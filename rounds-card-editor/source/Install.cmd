@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0Install.ps1" %*
if errorlevel 1 echo Installation failed. See README.md for manual installation.
pause
