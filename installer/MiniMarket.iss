#ifndef PublishDir
  #define PublishDir "..\work\desktop-publish"
#endif
#ifndef AppVersion
  #define AppVersion "2.2.1"
#endif

[Setup]
AppId={{4E7C84FD-1B2A-4536-BF78-81A0AD05382F}
AppName=YOVI Market
AppVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\MiniMarket
DefaultGroupName=YOVI Market
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SetupIconFile=..\src\MiniMarket.Desktop\MiniMarket.ico
UninstallDisplayIcon={app}\MiniMarket.Desktop.exe
OutputDir=..\outputs
OutputBaseFilename=YOVI-Market-{#AppVersion}-Setup
CloseApplications=yes
RestartApplications=no
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"
Name: "startup"; Description: "Iniciar YOVI Market con Windows"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
#ifdef WebViewInstaller
Source: "{#WebViewInstaller}"; DestDir: "{tmp}"; DestName: "WebView2Setup.exe"; Flags: dontcopy
#endif

[Icons]
Name: "{group}\YOVI Market"; Filename: "{app}\MiniMarket.Desktop.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\YOVI Market"; Filename: "{app}\MiniMarket.Desktop.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "YOVIMarket"; ValueData: """{app}\MiniMarket.Desktop.exe"""; Tasks: startup; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "YOVIMarket"; Tasks: not startup; Flags: deletevalue

[Run]
Filename: "{app}\MiniMarket.Desktop.exe"; Description: "Abrir YOVI Market"; Flags: nowait postinstall skipifsilent

[Code]
var
  RolePage: TInputOptionWizardPage;

procedure InitializeWizard();
begin
  RolePage := CreateInputOptionPage(wpSelectDir, 'Configuración de red',
    'Elige cómo se usará esta computadora', 'La PC principal guarda las ventas. Las cajas adicionales se conectan a ella.',
    True, False);
  RolePage.Add('Solo esta PC');
  RolePage.Add('PC principal (varias cajas)');
  RolePage.Add('Caja adicional');
  RolePage.SelectedValueIndex := 0;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Role, Marker, Params: String;
  Code: Integer;
begin
  if CurStep <> ssPostInstall then Exit;
  case RolePage.SelectedValueIndex of
    1: Role := 'principal';
    2: Role := 'caja';
  else
    Role := 'local';
  end;
  Marker := ExpandConstant('{app}\installation-role.txt');
  if not FileExists(Marker) then SaveStringToFile(Marker, Role, False);
  if Role = 'principal' then
  begin
    Params := 'advfirewall firewall add rule name="YOVI Market LAN" dir=in action=allow profile=private ' +
      'remoteip=LocalSubnet protocol=TCP localport=17837 program="' +
      ExpandConstant('{app}\MiniMarket.Desktop.exe') + '"';
    if not ShellExec('runas', ExpandConstant('{sys}\netsh.exe'), Params, '', SW_HIDE, ewWaitUntilTerminated, Code) or (Code <> 0) then
      MsgBox('No se pudo configurar el firewall. Las cajas podrían no conectarse.', mbInformation, MB_OK);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
  Marker: String;
  Role: AnsiString;
begin
  if CurUninstallStep = usUninstall then
  begin
    Marker := ExpandConstant('{app}\installation-role.txt');
    if LoadStringFromFile(Marker, Role) and (Role = 'principal') then
    begin
      ShellExec('runas', ExpandConstant('{sys}\netsh.exe'),
        'advfirewall firewall delete rule name="YOVI Market LAN" program="' +
        ExpandConstant('{app}\MiniMarket.Desktop.exe') + '"', '', SW_HIDE, ewWaitUntilTerminated, Code);
    end;
    DeleteFile(Marker);
  end;
end;

function HasWebView(RootKey: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(RootKey,
    'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
    'pv', Version) and (Version <> '') and (Version <> '0.0.0.0');
end;

function NeedsWebView(): Boolean;
begin
  Result := not (HasWebView(HKLM32) or HasWebView(HKLM64) or HasWebView(HKCU));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
  SetupPath, Verify, PowerShell: String;
begin
  Result := '';
  if not NeedsWebView() then Exit;
  Result := 'No se pudo instalar Microsoft WebView2. Revisa internet o instala WebView2 Evergreen y vuelve a intentar.';
  SetupPath := ExpandConstant('{tmp}\WebView2Setup.exe');
  try
    #ifdef WebViewInstaller
      ExtractTemporaryFile('WebView2Setup.exe');
    #else
      DownloadTemporaryFile('https://go.microsoft.com/fwlink/p/?LinkId=2124703', 'WebView2Setup.exe', '', nil);
    #endif
    PowerShell := ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe');
    Verify := '-NoProfile -NonInteractive -Command "$ErrorActionPreference=''Stop''; ' +
      '$s=Get-AuthenticodeSignature -LiteralPath ''.\WebView2Setup.exe''; ' +
      'if ($s.Status -ne ''Valid'' -or $s.SignerCertificate.Subject -notmatch ''CN=Microsoft Corporation(?:,|$)'') {exit 1}"';
    if not Exec(PowerShell, Verify, ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, Code) or (Code <> 0) then Exit;
    if not Exec(SetupPath, '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, Code) then Exit;
    if not NeedsWebView() then Result := '';
  except
    Result := Result + #13#10 + GetExceptionMessage;
  end;
end;
