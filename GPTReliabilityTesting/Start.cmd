@echo off
setlocal
pushd "%~dp0"
if not exist ".venv\Scripts\python.exe" goto missing
".venv\Scripts\python.exe" "project.py" menu
set "RESULT=%ERRORLEVEL%"
popd
exit /b %RESULT%
:missing
echo Run Setup.cmd first to create the local Python environment.
popd
pause
exit /b 1
