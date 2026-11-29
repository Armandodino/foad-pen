; =====================================================================
;  Foad Pen : programme d'installation (NSIS 3, Unicode)
;  © 2026 FOAD - Université Jean Lorougnon Guédé (UJLoG)
;  Conception et développement : Armando ANZAN
;
;  Construit par build_setup.sh :  makensis -DVERSION=2.3.0 FoadPen.nsi
;  Installation par utilisateur (pas de droits administrateur requis).
;  Une nouvelle version s'installe par-dessus l'ancienne : pas besoin de
;  désinstaller. Mode silencieux pour les mises à jour : /S /relancer
; =====================================================================
Unicode true
SetCompressor /SOLID lzma

!ifndef VERSION
  !define VERSION "2.3.0"
!endif
!define APPNAME   "Foad Pen"
!define EXENAME   "FoadPen.exe"
!define PUBLISHER "FOAD - Université Jean Lorougnon Guédé (UJLoG)"
!define AUTHOR    "Armando ANZAN"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\FoadPen"
!define APPKEY    "Software\FoadPen"
!define UNINSTEXE "Désinstaller Foad Pen.exe"

Name "${APPNAME}"
Caption "Installation de ${APPNAME} ${VERSION}"
UninstallCaption "Désinstallation de ${APPNAME}"
OutFile "FoadPen_Setup_${VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\Foad Pen"
InstallDirRegKey HKCU "${APPKEY}" "InstallDir"
RequestExecutionLevel user
BrandingText "${APPNAME} ${VERSION}  ·  FOAD UJLoG"
ShowInstDetails hide
ShowUninstDetails hide

!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"
!include "Sections.nsh"

; ---------------------------------------------------------------- apparence
!define MUI_ICON "FoadPen.ico"
!define MUI_UNICON "FoadPen.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "header.bmp"
!define MUI_HEADERIMAGE_UNBITMAP "header.bmp"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_SMALLDESC

!define MUI_WELCOMEPAGE_TITLE "Bienvenue dans l'installation de Foad Pen ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "Foad Pen est l'outil d'annotation à l'écran et de tableau numérique de la FOAD de l'Université Jean Lorougnon Guédé.$\r$\n$\r$\nIl permet d'écrire par-dessus n'importe quel support de cours, d'utiliser un tableau de 16 pages, d'insérer des formules mathématiques et des schémas de géosciences et d'hydrologie, au doigt, au stylet ou à la souris.$\r$\n$\r$\nConception et développement : ${AUTHOR}.$\r$\n$\r$\nSi une version précédente est installée, elle sera mise à jour : vos cours et vos réglages sont conservés.$\r$\n$\r$\nCliquez sur Suivant pour continuer."
!insertmacro MUI_PAGE_WELCOME
!define MUI_LICENSEPAGE_TEXT_TOP "Veuillez lire les conditions d'utilisation de Foad Pen."
!insertmacro MUI_PAGE_LICENSE "Conditions.txt"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "Foad Pen est installé"
!define MUI_FINISHPAGE_TEXT "Foad Pen ${VERSION} est prêt.$\r$\n$\r$\nLa barre d'outils apparaît sur le bord droit de l'écran. Elle se rétracte toute seule après quelques secondes ; touchez l'onglet pour la rouvrir, ou verrouillez-la avec le cadenas.$\r$\n$\r$\nVos captures, cours et schémas personnels se trouvent dans le dossier « Foad Pen » du Bureau."
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXENAME}"
!define MUI_FINISHPAGE_RUN_TEXT "Lancer Foad Pen maintenant"
!define MUI_FINISHPAGE_SHOWREADME "$INSTDIR\LISEZMOI.txt"
!define MUI_FINISHPAGE_SHOWREADME_TEXT "Lire le guide de démarrage"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "French"

; ---------------------------------------------------------------- informations du fichier
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=${LANG_FRENCH} "ProductName" "${APPNAME}"
VIAddVersionKey /LANG=${LANG_FRENCH} "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_FRENCH} "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=${LANG_FRENCH} "FileDescription" "Installation de Foad Pen, annotation et tableau numérique pour les cours en ligne"
VIAddVersionKey /LANG=${LANG_FRENCH} "CompanyName" "${PUBLISHER}"
VIAddVersionKey /LANG=${LANG_FRENCH} "LegalCopyright" "© 2026 ${PUBLISHER}. Tous droits réservés."
VIAddVersionKey /LANG=${LANG_FRENCH} "Comments" "Conception et développement : ${AUTHOR}"

