# Run the whole automated test suite (all must pass)
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
dotnet test AutoWorkshop.sln --nologo
