Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"

!define APPNAME "Hunter Block Free"
!define APPEXE  "HunterBlock.exe"
!define VERSION "2.5.3"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\HunterBlockFree"
!define OLDKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\NetBlockerPro"

Name "${APPNAME}"
OutFile "..\dist\HunterBlockFree-Setup-${VERSION}.exe"
InstallDir "$PROGRAMFILES64\Hunter Block Free"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
BrandingText "Hunter Block Free ${VERSION}"
VIProductVersion "2.5.3.0"
VIAddVersionKey /LANG=1033 "ProductName" "${APPNAME}"
VIAddVersionKey /LANG=1033 "FileDescription" "${APPNAME} Setup"
VIAddVersionKey /LANG=1033 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "LegalCopyright" "© 2026 Hunter Block"
VIAddVersionKey /LANG=1033 "CompanyName" "Hunter Block"
VIAddVersionKey /LANG=1033 "Comments" "Blocks only the programs you choose from the internet. https://hunterblockapp.github.io"

!define MUI_ICON "..\src\app.ico"
!define MUI_UNICON "..\src\app.ico"
!define MUI_ABORTWARNING
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP "header.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP "side.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "side.bmp"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APPEXE}"
!define MUI_LANGDLL_ALLLANGUAGES
; the language dialog pre-selects the last choice (the app updates this value when you switch language inside it)
!define MUI_LANGDLL_REGISTRY_ROOT "HKCU"
!define MUI_LANGDLL_REGISTRY_KEY "Software\HunterBlock"
!define MUI_LANGDLL_REGISTRY_VALUENAME "InstallerLanguage"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Arabic"
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_RESERVEFILE_LANGDLL

LangString SecMain ${LANG_ARABIC} "البرنامج (مطلوب)"
LangString SecMain ${LANG_ENGLISH} "Program (required)"
LangString SecGuard ${LANG_ARABIC} "الحماية القصوى (سجل الاتصالات الممنوعة — الإضافات مقفولة لحد ما تفعّلها)"
LangString SecGuard ${LANG_ENGLISH} "Maximum protection (blocked-connection log — extras off until you enable them)"
LangString SecSbie ${LANG_ARABIC} "Sandboxie Classic 5.74.2 (للعزل التلقائي — مجاني ومفتوح المصدر)"
LangString SecSbie ${LANG_ENGLISH} "Sandboxie Classic 5.74.2 (for auto-isolation — free, open source)"
LangString SbieHave ${LANG_ARABIC} "Sandboxie متثبت قبل كده ✔"
LangString SbieHave ${LANG_ENGLISH} "Sandboxie is already installed ✔"
LangString SbieInst ${LANG_ARABIC} "جاري تثبيت Sandboxie Classic..."
LangString SbieInst ${LANG_ENGLISH} "Installing Sandboxie Classic..."
LangString SbieFail ${LANG_ARABIC} "تثبيت Sandboxie ما كملش (كود: $0). البرنامج هيشتغل عادي، بس العزل التلقائي محتاج Sandboxie. ممكن تشغّل ملف التثبيت تاني بعد ريستارت."
LangString SbieFail ${LANG_ENGLISH} "Sandboxie setup did not complete (code: $0). Hunter Block works, but auto-isolation needs Sandboxie. You can run this setup again after a restart."
LangString SecDesk ${LANG_ARABIC} "اختصار على سطح المكتب"
LangString SecDesk ${LANG_ENGLISH} "Desktop shortcut"
LangString NetCheck ${LANG_ARABIC} "التأكد من وجود .NET Framework 4.8..."
LangString NetCheck ${LANG_ENGLISH} "Checking for .NET Framework 4.8..."
LangString NetOk ${LANG_ARABIC} ".NET Framework 4.8 موجود ✔"
LangString NetOk ${LANG_ENGLISH} ".NET Framework 4.8 is already installed ✔"
LangString NetDl ${LANG_ARABIC} "جاري تحميل .NET Framework 4.8 من مايكروسوفت (حوالي 120 ميجا)، استنى شوية..."
LangString NetDl ${LANG_ENGLISH} "Downloading .NET Framework 4.8 from Microsoft (about 120 MB), please wait..."
LangString NetInst ${LANG_ARABIC} "جاري تثبيت .NET Framework 4.8 (ممكن ياخد كام دقيقة)..."
LangString NetInst ${LANG_ENGLISH} "Installing .NET Framework 4.8 (this can take several minutes)..."
LangString NetDlFail ${LANG_ARABIC} "معرفناش ننزّل .NET Framework 4.8. اتأكد إن النت شغال وجرب تاني، أو نزّله بنفسك من الصفحة اللي هتتفتح."
LangString NetDlFail ${LANG_ENGLISH} "Could not download .NET Framework 4.8. Check your internet connection and retry, or install it manually from the page that will open."
LangString NetInstFail ${LANG_ARABIC} "تثبيت .NET Framework 4.8 فشل (كود: $1). نزّله بنفسك من الصفحة اللي هتتفتح وبعدين شغّل التثبيت تاني."
LangString NetInstFail ${LANG_ENGLISH} "The .NET Framework 4.8 installation failed (code: $1). Install it manually from the page that will open, then run this setup again."
LangString NetReboot ${LANG_ARABIC} "تم تثبيت .NET Framework 4.8. لازم تعمل ريستارت للجهاز قبل ما تشغّل Hunter Block."
LangString NetReboot ${LANG_ENGLISH} ".NET Framework 4.8 was installed. Please restart your PC before running Hunter Block."
LangString AskRules ${LANG_ARABIC} "تحب تشيل كل قواعد الحظر والمواقع المحظورة في DNS اللي عملها Hunter Block؟$\r$\n(نعم = كل البرامج ترجع توصل للنت ، لا = الحظر يفضل شغال)"
LangString AskRules ${LANG_ENGLISH} "Remove all block rules and DNS blocks created by Hunter Block?$\r$\n(Yes = all programs get internet back, No = blocks stay active)"
LangString Running ${LANG_ARABIC} "اقفل Hunter Block Free الأول وبعدين اضغط موافق."
LangString Running ${LANG_ENGLISH} "Please close Hunter Block Free, then press OK."

