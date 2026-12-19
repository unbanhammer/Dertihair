; Установщик Dertihair для Windows (NSIS Unicode).
; Сборка: makensis installer.nsi из каталога packaging/windows,
; в подкаталоге staging лежит dertihair.exe и все Qt-библиотеки.

Unicode true
Name "Dertihair"
OutFile "Dertihair-1.0.0-4-windows-x64-setup.exe"
InstallDir "$LOCALAPPDATA\Dertihair"
InstallDirRegKey HKCU "Software\Dertihair" "InstallDir"
RequestExecutionLevel user
SetCompressor /SOLID lzma

!include "MUI2.nsh"
!define MUI_ICON "icon.ico"
!define MUI_UNICON "icon.ico"
!define MUI_FINISHPAGE_RUN "$INSTDIR\dertihair.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Запустить Dertihair"

!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"
!insertmacro MUI_LANGUAGE "English"

VIProductVersion "1.0.0.4"
VIAddVersionKey "ProductName" "Dertihair"
VIAddVersionKey "FileDescription" "Dertihair Setup"
VIAddVersionKey "FileVersion" "1.0.0.4"
VIAddVersionKey "ProductVersion" "1.0.0.4"
VIAddVersionKey "LegalCopyright" "unbanhammer"

Section "Install"
  SetOutPath "$INSTDIR"
  File /r "staging\*.*"

  CreateDirectory "$SMPROGRAMS\Dertihair"
  CreateShortcut "$SMPROGRAMS\Dertihair\Dertihair.lnk" "$INSTDIR\dertihair.exe" "" "$INSTDIR"
  CreateShortcut "$SMPROGRAMS\Dertihair\Удалить Dertihair.lnk" "$INSTDIR\Uninstall Dertihair.exe" "" "$INSTDIR"

  WriteRegStr HKCU "Software\Dertihair" "InstallDir" $INSTDIR
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Dertihair" "DisplayName" "Dertihair"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Dertihair" "DisplayVersion" "1.0.0.4"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Dertihair" "Publisher" "unbanhammer"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Dertihair" "InstallLocation" $INSTDIR
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Dertihair" "DisplayIcon" "$INSTDIR\dertihair.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Dertihair" "UninstallString" '"$INSTDIR\Uninstall Dertihair.exe"'
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Dertihair" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Dertihair" "NoRepair" 1

  WriteUninstaller "$INSTDIR\Uninstall Dertihair.exe"
SectionEnd

Section "Uninstall"
  Delete "$SMPROGRAMS\Dertihair\Dertihair.lnk"
  Delete "$SMPROGRAMS\Dertihair\Удалить Dertihair.lnk"
  RMDir "$SMPROGRAMS\Dertihair"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\Dertihair"
  DeleteRegKey HKCU "Software\Dertihair"
SectionEnd