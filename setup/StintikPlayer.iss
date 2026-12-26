; Stintik Player — сценарий установщика Inno Setup (проверено на 7.1.1, совместим с 6.3+)
; Сборка: ISCC.exe StintikPlayer.iss  (или build.ps1)
; Результат: dist\StintikPlayerSetup.exe

#define AppName "Stintik Player"
#define AppVersion "0.2.0"
#define AppPublisher "Stintik"
#define AppExeName "StintikPlayer.exe"
#define AppExePath "..\dist\StintikPlayer.exe"

[Setup]
AppId={{8F3B2C6E-5A1D-4E9B-9C7A-3D2F1B6E4A90}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion=0.2.0.0
VersionInfoProductName={#AppName} Setup
VersionInfoProductVersion={#AppVersion}
VersionInfoDescription={#AppName} — установщик
VersionInfoCompany={#AppPublisher}
DefaultDirName={localappdata}\Programs\{#AppName}
DefaultGroupName={#AppName}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=dist
OutputBaseFilename=StintikPlayerSetup
SetupIconFile=..\app.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
Compression=lzma2/fast
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=no
UsePreviousAppDir=yes

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#AppExePath}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#AppExeName}"; IconIndex: 0; Comment: "{#AppName} — мини-плеер «сейчас играет»"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#AppExeName}"; IconIndex: 0; Comment: "{#AppName} — мини-плеер «сейчас играет»"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
