@echo off
setlocal
cd /d "%~dp0"
set "PYTHONNOUSERSITE=1"
set "PYTHONUTF8=1"
set "PYTHONHOME="
set "PYTHONPATH="
set "QT_PLUGIN_PATH="
set "QT_QPA_PLATFORM="
set "PATH=%~dp0.env;%~dp0.env\Library\bin;%~dp0.env\Scripts;%PATH%"
if not exist ".env\pythonw.exe" (
  echo Environnement Python absent. Consulter Documentation\Installation.md.
  pause
  exit /b 2
)
start "" "%~dp0.env\pythonw.exe" "%~dp0Entrainement\demarrage.pyw"
