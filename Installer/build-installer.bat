@echo off
setlocal
cd /d "%~dp0\.."

echo [1/2] Publishing self-contained win-x64 build...
dotnet publish CertManagerCS.csproj -c Release -r win-x64 --self-contained true -o publish
if errorlevel 1 exit /b 1

echo [2/2] Building installer with Inno Setup...
set ISCC=
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"
if "%ISCC%"=="" (
  echo Inno Setup 6 not found. Install it from https://jrsoftware.org/isdl.php
  exit /b 1
)
"%ISCC%" Installer\CertManager.iss
if errorlevel 1 exit /b 1

echo Done. Installer is in Installer\Output
endlocal
