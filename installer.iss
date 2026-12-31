; YawStar Folder Magician — Inno Setup script
; Build: publish first (publish.bat), then compile this with Inno Setup 6.
; Output: YawStar-Folder-Magician_v<version>_Setup.exe  (upload this to GitHub Releases)
; Silent update: YawStar-Folder-Magician_v1.5.3.0_Setup.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS
; WinGet: wingetcreate new https://github.com/YawStar/Folder-Magician/releases/.../YawStar-Folder-Magician_v1.5.3.0_Setup.exe

#define MyAppName "YawStar Folder Magician"
#define MyAppVersion "1.5.3.0"
#define MyAppPublisher "YawHackka (YawStar)"
#define MyAppURL "https://github.com/YawStar/Folder-Magician"
#define MyAppExeName "YawStar Folder Magician.exe"

[Setup]
AppId={{8E4A2C10-9B3F-4E5A-A1C2-595757535441}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
MinVersion=10.0.17763
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={localappdata}\Programs\YawStar\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
UsePreviousGroup=no
OutputBaseFilename=YawStar-Folder-Magician_v{#MyAppVersion}_Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern dynamic
SetupIconFile=FolderMagician\Resources\Main_Icon.ico
LicenseFile=LICENSE
UninstallDisplayIcon={app}\{#MyAppExeName}
ArchitecturesAllowed=x86compatible
PrivilegesRequired=lowest
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "publish\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "publish\RES ICONS\*"; DestDir: "{app}\RES ICONS"; Flags: ignoreversion recursesubdirs createallsubdirs
; Windows 11 modern context menu (sparse package identity)
Source: "ShellExtension\FolderMagicianShell.dll"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "ShellExtension\AppxManifest.xml"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "ShellExtension\Assets\*"; DestDir: "{app}\Assets"; Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist
Source: "ShellExtension\MenuIcons\*"; DestDir: "{app}\MenuIcons"; Flags: ignoreversion skipifsourcedoesntexist

[InstallDelete]
Type: files; Name: "{userprograms}\{#MyAppName}.lnk"
Type: files; Name: "{commonprograms}\{#MyAppName}.lnk"

[Icons]
Name: "{userstartmenu}\{#MyAppName}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{userstartmenu}\{#MyAppName}\Uninstall"; Filename: "{uninstallexe}"; IconFilename: "{sys}\shell32.dll"; IconIndex: 32
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[UninstallRun]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -Command ""Get-AppxPackage YawStar.FolderMagician | Remove-AppxPackage"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveSparsePackage"

[UninstallDelete]
; Files the app itself creates beside the exe at runtime
Type: files; Name: "{app}\USkinDLL.dll"
Type: files; Name: "{app}\skin.log"
; Hidden folder Windows creates for the sparse package identity
Type: filesandordirs; Name: "{app}\microsoft.system.package.metadata"
; App data: skin.log (real location), BINS (USkin engine, Default.msstyles,
; HookOpenNcThemeData.dll), TEMP icons, fallback RES ICONS
Type: filesandordirs; Name: "{userappdata}\YawStar\{#MyAppName}"
Type: dirifempty; Name: "{userappdata}\YawStar"
Type: dirifempty; Name: "{app}"
Type: dirifempty; Name: "{localappdata}\Programs\YawStar"

[Registry]
Root: HKCU; Subkey: "Software\YawStar\{#MyAppName}"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\YawStar"; Flags: dontcreatekey uninsdeletekeyifempty
; Explorer right-click menu (created by the app, not the installer):
; remove it too, or it points at the deleted exe
Root: HKCU; Subkey: "Software\Classes\Directory\shell\YawStar.FolderMagician"; Flags: dontcreatekey uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\YawStar.AColorFolders"; Flags: dontcreatekey uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\YawStar.BDesignFolders"; Flags: dontcreatekey uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\YawStar.CPersonalFolders"; Flags: dontcreatekey uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\YawStar.ZFolderMagician"; Flags: dontcreatekey uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\YawStar.FolderMagician"; Flags: dontcreatekey uninsdeletekey

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
; Silent self-update (Check for Update passes /RELAUNCH=1): reopen the app
; after installing. Plain silent installs (e.g. WinGet) do not relaunch.
Filename: "{app}\{#MyAppExeName}"; Flags: nowait runasoriginaluser; Check: ShouldRelaunch

[Code]
function ShouldRelaunch: Boolean;
begin
  Result := WizardSilent and (ExpandConstant('{param:RELAUNCH|0}') = '1');
end;

{ .NET 10 Desktop Runtime (x86) check: the framework-dependent exe
  will not start without it, and Windows does not ship it. }
function IsDotNet10DesktopX86Installed: Boolean;
var
  FindRec: TFindRec;
  Base: String;
begin
  Result := False;
  Base := ExpandConstant('{commonpf32}\dotnet\shared\Microsoft.WindowsDesktop.App\');
  if FindFirst(Base + '10.*', FindRec) then
  begin
    Result := True;
    FindClose(FindRec);
  end;
end;

var
  DownloadPage: TDownloadWizardPage;

function OnDownloadProgress(const Url, FileName: String;
  const Progress, ProgressMax: Int64): Boolean;
begin
  if ProgressMax <> 0 then
    Log(Format('Downloading %s: %d of %d bytes', [FileName, Progress, ProgressMax]));
  Result := True;
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(
    'Downloading .NET 10 Desktop Runtime',
    'YawStar Folder Magician needs the .NET 10 Desktop Runtime (x86).',
    @OnDownloadProgress);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  ResultCode: Integer;
begin
  Result := True;
  if (CurPageID = wpReady) and not IsDotNet10DesktopX86Installed then
  begin
    DownloadPage.Clear;
    DownloadPage.Add(
      'https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x86.exe',
      'windowsdesktop-runtime-win-x86.exe', '');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
        if not Exec(ExpandConstant('{tmp}\windowsdesktop-runtime-win-x86.exe'),
          '/install /quiet /norestart', '', SW_SHOW,
          ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
          MsgBox('The .NET 10 Desktop Runtime could not be installed.' + #13#10 +
            'Please install it manually from https://dotnet.microsoft.com/download/dotnet/10.0',
            mbError, MB_OK);
      except
        MsgBox('Downloading the .NET 10 Desktop Runtime failed:' + #13#10 +
          GetExceptionMessage + #13#10 +
          'Please install it manually from https://dotnet.microsoft.com/download/dotnet/10.0',
          mbError, MB_OK);
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;
