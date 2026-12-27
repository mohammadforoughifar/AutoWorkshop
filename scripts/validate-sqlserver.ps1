# AutoWorkshop SQL Server validation run (Windows).
#
# Full sequence (each step reported PASS/FAIL, exit code non-zero on any failure):
#   1. Preflight: sqlcmd / dotnet present, server reachable
#   2. Create the target database if it does not exist yet
#   3. Safety BACKUP of the existing database (before any migration)
#   4. dotnet build + dotnet test (full suite)
#   5. dotnet publish (API)
#   6. Start API with Database:AutoMigrate=true against the target DB, poll /api/health
#   7. Post-migration BACKUP
#   8. Restore the fresh backup into <DB>_Verify (with MOVE clauses), verify tables
#   9. Start API against the verify DB, poll /api/health
#  10. __EFMigrationsHistory sanity (count + latest migration id)
#
# The verify database is only ever dropped/recreated when its name ends in "_Verify".
#
# Usage (PowerShell, from repo root):
#   powershell -ExecutionPolicy Bypass -File .\scripts\validate-sqlserver.ps1
#   .\scripts\validate-sqlserver.ps1 -User sa -Password 'Strong!Pass' -SkipTests
#
# Parameters mirror backup-database.ps1. ApiKey is random-generated when omitted.
param(
    [string]$Server = "localhost",
    [string]$Database = "AutoWorkshopDb",
    [string]$VerifyDatabase = "",
    [string]$BackupFolder = "C:\AutoWorkshopBackups",
    [string]$User = "",
    [string]$Password = "",
    [string]$ApiKey = "",
    [int]$ApiPort = 5101,
    [switch]$SkipTests,
    [switch]$SkipPublish,
    [switch]$SkipRestore,
    [switch]$DropVerify
)

$ErrorActionPreference = 'Continue'
$Root = Split-Path -Parent $PSScriptRoot
Set-Location $Root
$Log = Join-Path $Root 'sqlserver-validation.log'
$ApiLog = Join-Path $Root 'api-validation.log'
$ApiErrLog = Join-Path $Root 'api-validation.err.log'
if ([string]::IsNullOrWhiteSpace($VerifyDatabase)) { $VerifyDatabase = "${Database}_Verify" }
if ([string]::IsNullOrWhiteSpace($ApiKey)) {
    $bytes = New-Object byte[] 24
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $ApiKey = -join ($bytes | ForEach-Object { $_.ToString('x2') })
}

$script:PassN = 0
$script:FailN = 0
$script:Results = @()
$script:ApiProcess = $null

function Note([string]$Msg) {
    $line = "[{0}] {1}" -f (Get-Date -Format 'HH:mm:ss'), $Msg
    Write-Host $line
    Add-Content -Path $Log -Value $line
}
function Ok([string]$Msg)   { $script:PassN++; $script:Results += "PASS  $Msg"; Note "PASS  $Msg" }
function Bad([string]$Msg)  { $script:FailN++; $script:Results += "FAIL  $Msg"; Note "FAIL  $Msg" }
function Escape-Sql([string]$S) { return $S.Replace("'", "''") }
function Test-Ident([string]$S) { return ($S -match '^[A-Za-z0-9_]+$') }

$auth = @()
if ($User) { $auth = @('-U', $User, '-P', $Password) } else { $auth = @('-E') }

function Invoke-SqlScalar([string]$Query, [string]$Db = '') {
    $args = @('-S', $Server) + $auth + @('-b', '-h', '-1', '-W')
    if ($Db) { $args += @('-d', $Db) }
    $args += @('-Q', "SET NOCOUNT ON; $Query")
    $out = & sqlcmd @args 2>$null
    if ($LASTEXITCODE -ne 0 -or $null -eq $out) { return '' }
    return (($out | Select-Object -First 1).ToString().Trim())
}
function Invoke-SqlBatch([string]$Batch, [string]$Db = '') {
    $args = @('-S', $Server) + $auth + @('-b')
    if ($Db) { $args += @('-d', $Db) }
    $args += @('-Q', $Batch)
    & sqlcmd @args >> $Log 2>&1
    return ($LASTEXITCODE -eq 0)
}

