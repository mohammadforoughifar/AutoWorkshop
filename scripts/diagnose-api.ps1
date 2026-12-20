# AutoWorkshop API diagnostics:
# - Records dotnet SDK/runtime versions (a very common cause: project needs .NET 8)
# - Tries to start the API for up to 60 seconds and saves its full output to api-startup-log.txt
# Run:  powershell -ExecutionPolicy Bypass -File .\scripts\diagnose-api.ps1
# Then send us the content of api-startup-log.txt (at least the last 40 lines).

$root = Split-Path -Parent $PSScriptRoot
$logFile = Join-Path $root 'api-startup-log.txt'
$apiDir = Join-Path $root 'src\AutoWorkshop.Api'

"=== AutoWorkshop API diagnostics $(Get-Date -Format s) ===" | Set-Content $logFile
"" | Add-Content $logFile
"--- dotnet info ---" | Add-Content $logFile
try {
    ("SDKs:") | Add-Content $logFile
    (& dotnet --list-sdks 2>&1) | Add-Content $logFile
    ("Runtimes:") | Add-Content $logFile
    (& dotnet --list-runtimes 2>&1) | Add-Content $logFile
    $sdks = & dotnet --list-sdks 2>$null
    if (-not ($sdks -match '^8\.')) {
        "" | Add-Content $logFile
        "WARNING: No .NET 8 SDK found above. This project targets .NET 8 - install .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0" | Add-Content $logFile
    }
} catch {
    "dotnet command FAILED: $($_.Exception.Message)" | Add-Content $logFile
    "Install .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0" | Add-Content $logFile
}

"" | Add-Content $logFile
"--- port check ---" | Add-Content $logFile
$busy = Get-NetTCPConnection -LocalPort 5101 -State Listen -ErrorAction SilentlyContinue
if ($busy) {
    "Port 5101 is ALREADY IN USE by PID $($busy.OwningProcess). Close that old process/window first." | Add-Content $logFile
} else {
    "Port 5101 is free." | Add-Content $logFile
}

"" | Add-Content $logFile
"--- starting API (max 60s) ---" | Add-Content $logFile
$outFile = Join-Path $root 'api-out.tmp'
$errFile = Join-Path $root 'api-err.tmp'
Remove-Item $outFile, $errFile -ErrorAction SilentlyContinue
$proc = Start-Process dotnet -ArgumentList @('run', '--urls', 'http://localhost:5101') -WorkingDirectory $apiDir `
    -RedirectStandardOutput $outFile -RedirectStandardError $errFile -PassThru -NoNewWindow

$healthy = $false
foreach ($i in 1..60) {
    Start-Sleep -Seconds 1
    if ($proc.HasExited) { break }
    try {
        $h = Invoke-RestMethod -Uri 'http://localhost:5101/api/health' -TimeoutSec 2
        "HEALTH RESPONSE: $($h | ConvertTo-Json -Compress)" | Add-Content $logFile
        $healthy = $true
        break
    } catch { }
}
if (-not $healthy) {
    try {
        $resp = Invoke-WebRequest -Uri 'http://localhost:5101/api/health' -TimeoutSec 3 -ErrorAction Stop
        "HEALTH HTTP $($resp.StatusCode): $($resp.Content)" | Add-Content $logFile
        $healthy = $true
    } catch {
        if ($_.Exception.Response) {
            $code = [int]$_.Exception.Response.StatusCode
            "HEALTH HTTP $code (API is up but database has a problem - see api output below)" | Add-Content $logFile
            $healthy = $true
        }
    }
}
if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
Start-Sleep -Seconds 1

"" | Add-Content $logFile
"--- API stdout ---" | Add-Content $logFile
if (Test-Path $outFile) { Get-Content $outFile | Add-Content $logFile }
"--- API stderr ---" | Add-Content $logFile
if (Test-Path $errFile) { Get-Content $errFile | Add-Content $logFile }
Remove-Item $outFile, $errFile -ErrorAction SilentlyContinue

"" | Add-Content $logFile
if ($healthy) {
    "RESULT: API started OK. If the Web still says API is down, start both with start-workshop.bat and keep both windows open." | Add-Content $logFile
} else {
    "RESULT: API failed to start. The real error is in the API output above (search for the first red/Exception line)." | Add-Content $logFile
}

Write-Host ''
Write-Host "Diagnostics saved to: $logFile" -ForegroundColor Green
Write-Host 'Please send the content of that file (at least the last 40 lines) so we can fix the exact error.' -ForegroundColor Yellow
Get-Content $logFile -Tail 30
pause
