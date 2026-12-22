; Build the game first (Baseball > Build Windows Player), then compile with Inno Setup 6.
[Setup]
AppName=Sandlot Baseball
AppVersion=1.0.1
SetupIconFile=SandlotBaseball.ico
UninstallDisplayIcon={app}\BaseballGame.exe
AppPublisher=WilBrown Creative
AppPublisherURL=https://wilbrown.net/sandlotbaseball/
DefaultDirName={autopf}\Sandlot Baseball
DefaultGroupName=Sandlot Baseball
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\Build-release
OutputBaseFilename=SandlotBaseball-Setup
Compression=lzma2
SolidCompression=yes

[Files]
Source: "..\Build\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion; Excludes: "*DoNotShip*"

[Icons]
Name: "{group}\Sandlot Baseball"; Filename: "{app}\BaseballGame.exe"
Name: "{autodesktop}\Sandlot Baseball"; Filename: "{app}\BaseballGame.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Run]
Filename: "{app}\BaseballGame.exe"; Description: "Play Sandlot Baseball"; Flags: nowait postinstall skipifsilent
