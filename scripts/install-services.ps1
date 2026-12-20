# Install API and Web as Windows Services (always-on, auto-start with Windows)
# Prerequisite: run scripts\publish.ps1 first and set publish\api\appsettings.json
# Run as Administrator:
#   powershell -ExecutionPolicy Bypass -File .\scripts\install-services.ps1
param([string]$InstallRoot = "")

$ErrorActionPreference = 'Stop'
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this script as Administrator.'
}
$root = Split-Path -Parent $PSScriptRoot
if (-not $InstallRoot) { $InstallRoot = Join-Path $root 'publish' }
$dotnet = (Get-Command dotnet).Source

function Install-One($name, $dll, $port) {
    $bin = "`"$dotnet`" `"$dll`" --urls http://0.0.0.0:$port"
    if (Get-Service $name -ErrorAction SilentlyContinue) {
        Stop-Service $name -ErrorAction SilentlyContinue
        sc.exe delete $name | Out-Null
        Start-Sleep -Seconds 2
    }
    sc.exe create $name binPath= $bin start= auto DisplayName= "AutoWorkshop $name" | Out-Null
    sc.exe failure $name reset= 86400 actions= restart/60000/restart/60000/restart/60000 | Out-Null
    sc.exe description $name "AutoWorkshop service ($name) on port $port" | Out-Null
    Start-Service $name
    Write-Host "$name service installed and started on port $port" -ForegroundColor Green
}

Install-One 'AutoWorkshop-Api' (Join-Path $InstallRoot 'api\AutoWorkshop.Api.dll') 5101
Install-One 'AutoWorkshop-Web' (Join-Path $InstallRoot 'web\AutoWorkshop.Web.dll') 5102

Write-Host ''
Write-Host 'Check: http://localhost:5101/api/health  and  http://localhost:5102' -ForegroundColor Cyan
Write-Host 'Services panel: services.msc -> AutoWorkshop-Api / AutoWorkshop-Web'
Write-Host 'Uninstall: scripts\uninstall-services.ps1'
