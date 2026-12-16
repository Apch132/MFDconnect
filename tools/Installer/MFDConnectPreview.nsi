Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!define APP_NAME "MFDConnect Private Preview"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MFDConnectPrivatePreview"
Name "${APP_NAME}"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\MFDConnect Preview"
RequestExecutionLevel user
SetCompressor /SOLID lzma
VIProductVersion "${APP_VERSION}"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "FileDescription" "Private test installer - not for redistribution"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "LegalCopyright" "Apch132"
!define MUI_ICON "${PAYLOAD}\Assets\AppIcon.ico"
!define MUI_UNICON "${PAYLOAD}\Assets\AppIcon.ico"
!define MUI_ABORTWARNING
!ifdef EFB_INCLUDED
  !define MUI_WELCOMEPAGE_TEXT "Private Windows x64 test build only. Close MFDConnect and back up your settings. This installer is not cleared for redistribution. The FPL + CHK bundle is included; installation into Community remains a separate Launcher action."
!else
  !define MUI_WELCOMEPAGE_TEXT "Private Windows x64 test build only. Close MFDConnect and back up your existing settings before continuing. This installer is not cleared for redistribution. The optional EFB Community bundle is excluded."
!endif
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${PAYLOAD}\MFDConnect-Notices\MICROSOFT-COMPONENT-TERMS.txt"
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  SetShellVarContext current
  SetRegView 64
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Windows x64 required."
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "Windows 10 or later required."
    Abort
  ${EndIf}
  ; Fixed isolated application directory; no arbitrary /D override.
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\MFDConnect Preview"
  IfFileExists "$INSTDIR\*.*" existing fresh
  existing:
    MessageBox MB_ICONSTOP "Uninstall the previous private preview first. If a failed installation left files, inspect the preview directory before retrying."
    Abort
  fresh:
FunctionEnd

Section "Install"
  SetOutPath "$INSTDIR"
  ClearErrors
  File /r "${PAYLOAD}\*"
  IfErrors install_failed
  WriteUninstaller "$INSTDIR\uninstall.exe"
  IfErrors install_failed
  CreateShortCut "$SMPROGRAMS\MFDConnect Private Preview.lnk" "$INSTDIR\MFDConnect.Launcher.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "Apch132"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\MFDConnect.Launcher.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  IfErrors install_failed
  Goto install_done
  install_failed:
    MessageBox MB_ICONSTOP "Installation incomplete. Close running applications and inspect the private preview directory."
    Abort
  install_done:
SectionEnd

Function un.onInit
  SetShellVarContext current
  SetRegView 64
  StrCmp $INSTDIR "$LOCALAPPDATA\Programs\MFDConnect Preview" valid invalid
  invalid:
    MessageBox MB_ICONSTOP "Unexpected uninstall location. No files removed."
    Abort
  valid:
FunctionEnd

Section "Uninstall"
  SetOutPath "$TEMP"
  ClearErrors
  !include "${UNINSTALL_LIST}"
  Delete "$SMPROGRAMS\MFDConnect Private Preview.lnk"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  Delete "$INSTDIR\uninstall.exe"
  RMDir "$INSTDIR"
  Goto uninstall_done
  uninstall_failed:
    MessageBox MB_ICONSTOP "Some program files are in use. Close MFDConnect and retry uninstall. Your settings are not deleted."
    Abort
  uninstall_done:
SectionEnd
