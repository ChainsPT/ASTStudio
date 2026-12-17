#define MyAppName "AST Studio"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "AST Studio"
#define MyAppURL "https://github.com/ChainsPT/ASTStudio"
#define MyAppExeName "ASTStudio.exe"

[Setup]
AppId={{C94B2D7E-6A18-4F2C-9E55-1B8A73D4F209}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=Installer
OutputBaseFilename=ASTStudio-Setup-v{#MyAppVersion}
SetupIconFile=Assets\ast_studio.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardStyle=modern dark
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes
RestartIfNeededByRun=no

[Languages]
Name: "portuguese"; MessagesFile: "compiler:Languages\Portuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "publish-dist\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{tmp}\MicrosoftEdgeWebview2Setup.exe"; Parameters: "/silent /install"; StatusMsg: "A instalar Microsoft Edge WebView2 Runtime..."; Check: ShouldRunWebView2Setup; Flags: waituntilterminated
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
var
  DownloadPage: TDownloadWizardPage;
  WebView2Downloaded: Boolean;

function HasValidVersion(const Version: string): Boolean;
begin
  Result := (Version <> '') and (Version <> '0.0.0.0');
end;

function IsWebView2RuntimeNeeded: Boolean;
var
  Version: string;
begin
  Result := True;
  if RegQueryStringValue(HKEY_LOCAL_MACHINE,
       'SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
       'pv', Version) and HasValidVersion(Version) then
  begin Result := False; Exit; end;

  if RegQueryStringValue(HKEY_CURRENT_USER,
       'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
       'pv', Version) and HasValidVersion(Version) then
  begin Result := False; Exit; end;
end;

function ShouldRunWebView2Setup: Boolean;
begin
  Result := WebView2Downloaded and FileExists(ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe'));
end;

procedure InitializeWizard;
begin
  WebView2Downloaded := False;
  DownloadPage := CreateDownloadPage('Requisitos do Sistema', 'A transferir o Microsoft Edge WebView2 Runtime...', nil);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpReady) and IsWebView2RuntimeNeeded then
  begin
    DownloadPage.Clear;
    DownloadPage.Add('https://go.microsoft.com/fwlink/p/?LinkId=2124703', 'MicrosoftEdgeWebview2Setup.exe', '');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
        WebView2Downloaded := True;
      except
        WebView2Downloaded := False;
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;