@echo off
chcp 65001 >nul
echo.
echo  === Instalador do Prestigio Host Mods ===
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0InstalarPrestigio.ps1"
echo.
pause
