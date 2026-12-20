@echo off
rem ================================================================
rem  Foad Pen - tests de l'editeur visuel de formules
rem
rem  Compile tests\FormulaTests.exe avec le compilateur C# de Windows,
rem  puis le lance. Le test ne demarre pas Foad Pen, n'ouvre aucune
rem  fenetre et n'ecrit aucun fichier (ni seance, ni reglages, ni Bureau).
rem ================================================================
setlocal EnableDelayedExpansion
cd /d "%~dp0\.."

set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FW%\csc.exe" set "FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FW%\csc.exe" (
  echo [ERREUR] .NET Framework 4 introuvable sur ce PC.
  goto :fin
)
set "WPF=%FW%\WPF"
set "REFS=/r:"%WPF%\PresentationCore.dll" /r:"%WPF%\PresentationFramework.dll" /r:"%WPF%\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" /r:System.Xml.dll /r:System.Core.dll"

echo Compilation des tests...
if exist "tests\FormulaTests.exe" del /q "tests\FormulaTests.exe"
"%FW%\csc.exe" /nologo /target:exe /codepage:65001 /out:tests\FormulaTests.exe /main:FoadPen.Tests.FormulaTests %REFS% src\*.cs tests\FormulaTests.cs
if not exist "tests\FormulaTests.exe" (
  echo.
  echo [ERREUR] La compilation des tests a echoue : voir les messages ci-dessus.
  goto :fin
)
echo.
chcp 65001 >nul
"tests\FormulaTests.exe"
echo.
if errorlevel 1 (echo Des verifications ont echoue.) else (echo Tous les tests sont passes.)

:fin
if /i not "%~1"=="/q" pause
