using System;
using System.IO;
using HybridCLR;
using HybridCLR.Commands;
using HybridCLR.Installer;
using HybridCLR.Settings;
using UnityEditor;
using UnityEditor.Build;
using UnityEditorInternal;
using UnityEngine;
using YooAsset.Editor;
using FPS.Resource;

public static class FpsPatchEnvironment
{
    private const string ASSEMBLY_PATH = "Assets/Scripts/HotUpdate/FPS.HotUpdate.asmdef";
    internal const BuildTarget TARGET = BuildTarget.StandaloneWindows64;

    [MenuItem("Tools/FPS/HotUpdate/Check Environment")]
    public static void Check()
    {
        string root = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/windowsstandalonesupport/Variations");
        string runtime = Path.Combine(root, "win64_player_nondevelopment_il2cpp/UnityPlayer.dll");
        if (!File.Exists(runtime))
            throw new BuildFailedException("请安装 Windows Build Support (IL2CPP)。");
        string playerVersion = System.Diagnostics.FileVersionInfo.GetVersionInfo(runtime).ProductVersion;
        if (playerVersion.Split(' ')[0] != Application.unityVersion)
            throw new BuildFailedException($"Windows IL2CPP 模块 {playerVersion} 与编辑器 {Application.unityVersion} 不匹配。");
        if (EditorUserBuildSettings.activeBuildTarget != TARGET)
            throw new BuildFailedException("请切换到 Windows x64。");
        if (AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(ASSEMBLY_PATH) == null)
            throw new BuildFailedException("找不到 FPS.HotUpdate.asmdef");
        Debug.Log("FPS Windows x64 IL2CPP 构建模块及热更程序集检查通过。");
    }

    [MenuItem("Tools/FPS/HotUpdate/Configure Project")]
    public static void Configure()
    {
        Check();
        var installer = new InstallerController();
        if (!installer.HasInstalledHybridCLR() || installer.PackageVersion != installer.InstalledLibil2cppVersion)
        {
            string source = Environment.GetEnvironmentVariable("FPS_HYBRIDCLR_SOURCE");
            if (string.IsNullOrEmpty(source)) installer.InstallDefaultHybridCLR();
            else installer.InstallFromLocal(Path.GetFullPath(source));
        }
        if (!installer.HasInstalledHybridCLR()) throw new BuildFailedException("HybridCLR 初始化失败。");
        var settings = HybridCLRSettings.instance;
        settings.enable = false; // 仅在正式客户端构建期间启用，避免污染独立服构建。
        settings.useGlobalIl2cpp = false;
        settings.hotUpdateAssemblyDefinitions = new[] { AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(ASSEMBLY_PATH) };
        settings.hotUpdateAssemblies = Array.Empty<string>();
        settings.preserveHotUpdateAssemblies = Array.Empty<string>();
        settings.externalHotUpdateAssembliyDirs = Array.Empty<string>();
        HybridCLRSettings.Save();
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Server, ScriptingImplementation.Mono2x);
        ConfigureCollector();
    }

    private static void ConfigureCollector()
    {
        var packages = BundleCollectorSettingData.Setting.Packages;
        var package = packages.Find(p => p.PackageName == GameResources.PACKAGE_NAME);
        if (package == null)
        {
            package = new BundleCollectorPackage { PackageName = GameResources.PACKAGE_NAME };
            packages.Add(package);
        }
        // GamePackage 由白名单维护，其他包保持原有设置。
        package.Groups.Clear();
        foreach (var entry in FpsPatchAssets.Entries())
        {
            var group = package.Groups.Find(g => g.GroupName == entry.Group);
            if (group == null)
            {
                group = new BundleCollectorGroup { GroupName = entry.Group, AssetTags = entry.Group };
                package.Groups.Add(group);
            }
            group.Collectors.Add(new BundleCollector
            {
                CollectPath = entry.Path,
                CollectorGUID = AssetDatabase.AssetPathToGUID(entry.Path),
                PackRuleName = nameof(PackGroup)
            });
        }
        EditorUtility.SetDirty(BundleCollectorSettingData.Setting);
        BundleCollectorSettingData.SaveFile();
        AssetDatabase.SaveAssetIfDirty(BundleCollectorSettingData.Setting);
    }

    [MenuItem("Tools/FPS/HotUpdate/Compile HotUpdate DLL")]
    public static void Compile()
    {
        Check();
        CompileDllCommand.CompileDll(TARGET, false);
        if (!File.Exists(HotDll)) throw new BuildFailedException("热更代码未编译。");
    }

    internal static string HotDll => Path.Combine(SettingsUtil.GetHotUpdateDllsOutputDirByTarget(TARGET), "FPS.HotUpdate.dll");

    [MenuItem("Tools/FPS/HotUpdate/Generate HybridCLR Files")]
    public static void Generate()
    {
        Configure();
        WithBackend(true, PrebuildCommand.GenerateAll);
    }

    internal static void WithBackend(bool client, Action build)
    {
        bool enabled = HybridCLRSettings.instance.enable;
        var previous = EditorUserBuildSettings.standaloneBuildSubtarget;
        bool development = EditorUserBuildSettings.development;
        bool solution = UnityEditor.WindowsStandalone.UserBuildSettings.createSolution;
        bool scriptsOnly = EditorUserBuildSettings.buildScriptsOnly;
        var standalone = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone);
        string path = Environment.GetEnvironmentVariable("UNITY_IL2CPP_PATH");
        try
        {
            EditorUserBuildSettings.development = false;
            UnityEditor.WindowsStandalone.UserBuildSettings.createSolution = false;
            EditorUserBuildSettings.buildScriptsOnly = false;
            EditorUserBuildSettings.standaloneBuildSubtarget = client ? StandaloneBuildSubtarget.Player : StandaloneBuildSubtarget.Server;
            // 2022.3 Windows 构建预检查也会读取 Standalone，切换专服时需要两处一致。
            if (!client) PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            HybridCLRSettings.instance.enable = client;
            build();
        }
        finally
        {
            HybridCLRSettings.instance.enable = enabled;
            EditorUserBuildSettings.standaloneBuildSubtarget = previous;
            EditorUserBuildSettings.development = development;
            UnityEditor.WindowsStandalone.UserBuildSettings.createSolution = solution;
            EditorUserBuildSettings.buildScriptsOnly = scriptsOnly;
            Environment.SetEnvironmentVariable("UNITY_IL2CPP_PATH", path);
            if (!client)
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, standalone);
                AssetDatabase.SaveAssets();
            }
        }
    }
}