function Start-Api([string]$DbName) {
    $conn = "Server=$Server;Database=$DbName;TrustServerCertificate=True"
    if ($User) { $conn = "Server=$Server;Database=$DbName;User Id=$User;Password=$Password;TrustServerCertificate=True" }
    else { $conn = "$conn;Trusted_Connection=True" }
    $env:ConnectionStrings__Default = $conn
    $env:Database__Provider = 'SqlServer'
    $env:Database__AutoMigrate = 'true'
    $env:Api__ApiKey = $ApiKey
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    Note "Starting API against [$DbName] (log: api-validation.log) ..."
    $dll = Join-Path $Root 'publish\api\AutoWorkshop.Api.dll'
    $script:ApiProcess = Start-Process -FilePath 'dotnet' `
        -ArgumentList @($dll, '--urls', "http://127.0.0.1:$ApiPort") `
        -RedirectStandardOutput $ApiLog -RedirectStandardError $ApiErrLog -PassThru -NoNewWindow
}
function Wait-Health([int]$TimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if ($null -ne $script:ApiProcess -and $script:ApiProcess.HasExited) {
            Note "API exited early - see api-validation.log / api-validation.err.log"; return $false
        }
        try {
            $resp = Invoke-WebRequest -UseBasicParsing -TimeoutSec 3 -Uri "http://127.0.0.1:$ApiPort/api/health"
            if ($resp.StatusCode -eq 200) { return $true }
        } catch { }
        Start-Sleep -Seconds 2
    }
    return $false
}
function Stop-Api {
    if ($null -ne $script:ApiProcess -and -not $script:ApiProcess.HasExited) {
        Stop-Process -Id $script:ApiProcess.Id -Force -ErrorAction SilentlyContinue
        $null = $script:ApiProcess.WaitForExit(10000)
    }
    $script:ApiProcess = $null
}

