# Restore the database from a backup file - WARNING: current database will be REPLACED!
# NOTE: this script restores into the SAME database name (no MOVE clauses).
# To restore into a differently-named verify database, use scripts\validate-sqlserver.ps1
# (it builds MOVE clauses from RESTORE FILELISTONLY) or restore manually with MOVE.
# Example: .\scripts\restore-database.ps1 -BackupFile "C:\AutoWorkshopBackups\AutoWorkshopDb-20260101-233000.bak"
param(
    [Parameter(Mandatory = $true)][string]$BackupFile,
    [string]$Server = "localhost",
    [string]$Database = "AutoWorkshopDb",
    [string]$User = "",
    [string]$Password = "",
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path $BackupFile)) { throw "Backup file not found: $BackupFile" }
if (-not $Force) {
    $answer = Read-Host "WARNING: Database [$Database] on $Server will be REPLACED by this backup. Type YES to continue"
    if ($answer -ne 'YES') { Write-Host 'Cancelled.'; exit 1 }
}
$auth = @()
if ($User) { $auth = @('-U', $User, '-P', $Password) } else { $auth = @('-E') }

$sql = @"
ALTER DATABASE [$Database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE [$Database] FROM DISK = N'$BackupFile' WITH REPLACE, STATS = 10;
ALTER DATABASE [$Database] SET MULTI_USER;
"@
Write-Host "Restoring $BackupFile -> [$Database] on $Server ..."
& sqlcmd -S $Server @auth -b -Q $sql
if ($LASTEXITCODE -ne 0) { throw "RESTORE failed with exit code $LASTEXITCODE" }
Write-Host 'Restore completed. Start the API and check /api/health.' -ForegroundColor Green
