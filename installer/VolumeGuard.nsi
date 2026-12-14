; 音量卫士安装脚本（NSIS 3）
; 安装到当前用户目录，不需要管理员权限。

Unicode true
!include "MUI2.nsh"

Name "音量卫士 / VolumeGuard"
OutFile "..\dist\VolumeGuard-Setup.exe"
InstallDir "D:\VolumeGuard"
InstallDirRegKey HKCU "Software\VolumeGuard" "InstallDir"
RequestExecutionLevel user
SetCompressor /SOLID lzma

!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Section "VolumeGuard" SecMain
  SetOutPath "$INSTDIR"

  File "..\dist\VolumeGuard\VolumeGuard.exe"
  File "..\dist\VolumeGuard\VolumeGuard.exe.config"
  File "..\dist\VolumeGuard\VolumeGuard.Core.dll"
  File "..\dist\VolumeGuard\VolumeGuard.Audio.dll"
  File "..\dist\VolumeGuard\Newtonsoft.Json.dll"
  File "..\dist\VolumeGuard\Microsoft.Win32.Registry.dll"
  File "..\dist\VolumeGuard\System.Security.AccessControl.dll"
  File "..\dist\VolumeGuard\System.Security.Principal.Windows.dll"
  File "..\dist\VolumeGuard\NAudio.dll"
  File "..\dist\VolumeGuard\NAudio.Core.dll"
  File "..\dist\VolumeGuard\NAudio.Wasapi.dll"
  File "..\dist\VolumeGuard\NAudio.WinMM.dll"
  File "..\dist\VolumeGuard\NAudio.Midi.dll"
  File "..\dist\VolumeGuard\NAudio.Asio.dll"
  File "..\dist\VolumeGuard\NAudio.WinForms.dll"

  ; 桌面和开始菜单快捷方式（启动入口要显眼）
  CreateShortcut "$DESKTOP\VolumeGuard.lnk" "$INSTDIR\VolumeGuard.exe"
  CreateDirectory "$SMPROGRAMS\VolumeGuard"
  CreateShortcut "$SMPROGRAMS\VolumeGuard\VolumeGuard.lnk" "$INSTDIR\VolumeGuard.exe"

  WriteUninstaller "$INSTDIR\Uninstall.exe"

  WriteRegStr HKCU "Software\VolumeGuard" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VolumeGuard" "DisplayName" "音量卫士 / VolumeGuard"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VolumeGuard" "DisplayIcon" "$INSTDIR\VolumeGuard.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VolumeGuard" "UninstallString" "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VolumeGuard" "Publisher" "VolumeGuard"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VolumeGuard" "DisplayVersion" "0.2.5"
SectionEnd

Section "Uninstall"
  Delete "$DESKTOP\VolumeGuard.lnk"
  Delete "$SMPROGRAMS\VolumeGuard\VolumeGuard.lnk"
  RMDir "$SMPROGRAMS\VolumeGuard"

  ; 注意：不删 VolumeGuard-data，用户配置保留
  Delete "$INSTDIR\VolumeGuard.exe"
  Delete "$INSTDIR\VolumeGuard.exe.config"
  Delete "$INSTDIR\VolumeGuard.Core.dll"
  Delete "$INSTDIR\VolumeGuard.Audio.dll"
  Delete "$INSTDIR\Newtonsoft.Json.dll"
  Delete "$INSTDIR\Microsoft.Win32.Registry.dll"
  Delete "$INSTDIR\System.Security.AccessControl.dll"
  Delete "$INSTDIR\System.Security.Principal.Windows.dll"
  Delete "$INSTDIR\NAudio.dll"
  Delete "$INSTDIR\NAudio.Core.dll"
  Delete "$INSTDIR\NAudio.Wasapi.dll"
  Delete "$INSTDIR\NAudio.WinMM.dll"
  Delete "$INSTDIR\NAudio.Midi.dll"
  Delete "$INSTDIR\NAudio.Asio.dll"
  Delete "$INSTDIR\NAudio.WinForms.dll"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"

  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\VolumeGuard"
  DeleteRegKey HKCU "Software\VolumeGuard"
SectionEnd
