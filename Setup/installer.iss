; Установщик для Windows (Inno Setup 6). Нужен только для первой установки: дальше программу обновляет Updater.
; Сборка: ISCC /DAppVersion=3.0.0 /DSourceDir=<папка publish win-x64> /O<куда> Setup\installer.iss

#ifndef AppVersion
  #error Pass /DAppVersion=...
#endif
#ifndef SourceDir
  #error Pass /DSourceDir=...
#endif
#define AppName "Excel Shop Synchronizer"
#define AppExe "ExcelShopSyncronizer.exe"
#define RepoUrl "https://github.com/FreidFry/ExcelShopSync"

[Setup]
; Менять нельзя: по AppId новая версия узнаёт установленную, а InstalledAppEntry находит запись в реестре.
AppId={{7C0B5F0E-3D0B-4E0C-9E0B-5B1F3C6A2D84}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=F4Labs
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}
VersionInfoVersion={#AppVersion}
; Без версии в названии: автообновление меняет в реестре только DisplayVersion.
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
; Установка для текущего пользователя, не в Program Files: автообновлению нужна запись в папку программы.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\ExcelShopSyncronizer
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\Ui\AppIco.ico
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputBaseFilename=ExShSy-{#AppVersion}-win-x64-setup

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "uk"; MessagesFile: "compiler:Languages\Ukrainian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[InstallDelete]
; Остатки прерванного обновления: из .update-backup следующее обновление вернуло бы старые файлы поверх новых.
Type: filesandordirs; Name: "{app}\.update-backup"
Type: filesandordirs; Name: "{app}\.update-staging"
Type: filesandordirs; Name: "{app}\.update-trash"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs; AfterInstall: RememberInstalledFile

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Служебные файлы обновлятора. Данные пользователя (%USERPROFILE%\F4Labs) не трогаем.
Type: filesandordirs; Name: "{app}\.update-backup"
Type: filesandordirs; Name: "{app}\.update-staging"
Type: filesandordirs; Name: "{app}\.update-trash"
Type: files; Name: "{app}\.update-manifest"
Type: files; Name: "{app}\Updater_tmp.exe"
Type: files; Name: "{app}\update-*.log"
Type: dirifempty; Name: "{app}"

[Code]
var
  InstalledFiles: TStringList;

function ManifestPath: String;
begin
  Result := ExpandConstant('{app}\.update-manifest');
end;

procedure RememberInstalledFile;
var
  Root: String;
begin
  if InstalledFiles = nil then
    InstalledFiles := TStringList.Create;
  Root := AddBackslash(ExpandConstant('{app}'));
  InstalledFiles.Add(Copy(ExpandConstant(CurrentFileName), Length(Root) + 1, MaxInt));
end;

{ Удаляет файлы из манифеста, кроме перечисленных в Keep, и опустевшие после них папки. }
procedure DeleteManifestFiles(Keep: TStringList);
var
  Lines: TArrayOfString;
  Root, Name, Dir: String;
  I: Integer;
begin
  if not LoadStringsFromFile(ManifestPath, Lines) then
    Exit;
  Root := ExpandConstant('{app}');
  for I := 0 to GetArrayLength(Lines) - 1 do
  begin
    Name := Trim(Lines[I]);
    { Повреждённый манифест не должен задеть файлы за пределами папки программы. }
    if (Name = '') or (Pos('..', Name) > 0) or (Pos(':', Name) > 0) or (Name[1] = '\') or (Name[1] = '/') then
      Continue;
    if (Keep <> nil) and (Keep.IndexOf(Name) >= 0) then
      Continue;
    DeleteFile(Root + '\' + Name);
    Dir := ExtractFileDir(Name);
    { RemoveDir удаляет только пустую папку. }
    while (Dir <> '') and RemoveDir(Root + '\' + Dir) do
      Dir := ExtractFileDir(Dir);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep <> ssPostInstall) or (InstalledFiles = nil) then
    Exit;
  DeleteManifestFiles(InstalledFiles);
  { Тот же манифест, что ведёт UpdateInstaller: по нему первое же обновление уберёт устаревшие файлы. }
  InstalledFiles.SaveToFile(ManifestPath);
end;

function IsAppRunning: Boolean;
var
  Stream: TFileStream;
begin
  Result := False;
  if not FileExists(ExpandConstant('{app}\{#AppExe}')) then
    Exit;
  try
    { Запущенный exe нельзя открыть на запись. }
    Stream := TFileStream.Create(ExpandConstant('{app}\{#AppExe}'), fmOpenReadWrite or fmShareExclusive);
    Stream.Free;
  except
    Result := True;
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  while Result and IsAppRunning do
    Result := SuppressibleMsgBox(
      FmtMessage(SetupMessage(msgUninstallAppRunningError), ['{#AppName}']),
      mbError, MB_OKCANCEL, IDCANCEL) = IDOK;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  { Файлы, которые добавило автообновление, установщику неизвестны: они есть только в манифесте. }
  if CurUninstallStep = usUninstall then
    DeleteManifestFiles(nil);
end;
