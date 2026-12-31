; Instalator programu Paker – NSIS 3, kodowanie UTF-8
Unicode true
!define LP_FULL
ManifestDPIAware true
!define APPNAME "Paker"
!ifndef VERSION
  !define VERSION "1.3.0"
!endif
!ifndef SRCDIR
  !define SRCDIR "..\publish"
!endif
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Paker"
; reguła Zapory Windows dla „Wyślij przez Paker” (ta sama nazwa w Paker/SendForm.cs)
!define FWRULE "Paker - Wyslij przez Paker"

Name "Paker by Paker"
!ifdef LEGACY ; 32 bity, Windows 7 i nowsze
OutFile "Paker-Windows7.exe"
!else
OutFile "Paker-Setup-${VERSION}.exe"
!endif
InstallDir "$LOCALAPPDATA\Programs\Paker"
InstallDirRegKey HKCU "${UNINSTKEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 64
BrandingText "Paker by Paker ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Paker"
VIAddVersionKey "FileDescription" "Instalator programu Paker"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "Copyright © 2026 PakerSoft (pakersoft.com) – licencja GPL v3"
VIAddVersionKey "CompanyName" "Paker"

!include "MUI2.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"
!insertmacro GetFileName
!insertmacro un.GetFileName
!include "LogicLib.nsh"
!ifdef LEGACY
  !include "WinVer.nsh"
!endif
!include "nsDialogs.nsh"
!include "skroty.nsh"
!include "wznowienie.nsh"

!define MUI_ICON "paker.ico"
!define MUI_UNICON "paker.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "header.bmp"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_SMALLDESC
!define MUI_LANGDLL_REGISTRY_ROOT "HKCU"
!define MUI_LANGDLL_REGISTRY_KEY "Software\Paker\Settings"
!define MUI_LANGDLL_REGISTRY_VALUENAME "InstallerLanguage"
!define MUI_LANGDLL_ALLLANGUAGES

!define MUI_WELCOMEPAGE_TITLE "$(T_WELCOME)"
!ifdef LEGACY
  !define MUI_WELCOMEPAGE_TEXT "$(T_WELCOME_TEXT)$\r$\n$\r$\n$(T_WIN7)"
!else
  !define MUI_WELCOMEPAGE_TEXT "$(T_WELCOME_TEXT)"
!endif

!define MUI_PAGE_CUSTOMFUNCTION_SHOW WelcomeAnimShow
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE WelcomeAnimLeave
!insertmacro MUI_PAGE_WELCOME
Page custom LangPageShow LangPageLeave

; ───── animowany ekran powitalny (6 klatek, kolejność tam i z powrotem) ─────
Var AnimIdx
Var AnimImg
Function WelcomeAnimShow
  InitPluginsDir
  File "/oname=$PLUGINSDIR\wa1.bmp" "welcome-1.bmp"
  File "/oname=$PLUGINSDIR\wa2.bmp" "welcome-2.bmp"
  File "/oname=$PLUGINSDIR\wa3.bmp" "welcome-3.bmp"
  File "/oname=$PLUGINSDIR\wa4.bmp" "welcome-4.bmp"
  File "/oname=$PLUGINSDIR\wa5.bmp" "welcome-5.bmp"
  File "/oname=$PLUGINSDIR\wa6.bmp" "welcome-6.bmp"
  StrCpy $AnimIdx 0
  StrCpy $AnimImg ""
  ${NSD_CreateTimer} WelcomeAnimTick 200
FunctionEnd
Function WelcomeAnimTick
  Push $0
  IntOp $AnimIdx $AnimIdx + 1
  ${If} $AnimIdx >= 10
    StrCpy $AnimIdx 0
  ${EndIf}
  ${If} $AnimIdx > 5
    IntOp $0 11 - $AnimIdx
  ${Else}
    IntOp $0 $AnimIdx + 1
  ${EndIf}
  ${If} $AnimImg != ""
    ${NSD_FreeImage} $AnimImg
  ${EndIf}
  ${NSD_SetStretchedImage} $mui.WelcomePage.Image "$PLUGINSDIR\wa$0.bmp" $AnimImg
  Pop $0
FunctionEnd
Function WelcomeAnimLeave
  ${NSD_KillTimer} WelcomeAnimTick
FunctionEnd

!insertmacro MUI_PAGE_LICENSE "license.txt"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES

