@echo off
rem Attack probes against the running API. Usage: demo-kit\probes.cmd [-BaseUrl http://localhost:8080]
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0probes.ps1" %*
exit /b %ERRORLEVEL%
