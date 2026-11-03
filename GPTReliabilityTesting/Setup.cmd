@echo off
setlocal
pushd "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Setup.ps1" %*
set "RESULT=%ERRORLEVEL%"
popd
echo.
pause
exit /b %RESULT%