!define MUI_FINISHPAGE_TITLE "$(T_FINISH)"
!define MUI_FINISHPAGE_TEXT "$(T_FINISH_TEXT)"
!define MUI_FINISHPAGE_RUN "$INSTDIR\Paker.exe"
!define MUI_FINISHPAGE_RUN_TEXT "$(T_RUN)"
!define MUI_FINISHPAGE_SHOWREADME ""
!define MUI_FINISHPAGE_SHOWREADME_TEXT "$(T_DEFAULT)"
!define MUI_FINISHPAGE_SHOWREADME_FUNCTION OpenDefaultApps
!define MUI_PAGE_CUSTOMFUNCTION_SHOW FinishImgShow
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!include "lang.nsh"
!include "langpage.nsh"
!ifdef LEGACY
  !include "win7.nsh"
!endif
!insertmacro MUI_RESERVEFILE_LANGDLL

Var IsWin11


Function .onInstSuccess
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/RUN" $R1
  ${IfNot} ${Errors}
    Exec '"$INSTDIR\Paker.exe"'
  ${EndIf}
FunctionEnd

Function OpenDefaultApps
  Exec '"$INSTDIR\Paker.exe" /set-default'
FunctionEnd

; ekran końcowy: obraz skalowany do panelu (domyślnie MUI rozciąga go z niskiej rozdzielczości i jest rozmyty)
Var FinImg
Function FinishImgShow
  InitPluginsDir
  File "/oname=$PLUGINSDIR\fin.bmp" "welcome.bmp"
  ${NSD_SetStretchedImage} $mui.FinishPage.Image "$PLUGINSDIR\fin.bmp" $FinImg
FunctionEnd

Section "$(S_MAIN)" SecMain
  SectionIn RO
  ; zamknij działającą wersję (aktualizacja)
  !insertmacro PakerZapiszPrace "Paker"
  SetShellVarContext current
  nsExec::Exec 'taskkill /im Paker.exe /f'
  Sleep 300
  ; Folder instalacji zawsze nazywa się „Paker” – dzięki temu odinstalowanie nie usunie cudzych plików
  ; (np. gdy ktoś wskaże „Dokumenty” jako folder instalacji).
  ${GetFileName} "$INSTDIR" $0
  ${If} $0 != "Paker"
    StrCpy $INSTDIR "$INSTDIR\Paker"
  ${EndIf}
  SetOutPath "$INSTDIR"
  ; PakerShell.dll może być załadowana przez Eksploratora (menu przeciągania) – nie da się jej nadpisać,
  ; ale można zmienić nazwę; Eksplorator przestaje jej używać po restarcie
  Delete "$INSTDIR\PakerShell.old"
  Rename "$INSTDIR\PakerShell.dll" "$INSTDIR\PakerShell.old"
  File /r /x "*.pdb" "${SRCDIR}\*.*"
  WriteUninstaller "$INSTDIR\Odinstaluj.exe"

  CreateShortCut "$SMPROGRAMS\Paker.lnk" "$INSTDIR\Paker.exe" "" "$INSTDIR\Paker.exe" 0 SW_SHOWNORMAL "" "$(M_SHORTCUT)"

  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "$(T_ARPNAME)"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\Paker.exe,0"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "pakersoft.com"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Odinstaluj.exe"'
  WriteRegStr HKCU "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Odinstaluj.exe" /S'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${UNINSTKEY}" "EstimatedSize" "$0"
SectionEnd

Section "$(S_MENU)" SecMenu
SectionEnd

Section "$(S_ASSOC)" SecAssoc
SectionEnd

Section "$(S_W11)" SecW11
SectionEnd

Section "$(S_DESK)" SecDesk
  CreateShortCut "$DESKTOP\Paker.lnk" "$INSTDIR\Paker.exe" "" "$INSTDIR\Paker.exe" 0
SectionEnd

; „Wyślij przez Paker” – telefon łączy się z Pakerem w sieci lokalnej. Reguła zapory wymaga zgody
; administratora (okno UAC); przy aktualizacji z programu i instalacji cichej jej nie dodajemy –
; wtedy można ją dodać z okna wysyłania („Telefon nie widzi komputera?”).
Section "$(S_FW)" SecFw
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/UPDATE" $R1
  ${IfNot} ${Errors}
    Return
  ${EndIf}
  IfSilent fw_done
  DetailPrint "$(M_FW)"
  ExecShellWait "runas" "$SYSDIR\cmd.exe" '/c ""$SYSDIR\netsh.exe" advfirewall firewall delete rule name="${FWRULE}" >nul 2>&1 & "$SYSDIR\netsh.exe" advfirewall firewall add rule name="${FWRULE}" dir=in action=allow program="$INSTDIR\Paker.exe" enable=yes profile=any"' SW_HIDE
  fw_done:
SectionEnd

