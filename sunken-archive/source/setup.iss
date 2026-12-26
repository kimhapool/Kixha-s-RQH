#ifndef BinDir
#define BinDir "target\release"
#endif
[Setup]
AppId={{42AE2E50-869F-47CE-A4D3-1EE23AFBC148}
AppName=Sunken ARchive
AppVersion=1.0.0
AppPublisher=Kixha
VersionInfoVersion=1.0.0.0
DefaultDirName={localappdata}\Programs\SunkenArchive
DefaultGroupName=Sunken ARchive
DisableProgramGroupPage=yes
AllowNoIcons=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
SetupIconFile=sar.ico
UninstallDisplayIcon={app}\SunkenArchive.exe
OutputBaseFilename=SunkenArchive-Setup
OutputDir=..
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ChangesAssociations=yes
Uninstallable=not IsPortable
UsePreviousAppDir=no
UsePreviousTasks=no
[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
[CustomMessages]
korean.SarFiles=.sar 파일의 연결 프로그램으로 등록
english.SarFiles=Register Sunken ARchive for .sar files
korean.Menu=파일 및 폴더의 마우스 오른쪽 버튼 메뉴에 추가
english.Menu=Add file and folder context menu commands
korean.Pack=Sunken ARchive로 압축
english.Pack=Compress with Sunken ARchive
[Tasks]
Name: "assoc"; Description: "{cm:SarFiles}"; Check: not IsPortable
Name: "shell"; Description: "{cm:Menu}"; Check: not IsPortable
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked; Check: not IsPortable
[Files]
Source: "{#BinDir}\SunkenArchive.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#BinDir}\sar.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "사용법.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "THIRD-PARTY.txt"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\Sunken ARchive"; Filename: "{app}\SunkenArchive.exe"; Check: not IsPortable
Name: "{group}\SAR CMD"; Filename: "{cmd}"; Parameters: "/D /K ""set ""PATH={app};%PATH%"" && sar --help"""; WorkingDir: "{userdocs}"; IconFilename: "{app}\sar.exe"; Check: not IsPortable
Name: "{userdesktop}\Sunken ARchive"; Filename: "{app}\SunkenArchive.exe"; Tasks: desktopicon
[Registry]
Root: HKCU; Subkey: "Software\Classes\.sar"; ValueType: string; ValueName: ""; ValueData: "SunkenArchive.SAR"; Flags: createvalueifdoesntexist uninsdeletekeyifempty; Tasks: assoc
Root: HKCU; Subkey: "Software\Classes\.sar\OpenWithProgids"; ValueType: none; ValueName: "SunkenArchive.SAR"; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: assoc
Root: HKCU; Subkey: "Software\Classes\SunkenArchive.SAR"; ValueType: string; ValueData: "Sunken ARchive"; Flags: uninsdeletekey; Tasks: assoc
Root: HKCU; Subkey: "Software\Classes\SunkenArchive.SAR\DefaultIcon"; ValueType: string; ValueData: """{app}\SunkenArchive.exe"",0"; Tasks: assoc
Root: HKCU; Subkey: "Software\Classes\SunkenArchive.SAR\shell\open\command"; ValueType: string; ValueData: """{app}\SunkenArchive.exe"" ""%1"""; Tasks: assoc
Root: HKCU; Subkey: "Software\Classes\*\shell\SunkenArchive"; ValueType: string; ValueData: "{cm:Pack}"; Flags: uninsdeletekey; Tasks: shell
Root: HKCU; Subkey: "Software\Classes\*\shell\SunkenArchive"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\SunkenArchive.exe"; Tasks: shell
Root: HKCU; Subkey: "Software\Classes\*\shell\SunkenArchive\command"; ValueType: string; ValueData: """{app}\SunkenArchive.exe"" --compress ""%1"""; Tasks: shell
Root: HKCU; Subkey: "Software\Classes\Directory\shell\SunkenArchive"; ValueType: string; ValueData: "{cm:Pack}"; Flags: uninsdeletekey; Tasks: shell
Root: HKCU; Subkey: "Software\Classes\Directory\shell\SunkenArchive"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\SunkenArchive.exe"; Tasks: shell
Root: HKCU; Subkey: "Software\Classes\Directory\shell\SunkenArchive\command"; ValueType: string; ValueData: """{app}\SunkenArchive.exe"" --compress ""%1"""; Tasks: shell
[Code]
function IsPortable: Boolean;
begin
  Result := ExpandConstant('{param:PORTABLE|0}') = '1';
end;
procedure CurUninstallStepChanged(Step: TUninstallStep);
var Current: String;
begin
  if (Step=usUninstall) and RegQueryStringValue(HKCU,'Software\Classes\.sar','',Current) and (Current='SunkenArchive.SAR') then
    RegDeleteValue(HKCU,'Software\Classes\.sar','');
end;
