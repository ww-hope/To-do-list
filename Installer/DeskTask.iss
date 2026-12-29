#define MyAppName "DeskTask"
#define MyAppVersion "1.0.1"
#define MyAppPublisher "DeskTask"
#define MyAppExeName "DeskTask.exe"

[Setup]
AppId={{A2D61F2B-CC5A-4E07-8889-21D0E2F4458D}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\DeskTask
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=Output
OutputBaseFilename=DeskTask-Setup
SetupIconFile=..\DeskTask\DeskTask.ico
UninstallDisplayIcon={app}\DeskTask.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern

[Tasks]
Name: "autostart"; Description: "登录 Windows 后自动启动 DeskTask（只显示托盘图标）"; GroupDescription: "启动选项："; Flags: unchecked

[Files]
Source: "Payload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\DeskTask"; Filename: "{app}\DeskTask.exe"; WorkingDir: "{app}"; IconFilename: "{app}\DeskTask.exe"
Name: "{userstartup}\DeskTask"; Filename: "{app}\DeskTask.exe"; Parameters: "--tray"; WorkingDir: "{app}"; Tasks: autostart

[Run]
Filename: "{app}\DeskTask.exe"; Description: "启动 DeskTask"; Flags: postinstall nowait skipifsilent unchecked
