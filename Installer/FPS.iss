; 先在 Unity 执行 Tools > PVP Dedicated Server > Build Windows Client，再编译此脚本。
#ifndef PatchChannel
  #error Use Tools/Build-FpsInstaller.ps1 with an explicit channel.
#endif
#if PatchChannel != "test" && PatchChannel != "production"
  #error Invalid patch channel.
#endif
#define ClientDir "..\Builds\FpsPatch\Players\" + PatchChannel
#define ProjectFile SourcePath + "..\ProjectSettings\ProjectSettings.asset"

; Unity 的 EXE 版本资源记录的是引擎版本，游戏名和版本取自 Player Settings。
#define AppName ""
#define AppVersion ""
#define Settings FileOpen(ProjectFile)
#sub ReadSetting
  #define Line Trim(FileRead(Settings))
  #if Pos("productName: ", Line) == 1
    #expr AppName = Trim(Copy(Line, Pos(":", Line) + 1))
  #elif Pos("bundleVersion: ", Line) == 1
    #expr AppVersion = Trim(Copy(Line, Pos(":", Line) + 1))
  #endif
#endsub
#for {0; !FileEof(Settings); 0} ReadSetting
#expr FileClose(Settings)
#if AppName == "" || AppVersion == ""
  #error Cannot read productName or bundleVersion from ProjectSettings.asset.
#endif

#define AppPublisher AppName + " Team"
#define AppExeName AppName + ".exe"
#define DataDir AppName + "_Data"
#define BuildData SourcePath + ClientDir + "\" + DataDir + "\"
#define LastModified(str Path) GetFileDateTimeString(Path, "yyyymmddhhnnss", "", "")
#if !FileExists(BuildData + "app.info") || !FileExists(BuildData + "globalgamemanagers")
  #error Missing Unity client data. Run Tools > PVP Dedicated Server > Build Windows Client.
#endif
#if !FileExists(SourcePath + ClientDir + "\GameAssembly.dll") || !FileExists(BuildData + "StreamingAssets\FpsPatch\base\version.sig") || !FileExists(BuildData + "StreamingAssets\FpsPatch\bootstrap.json")
  #error Missing IL2CPP runtime or signed FPS content. Build the full client first.
#endif
#define AppInfo FileOpen(BuildData + "app.info")
#expr FileRead(AppInfo)
#define BuiltName FileRead(AppInfo)
#expr FileClose(AppInfo)
#if BuiltName != AppName
  #error The existing client has a different product name.
#endif
; The test repack path verifies the signed base and matching player version in Build-FpsInstaller.ps1.
#if PatchChannel != "test" || !defined(ReuseTestBase)
  #if LastModified(ProjectFile) > LastModified(BuildData + "globalgamemanagers")
    #error Unity client does not match current Player Settings. Build the full client first.
  #endif
#endif
#expr Message("Packaging " + AppName + " " + AppVersion + " from " + BuildData)

[Setup]
; 沿用 FPS 的 AppId 和已有安装目录，开始菜单改用新名称。
#if PatchChannel == "test"
AppId={{91C0C07D-71A4-4A77-8417-176EEAB9782A}
#else
AppId={{8D49AFE8-EEB1-4336-B7FA-B5C197BFAF15}
#endif
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion={#AppVersion}

PrivilegesRequired=lowest
#if PatchChannel == "test"
DefaultDirName={localappdata}\{#AppName}-test
DefaultGroupName={#AppName} Test
#else
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
#endif
UsePreviousGroup=no
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExeName}

; 只支持 64 位 Windows（Unity 打的就是 64 位）
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

OutputDir=..\Builds\Installer
OutputBaseFilename={#AppName}_{#PatchChannel}_Setup_{#AppVersion}

Compression=lzma2/max
SolidCompression=yes
LZMAUseSeparateProcess=yes

WizardStyle=modern
; 安装时如果游戏正在运行，提示先关闭
CloseApplications=yes

[Languages]
Name: "english";           MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[InstallDelete]
#if PatchChannel == "production"
; 旧安装包可能同时装了两个客户端，且 FPS 组中的两个游戏快捷方式都指向 FPS.exe。
Type: files; Name: "{autodesktop}\FPS.lnk"; Check: IsFpsUpgrade
Type: files; Name: "{autoprograms}\FPS\FPS.lnk"; Check: IsFpsUpgrade
Type: files; Name: "{autoprograms}\FPS\{cm:UninstallProgram,FPS}.lnk"; Check: IsFpsUpgrade
Type: files; Name: "{autoprograms}\FPS\{#AppName}.lnk"
Type: files; Name: "{autoprograms}\FPS\{cm:UninstallProgram,{#AppName}}.lnk"
Type: dirifempty; Name: "{autoprograms}\FPS"
Type: files; Name: "{autodesktop}\{#AppName}.lnk"; Check: not WizardIsTaskSelected('desktopicon')
Type: files; Name: "{app}\FPS.exe"; Check: IsFpsUpgrade
Type: filesandordirs; Name: "{app}\FPS_Data"; Check: IsFpsUpgrade
#endif
Type: filesandordirs; Name: "{app}\{#DataDir}"
Type: filesandordirs; Name: "{app}\MonoBleedingEdge"

[UninstallDelete]
; YooAsset 首次启动时生成此标记。仅删除标记和空目录，保留玩家设置及独立热更缓存。
Type: files; Name: "{app}\{#DataDir}\yoo\GamePackage\UnpackManifestFiles\ApplicationFootprint.bytes"
Type: dirifempty; Name: "{app}\{#DataDir}\yoo\GamePackage\UnpackManifestFiles"
Type: dirifempty; Name: "{app}\{#DataDir}\yoo\GamePackage"
Type: dirifempty; Name: "{app}\{#DataDir}\yoo"

[Files]
; IL2CPP 客户端只收集运行文件，旧 Mono 安装目录在升级时清理。
Source: "{#ClientDir}\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ClientDir}\UnityPlayer.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ClientDir}\GameAssembly.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ClientDir}\baselib.dll"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "{#ClientDir}\UnityCrashHandler64.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ClientDir}\{#DataDir}\*"; DestDir: "{app}\{#DataDir}"; \
    Excludes: "*_DoNotShip,*.pdb,*.log,\yoo\*"; \
    Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName} {#PatchChannel}"; Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
; 安装完成页提供「立即运行游戏」勾选框
Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,{#AppName}}"; \
    Flags: nowait postinstall skipifsilent

[Code]
function IsFpsUpgrade: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\FPS_Data\app.info')) or
            FileExists(ExpandConstant('{autoprograms}\FPS\{#AppName}.lnk'));
end;
