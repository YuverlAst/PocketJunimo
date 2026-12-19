@echo off
chcp 65001 >nul
title 鹈鹕镇掌中宝 (PelicanPocket) 一键安装与配置向导
set "SCRIPT_DIR=%~dp0"
if exist "%SCRIPT_DIR%PelicanPocketInstaller.ps1" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%PelicanPocketInstaller.ps1"
) else if exist "%SCRIPT_DIR%tools\PelicanPocketInstaller.ps1" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%tools\PelicanPocketInstaller.ps1"
) else (
    echo [错误] 未找到 PelicanPocketInstaller.ps1，请完整解压发布压缩包后再双击运行。
    pause
    exit /b 1
)
