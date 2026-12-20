# Remove the AutoWorkshop Windows services (run as Administrator)
foreach ($name in 'AutoWorkshop-Api', 'AutoWorkshop-Web') {
    if (Get-Service $name -ErrorAction SilentlyContinue) {
        Stop-Service $name -ErrorAction SilentlyContinue
        sc.exe delete $name | Out-Null
        Write-Host "$name removed"
    }
}
Write-Host 'Done.'