# Builds MOVE clauses for restoring $Backup into $VerifyDatabase.
function Get-MoveClauses([string]$Backup) {
    $escBackup = Escape-Sql $Backup
    $rows = & sqlcmd -S $Server @auth -b -W -w 65535 -s '|' -h -1 -Q "RESTORE FILELISTONLY FROM DISK = N'$escBackup'" 2>$null
    if ($LASTEXITCODE -ne 0) { return '' }
    $moves = ''
    foreach ($line in $rows) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $parts = $line -split '\|'
        if ($parts.Count -lt 3) { continue }
        $logical = $parts[0].Trim(); $physical = $parts[1].Trim()
        if (-not $logical -or $logical.StartsWith('(') -or -not $physical) { continue }
        if ($physical.Contains('\')) {
            $idx = $physical.LastIndexOf('\'); $sep = '\'
        } else {
            $idx = $physical.LastIndexOf('/'); $sep = '/'
        }
        if ($idx -lt 0) { continue }
        $dir = $physical.Substring(0, $idx); $base = $physical.Substring($idx + 1)
        $newPath = "$dir$sep${VerifyDatabase}_$base"
        $moves += ", MOVE N'$(Escape-Sql $logical)' TO N'$(Escape-Sql $newPath)'"
    }
    return $moves
}

# --- main -------------------------------------------------------------------
'' | Set-Content -Path $Log
Note "AutoWorkshop SQL Server validation"
Note "Server=$Server Database=$Database VerifyDatabase=$VerifyDatabase BackupFolder=$BackupFolder"

try {
    # 1. Preflight
    $missing = @()
    foreach ($tool in @('sqlcmd', 'dotnet')) {
        if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { $missing += $tool }
    }
    if ($missing.Count -eq 0) { Ok "tools present (sqlcmd, dotnet)" } else { Bad "tools present (missing: $($missing -join ', '))" }

    if (-not (Test-Ident $Database) -or -not (Test-Ident $VerifyDatabase)) {
        Bad "database names are simple identifiers"; Note "ABORT: invalid database name(s)."; return
    }
    if ($VerifyDatabase.EndsWith('_Verify')) { Ok "verify database name guard (*_Verify)" }
    else { Bad "verify database name guard (*_Verify)"; Note "ABORT: VerifyDatabase must end with _Verify"; return }
    if ($VerifyDatabase -eq $Database) { Bad "verify database differs from target database"; return }

    $version = Invoke-SqlScalar 'SELECT @@VERSION'
    if ($version) { Ok "SQL Server reachable: $($version.Substring(0, [Math]::Min(80, $version.Length)))" }
    else { Bad "SQL Server reachable"; Note "ABORT: cannot connect - check server, credentials, firewall (1433)."; return }

    # 2. Create target database if needed
    $dbId = Invoke-SqlScalar "SELECT DB_ID(N'$(Escape-Sql $Database)')"
    if (-not $dbId -or $dbId -eq 'NULL') {
        if (Invoke-SqlBatch "CREATE DATABASE [$Database]") { Ok "database [$Database] created" } else { Bad "database [$Database] created" }
    } else {
        Ok "database [$Database] already exists (id=$dbId)"
    }

    # 3. Safety backup before migrations
    $backupParams = @{ Server = $Server; Database = $Database; BackupFolder = $BackupFolder }
    if ($User) { $backupParams['User'] = $User; $backupParams['Password'] = $Password }
    & (Join-Path $Root 'scripts\backup-database.ps1') @backupParams >> $Log 2>&1
    if ($LASTEXITCODE -eq 0) { Ok "pre-migration safety backup" } else { Bad "pre-migration safety backup" }

    # 4. Build + test
    if ($SkipTests) {
        Note "SKIP  build+tests (-SkipTests)"
    } else {
        & dotnet build AutoWorkshop.sln -c Release --nologo >> $Log 2>&1
        if ($LASTEXITCODE -eq 0) { Ok "dotnet build (Release)" } else { Bad "dotnet build (Release)" }
        & dotnet test AutoWorkshop.sln -c Release --nologo --no-build >> $Log 2>&1
        if ($LASTEXITCODE -eq 0) { Ok "dotnet test (full suite)" } else { Bad "dotnet test (full suite) - see log" }
    }

    # 5. Publish API
    $apiDll = Join-Path $Root 'publish\api\AutoWorkshop.Api.dll'
    if ($SkipPublish -and (Test-Path $apiDll)) {
        Note "SKIP  publish (-SkipPublish, existing output reused)"
    } else {
        & dotnet publish src\AutoWorkshop.Api -c Release -o publish\api --nologo >> $Log 2>&1
        if ($LASTEXITCODE -eq 0) { Ok "dotnet publish API" } else { Bad "dotnet publish API" }
    }

    # 6. AutoMigrate + health on target DB
    if (Test-Path $apiDll) {
        Start-Api $Database
        if (Wait-Health 240) { Ok "API healthy on target DB (migrations applied)" } else { Bad "API healthy on target DB - see api-validation.log" }
        Stop-Api
    } else {
        Bad "API healthy on target DB (no published API)"
    }

    # 7+8. Post-migration backup + restore-verify
    if ($SkipRestore) {
        Note "SKIP  backup/restore-verify (-SkipRestore)"
    } else {
        & (Join-Path $Root 'scripts\backup-database.ps1') @backupParams >> $Log 2>&1
        if ($LASTEXITCODE -eq 0) { Ok "post-migration backup" } else { Bad "post-migration backup" }

        $bak = Get-ChildItem $BackupFolder -Filter "$Database-*.bak" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        $moves = ''
        if ($bak) { $moves = Get-MoveClauses $bak.FullName }
        if ($moves) {
            $escVerify = Escape-Sql $VerifyDatabase
            $restoreSql = "IF DB_ID(N'$escVerify') IS NOT NULL BEGIN ALTER DATABASE [$VerifyDatabase] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$VerifyDatabase]; END; " +
                          "RESTORE DATABASE [$VerifyDatabase] FROM DISK = N'$(Escape-Sql $bak.FullName)' WITH REPLACE, STATS = 5$moves;"
            if (Invoke-SqlBatch $restoreSql) {
                Ok "restore-verify into [$VerifyDatabase] (with MOVE)"
                $tables = Invoke-SqlScalar 'SELECT COUNT(*) FROM sys.tables' $VerifyDatabase
                $tablesInt = 0
                if ([int]::TryParse($tables, [ref]$tablesInt) -and $tablesInt -gt 30) { Ok "verify DB table count ($tablesInt)" }
                else { Bad "verify DB table count (got '$tables')" }
            } else {
                Bad "restore-verify into [$VerifyDatabase]"
            }
        } else {
            Bad "restore-verify (cannot parse FILELISTONLY)"
        }

        # 9. Health on verify DB
        if (Test-Path $apiDll) {
            Start-Api $VerifyDatabase
            if (Wait-Health 120) { Ok "API healthy on verify DB" } else { Bad "API healthy on verify DB - see api-validation.log" }
            Stop-Api
        }
        if ($DropVerify) {
            $escVerify = Escape-Sql $VerifyDatabase
            $dropped = Invoke-SqlBatch "IF DB_ID(N'$escVerify') IS NOT NULL BEGIN ALTER DATABASE [$VerifyDatabase] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$VerifyDatabase]; END"
            if ($dropped) { Note "verify database dropped (-DropVerify)" } else { Note "WARN: could not drop verify database" }
        } else {
            Note "NOTE: verify database [$VerifyDatabase] kept for inspection (use -DropVerify to drop it)"
        }
    }

    # 10. Migration history sanity
    $migCount = Invoke-SqlScalar 'SELECT COUNT(*) FROM __EFMigrationsHistory' $Database
    $migLatest = Invoke-SqlScalar 'SELECT TOP 1 MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId DESC' $Database
    $migInt = 0
    if ([int]::TryParse($migCount, [ref]$migInt) -and $migInt -gt 0) {
        Ok "EF migrations applied: $migInt (latest: $migLatest)"
    } else {
        Bad "EF migrations applied (history table missing/empty)"
    }
}
finally {
    Stop-Api
    Note "================ SUMMARY ================"
    foreach ($r in $script:Results) { Note $r }
    Note "PASS=$script:PassN FAIL=$script:FailN  (full log: sqlserver-validation.log)"
}
if ($script:FailN -gt 0) { exit 1 } else { exit 0 }
