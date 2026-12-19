; Lirin's Workshop setup. Built by .github/workflows/release.yml with Inno Setup 7.1.1:
;   ISCC.exe /DAppVersion=1.0.0 /DSourceDir=..\publish installer\LirinsWorkshop.iss
; Installs for the current user, without administrator rights, to %LOCALAPPDATA%\Programs\LirinsWorkshop.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif
#define AppName "Lirin's Workshop"
#define AppExe "LirinsWorkshop.exe"
#define Publisher "Lirin's Workshop"

[Setup]
; The AppId never changes, so a new version replaces the old one.
AppId={{75178AB8-DF73-4339-AD04-71BDA5762E1E}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL=https://github.com/Lirin111/LirinsWorkshop
AppSupportURL=https://github.com/Lirin111/LirinsWorkshop/issues
AppUpdatesURL=https://github.com/Lirin111/LirinsWorkshop/releases
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#Publisher}
VersionInfoDescription={#AppName} setup
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}
VersionInfoCopyright=Copyright (c) 2026 {#Publisher}
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=
DefaultDirName={autopf}\LirinsWorkshop
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
DefaultGroupName={#AppName}
DisableWelcomePage=yes
DisableReadyPage=yes
DisableDirPage=no
ShowLanguageDialog=yes
UsePreviousLanguage=yes
LanguageDetectionMethod=uilanguage
OutputDir=Output
OutputBaseFilename=LirinsWorkshopSetup
SetupIconFile=..\src\LirinsWorkshop\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Close a running copy (it holds this mutex) and do not restart it from here.
AppMutex=LirinsWorkshop_AppMutex_7D3B
CloseApplications=yes
CloseApplicationsFilter={#AppExe}
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "Languages\Default.isl"
Name: "pl"; MessagesFile: "Languages\Polish.isl"
Name: "fr"; MessagesFile: "Languages\French.isl"
Name: "zh_Hant"; MessagesFile: "Languages\ChineseTraditional.isl"

[CustomMessages]
en.DesktopIcon=Create a &desktop shortcut
pl.DesktopIcon=Utwórz skrót na &pulpicie
fr.DesktopIcon=Créer un raccourci sur le &Bureau
zh_Hant.DesktopIcon=建立桌面捷徑(&D)
en.StartApp=Start Lirin's Workshop
pl.StartApp=Uruchom Lirin's Workshop
fr.StartApp=Démarrer Lirin's Workshop
zh_Hant.StartApp=啟動 Lirin's Workshop
en.AskDeleteData=Also delete your Lirin's Workshop settings, the records of installed mods and the backups of game files?%n%nWithout them, Lirin's Workshop can no longer undo its mod installations. Installed mods stay in your games either way.%n%nChoose No to keep them, for example if you install Lirin's Workshop again later.
pl.AskDeleteData=Usunąć również ustawienia Lirin's Workshop, zapisy zainstalowanych modów i kopie zapasowe plików gier?%n%nBez nich Lirin's Workshop nie będzie już mógł cofnąć instalacji modów. Zainstalowane mody i tak pozostaną w grach.%n%nWybierz Nie, aby je zachować, na przykład jeśli później ponownie zainstalujesz Lirin's Workshop.
fr.AskDeleteData=Supprimer aussi les paramètres de Lirin's Workshop, les enregistrements des mods installés et les sauvegardes des fichiers de jeu ?%n%nSans eux, Lirin's Workshop ne pourra plus annuler ses installations de mods. Les mods installés restent dans vos jeux dans tous les cas.%n%nChoisissez Non pour les conserver, par exemple si vous réinstallez Lirin's Workshop plus tard.
zh_Hant.AskDeleteData=是否也要刪除 Lirin's Workshop 的設定、已安裝模組的紀錄，以及遊戲檔案的備份？%n%n刪除後，Lirin's Workshop 將無法再復原它安裝的模組。不論如何，已安裝的模組都會留在遊戲中。%n%n如果之後還會再安裝 Lirin's Workshop，請選擇「否」保留這些資料。

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
; Self-update: the app starts this setup with /SILENT /RESTARTAPP and closes; the new version starts again here.
Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Flags: nowait; Check: RestartRequested
Filename: "{app}\{#AppExe}"; Description: "{cm:StartApp}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Downloads, temporary files and the saved list are removed with the app. Settings, receipts and backups are asked about below.
Type: filesandordirs; Name: "{localappdata}\LirinsWorkshop\downloads"
Type: filesandordirs; Name: "{localappdata}\LirinsWorkshop\temp"
Type: filesandordirs; Name: "{localappdata}\LirinsWorkshop\cache"
Type: filesandordirs; Name: "{localappdata}\LirinsWorkshop\jobs"
Type: filesandordirs; Name: "{localappdata}\LirinsWorkshop\setups"

[Code]
function RestartRequested: Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), '/RESTARTAPP') = 0 then
      Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    DataDir := ExpandConstant('{localappdata}\LirinsWorkshop');
    if DirExists(DataDir) then
    begin
      // Silent uninstall keeps the data (the default answer is No).
      if SuppressibleMsgBox(CustomMessage('AskDeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
        DelTree(DataDir, True, True, True);
    end;
  end;
end;