Function .onInit
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}
  !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

Function un.onInit
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}
  !insertmacro MUI_UNGETLANGUAGE
FunctionEnd

!define NET48_URL "https://go.microsoft.com/fwlink/?linkid=2088631"
!define NET48_PAGE "https://dotnet.microsoft.com/download/dotnet-framework/net48"

Section "-.NET Framework 4.8" SEC_NET
  DetailPrint "$(NetCheck)"
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${If} $0 >= 528040
    DetailPrint "$(NetOk)"
    Return
  ${EndIf}

  StrCpy $2 "$TEMP\ndp48-offline.exe"
  Delete "$2"
  DetailPrint "$(NetDl)"
  SetDetailsPrint none
  ; 1) PowerShell download (TLS 1.2)
  nsExec::ExecToLog `powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12; (New-Object Net.WebClient).DownloadFile('${NET48_URL}','$2')"`
  Pop $1
  ; 2) fallback: curl.exe (Windows 10+)
  ${IfNot} ${FileExists} "$2"
    nsExec::ExecToLog '"$SYSDIR\curl.exe" -L --retry 3 -o "$2" "${NET48_URL}"'
    Pop $1
  ${EndIf}
  ; 3) fallback: bitsadmin
  ${IfNot} ${FileExists} "$2"
    nsExec::ExecToLog 'bitsadmin /transfer Hunter BlockNet48 /priority foreground "${NET48_URL}" "$2"'
    Pop $1
  ${EndIf}
  SetDetailsPrint both

  ${IfNot} ${FileExists} "$2"
    MessageBox MB_ICONSTOP|MB_OK "$(NetDlFail)"
    ExecShell "open" "${NET48_PAGE}"
    Abort
  ${EndIf}

  DetailPrint "$(NetInst)"
  ExecWait '"$2" /q /norestart' $1
  Delete "$2"
  ${If} $1 == 0
    DetailPrint "$(NetOk)"
  ${ElseIf} $1 == 3010
  ${OrIf} $1 == 1641
    SetRebootFlag true
    MessageBox MB_ICONINFORMATION|MB_OK "$(NetReboot)"
  ${Else}
    MessageBox MB_ICONSTOP|MB_OK "$(NetInstFail)"
    ExecShell "open" "${NET48_PAGE}"
    Abort
  ${EndIf}
SectionEnd