Var Relaunch

; ---------------------------------------------------------------- installation
Section "Foad Pen (obligatoire)" SecMain
  SectionIn RO
  DetailPrint "Fermeture de Foad Pen s'il est ouvert…"
  nsExec::Exec 'taskkill /f /im ${EXENAME}'
  Pop $0
  nsExec::Exec 'taskkill /f /im StyloFOAD.exe'
  Pop $0
  Sleep 600

  ; --- préparation de l'application avec le compilateur fourni par Windows (.NET Framework 4)
  InitPluginsDir
  SetOutPath "$PLUGINSDIR\build"
  File /r "build\*.*"
  StrCpy $1 "$WINDIR\Microsoft.NET\Framework64\v4.0.30319"
  ${IfNot} ${FileExists} "$1\csc.exe"
    StrCpy $1 "$WINDIR\Microsoft.NET\Framework\v4.0.30319"
  ${EndIf}
  ${IfNot} ${FileExists} "$1\csc.exe"
    MessageBox MB_ICONSTOP "Le .NET Framework 4 est introuvable sur cet ordinateur.$\r$\nIl est présent d'origine sur Windows 10 et 11 : vérifiez les mises à jour Windows." /SD IDOK
    Abort
  ${EndIf}
  DetailPrint "Préparation de Foad Pen ${VERSION}…"
  nsExec::ExecToLog '"$1\csc.exe" @build.rsp /r:"$1\WPF\PresentationCore.dll" /r:"$1\WPF\PresentationFramework.dll" /r:"$1\WPF\WindowsBase.dll" /r:"$1\System.Xaml.dll"'
  Pop $0
  ${IfNot} ${FileExists} "$PLUGINSDIR\build\${EXENAME}"
    ; second essai sans icône (anciens compilateurs)
    nsExec::ExecToLog '"$1\csc.exe" @build_sans_icone.rsp /r:"$1\WPF\PresentationCore.dll" /r:"$1\WPF\PresentationFramework.dll" /r:"$1\WPF\WindowsBase.dll" /r:"$1\System.Xaml.dll"'
    Pop $0
  ${EndIf}
  ${IfNot} ${FileExists} "$PLUGINSDIR\build\${EXENAME}"
    MessageBox MB_ICONSTOP "La préparation de Foad Pen a échoué (code $0).$\r$\nAfficher les détails de l'installation et transmettez-les à la FOAD UJLoG." /SD IDOK
    Abort
  ${EndIf}

  ; --- copie des fichiers
  SetOutPath "$INSTDIR"
  SetOverwrite on
  CopyFiles /SILENT "$PLUGINSDIR\build\${EXENAME}" "$INSTDIR\${EXENAME}"
  File "FoadPen.ico"
  File "LISEZMOI.txt"
  File "Conditions.txt"
  File "miseajour.url"
  WriteUninstaller "$INSTDIR\${UNINSTEXE}"

  ; --- nettoyage des anciennes versions installées par script
  Delete "$DESKTOP\Stylo FOAD.lnk"
  Delete "$SMPROGRAMS\Stylo FOAD.lnk"
  Delete "$SMSTARTUP\Stylo FOAD.lnk"
  RMDir /r "$LOCALAPPDATA\StyloFOAD"
  Delete "$LOCALAPPDATA\FoadPen\FoadPen.exe"
  RMDir "$LOCALAPPDATA\FoadPen"
  Delete "$DESKTOP\Foad Pen.lnk"
  Delete "$SMSTARTUP\Foad Pen.lnk"
  Delete "$SMPROGRAMS\Foad Pen.lnk"

  ; --- menu Démarrer
  CreateShortcut "$SMPROGRAMS\Foad Pen.lnk" "$INSTDIR\${EXENAME}" "" "$INSTDIR\${EXENAME}" 0 SW_SHOWNORMAL "" "Annotation à l'écran et tableau numérique, FOAD UJLoG"

  ; --- inscription dans « Applications installées »
  WriteRegStr HKCU "${APPKEY}" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${APPKEY}" "Version" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "${APPNAME}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "${PUBLISHER}"
  WriteRegStr HKCU "${UNINSTKEY}" "Comments" "Annotation à l'écran et tableau numérique pour les cours en ligne. Conception et développement : ${AUTHOR}."
  WriteRegStr HKCU "${UNINSTKEY}" "Contact" "${AUTHOR}"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\${EXENAME},0"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\${UNINSTEXE}"'
  WriteRegStr HKCU "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\${UNINSTEXE}" /S'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $2 $3
  IntFmt $0 "0x%08X" $0
  WriteRegDWORD HKCU "${UNINSTKEY}" "EstimatedSize" "$0"
