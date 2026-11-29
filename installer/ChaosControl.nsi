Unicode true
!include "MUI2.nsh"
Name "Chaos Control"
OutFile "..\dist\1.7.0\ChaosControl-Setup-1.7.0.exe"
InstallDir "$LOCALAPPDATA\Programs\ChaosControl"
RequestExecutionLevel user
SetCompressor /SOLID lzma
!define MUI_ICON "..\src\UI\ChaosControl.ico"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "PortugueseBR"

Section "Chaos Control"
  SetOutPath "$INSTDIR"
  File "..\dist\1.7.0\ChaosControl.exe"
  WriteUninstaller "$INSTDIR\Desinstalar.exe"
  CreateShortcut "$SMPROGRAMS\Chaos Control.lnk" "$INSTDIR\ChaosControl.exe"
  CreateShortcut "$DESKTOP\Chaos Control.lnk" "$INSTDIR\ChaosControl.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ChaosControl" "DisplayName" "Chaos Control"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ChaosControl" "DisplayVersion" "1.7.0"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ChaosControl" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
SectionEnd

Section "Uninstall"
  Delete "$SMPROGRAMS\Chaos Control.lnk"
  Delete "$DESKTOP\Chaos Control.lnk"
  Delete "$INSTDIR\ChaosControl.exe"
  Delete "$INSTDIR\Desinstalar.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ChaosControl"
SectionEnd
