Unicode true
!include "FileFunc.nsh"
Name "CANCKA Media"
OutFile "dist\make-remover.exe"
RequestExecutionLevel user
SilentInstall silent
SilentUnInstall silent
Icon "app.ico"
UninstallIcon "app.ico"
VIProductVersion "${VERSION}"
VIAddVersionKey "ProductName" "CANCKA-Downloader"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileDescription" "CANCKA Media Uninstaller"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "Can Çiftçi"

Section
    WriteUninstaller "$EXEDIR\CANCKAMedia-Kaldir.exe"
SectionEnd

Section "Uninstall"
    System::Call 'kernel32::CreateMutexW(p0,i1,w "Local\CANCKADownloader-Removing")p.r3 ?e'
    Pop $4
    StrCmp $3 0 busy
    StrCmp $4 183 busy
    SetRegView 64
    SetShellVarContext current
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    File "/oname=CANCKAMedia-Maintenance.exe" "dist\CANCKAMedia-Maintenance.exe"
    ${GetParameters} $1
    ClearErrors
    ${GetOptions} $1 "/quiet" $2
    IfErrors interactive
    ExecWait '"$PLUGINSDIR\CANCKAMedia-Maintenance.exe" /quiet' $0
    Goto checked
interactive:
    ExecWait '"$PLUGINSDIR\CANCKAMedia-Maintenance.exe"' $0
checked:
    StrCmp $0 0 finish
    SetErrorLevel $0
    Quit
finish:
    SetOutPath "$TEMP"
    ClearErrors
    Delete "$LOCALAPPDATA\Programs\CANCKA-Downloader\CANCKAMedia-Kaldir.exe"
    IfErrors failed
    RMDir "$LOCALAPPDATA\Programs\CANCKA-Downloader"
    DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\CANCKA-Downloader"
    SetErrorLevel 0
    Quit
busy:
    SetErrorLevel 1
    Quit
failed:
    MessageBox MB_ICONEXCLAMATION "CANCKA Media: kaldırma tamamlanamadı. / Uninstall incomplete."
    SetErrorLevel 1
SectionEnd
