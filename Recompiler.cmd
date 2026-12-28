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
if not exist "Sessions" mkdir "Sessions"
echo Compilation de la scene enregistree. Fermer au prealable le lecteur et cet editeur Unity.
"%UNITY%" -batchmode -quit -force-d3d11 -projectPath "%~dp0ProjetUnity" -executeMethod Sylve.Editeur.Fabrique.Compiler -logFile "%~dp0Sessions\compilation.log"
if errorlevel 1 (
  echo Echec. Voir Sessions\compilation.log.
  pause
  exit /b 1
)
echo Lecteur mis a jour dans Application\Sylve.exe
pause
