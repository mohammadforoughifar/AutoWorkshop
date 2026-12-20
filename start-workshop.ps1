# AutoWorkshop launcher (Windows): starts API (5101) first, then Web (5102)
#   powershell -ExecutionPolicy Bypass -File .\start-workshop.ps1
#   powershell -ExecutionPolicy Bypass -File .\start-workshop.ps1 -Demo   (no SQL Server needed)
param([switch]$Demo)

$root = Split-Path -Parent $MyInvocation.MyCommand.Path

function Test-ApiHealth {
    try {
        $h = Invoke-RestMethod -Uri 'http://localhost:5101/api/health' -TimeoutSec 2
        return $h.status -eq 'ok'
    } catch { return $false }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Host '.NET 8 SDK not found. Install it from dotnet.microsoft.com' -ForegroundColor Red
    pause; exit 1
}

if (Test-ApiHealth) {
    Write-Host 'API is already running and healthy on port 5101.' -ForegroundColor Green
} else {
    $apiScript = Join-Path $root 'scripts\run-api.ps1'
    $apiArgs = @('-ExecutionPolicy', 'Bypass', '-NoExit', '-File', "`"$apiScript`"")
    if ($Demo) { $apiArgs += '-Demo' }
    Write-Host 'Starting API in a separate window...' -ForegroundColor Green
    Start-Process powershell.exe -ArgumentList $apiArgs | Out-Null

    $ok = $false
    foreach ($i in 1..90) {
        Start-Sleep -Seconds 1
        if (Test-ApiHealth) { $ok = $true; break }
    }
    if (-not $ok) {
        Write-Host ''
        Write-Host 'API did not become healthy within 90 seconds.' -ForegroundColor Red
        Write-Host 'Look at the API PowerShell window: the first red error there is the real cause.' -ForegroundColor Yellow
        Write-Host 'Also open http://localhost:5101/api/health - it shows the exact database error.' -ForegroundColor Yellow
        pause; exit 1
    }
}

$webBusy = Get-NetTCPConnection -LocalPort 5102 -State Listen -ErrorAction SilentlyContinue
if ($webBusy) {
    Write-Host 'Web is already running on port 5102 - reusing it (close its old window if you want a fresh one).' -ForegroundColor Yellow
} else {
    $webScript = Join-Path $root 'scripts\run-web.ps1'
    Start-Process powershell.exe -ArgumentList @('-ExecutionPolicy', 'Bypass', '-NoExit', '-File', "`"$webScript`"") | Out-Null
}
Write-Host ''
Write-Host 'Both services are starting:' -ForegroundColor Green
Write-Host '  Web (main app):  http://localhost:5102'
Write-Host '  API + Swagger:   http://localhost:5101/swagger'
Write-Host 'To stop: close both PowerShell windows.' -ForegroundColor Yellow
Start-Sleep -Seconds 4
Start-Process 'http://localhost:5102'
