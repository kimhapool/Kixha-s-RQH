#define Version "0.6.0"
[Setup]
AppId={{1602340D-1ABB-4AB1-8B7A-49F7DCD83E02}
AppName=CODA
AppVersion={#Version}
AppPublisher=Kixha's R.Q.H
AppPublisherURL=https://github.com/kimhapool/Kixha-s-RQH/tree/main/coda
DefaultDirName={localappdata}\Programs\CODA
DefaultGroupName=CODA
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputBaseFilename=CODA-Setup-{#Version}-x64
SetupIconFile=..\assets\icon\variants\coda.ico
UninstallDisplayIcon={app}\CODA.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked
[Files]
Source: "..\target\release\ytm-rs.exe"; DestDir: "{app}"; DestName: "CODA.exe"; Flags: ignoreversion
Source: "..\assets\icon\variants\*.ico"; DestDir: "{app}\icons"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\CODA.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\PRIVACY.md"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\CODA"; Filename: "{app}\CODA.exe"
Name: "{autodesktop}\CODA"; Filename: "{app}\CODA.exe"; Tasks: desktopicon
[Registry]
Root: HKCU; Subkey: "Software\Classes\coda-music"; ValueType: string; ValueName: ""; ValueData: "URL:CODA Music"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\coda-music"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\coda-music\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\CODA.exe"",0"
Root: HKCU; Subkey: "Software\Classes\coda-music\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\CODA.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "CODA"; Flags: uninsdeletevalue dontcreatekey
[Run]
Filename: "{app}\CODA.exe"; Description: "{cm:LaunchProgram,CODA}"; Flags: nowait postinstall skipifsilent unchecked

