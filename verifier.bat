@echo off
rem Foad Pen - lance l'application et sa verification automatique
rem (resultat affiche a l'ecran et enregistre dans Bureau\Foad Pen\verification.txt)
cd /d "%~dp0"
if not exist "FoadPen.exe" call compiler.bat /q
if not exist "FoadPen.exe" ( pause & exit /b 1 )
taskkill /im FoadPen.exe /f >nul 2>&1
start "" "FoadPen.exe" /test
