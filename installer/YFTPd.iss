#define MyAppName "YFTPd"
#define MyAppVersion "1.0.9"
#define MyAppPublisher "YFTPd"
#define MyAppExeName "YFTPd.exe"

[Setup]
AppId={{D8E9F226-A574-41DF-B0A7-EF408CA76803}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
VersionInfoVersion=1.0.9.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Instalador de YFTPd para Windows
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
DefaultDirName={autopf}\YFTPd
DefaultGroupName=YFTPd
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\build
OutputBaseFilename=YFTPd-Setup-x64
SetupIconFile=..\src\YFTPd.App\Assets\AppIcon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
UsePreviousAppDir=yes
ShowLanguageDialog=no
ChangesAssociations=no

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"; Flags: unchecked

[Files]
Source: "..\build\app-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\YFTPd"; Filename: "{app}\Iniciar YFTPd.cmd"; IconFilename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "Servidor FTP y SFTP"
Name: "{group}\Desinstalar YFTPd"; Filename: "{uninstallexe}"
Name: "{autodesktop}\YFTPd"; Filename: "{app}\Iniciar YFTPd.cmd"; IconFilename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Iniciar YFTPd.cmd"; Description: "Iniciar YFTPd"; Flags: nowait postinstall skipifsilent runhidden
