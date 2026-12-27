@echo off
setlocal
cd /d "%~dp0"
if exist "%LOCALAPPDATA%\OrclDev\dotnet\dotnet.exe" set "DOTNET_ROOT_X64=%LOCALAPPDATA%\OrclDev\dotnet"
if exist current.txt (
  set /p active=<current.txt
)
if defined active if exist "%~dp0%active%\OrclGANTT.exe" (
  start "" "%~dp0%active%\OrclGANTT.exe"
  exit /b
)
if exist "%~dp0..\dist\OrclGANTT.exe" (
  start "" "%~dp0..\dist\OrclGANTT.exe"
  exit /b
)
echo Build the project first. See README.md.
pause
