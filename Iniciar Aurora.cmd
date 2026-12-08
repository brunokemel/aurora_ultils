@echo off
setlocal
if not exist "%~dp0bin\AuroraDock.exe" (
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
  if errorlevel 1 (
    echo Nao foi possivel compilar o Aurora Dock.
    pause
    exit /b 1
  )
)
start "" "%~dp0bin\AuroraDock.exe" %*
