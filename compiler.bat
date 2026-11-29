@echo off
rem ================================================================
rem  Foad Pen - compilation
rem  (c) 2026 FOAD - Universite Jean Lorougnon Guede (UJLoG)
rem
rem  Utilise le compilateur C# fourni avec Windows (.NET Framework 4.x,
rem  present sur Windows 8, 10 et 11). Aucun logiciel a installer.
rem ================================================================
setlocal EnableDelayedExpansion
cd /d "%~dp0"

set "FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FW%\csc.exe" set "FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FW%\csc.exe" (
  echo [ERREUR] .NET Framework 4 introuvable sur ce PC.
  goto :fin
)
set "WPF=%FW%\WPF"
set "REFS=/r:"%WPF%\PresentationCore.dll" /r:"%WPF%\PresentationFramework.dll" /r:"%WPF%\WindowsBase.dll" /r:"%FW%\System.Xaml.dll" /r:System.Xml.dll /r:System.Core.dll"
set "RES=/resource:assets\logo.png,FoadPen.logo.png /resource:assets\logo_small.png,FoadPen.logo_small.png"
for %%f in (assets\schemas\*.svg) do set "RES=!RES! /resource:assets\schemas\%%~nxf,FoadPen.schemas.%%~nxf"

echo Compilation de Foad Pen...
if exist "FoadPen.exe" del /q "FoadPen.exe"
"%FW%\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /out:FoadPen.exe /win32icon:assets\FoadPen.ico %REFS% !RES! src\*.cs
if not exist "FoadPen.exe" (
  echo Nouvel essai sans icone...
  "%FW%\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /out:FoadPen.exe %REFS% !RES! src\*.cs
)
if not exist "FoadPen.exe" (
  echo.
  echo [ERREUR] La compilation a echoue. Envoyez le message ci-dessus a l'equipe FOAD.
  goto :fin
)
echo.
echo OK : FoadPen.exe a ete cree dans ce dossier.

:fin
if /i not "%~1"=="/q" pause
