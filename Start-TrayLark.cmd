@echo off
setlocal
cd /d "%~dp0"
if exist "build\TrayLark.exe" goto launch
call build.cmd
if errorlevel 1 (
  echo Build failed. See the compiler messages above.
  pause
  exit /b 1
)
:launch
start "" "%~dp0build\TrayLark.exe"
