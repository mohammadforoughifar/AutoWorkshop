@echo off
REM AutoWorkshop launcher: double-click this file (real SQL Server mode)
REM Demo mode without SQL Server: run  start-workshop.bat demo  from a command line
if /I "%~1"=="demo" (
    powershell -ExecutionPolicy Bypass -File "%~dp0start-workshop.ps1" -Demo
) else (
    powershell -ExecutionPolicy Bypass -File "%~dp0start-workshop.ps1"
)
pause