Section "-Rejestracja" SecReg
  StrCpy $0 "0"
  StrCpy $1 "0"
  StrCpy $2 "0"
  ${If} ${SectionIsSelected} ${SecMenu}
    StrCpy $0 "1"
  ${EndIf}
  ${If} ${SectionIsSelected} ${SecAssoc}
    StrCpy $1 "1"
  ${EndIf}
  ${If} $IsWin11 == "1"
  ${AndIf} ${SectionIsSelected} ${SecW11}
    StrCpy $2 "1"
  ${EndIf}
  ; czy pełne menu Windows 11 było już włączone?
  StrCpy $3 "0"
  ClearErrors
  EnumRegKey $4 HKCU "Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}" 0
  ${IfNot} ${Errors}
  ${AndIf} $4 != ""
    StrCpy $3 "1"
  ${EndIf}

  DetailPrint "$(M_REG)"
  ; język programu = język wybrany w instalatorze (tylko przy pierwszej instalacji)
  ClearErrors
  ReadRegStr $5 HKCU "Software\Paker\Settings" "Language"
  ${If} ${Errors}
    WriteRegStr HKCU "Software\Paker\Settings" "Language" "$(LANGCODE)"
  ${EndIf}
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/UPDATE" $R1
  ${IfNot} ${Errors}
    ; aktualizacja z programu – zachowaj dotychczasowe ustawienia użytkownika
    ExecWait '"$INSTDIR\Paker.exe" /register'
    Return
  ${EndIf}
  ExecWait '"$INSTDIR\Paker.exe" /setup menu=$0 flat=1 assoc=$1 win11=$2'

  ${If} $2 == "1"
  ${AndIf} $3 == "0"
    MessageBox MB_OK|MB_ICONINFORMATION "$(M_W11)" /SD IDOK
  ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain} "$(D_MAIN)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMenu} "$(D_MENU)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecAssoc} "$(D_ASSOC)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecW11} "$(D_W11)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesk} "$(D_DESK)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecFw} "$(D_FW)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function .onInit
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/UPDATE" $R1
  ${If} ${Errors}
    Call LangParse
  ${Else}
    ; aktualizacja z programu: nie odtwarzamy skrótu na pulpicie, jeśli ktoś go usunął
    SectionSetFlags ${SecDesk} 0
  ${EndIf}
!ifdef LEGACY
  ${IfNot} ${AtLeastWin7}
    MessageBox MB_ICONSTOP "$(M_WIN7)"
    Abort
  ${EndIf}
!else
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "$(M_X64)"
    Abort
  ${EndIf}
!endif
  ReadRegStr $0 HKLM "SOFTWARE\Microsoft\Windows NT\CurrentVersion" "CurrentBuildNumber"
  ${If} $0 >= 22000
    StrCpy $IsWin11 "1"
  ${Else}
    StrCpy $IsWin11 "0"
    SectionSetText ${SecW11} ""
    SectionSetFlags ${SecW11} 0
  ${EndIf}
FunctionEnd

Function un.onInit
  !insertmacro MUI_UNGETLANGUAGE
FunctionEnd

Section "Uninstall"
  nsExec::Exec 'taskkill /im Paker.exe /f'
  Sleep 300
  ExecWait '"$INSTDIR\Paker.exe" /unregister'
  ; reguła zapory (jeśli była dodana) – usunięcie wymaga zgody administratora
  nsExec::Exec '"$SYSDIR\netsh.exe" advfirewall firewall show rule name="${FWRULE}"'
  Pop $0
  ${If} $0 == "0"
    IfSilent fw_skip
    ExecShellWait "runas" "$SYSDIR\netsh.exe" 'advfirewall firewall delete rule name="${FWRULE}"' SW_HIDE
    fw_skip:
  ${EndIf}
  !insertmacro PakerUsunSkroty "$INSTDIR\Paker.exe" current
  Delete "$SMPROGRAMS\Paker.lnk"
  Delete "$DESKTOP\Paker.lnk"
  ; Całość usuwamy tylko z folderu o nazwie „Paker”; w innym miejscu (starsza instalacja) – wyłącznie pliki programu.
  ${un.GetFileName} "$INSTDIR" $0
  ${If} $0 == "Paker"
    RMDir /r "$INSTDIR"
  ${Else}
    Delete "$INSTDIR\Paker.exe"
    Delete "$INSTDIR\PakerShell.dll"
    Delete "$INSTDIR\PakerShell.old"
    Delete "$INSTDIR\*.dll"
    Delete "$INSTDIR\*.json"
    Delete "$INSTDIR\Odinstaluj.exe"
    RMDir "$INSTDIR"
  ${EndIf}
  DeleteRegKey HKCU "${UNINSTKEY}"
SectionEnd
