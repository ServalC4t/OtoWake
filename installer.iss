; Inno Setup script. Per-user install, no administrator rights needed.
#define Version "1.1.0"

[Setup]
AppId={{6B0E4C1A-9D3F-4E57-9A52-3C7F1E8B2D64}
AppName=OtoWake
AppVersion={#Version}
AppPublisher=ServalC4t
AppPublisherURL=https://github.com/ServalC4t/OtoWake
DefaultDirName={localappdata}\Programs\OtoWake
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
LicenseFile=LICENSE
OutputDir=dist
OutputBaseFilename=OtoWake-{#Version}-setup
UninstallDisplayIcon={app}\OtoWake.exe
ShowLanguageDialog=no
LanguageDetectionMethod=uilanguage
CloseApplications=no
WizardStyle=modern

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"

[CustomMessages]
en.StartWithWindows=Start OtoWake with Windows
ja.StartWithWindows=Windows起動時にOtoWakeを自動で開始する

[Tasks]
Name: "autostart"; Description: "{cm:StartWithWindows}"; Flags: unchecked

[Files]
Source: "OtoWake.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"
Source: "README.ja.md"; DestDir: "{app}"
Source: "LICENSE"; DestDir: "{app}"

[Icons]
Name: "{userprograms}\OtoWake"; Filename: "{app}\OtoWake.exe"

[Registry]
; The same value the tray menu writes. The first line removes it on uninstall however it was turned on.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "OtoWake"; Flags: dontcreatekey uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "OtoWake"; ValueData: """{app}\OtoWake.exe"""; Tasks: autostart

[Run]
Filename: "{app}\OtoWake.exe"; Description: "{cm:LaunchProgram,OtoWake}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{userappdata}\OtoWake"

[Code]
// Ask a running copy to exit so that its exe can be replaced or removed.
procedure StopRunning;
var
  Code: Integer;
begin
  if FileExists(ExpandConstant('{app}\OtoWake.exe')) then
  begin
    Exec(ExpandConstant('{app}\OtoWake.exe'), '--stop', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(3000);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunning;
  Result := '';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usUninstall then
    StopRunning;
end;
