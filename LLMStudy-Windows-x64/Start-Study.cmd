@echo off
setlocal
"%~dp0python\python.exe" -B -u "%~dp0study.py" %*
set "study_result=%errorlevel%"
if not "%study_result%"=="0" if "%~1"=="" pause
exit /b %study_result%
