Unicode true
OutFile "..\dist\VGTest-Setup.exe"
InstallDir "$TEMP\VGTest"
RequestExecutionLevel user

Section
  SetOutPath "$INSTDIR"
  FileOpen $0 "$INSTDIR\marker.txt" w
  FileWrite $0 "ok"
  FileClose $0
  CreateShortcut "$DESKTOP\VGTest.lnk" "$WINDIR\notepad.exe"
  WriteRegStr HKCU "Software\VGTest" "Path" "$INSTDIR"
SectionEnd
