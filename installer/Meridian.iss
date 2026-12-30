#define AppVersion "0.4.4"
[Setup]
SetupIconFile=..\src\Meridian.Desktop\Meridian.ico
AppId={{DD3EED62-5C28-49B7-9740-4270F232C471}
AppName=Meridian
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\Meridian
DefaultGroupName=Meridian
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts
OutputBaseFilename=Meridian-Setup-{#AppVersion}-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\Meridian.exe
CloseApplications=yes
[Files]
Source: "..\artifacts\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\extension\*"; DestDir: "{app}\extension"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\DEVELOPMENT_ROADMAP.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\docs\*"; DestDir: "{app}\docs"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{group}\Meridian"; Filename: "{app}\Meridian.exe"
Name: "{autodesktop}\Meridian"; Filename: "{app}\Meridian.exe"; Tasks: desktopicon
[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked
[Run]
Filename: "{app}\Meridian.exe"; Description: "Launch Meridian"; Flags: nowait postinstall skipifsilent
[Registry]
Root: HKCU; Subkey: "Software\Google\Chrome\NativeMessagingHosts\org.meridian.downloads"; Flags: uninsdeletekey
[UninstallDelete]
Type: files; Name: "{app}\native-host.json"
