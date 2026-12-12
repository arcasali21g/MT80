@echo off
setlocal
set "MT80_ADDRESS=20223306A2E1"
"%~dp0MT80-Bluetooth.exe" serve %MT80_ADDRESS%
if errorlevel 1 pause
