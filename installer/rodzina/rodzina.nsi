; Zbiorczy instalator rodziny Paker – NSIS 3, kodowanie UTF-8
; Zawiera trzy gotowe instalatory i uruchamia je po cichu (/S) w kolejności zaznaczonej przez użytkownika.
;
; Budowanie (Linux lub Windows), w tym katalogu:
;   makensis -DVERSION=1.0.0 -DSETUPS=/sciezka/do/instalatorow \
;            -DPAKER=Paker-Setup-1.8.6.exe -DREADER=PakerReader-Setup-0.9.5.exe -DPRINT=PakerPDF-Setup-0.9.5.exe rodzina.nsi
Unicode true
ManifestDPIAware true

!ifndef VERSION
  !define VERSION "1.8.17"
!endif
!ifndef SETUPS
  !define SETUPS "."
!endif

Name "Rodzina Paker"
OutFile "Paker-Rodzina-Setup-${VERSION}.exe"
; Print to PDF instaluje sterownik drukarki, więc potrzebne są uprawnienia administratora
RequestExecutionLevel admin
SetCompressor /SOLID lzma
SetCompressorDictSize 64
BrandingText "Rodzina Paker ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Rodzina Paker"
VIAddVersionKey "FileDescription" "Zbiorczy instalator: Paker, PDF Reader i Print to PDF by Paker"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "Copyright © 2026 PakerSoft (pakersoft.com) – licencja GPL v3"
VIAddVersionKey "CompanyName" "Paker"

!include "MUI2.nsh"
!include "LogicLib.nsh"

!define MUI_ICON "rodzina.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "header.bmp"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_SMALLDESC

!define MUI_WELCOMEPAGE_TITLE "$(T_WELCOME)"
!define MUI_WELCOMEPAGE_TEXT "$(T_WELCOME_TEXT)"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "$(T_DONE)"
!define MUI_FINISHPAGE_TEXT "$(T_DONE_TEXT)"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Polish"

LangString T_WELCOME       ${LANG_POLISH}  "Rodzina Paker"
LangString T_WELCOME_TEXT  ${LANG_POLISH}  "Ten instalator zainstaluje programy z rodziny Paker:$\r$\n$\r$\n• Paker by Paker – spakuje wszystko$\r$\n• PDF Reader by Paker – czyta każdy PDF$\r$\n• Print to PDF by Paker – drukuje do PDF z każdego programu$\r$\n$\r$\nNa następnym ekranie możesz odznaczyć programy, których nie chcesz."
LangString T_WELCOME       ${LANG_ENGLISH} "Paker family"
LangString T_WELCOME_TEXT  ${LANG_ENGLISH} "This installer sets up the Paker family of programs:$\r$\n$\r$\n• Paker by Paker – packs everything$\r$\n• PDF Reader by Paker – reads any PDF$\r$\n• Print to PDF by Paker – prints to PDF from any program$\r$\n$\r$\nOn the next screen you can untick the programs you don't want."
LangString T_DONE          ${LANG_POLISH}  "Gotowe"
LangString T_DONE_TEXT     ${LANG_POLISH}  "Zaznaczone programy są zainstalowane."
LangString T_DONE          ${LANG_ENGLISH} "Done"
LangString T_DONE_TEXT     ${LANG_ENGLISH} "The selected programs are installed."
LangString T_FAIL          ${LANG_POLISH}  "Instalacja nie powiodła się (kod $0): "
LangString T_FAIL          ${LANG_ENGLISH} "Installation failed (code $0): "
LangString D_PAKER         ${LANG_POLISH}  "Archiwizator ZIP, RAR, 7z – spakuje wszystko."
LangString D_PAKER         ${LANG_ENGLISH} "ZIP, RAR, 7z archiver – packs everything."
LangString D_READER        ${LANG_POLISH}  "Darmowy Czytnik PDF – czyta każdy PDF."
LangString D_READER        ${LANG_ENGLISH} "Free PDF reader – reads any PDF."
LangString D_PRINT         ${LANG_POLISH}  "Wirtualna drukarka PDF – drukuje do PDF z każdego programu."
LangString D_PRINT         ${LANG_ENGLISH} "Virtual PDF printer – prints to PDF from any program."

!macro RUN_SETUP FILE TITLE
  SetOutPath "$PLUGINSDIR"
  File "${SETUPS}\${FILE}"
  DetailPrint "${TITLE}…"
  ExecWait '"$PLUGINSDIR\${FILE}" /S' $0
  ${If} $0 != 0
    MessageBox MB_ICONEXCLAMATION|MB_OK "$(T_FAIL)${TITLE}"
  ${EndIf}
  Delete "$PLUGINSDIR\${FILE}"
!macroend

Section "Paker by Paker" SEC_PAKER
  !insertmacro RUN_SETUP "${PAKER}" "Paker by Paker"
SectionEnd

Section "PDF Reader by Paker" SEC_READER
  !insertmacro RUN_SETUP "${READER}" "PDF Reader by Paker"
SectionEnd

Section "Print to PDF by Paker" SEC_PRINT
  !insertmacro RUN_SETUP "${PRINT}" "Print to PDF by Paker"
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_PAKER}  "$(D_PAKER)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_READER} "$(D_READER)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SEC_PRINT}  "$(D_PRINT)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function .onInit
  InitPluginsDir
FunctionEnd
