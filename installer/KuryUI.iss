; KuryUI installer (Inno Setup 6). Built by installer\build-installer.ps1 / the GitHub release workflow.
;   ISCC.exe /DAppVersion=1.0.0 /DSourceDir=..\dist\publish KuryUI.iss

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef AppVersionNumeric
  ; The numeric part only (1.6.7 for 1.6.7-rc1): Windows file versions cannot carry a suffix.
  #define AppVersionNumeric AppVersion
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\publish"
#endif

[Setup]
AppId={{8C2E7F3A-5D2B-4F8C-9B74-6F1D3E5A9B22}
AppName=KuryUI
AppVersion={#AppVersion}
AppVerName=KuryUI {#AppVersion}
AppPublisher=Guru Swarupa
VersionInfoVersion={#AppVersionNumeric}
VersionInfoCompany=Guru Swarupa
VersionInfoDescription=KuryUI Setup
VersionInfoProductName=KuryUI
; Per-user install: no administrator rights needed for KuryUI itself.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\KuryUI\app
DisableDirPage=yes
DisableProgramGroupPage=yes
DefaultGroupName=KuryUI
UninstallDisplayName=KuryUI
UninstallDisplayIcon={app}\KuryUI.exe
SetupIconFile=..\src\KuryUI\KuryUI.ico
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=KuryUI-Setup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
MinVersion=10.0.19041

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "startup";    Description: "Start KuryUI as soon as I sign in (highest priority)"; GroupDescription: "Startup:"
Name: "terminal";   Description: "macOS-style Terminal: Windows Terminal with Command Prompt as the default, translucent look"; GroupDescription: "Terminal and Linux commands:"
Name: "linuxtools"; Description: "Linux commands in Command Prompt (ls, grep, cat, touch, sed, awk, ...) - installs Git for Windows if needed"; GroupDescription: "Terminal and Linux commands:"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "configure.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\src\KuryUI\KuryUI.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\KuryUI"; Filename: "{app}\KuryUI.exe"; WorkingDir: "{app}"; IconFilename: "{app}\KuryUI.ico"; Comment: "macOS-style menu bar, Dock, search and Control Center"

[Run]
Filename: "powershell.exe"; \
  Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\configure.ps1"" -InstallDir ""{app}""{code:ConfigureArgs}"; \
  StatusMsg: "Setting up Terminal, Linux commands and start-up..."; Flags: runhidden waituntilterminated
; An automatic update (KuryUI itself starts the installer with /restart=1) brings KuryUI back up when it is done.
Filename: "{app}\KuryUI.exe"; Flags: nowait; Check: RestartAfterUpdate
Filename: "{app}\KuryUI.exe"; Description: "Start KuryUI now"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "powershell.exe"; \
  Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\configure.ps1"" -InstallDir ""{app}"" -Uninstall"; \
  RunOnceId: "KuryUIConfigureUninstall"; Flags: runhidden waituntilterminated

[Code]
function RestartAfterUpdate: Boolean;
begin
  Result := ExpandConstant('{param:restart|0}') = '1';
end;

function ConfigureArgs(Param: String): String;
begin
  Result := '';
  if not WizardIsTaskSelected('startup')    then Result := Result + ' -NoAutoStart';
  if not WizardIsTaskSelected('terminal')   then Result := Result + ' -SkipTerminal';
  if not WizardIsTaskSelected('linuxtools') then Result := Result + ' -SkipLinuxTools';
end;

// Upgrading: stop the running KuryUI so its files can be replaced (this also gives the taskbar back).
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\KuryUI.exe')) then
  begin
    Exec(ExpandConstant('{app}\KuryUI.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(2500);
  end;
end;
