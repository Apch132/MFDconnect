Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
Name "MFDConnect"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\MFDConnect"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetDateSave on
VIProductVersion "${APP_VERSION}"
VIAddVersionKey "ProductName" "MFDConnect"
VIAddVersionKey "FileDescription" "MFDConnect x64 Setup"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "LegalCopyright" "Apch132"
!define MUI_ICON "${PAYLOAD}\Assets\AppIcon.ico"
!define MUI_UNICON "${PAYLOAD}\Assets\AppIcon.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TEXT "Install or update MFDConnect for Windows x64. Close MFDConnect before continuing. Your application settings and MSFS Community packages are preserved. Missing Microsoft prerequisites can be downloaded during setup."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${PAYLOAD}\MFDConnect-Notices\MICROSOFT-COMPONENT-TERMS.txt"
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

!macro SetupMutex
  System::Call 'kernel32::CreateMutexW(p0,i0,w "Local\MFDConnectSetup-2C9BC33F") p.r0 ?e'
  Pop $1
  ${If} $0 == 0
    MessageBox MB_ICONSTOP "Cannot acquire the setup lock." /SD IDOK
    Abort
  ${EndIf}
  ${If} $1 == 183
    MessageBox MB_ICONSTOP "Another MFDConnect installer or uninstaller is running." /SD IDOK
    Abort
  ${EndIf}
!macroend

Function .onInit
  SetShellVarContext current
  SetRegView 64
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Windows x64 is required." /SD IDOK
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "Windows 10 or later is required." /SD IDOK
    Abort
  ${EndIf}
  !insertmacro SetupMutex
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\MFDConnect"
FunctionEnd

Section "Install or update"
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File "${HELPERS}\Prerequisites.ps1"
  File "${HELPERS}\Install-Layout.ps1"
  DetailPrint "Checking Microsoft prerequisites..."
  nsExec::ExecToLog '"$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\Prerequisites.ps1" -Mode Check'
  Pop $0
  StrCmp $0 "0" prerequisites_done
  StrCmp $0 "10" prerequisites_missing prerequisite_failed
  prerequisites_missing:
    MessageBox MB_ICONQUESTION|MB_YESNO "Microsoft Visual C++ x64 or WebView2 Runtime is missing or outdated. Download and install the required Microsoft prerequisites now? Internet access and administrator approval for Visual C++ may be required." /SD IDNO IDYES install_prerequisites IDNO prerequisite_declined
  install_prerequisites:
    nsExec::ExecToLog '"$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\Prerequisites.ps1" -Mode Install'
    Pop $0
    StrCmp $0 "0" prerequisites_done
    StrCmp $0 "3010" prerequisite_restart prerequisite_failed
  prerequisite_declined:
    MessageBox MB_ICONSTOP "Setup stopped before changing application files. Install the Microsoft prerequisites and run setup again." /SD IDOK
    SetErrorLevel 1
    Abort
  prerequisite_restart:
    MessageBox MB_ICONINFORMATION "Restart Windows, then run MFDConnect Setup again. Application files have not been changed." /SD IDOK
    SetErrorLevel 3010
    Abort
  prerequisite_failed:
    MessageBox MB_ICONSTOP "Prerequisite installation could not be verified. See setup details, or install the latest Microsoft Visual C++ x64 Redistributable and WebView2 Evergreen Runtime manually. Application files have not been changed." /SD IDOK
    SetErrorLevel 1
    Abort
  prerequisites_done:
  DetailPrint "Preparing a separate installation stage..."
  nsExec::ExecToLog '"$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\Install-Layout.ps1" -Action Prepare -Version "${APP_VERSION}"'
  Pop $0
  StrCmp $0 "0" prepare_done install_failed
  prepare_done:
  SetOutPath "$INSTDIR.__new"
  ClearErrors
  File /r "${PAYLOAD}\*"
  IfErrors install_failed
  WriteUninstaller "$INSTDIR.__new\uninstall.exe"
  IfErrors install_failed
  SetOutPath "$PLUGINSDIR"
  DetailPrint "Verifying the complete staged payload and committing the update..."
  nsExec::ExecToLog '"$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\Install-Layout.ps1" -Action Commit -Version "${APP_VERSION}"'
  Pop $0
  StrCmp $0 "0" install_done install_failed
  install_failed:
    MessageBox MB_ICONSTOP "Setup did not complete. See details. Existing settings and Community files were not targeted. If a staging or recovery folder remains, inspect it before retrying." /SD IDOK
    SetErrorLevel 1
    Abort
  install_done:
SectionEnd

Function un.onInit
  SetShellVarContext current
  SetRegView 64
  StrCmp $INSTDIR "$LOCALAPPDATA\Programs\MFDConnect" valid invalid
  invalid:
    MessageBox MB_ICONSTOP "Unexpected uninstall location. No files removed." /SD IDOK
    Abort
  valid:
  !insertmacro SetupMutex
FunctionEnd

Section "Uninstall"
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File "${HELPERS}\Install-Layout.ps1"
  nsExec::ExecToLog '"$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "$PLUGINSDIR\Install-Layout.ps1" -Action Uninstall -Version "${APP_VERSION}"'
  Pop $0
  StrCmp $0 "0" uninstall_done
    MessageBox MB_ICONSTOP "Uninstallation could not complete. Close MFDConnect and inspect the setup details. Your application settings and Community files are not targeted." /SD IDOK
    SetErrorLevel 1
    Abort
  uninstall_done:
SectionEnd
