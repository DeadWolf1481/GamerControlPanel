; Installer for Gamer Control Panel (Inno Setup 6).
; Built by tools\publish.ps1, which passes /DAppVersion=... and /DSourceExe=...
;
; - Installs for the current user only: no administrator rights needed for the app itself.
; - If no .NET Desktop Runtime 10 (or newer) is installed, downloads the official one from
;   Microsoft and installs it. Only that step asks for administrator rights (Windows UAC).
; - Before installing over an existing copy and before uninstalling, asks the running app to
;   exit cleanly ("--exit"), so everything it changed on the system is restored first.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\artifacts\publish\small\GamerControlPanel.exe"
#endif
#define AppExe "GamerControlPanel.exe"
#define RuntimeUrl "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe"

[Setup]
AppId={{3ED90D9D-E5BB-43B2-8C95-448CD98618F6}
AppName=Gamer Control Panel
AppVersion={#AppVersion}
AppPublisher=DeadWolf1481
AppCopyright=Copyright (c) 2026 DeadWolf1481
UninstallDisplayName={cm:AppName}
UninstallDisplayIcon={app}\{#AppExe}
DefaultDirName={autopf}\GamerControlPanel
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
SetupIconFile=..\src\GamerControlPanel.App\Assets\app.ico
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=no
; English for everyone; an update keeps the language of the installed copy (UsePreviousLanguage).
; "/LANG=tr" still gives a Turkish setup.
ShowLanguageDialog=no
LanguageDetectionMethod=none
OutputDir=..\artifacts\release
OutputBaseFilename=GamerControlPanel-Setup-v{#AppVersion}

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"

[CustomMessages]
tr.AppName=Oyuncu Kontrol Paneli
en.AppName=Gamer Control Panel
tr.RuntimeDownloading=Gerekli .NET 10 Masaüstü Çalışma Zamanı Microsoft'tan indiriliyor...
en.RuntimeDownloading=Downloading the required .NET 10 Desktop Runtime from Microsoft...
tr.RuntimeMemo=Bu bilgisayarda .NET 10 Masaüstü Çalışma Zamanı yok. Microsoft'tan indirilip kurulacak (yaklaşık 57 MB, yalnızca bir kez). Bu adım için Windows yönetici izni isteyebilir.
en.RuntimeMemo=The .NET 10 Desktop Runtime is not installed. It will be downloaded from Microsoft and installed (about 57 MB, only once). Windows may ask for administrator permission for this step.
tr.RuntimeFailed=.NET 10 Masaüstü Çalışma Zamanı kurulamadı. İnternet bağlantını kontrol edip kurulumu tekrar çalıştır ya da https://dotnet.microsoft.com/download/dotnet/10.0 adresinden elle kur.
en.RuntimeFailed=The .NET 10 Desktop Runtime could not be installed. Check your internet connection and run setup again, or install it from https://dotnet.microsoft.com/download/dotnet/10.0.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "{#AppExe}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{cm:AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{cm:AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{cm:AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
const
  RuntimeFile = 'windowsdesktop-runtime-win-x64.exe';

var
  DownloadPage: TDownloadWizardPage;

{ True when a .NET Desktop Runtime 10 or newer is installed (the app rolls forward to newer ones). }
function IsDesktopRuntimeInstalled(): Boolean;
var
  FindRec: TFindRec;
  DotPos: Integer;
begin
  Result := False;
  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\*'), FindRec) then
  begin
    try
      repeat
        if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
        begin
          DotPos := Pos('.', FindRec.Name);
          if (DotPos > 1) and (StrToIntDef(Copy(FindRec.Name, 1, DotPos - 1), 0) >= 10) then
            Result := True;
        end;
      until Result or not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

{ Asks a running copy to exit cleanly (it restores what it changed) and waits until it has. }
procedure CloseRunningApp();
var
  ExePath: String;
  ResultCode: Integer;
begin
  ExePath := ExpandConstant('{app}\{#AppExe}');
  if FileExists(ExePath) then
    Exec(ExePath, '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function InstallRuntime(): Boolean;
var
  Installer: String;
  ResultCode: Integer;
begin
  Installer := ExpandConstant('{tmp}\' + RuntimeFile);
  { The Microsoft installer asks for administrator rights itself (UAC). }
  if not Exec(Installer, '/install /passive /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
    ShellExec('runas', Installer, '/install /passive /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode);

  { Trust what is on disk, not the exit code. }
  Result := IsDesktopRuntimeInstalled();
  if not Result then
    SuppressibleMsgBox(CustomMessage('RuntimeFailed'), mbCriticalError, MB_OK, IDOK);
end;

procedure InitializeWizard();
begin
  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), CustomMessage('RuntimeDownloading'), nil);
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := MemoDirInfo;
  if MemoTasksInfo <> '' then
    Result := Result + NewLine + NewLine + MemoTasksInfo;
  if not IsDesktopRuntimeInstalled() then
    Result := Result + NewLine + NewLine + CustomMessage('RuntimeMemo');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID <> wpReady) or IsDesktopRuntimeInstalled() then
    Exit;

  DownloadPage.Clear;
  DownloadPage.Add('{#RuntimeUrl}', RuntimeFile, '');
  DownloadPage.Show;
  try
    try
      DownloadPage.Download;
      Result := InstallRuntime();
    except
      if DownloadPage.AbortedByUser then
        Log('Runtime download cancelled by the user.')
      else
        SuppressibleMsgBox(AddPeriod(GetExceptionMessage), mbCriticalError, MB_OK, IDOK);
      Result := False;
    end;
  finally
    DownloadPage.Hide;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseRunningApp();
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    CloseRunningApp();
    { Remove "Start with Windows" if the user had turned it on in the app. }
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'GamerControlPanel');
  end;
end;
