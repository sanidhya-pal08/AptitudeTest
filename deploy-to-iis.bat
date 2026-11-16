@echo off
title Deploy AptitudeTest to IIS
echo Requesting administrator execution...
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0deploy-to-iis.ps1"
echo.
pause
