# SQL Server backup for AutoWorkshop + automatic rotation of old backups
# Example:  powershell -ExecutionPolicy Bypass -File .\scripts\backup-database.ps1
# Example:  .\scripts\backup-database.ps1 -Server ".\SQLEXPRESS" -KeepCount 30
param(
    [string]$Server = "localhost",
    [string]$Database = "AutoWorkshopDb",
    [string]$BackupFolder = "C:\AutoWorkshopBackups",
    [int]$KeepCount = 14,
    [string]$User = "",
    [string]$Password = ""
)

$ErrorActionPreference = 'Stop'
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw "sqlcmd not found. Install SQL Server Command Line Utilities."
}
New-Item -ItemType Directory -Force -Path $BackupFolder | Out-Null

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$file = Join-Path $BackupFolder "$Database-$stamp.bak"
$log = Join-Path $BackupFolder 'backup.log'

$auth = @()
if ($User) { $auth = @('-U', $User, '-P', $Password) } else { $auth = @('-E') }

Write-Host "Backing up [$Database] from $Server -> $file"
& sqlcmd -S $Server @auth -b -Q "BACKUP DATABASE [$Database] TO DISK = N'$file' WITH INIT, COMPRESSION, STATS = 10"
if ($LASTEXITCODE -ne 0) {
    Add-Content $log "$(Get-Date -Format s) FAILED backup of $Database (exit $LASTEXITCODE)"
    throw "BACKUP failed with exit code $LASTEXITCODE"
}
$sizeMb = [math]::Round((Get-Item $file).Length / 1MB, 2)
Add-Content $log "$(Get-Date -Format s) OK $file ($sizeMb MB)"
Write-Host "Backup OK: $file ($sizeMb MB)" -ForegroundColor Green

# Rotation: keep only the newest KeepCount backups
$old = Get-ChildItem $BackupFolder -Filter "$Database-*.bak" | Sort-Object LastWriteTime -Descending | Select-Object -Skip $KeepCount
foreach ($f in $old) {
    Remove-Item $f.FullName -Force
    Add-Content $log "$(Get-Date -Format s) ROTATED OUT $($f.Name)"
    Write-Host "Removed old backup: $($f.Name)"
}
Write-Host "Done. Kept last $KeepCount backups in $BackupFolder"
