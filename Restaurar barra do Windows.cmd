@echo off
setlocal
if not exist "%~dp0bin\AuroraDock.exe" (
  echo Executavel nao encontrado. Compile o Aurora Dock primeiro.
  pause
  exit /b 1
)
start "" "%~dp0bin\AuroraDock.exe" --restore-taskbar