SectionEnd

Section "Raccourci sur le Bureau" SecDesktop
  CreateShortcut "$DESKTOP\Foad Pen.lnk" "$INSTDIR\${EXENAME}" "" "$INSTDIR\${EXENAME}" 0 SW_SHOWNORMAL "" "Foad Pen, FOAD UJLoG"
SectionEnd

Section "Lancer Foad Pen au démarrage de l'ordinateur" SecStartup
  CreateShortcut "$SMSTARTUP\Foad Pen.lnk" "$INSTDIR\${EXENAME}" "/demarrage" "$INSTDIR\${EXENAME}" 0 SW_SHOWNORMAL "" "Foad Pen, FOAD UJLoG"
SectionEnd

Section "-Finalisation"
  ; mémorise les choix pour les mises à jour silencieuses
  ${If} ${SectionIsSelected} ${SecDesktop}
    WriteRegStr HKCU "${APPKEY}" "RaccourciBureau" "1"
  ${Else}
    WriteRegStr HKCU "${APPKEY}" "RaccourciBureau" "0"
  ${EndIf}
  ${If} ${SectionIsSelected} ${SecStartup}
    WriteRegStr HKCU "${APPKEY}" "Demarrage" "1"
  ${Else}
    WriteRegStr HKCU "${APPKEY}" "Demarrage" "0"
  ${EndIf}
  ; rafraîchit le cache des icônes de Windows (sinon l'ancienne icône peut rester affichée)
  nsExec::Exec '"$SYSDIR\ie4uinit.exe" -show'
  Pop $0
  nsExec::Exec '"$SYSDIR\ie4uinit.exe" -ClearIconCache'
  Pop $0
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain} "L'application Foad Pen et son raccourci dans le menu Démarrer."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "Une icône Foad Pen sur le Bureau."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecStartup} "Foad Pen s'ouvre tout seul à chaque démarrage, barre d'outils à droite de l'écran."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function .onInit
  StrCpy $Relaunch "0"
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/relancer" $R1
  ${IfNot} ${Errors}
    StrCpy $Relaunch "1"
  ${EndIf}
  ; mise à jour : reprendre les choix faits lors de la première installation
  ReadRegStr $R2 HKCU "${APPKEY}" "RaccourciBureau"
  ${If} $R2 == "0"
    !insertmacro UnselectSection ${SecDesktop}
  ${EndIf}
  ReadRegStr $R2 HKCU "${APPKEY}" "Demarrage"
  ${If} $R2 == "0"
    !insertmacro UnselectSection ${SecStartup}
  ${EndIf}
FunctionEnd

Function .onInstSuccess
  ${If} $Relaunch == "1"
    Exec '"$INSTDIR\${EXENAME}"'
  ${EndIf}
FunctionEnd

; ---------------------------------------------------------------- désinstallation
Section "Uninstall"
  nsExec::Exec 'taskkill /f /im ${EXENAME}'
  Pop $0
  Sleep 500
  Delete "$INSTDIR\${EXENAME}"
  Delete "$INSTDIR\FoadPen.ico"
  Delete "$INSTDIR\LISEZMOI.txt"
  Delete "$INSTDIR\Conditions.txt"
  Delete "$INSTDIR\miseajour.url"
  Delete "$INSTDIR\${UNINSTEXE}"
  RMDir "$INSTDIR"
  Delete "$DESKTOP\Foad Pen.lnk"
  Delete "$SMPROGRAMS\Foad Pen.lnk"
  Delete "$SMSTARTUP\Foad Pen.lnk"
  DeleteRegKey HKCU "${UNINSTKEY}"
  DeleteRegKey HKCU "${APPKEY}"
  ; les cours, captures et schémas du dossier « Foad Pen » du Bureau sont conservés
SectionEnd
