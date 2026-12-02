; Instalator programu Paker – NSIS 3, kodowanie UTF-8
Unicode true
ManifestDPIAware true
!define APPNAME "Paker"
!ifndef VERSION
  !define VERSION "1.2.0"
!endif
!ifndef SRCDIR
  !define SRCDIR "..\publish"
!endif
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Paker"

Name "${APPNAME}"
OutFile "Paker-Setup-${VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\Paker"
InstallDirRegKey HKCU "${UNINSTKEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 64
BrandingText "Paker ${VERSION} – darmowy archiwizator"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Paker"
VIAddVersionKey "FileDescription" "Instalator programu Paker"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "Licencja MIT"
VIAddVersionKey "CompanyName" "Paker"

!include "MUI2.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"

!define MUI_ICON "paker.ico"
!define MUI_UNICON "paker.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "header.bmp"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_SMALLDESC

!define MUI_WELCOMEPAGE_TITLE "Witaj w instalatorze programu Paker"
!define MUI_WELCOMEPAGE_TEXT "Paker to darmowy program do pakowania i rozpakowywania archiwów: ZIP, RAR, 7z, TAR, GZ i innych.$\r$\n$\r$\nPo instalacji kliknij prawym przyciskiem myszy na dowolny plik lub archiwum – znajdziesz tam polecenia „Wypakuj tutaj”, „Dodaj do archiwum…” i inne.$\r$\n$\r$\nInstalacja nie wymaga uprawnień administratora.$\r$\n$\r$\nKliknij Dalej, aby kontynuować."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "license.txt"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES

!define MUI_FINISHPAGE_TITLE "Paker jest gotowy!"
!define MUI_FINISHPAGE_TEXT "Kliknij prawym przyciskiem myszy na archiwum, aby je wypakować, albo na pliki, aby je spakować.$\r$\n$\r$\nArchiwa ZIP, RAR i 7z otworzysz teraz podwójnym kliknięciem."
!define MUI_FINISHPAGE_RUN "$INSTDIR\Paker.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Uruchom Pakera"
!define MUI_FINISHPAGE_SHOWREADME ""
!define MUI_FINISHPAGE_SHOWREADME_TEXT "Ustaw Pakera jako program domyślny"
!define MUI_FINISHPAGE_SHOWREADME_FUNCTION OpenDefaultApps
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Polish"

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

Section "Paker (wymagany)" SecMain
  SectionIn RO
  ; zamknij działającą wersję (aktualizacja)
  nsExec::Exec 'taskkill /im Paker.exe /f'
  Sleep 300
  SetOutPath "$INSTDIR"
  File /r /x "*.pdb" "${SRCDIR}\*.*"
  WriteUninstaller "$INSTDIR\Odinstaluj.exe"

  CreateShortCut "$SMPROGRAMS\Paker.lnk" "$INSTDIR\Paker.exe" "" "$INSTDIR\Paker.exe" 0 SW_SHOWNORMAL "" "Paker – archiwizator"

  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "Paker"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\Paker.exe,0"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "Paker"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Odinstaluj.exe"'
  WriteRegStr HKCU "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Odinstaluj.exe" /S'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${UNINSTKEY}" "EstimatedSize" "$0"
SectionEnd

Section "Menu pod prawym przyciskiem" SecMenu
SectionEnd

Section "Otwieraj archiwa w Pakerze" SecAssoc
SectionEnd

Section "Pełne menu w Windows 11" SecW11
SectionEnd

Section /o "Skrót na pulpicie" SecDesk
  CreateShortCut "$DESKTOP\Paker.lnk" "$INSTDIR\Paker.exe" "" "$INSTDIR\Paker.exe" 0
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

  DetailPrint "Rejestrowanie menu i skojarzeń plików…"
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
    MessageBox MB_YESNO|MB_ICONQUESTION "Pełne menu pod prawym przyciskiem zadziała po ponownym uruchomieniu Eksploratora Windows (pasek zadań zniknie na kilka sekund, zamkną się otwarte okna folderów).$\r$\n$\r$\nZrobić to teraz? Jeśli wybierzesz „Nie”, zmiana zadziała po ponownym uruchomieniu komputera." /SD IDNO IDNO skip_restart
      DetailPrint "Ponowne uruchamianie Eksploratora Windows…"
      ExecWait '"$INSTDIR\Paker.exe" /restart-explorer'
    skip_restart:
  ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain} "Program Paker."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMenu} "Wypakuj tutaj, Wypakuj pliki…, Dodaj do archiwum…, Spakuj do ZIP/7z – po kliknięciu prawym przyciskiem myszy."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecAssoc} "ZIP, RAR, 7z, TAR i inne otworzą się w Pakerze po podwójnym kliknięciu i dostaną ikony Pakera."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecW11} "Polecenia Pakera widoczne od razu po kliknięciu prawym przyciskiem, bez „Pokaż więcej opcji” (jak w Windows 10). Można to wyłączyć w ustawieniach Pakera."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesk} "Ikona Pakera na pulpicie."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Paker wymaga 64-bitowego systemu Windows 10 lub 11."
    Abort
  ${EndIf}
  ReadRegStr $0 HKLM "SOFTWARE\Microsoft\Windows NT\CurrentVersion" "CurrentBuildNumber"
  ${If} $0 >= 22000
    StrCpy $IsWin11 "1"
  ${Else}
    StrCpy $IsWin11 "0"
    SectionSetText ${SecW11} ""
    SectionSetFlags ${SecW11} 0
  ${EndIf}
FunctionEnd

Section "Uninstall"
  nsExec::Exec 'taskkill /im Paker.exe /f'
  Sleep 300
  ExecWait '"$INSTDIR\Paker.exe" /unregister'
  Delete "$SMPROGRAMS\Paker.lnk"
  Delete "$DESKTOP\Paker.lnk"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTKEY}"
SectionEnd
