@echo off
setlocal
cd /d "%~dp0"
set "UNITY=%LOCALAPPDATA%\Programs\Unity\Hub\Editor\6000.3.31f1\Editor\Unity.exe"
if not exist "%UNITY%" set "UNITY=%ProgramFiles%\Unity\Hub\Editor\6000.3.31f1\Editor\Unity.exe"
if not exist "%UNITY%" (
  echo Unity 6000.3.31f1 introuvable. Consulter Documentation\Installation.md.
  pause
  exit /b 2
)
start "" "%UNITY%" -projectPath "%~dp0ProjetUnity" -force-d3d11 -executeMethod Sylve.Editeur.Fabrique.Ouvrir
