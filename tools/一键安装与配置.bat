@echo off
setlocal
set "SCRIPT_DIR=%~dp0"
if exist "%SCRIPT_DIR%PelicanPocketInstaller.ps1" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%PelicanPocketInstaller.ps1"
    set "EXIT_CODE=%ERRORLEVEL%"
) else if exist "%SCRIPT_DIR%tools\PelicanPocketInstaller.ps1" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%tools\PelicanPocketInstaller.ps1"
    set "EXIT_CODE=%ERRORLEVEL%"
) else (
    echo [ERROR] PelicanPocketInstaller.ps1 not found. Please extract the full zip archive first.
    pause
    exit /b 1
)
if not "%EXIT_CODE%"=="0" (
    echo.
    echo [ERROR] Installer exited with code %EXIT_CODE%.
    pause
)
exit /b %EXIT_CODE%
