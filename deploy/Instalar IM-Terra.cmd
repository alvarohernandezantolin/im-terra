@echo off
rem Instala IM-Terra para el usuario actual (no necesita administrador).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0instalar-paquete.ps1"
echo.
pause
