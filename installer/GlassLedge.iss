; Inno Setup 6.3+ script for GlassLedge.
; Build it with build\build-installer.ps1, which publishes the app first and passes
; AppVersion and PublishDir. Defaults below allow compiling it straight from the Inno Setup IDE.

#define AppName "GlassLedge"
#define AppPublisher "dah007"
#define AppURL "https://github.com/dah007/glass-ledge"
#define AppExeName "GlassLedge.exe"

#ifndef AppVersion
  #define AppVersion "0.9.1"
#endif

; The .NET major version GlassLedge and its plugins target (net10.0-windows). Setup checks for that version
; of the Desktop and ASP.NET Core runtimes and downloads them if missing. Change it with the TargetFramework.
#ifndef DotNetMajor
  #define DotNetMajor "10"
#endif

#ifndef PublishDir
  #define PublishDir "..\artifacts\publish\win-x64"
#endif

[Setup]
; AppId identifies the app for upgrades and uninstall. Never change it.
AppId={{B1E966D6-A193-431F-9421-07D66A71E5B3}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases
VersionInfoVersion={#AppVersion}

; Per-user install, no admin prompt. {autopf} resolves to %LOCALAPPDATA%\Programs.
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto

; Windows 11 22H2 or later, 64-bit.
MinVersion=10.0.22621
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

OutputDir=..\artifacts\installer
OutputBaseFilename=GlassLedge-Setup-{#AppVersion}
SetupIconFile=..\src\GlassLedge.App\Assets\app.ico
WizardImageFile=wizard-164x314.bmp,wizard-328x628.bmp
WizardSmallImageFile=wizard-small-55.bmp,wizard-small-110.bmp
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes

; Close a running copy before upgrading, and start it again afterwards.
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "{#PublishDir}\*"; Excludes: "*.pdb"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; Leftovers from before the app was renamed (it was called Floating Window Organizer).
Type: files; Name: "{app}\FloatingWindowOrganizer.*"
Type: files; Name: "{autoprograms}\Floating Window Organizer.lnk"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"

[Registry]
; The old name's startup entry would point at a file that no longer exists, so remove it.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "FloatingWindowOrganizer"; Flags: deletevalue
; Per-user "Run" entry; also listed (and switchable) in Settings > Apps > Startup.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "GlassLedge"; ValueData: """{app}\{#AppExeName}"""; Flags: uninsdeletevalue; Check: StartWithWindows

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; The widgets have no window to close from, so stop the app before removing its files.
Filename: "{sys}\taskkill.exe"; Parameters: "/im {#AppExeName} /f"; Flags: runhidden; RunOnceId: "StopApp"

; Widget settings in %APPDATA%\GlassLedge are kept on uninstall so a reinstall restores them.

[Code]
// ---- Look: follows the Preferences window (Segoe UI Variable, semibold 14 px titles, 12.5 px secondary
// text, a rounded-looking row with an icon tile). Colours are the light brand palette, as Inno BGR values.
const
  ColorText = $1E1C1C;          // Graphite
  ColorSecondary = $5C5552;     // brand secondary text
  ColorFocus = $00538A;         // deep amber
  ColorCard = $F7F5F4;          // faint tile on the white page
  ColorTile = $E9E5E2;          // icon tile

  // ---- .NET: GlassLedge and its plugins are framework-dependent (they use the machine's shared .NET, as
  // every .NET plugin does). Setup checks for each runtime below and, when one is missing, downloads
  // Microsoft's own installer for the newest release in this channel, checks Microsoft signed it, and runs it.
  DotNetChannel = '{#DotNetMajor}.0';
  DotNetMajor = '{#DotNetMajor}';
  RuntimeCount = 2;
  DotNetPage = 'https://dotnet.microsoft.com/download/dotnet/{#DotNetMajor}.0';

var
  StartCheck: TNewCheckBox;
  DownloadPage: TDownloadWizardPage;

// The shared-framework folder name, the name Microsoft's download page uses, and the installer file
// (https://aka.ms/dotnet/<channel>/<file> always points at the newest one). The Desktop Runtime comes first:
// it also installs the base .NET Runtime that the ASP.NET Core Runtime builds on.
function RuntimeFramework(I: Integer): String;
begin
  if I = 0 then Result := 'Microsoft.WindowsDesktop.App' else Result := 'Microsoft.AspNetCore.App';
end;

function RuntimeName(I: Integer): String;
begin
  if I = 0 then Result := '.NET Desktop Runtime ' + DotNetChannel else Result := 'ASP.NET Core Runtime ' + DotNetChannel;
end;

function RuntimeFile(I: Integer): String;
begin
  if I = 0 then Result := 'windowsdesktop-runtime-win-x64.exe' else Result := 'aspnetcore-runtime-win-x64.exe';
end;

// True when Root\shared\Framework holds a release (not a preview) of this major version. Any 10.x will do:
// .NET rolls a program built for 10.0 forward to the newest 10.x installed.
function HasRuntimeIn(const Root, Framework: String): Boolean;
var
  FindRec: TFindRec;
begin
  Result := False;
  if (Root <> '') and FindFirst(AddBackslash(Root) + 'shared\' + Framework + '\' + DotNetMajor + '.*', FindRec) then
    try
      repeat
        Result := (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0) and (Pos('-', FindRec.Name) = 0);
      until Result or not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
end;

// Looks where the .NET host does: the location the .NET installers record (in the 32-bit registry view),
// then Program Files\dotnet.
function HasRuntime(I: Integer): Boolean;
var
  Registered: String;
begin
  if not RegQueryStringValue(HKLM32, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64', 'InstallLocation', Registered) then
    Registered := '';
  Result := HasRuntimeIn(Registered, RuntimeFramework(I)) or HasRuntimeIn(ExpandConstant('{commonpf64}\dotnet'), RuntimeFramework(I));
end;

function AnyRuntimeMissing: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 0 to RuntimeCount - 1 do
    if not HasRuntime(I) then
      Result := True;
end;

// Only run what Microsoft signed: a valid Authenticode signature from Microsoft Corporation.
function IsSignedByMicrosoft(const FileName: String): Boolean;
var
  ResultCode: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "$s = Get-AuthenticodeSignature -LiteralPath ''' + FileName + '''; ' +
    'if ($s.Status -eq ''Valid'' -and $s.SignerCertificate.Subject -match ''O=Microsoft Corporation'') { exit 0 } else { exit 1 }"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;

// Listed on the Ready page, so the person knows before anything is downloaded.
function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  I: Integer;
begin
  Result := MemoDirInfo;
  if AnyRuntimeMissing then
  begin
    if Result <> '' then
      Result := Result + NewLine + NewLine;
    Result := Result + 'Downloaded from Microsoft and installed first (Windows asks for permission):';
    for I := 0 to RuntimeCount - 1 do
      if not HasRuntime(I) then
        Result := Result + NewLine + Space + RuntimeName(I);
  end;
end;

// Downloads the missing runtimes when the person clicks Install (also on a silent install). A failed download
// keeps Setup on the Ready page, to try again or cancel.
function NextButtonClick(CurPageID: Integer): Boolean;
var
  I: Integer;
begin
  Result := True;
  if CurPageID <> wpReady then
    Exit;
  for I := 0 to RuntimeCount - 1 do
    if HasRuntime(I) then Log(RuntimeName(I) + ': installed') else Log(RuntimeName(I) + ': missing');
  if not AnyRuntimeMissing then
    Exit;

  DownloadPage.Clear;
  for I := 0 to RuntimeCount - 1 do
    if not HasRuntime(I) then
      DownloadPage.Add('https://aka.ms/dotnet/' + DotNetChannel + '/' + RuntimeFile(I), RuntimeFile(I), '');
  DownloadPage.Show;
  try
    try
      DownloadPage.Download;
    except
      if not DownloadPage.AbortedByUser then
        SuppressibleMsgBox('Setup couldn''t download ' + DownloadPage.LastBaseNameOrUrl + ': ' + GetExceptionMessage + #13#10#13#10 +
          'Check your internet connection and try again, or install .NET ' + DotNetChannel + ' yourself from ' + DotNetPage + '.',
          mbCriticalError, MB_OK, IDOK);
      Result := False;
    end;
  finally
    DownloadPage.Hide;
  end;
end;

// Installs each downloaded runtime before GlassLedge's files are copied. Any failure stops Setup with the reason,
// since GlassLedge can't start without them.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  I, ResultCode: Integer;
  FileName: String;
begin
  Result := '';
#ifdef RuntimeCheckOnly
  // Test compile only (ISCC /DRuntimeCheckOnly): stop here, before anything is installed. Never in a release.
  Result := 'Runtime check only.';
  Exit;
#endif
  for I := 0 to RuntimeCount - 1 do
  begin
    if (Result <> '') or HasRuntime(I) then
      Continue;

    FileName := ExpandConstant('{tmp}\') + RuntimeFile(I);
    WizardForm.PreparingLabel.Caption := 'Installing the ' + RuntimeName(I) + '...';
    if not FileExists(FileName) then
      Result := 'Setup couldn''t download the ' + RuntimeName(I) + '.'
    else if not IsSignedByMicrosoft(FileName) then
      Result := 'The downloaded ' + RuntimeName(I) + ' installer isn''t signed by Microsoft, so Setup didn''t run it.'
    else if not ShellExec('runas', FileName, '/install /passive /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
      Result := 'The ' + RuntimeName(I) + ' wasn''t installed (' + SysErrorMessage(ResultCode) + ').'
    else if not HasRuntime(I) then
      Result := 'The ' + RuntimeName(I) + ' installer finished (code ' + IntToStr(ResultCode) + '), but the runtime still isn''t there.';

    if Result <> '' then
      Result := Result + #13#10#13#10 + 'GlassLedge needs it to run. Install .NET ' + DotNetChannel + ' from ' + DotNetPage + ' and run Setup again.';
  end;
end;

// "Start with Windows" row on its own page. Silent installs can pass /StartWithWindows=0 to leave it off.
function StartWithWindows: Boolean;
begin
  Result := (StartCheck = nil) or StartCheck.Checked;
end;

procedure UseFont(Control: TNewStaticText; const Name: String; Size: Integer; Color: TColor);
begin
  Control.Font.Name := Name;
  Control.Font.Size := Size;
  Control.Font.Style := [];
  Control.Font.Color := Color;
end;

procedure InitializeWizard;
var
  Page: TWizardPage;
  Card, Tile: TPanel;
  Glyph, Detail: TNewStaticText;
begin
  // Typography. Only names, styles and colours change; sizes stay so Inno's own layout still fits.
  WizardForm.Font.Name := 'Segoe UI Variable Text';
  WizardForm.PageNameLabel.Font.Name := 'Segoe UI Semibold';
  WizardForm.PageNameLabel.Font.Style := [];
  WizardForm.PageNameLabel.Font.Color := ColorText;
  WizardForm.PageDescriptionLabel.Font.Color := ColorSecondary;
  WizardForm.WelcomeLabel1.Font.Name := 'Segoe UI Semibold';
  WizardForm.WelcomeLabel1.Font.Style := [];
  WizardForm.FinishedHeadingLabel.Font.Name := 'Segoe UI Semibold';
  WizardForm.FinishedHeadingLabel.Font.Style := [];

  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), 'Downloading the .NET runtimes GlassLedge needs from Microsoft.', nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;

  // Startup option, laid out like a Preferences row: icon tile, title, then detail text beneath.
  Page := CreateCustomPage(wpSelectDir, 'Startup', 'Choose whether GlassLedge opens when you sign in.');

  Card := TPanel.Create(Page);
  Card.Parent := Page.Surface;
  Card.SetBounds(0, 0, Page.SurfaceWidth, ScaleY(72));
  Card.BevelOuter := bvNone;
  Card.ParentBackground := False;
  Card.Color := ColorCard;

  Tile := TPanel.Create(Page);
  Tile.Parent := Card;
  Tile.SetBounds(ScaleX(14), ScaleY(18), ScaleX(36), ScaleY(36));
  Tile.BevelOuter := bvNone;
  Tile.ParentBackground := False;
  Tile.Color := ColorTile;

  // The same power icon as Preferences, from the Windows icon font.
  Glyph := TNewStaticText.Create(Page);
  Glyph.Parent := Tile;
  Glyph.Caption := #$E7E8;
  UseFont(Glyph, 'Segoe Fluent Icons', 12, ColorFocus);
  Glyph.Left := (Tile.Width - Glyph.Width) div 2;
  Glyph.Top := (Tile.Height - Glyph.Height) div 2;

  StartCheck := TNewCheckBox.Create(Page);
  StartCheck.Parent := Card;
  StartCheck.SetBounds(ScaleX(64), ScaleY(12), Card.Width - ScaleX(78), ScaleY(22));
  StartCheck.Caption := 'Start with Windows';
  StartCheck.Font.Name := 'Segoe UI Semibold';
  StartCheck.Font.Size := 10;
  StartCheck.Font.Color := ColorText;
  StartCheck.Checked := ExpandConstant('{param:StartWithWindows|1}') <> '0';

  Detail := TNewStaticText.Create(Page);
  Detail.Parent := Card;
  Detail.AutoSize := False;
  Detail.WordWrap := True;
  Detail.SetBounds(ScaleX(64) + ScaleX(20), ScaleY(36), Card.Width - ScaleX(64) - ScaleX(34), ScaleY(32));
  Detail.Caption := 'Open GlassLedge in the tray when you sign in to Windows.';
  UseFont(Detail, 'Segoe UI Variable Text', 9, ColorSecondary);
end;

// An old (pre-rename) copy keeps running under its old file name, which the installer would not otherwise close.
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssInstall then
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/im FloatingWindowOrganizer.exe /f', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;
