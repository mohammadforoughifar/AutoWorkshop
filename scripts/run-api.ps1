# Run the API alone (separate window with visible logs)
param([switch]$Demo)
if (Get-NetTCPConnection -LocalPort 5101 -State Listen -ErrorAction SilentlyContinue) {
    Write-Host 'Port 5101 is already in use - an old API window is still running. Close it first, or check http://localhost:5101/api/health' -ForegroundColor Yellow
    pause; exit 1
}
$root = Split-Path -Parent $PSScriptRoot
Set-Location (Join-Path $root 'src\AutoWorkshop.Api')
if ($Demo) {
    $env:Database__Provider = 'Sqlite'
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    Write-Host 'Demo mode: local SQLite database' -ForegroundColor Yellow
}
Write-Host 'Starting API on http://localhost:5101  (Health: /api/health - Swagger: /swagger)' -ForegroundColor Green
dotnet run --urls http://localhost:5101
Write-Host ''
Write-Host 'API stopped. The red error above is the reason - fix it before running Web.' -ForegroundColor Red
pause
