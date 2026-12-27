@echo off
setlocal
cd /d "%~dp0"
if exist "%LOCALAPPDATA%\OrclDev\dotnet\dotnet.exe" set "DOTNET_ROOT_X64=%LOCALAPPDATA%\OrclDev\dotnet"
if exist "%~dp0dist\OrclGANTT.exe" (
  start "" "%~dp0dist\OrclGANTT.exe"
) else (
  echo Build the project first. See README.md.
  pause
)
