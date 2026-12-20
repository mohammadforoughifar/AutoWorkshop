# Build the production (Publish) output of both services into the publish folder
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
dotnet publish src\AutoWorkshop.Api -c Release -o publish\api --nologo
dotnet publish src\AutoWorkshop.Web -c Release -o publish\web --nologo
Write-Host ''
Write-Host 'Published:' -ForegroundColor Green
Write-Host '  API: publish\api\AutoWorkshop.Api.dll  (port 5101)'
Write-Host '  Web: publish\web\AutoWorkshop.Web.dll  (port 5102)'
Write-Host 'Next: edit publish\api\appsettings.json (SQL connection), then run scripts\install-services.ps1 as Administrator.'
