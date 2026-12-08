@echo off
rem Security gate. Usage: demo-kit\gate.cmd [-SkipImage]
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0gate.ps1" %*
exit /b %ERRORLEVEL%
