#define MyAppName "YFTPd"
#define MyAppVersion "1.2.0"
#define MyAppPublisher "YFTPd"
#define MyAppExeName "YFTPd.exe"

[Setup]
AppId={{D8E9F226-A574-41DF-B0A7-EF408CA76803}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
VersionInfoVersion=1.2.0.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Instalador de YFTPd para Windows
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
DefaultDirName={code:GetInstallDir}
DefaultGroupName=YFTPd
DisableProgramGroupPage=yes
DisableDirPage=no
PrivilegesRequired=admin
DisablePrecompiledFileVerifications=setupldr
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
UsePreviousAppDir=no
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
Name: "{commonprograms}\YFTPd\YFTPd"; Filename: "{app}\Iniciar YFTPd.cmd"; IconFilename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "Servidor FTP y SFTP"; Check: IsAllUsers
Name: "{userprograms}\YFTPd\YFTPd"; Filename: "{app}\Iniciar YFTPd.cmd"; IconFilename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "Servidor FTP y SFTP"; Check: IsCurrentUser
Name: "{commonprograms}\YFTPd\Desinstalar YFTPd"; Filename: "{uninstallexe}"; Check: IsAllUsers
Name: "{userprograms}\YFTPd\Desinstalar YFTPd"; Filename: "{uninstallexe}"; Check: IsCurrentUser
Name: "{commondesktop}\YFTPd"; Filename: "{app}\Iniciar YFTPd.cmd"; IconFilename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon; Check: IsAllUsers
Name: "{userdesktop}\YFTPd"; Filename: "{app}\Iniciar YFTPd.cmd"; IconFilename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon; Check: IsCurrentUser

[Run]
Filename: "{app}\Iniciar YFTPd.cmd"; Description: "Iniciar YFTPd"; Flags: nowait postinstall skipifsilent runhidden

[Code]
var
  ScopePage: TInputOptionWizardPage;

function IsAllUsers: Boolean;
begin
  Result := (ScopePage = nil) or ScopePage.Values[0];
end;

function IsCurrentUser: Boolean;
begin
  Result := (ScopePage <> nil) and ScopePage.Values[1];
end;

function GetInstallDir(Param: String): String;
begin
  if IsAllUsers then
    Result := ExpandConstant('{commonpf64}\YFTPd')
  else
    Result := ExpandConstant('{localappdata}\Programs\YFTPd');
end;

procedure InitializeWizard;
begin
  ScopePage := CreateInputOptionPage(
    wpWelcome,
    'Tipo de instalación',
    '¿Para quién quieres instalar YFTPd?',
    'Elige si quieres instalar YFTPd para todos los usuarios o solo para el usuario actual.',
    True,
    False);
  ScopePage.Add('Todos los usuarios (C:\Program Files\YFTPd)');
  ScopePage.Add('Solo el usuario actual (%LOCALAPPDATA%\Programs\YFTPd)');
  ScopePage.Values[0] := True;
  ScopePage.Values[1] := False;
  WizardForm.DirEdit.Text := GetInstallDir('');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = ScopePage.ID then
    WizardForm.DirEdit.Text := GetInstallDir('');
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  if PageID = wpSelectDir then
    Result := not IsAllUsers
  else
    Result := False;
end;
