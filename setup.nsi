Unicode true
RequestExecutionLevel user
!include "LogicLib.nsh"
!include "x64.nsh"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Wense"
Name "纹色"
OutFile "dist\Wense-Setup-1.2.0.exe"
InstallDir "$LOCALAPPDATA\Programs\Wense"
Icon "build\mark.ico"
UninstallIcon "build\mark.ico"
VIProductVersion "1.2.0.0"
VIAddVersionKey "ProductName" "纹色"
VIAddVersionKey "FileDescription" "纹色 · 个人版安装程序"
VIAddVersionKey "FileVersion" "1.2.0"
VIAddVersionKey "LegalCopyright" "Copyright (c) 2026 neverfang"
SetCompressor /SOLID lzma
AutoCloseWindow true
Page instfiles
UninstPage uninstConfirm
UninstPage instfiles
LoadLanguageFile "${NSISDIR}\Contrib\Language files\SimpChinese.nlf"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "纹色需要 64 位 Windows 系统。" /SD IDOK
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${If} $0 < 528040
    MessageBox MB_OK|MB_ICONSTOP "请先安装 Microsoft .NET Framework 4.8 或更高版本。" /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

Section "纹色"
  SetShellVarContext current
  SetRegView 64
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\Wense"
  SetOutPath "$INSTDIR"
  SetOverwrite on
  ClearErrors
  File /oname=Wense-1.2.exe "dist\Wense.exe"
  File "LICENSE"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\纹色.lnk" "$INSTDIR\Wense-1.2.exe"
  CreateShortcut "$SMPROGRAMS\纹色.lnk" "$INSTDIR\Wense-1.2.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "纹色"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "1.2.0"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\Wense-1.2.exe"
  WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
  IfErrors failed
  IfSilent done
  Exec '"$INSTDIR\Wense-1.2.exe"'
  Goto done
  failed:
    MessageBox MB_ICONSTOP|MB_OK "部分文件或快捷方式无法写入，请关闭正在运行的纹色后重试。" /SD IDOK
    SetErrorLevel 2
  done:
SectionEnd
Section "Uninstall"
  SetShellVarContext current
  SetRegView 64
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\Wense"
  ClearErrors
  Delete "$INSTDIR\Wense.exe"
  IfErrors locked
  Delete "$INSTDIR\Wense-1.1.exe"
  IfErrors locked
  Delete "$INSTDIR\Wense-1.2.exe"
  IfErrors 0 clean
  locked:
    MessageBox MB_OK|MB_ICONSTOP "请关闭纹色，然后重新卸载。" /SD IDOK
    SetErrorLevel 2
    Abort
  clean:
  Delete "$INSTDIR\LICENSE"
  Delete "$DESKTOP\纹色.lnk"
  Delete "$SMPROGRAMS\纹色.lnk"
  DeleteRegKey HKCU "${KEY}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
