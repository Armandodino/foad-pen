@echo off
rem ================================================================
rem  Foad Pen - tests de l'import SVG (reutilisations <use>, signalements)
rem
rem  Compile tests\SvgTests.exe avec le compilateur C# de Windows, puis le
rem  lance sur les schemas integres. Le test ne demarre pas Foad Pen,
rem  n'ouvre aucune fenetre, n'ecrit aucun fichier et n'accede pas au reseau.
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

echo Compilation des tests SVG...
if exist "tests\SvgTests.exe" del /q "tests\SvgTests.exe"
"%FW%\csc.exe" /nologo /target:exe /codepage:65001 /out:tests\SvgTests.exe /main:FoadPen.Tests.SvgTests %REFS% src\*.cs tests\SvgTests.cs
if not exist "tests\SvgTests.exe" (
  echo.
  echo [ERREUR] La compilation des tests a echoue : voir les messages ci-dessus.
  goto :fin
)
echo.
chcp 65001 >nul
"tests\SvgTests.exe" assets\schemas
echo.
if errorlevel 1 (echo Des verifications ont echoue.) else (echo Tous les tests sont passes.)

:fin
if /i not "%~1"=="/q" pause
