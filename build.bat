@echo off
rem ============================================================
rem  VolumeGuard - one-click build (double-click this file)
rem
rem  This is only a wrapper; build.ps1 does the real work.
rem  ExecutionPolicy Bypass is limited to this single run
rem  because Windows blocks unsigned PowerShell scripts.
rem ============================================================

setlocal
cd /d "%~dp0"

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*

echo.
pause
endlocal
