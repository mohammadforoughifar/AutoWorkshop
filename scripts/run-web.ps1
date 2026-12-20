# Run the Web app alone (API must already be healthy on port 5101)
if (Get-NetTCPConnection -LocalPort 5102 -State Listen -ErrorAction SilentlyContinue) {
    Write-Host 'Port 5102 is already in use - an old Web window is still running. Close it first, or just use the already-open app at http://localhost:5102' -ForegroundColor Yellow
    pause; exit 1
}
$root = Split-Path -Parent $PSScriptRoot
Set-Location (Join-Path $root 'src\AutoWorkshop.Web')
$env:ApiBaseUrl = 'http://localhost:5101'
Write-Host 'Starting Web on http://localhost:5102 (API must be running on 5101)' -ForegroundColor Green
dotnet run --urls http://localhost:5102
pause
