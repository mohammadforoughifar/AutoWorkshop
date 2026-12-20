# Register the daily backup in Windows Task Scheduler (every night at 23:30)
# Run as Administrator:
#   powershell -ExecutionPolicy Bypass -File .\scripts\register-backup-task.ps1
param(
    [string]$Server = "localhost",
    [string]$Database = "AutoWorkshopDb",
    [string]$BackupFolder = "C:\AutoWorkshopBackups",
    [int]$KeepCount = 14,
    [string]$At = "23:30"
)

$root = Split-Path -Parent $PSScriptRoot
$script = Join-Path $root 'scripts\backup-database.ps1'
$arguments = "-ExecutionPolicy Bypass -File `"$script`" -Server `"$Server`" -Database `"$Database`" -BackupFolder `"$BackupFolder`" -KeepCount $KeepCount"

$action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $arguments
$trigger = New-ScheduledTaskTrigger -Daily -At $At
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Hours 1)
Register-ScheduledTask -TaskName 'AutoWorkshop-DatabaseBackup' -Action $action -Trigger $trigger `
    -Settings $settings -Description 'AutoWorkshop daily SQL Server backup with rotation' -Force | Out-Null

Write-Host "Scheduled task 'AutoWorkshop-DatabaseBackup' registered: daily at $At" -ForegroundColor Green
Write-Host "Test it now: Start-ScheduledTask -TaskName 'AutoWorkshop-DatabaseBackup'"
