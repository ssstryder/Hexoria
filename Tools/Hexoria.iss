#define GameDir "..\Build\Windows"
#define GameVersion "0.4.12"

[Setup]
AppId={{1A834CC8-9D30-4AD4-94C7-77BFF0468C4B}
AppName=Hexoria
AppVersion={#GameVersion}
VersionInfoVersion={#GameVersion}.0
AppPublisher=Hexoria
DefaultDirName={localappdata}\Programs\Hexoria
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DisableProgramGroupPage=yes
WizardStyle=modern
DisableWelcomePage=no
WizardImageFile=SetupSide.png
WizardSmallImageFile=SetupMark.png
VersionInfoDescription=Hexoria Setup
VersionInfoProductName=Hexoria
VersionInfoProductVersion={#GameVersion}
AppReadmeFile={app}\QuickStart.txt
SetupIconFile=Hexoria.ico
UninstallDisplayIcon={app}\Hexoria.ico
OutputDir=..\Build
OutputBaseFilename=Hexoria-Setup
Compression=lzma2
SolidCompression=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "portuguese"; MessagesFile: "compiler:Languages\Portuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#GameDir}\Hexoria.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#GameDir}\UnityCrashHandler64.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#GameDir}\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#GameDir}\D3D12\*"; DestDir: "{app}\D3D12"; Flags: ignoreversion recursesubdirs
Source: "{#GameDir}\MonoBleedingEdge\*"; DestDir: "{app}\MonoBleedingEdge"; Flags: ignoreversion recursesubdirs
Source: "{#GameDir}\Hexoria_Data\*"; DestDir: "{app}\Hexoria_Data"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "Hexoria.ico"; DestDir: "{app}"; Flags: ignoreversion

Source: "QuickStart.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Hexoria\Assets\Art\Fonts\*-OFL.txt"; DestDir: "{app}\Licenses"; Flags: ignoreversion
Source: "..\Hexoria\Assets\TextMesh Pro\Fonts\LiberationSans - OFL.txt"; DestDir: "{app}\Licenses"; Flags: ignoreversion

[CustomMessages]
english.QuickGuide=Hexoria - Quick start
portuguese.QuickGuide=Hexoria - Início rápido

[Icons]
Name: "{userprograms}\Hexoria - Quick Start"; Comment: "{cm:QuickGuide}"; Filename: "{app}\QuickStart.txt"; WorkingDir: "{app}"
Name: "{userprograms}\Hexoria"; Filename: "{app}\Hexoria.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Hexoria.ico"; IconIndex: 0
Name: "{userdesktop}\Hexoria"; Filename: "{app}\Hexoria.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Hexoria.ico"; IconIndex: 0; Tasks: desktopicon

[Run]
Filename: "{app}\Hexoria.exe"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,Hexoria}"; Flags: nowait postinstall skipifsilent
