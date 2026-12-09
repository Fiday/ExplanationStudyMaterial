@echo off
setlocal
pushd "%~dp0"
if not exist ".venv\Scripts\python.exe" goto missing
".venv\Scripts\python.exe" "project.py" %*
set "RESULT=%ERRORLEVEL%"
popd
exit /b %RESULT%
:missing
echo Run Setup.cmd first. Or use an existing Python with: python project.py --help
popd
exit /b 1