Section "$(SecMain)" SEC_MAIN
  SectionIn RO
  nsExec::Exec 'taskkill /IM ${APPEXE} /F'
  ; ---- migrate from the old "NetBlocker Pro" install (keeps all blocks) ----
  ReadRegStr $3 HKLM "${OLDKEY}" "InstallLocation"
  ${If} $3 != ""
    DetailPrint "Removing old NetBlocker Pro..."
    nsExec::Exec 'schtasks /End /TN "NetBlocker Guard"'
    nsExec::Exec 'schtasks /Delete /TN "NetBlocker Guard" /F'
    nsExec::Exec 'taskkill /IM NetBlocker.exe /F'
    Sleep 1000
    Delete "$3\NetBlocker.exe"
    Delete "$3\app.ico"
    Delete "$3\Uninstall.exe"
    RMDir "$3"
    Delete "$DESKTOP\NetBlocker Pro.lnk"
    RMDir /r "$SMPROGRAMS\NetBlocker Pro"
    DeleteRegKey HKLM "${OLDKEY}"
  ${EndIf}
  SetOutPath "$INSTDIR"
  File "..\src\bin\Release\net48\HunterBlock.exe"
  File "..\src\app.ico"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\${APPNAME}"
  CreateShortcut "$SMPROGRAMS\${APPNAME}\${APPNAME}.lnk" "$INSTDIR\${APPEXE}" "" "$INSTDIR\app.ico"
  CreateShortcut "$SMPROGRAMS\${APPNAME}\Uninstall.lnk" "$INSTDIR\Uninstall.exe"
  ; language picked in the installer = the app's first-run language (the user's own choice in the app wins after that)
  ; the language picked in the installer becomes the app's language right away
  StrCpy $5 "ar"
  ${If} $LANGUAGE == ${LANG_ENGLISH}
    StrCpy $5 "en"
  ${EndIf}
  WriteRegStr HKLM "Software\HunterBlock" "InstallLang" "$5"
  WriteRegStr HKCU "Software\HunterBlock" "Lang" "$5"
  SetShellVarContext all
  CreateDirectory "$APPDATA\NetBlocker"
  FileOpen $6 "$APPDATA\NetBlocker\settings.txt" w
  FileWrite $6 "$5"
  FileClose $6
  SetShellVarContext current
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayName" "${APPNAME}"
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNINSTKEY}" "Publisher" "Hunter Block"
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\app.ico"
  WriteRegStr HKLM "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "EstimatedSize" 400
SectionEnd

Section "$(SecSbie)" SEC_SBIE
  ; skip when any Sandboxie (Classic or Plus) is already installed: its service is present
  ReadRegStr $0 HKLM "SYSTEM\CurrentControlSet\Services\SbieSvc" "ImagePath"
  StrCmp $0 "" 0 sbie_have
  DetailPrint "$(SbieInst)"
  InitPluginsDir
  File "/oname=$PLUGINSDIR\Sandboxie-Classic-x64-v5.74.2.exe" "vendor\Sandboxie-Classic-x64-v5.74.2.exe"
  ExecWait '"$PLUGINSDIR\Sandboxie-Classic-x64-v5.74.2.exe" /install /S' $0
  DetailPrint "Sandboxie setup exit code: $0"
  ReadRegStr $1 HKLM "SYSTEM\CurrentControlSet\Services\SbieSvc" "ImagePath"
  StrCmp $1 "" 0 sbie_done
  MessageBox MB_ICONEXCLAMATION|MB_OK "$(SbieFail)" /SD IDOK
  Goto sbie_done
sbie_have:
  DetailPrint "$(SbieHave)"
sbie_done:
  SetOutPath "$INSTDIR\licenses"
  File "/oname=Sandboxie-GPLv3.txt" "vendor\Sandboxie-LICENSE.txt"
  File "/oname=Sandboxie-README.md" "vendor\README.md"
  SetOutPath "$INSTDIR"
SectionEnd

Section "$(SecGuard)" SEC_GUARD
  DetailPrint "Hunter Block Guard..."
  nsExec::ExecToLog '"$INSTDIR\${APPEXE}" --install-guard'
  Pop $0
SectionEnd

Section "$(SecDesk)" SEC_DESK
  CreateShortcut "$DESKTOP\${APPNAME}.lnk" "$INSTDIR\${APPEXE}" "" "$INSTDIR\app.ico"
SectionEnd

Section "Uninstall"
  nsExec::Exec '"$INSTDIR\${APPEXE}" --uninstall-guard'
  nsExec::Exec 'taskkill /IM ${APPEXE} /F'
  MessageBox MB_YESNO|MB_ICONQUESTION "$(AskRules)" IDNO skiprules
    nsExec::Exec '"$INSTDIR\${APPEXE}" --remove-all'
  skiprules:
  Delete "$INSTDIR\${APPEXE}"
  Delete "$INSTDIR\app.ico"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir /r "$INSTDIR\licenses"
  RMDir "$INSTDIR"
  Delete "$DESKTOP\${APPNAME}.lnk"
  RMDir /r "$SMPROGRAMS\${APPNAME}"
  DeleteRegKey HKLM "${UNINSTKEY}"
  DeleteRegKey HKLM "Software\HunterBlock"
SectionEnd
