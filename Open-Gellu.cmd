@echo off
setlocal
set "EDITOR=%ProgramFiles%\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe"
if not exist "%EDITOR%" (
  echo Open this folder with Unity 6000.7.0f1 in Unity Hub.
  pause
  exit /b 1
)
start "Gellu" "%EDITOR%" -projectPath "%~dp0." -executeMethod Gellu.GelluChecks.OpenPrototype
