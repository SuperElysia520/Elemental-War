using System;
using System.IO;
using System.Linq;
using FPS.Resource;
using FPS.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using YooAsset;
using YooAsset.Editor;

public static class FpsPatchAssets
{
    internal static System.Collections.Generic.IEnumerable<(string Group, string Path, ContentKind Kind)> Entries()
    {
        var known = PanelCatalog.Entries().ToDictionary(entry => entry.Path);
        foreach (var entry in known.Values) yield return entry;
        var index = ClientIndex.Parse(File.ReadAllText(ClientIndex.Path));
        foreach (var item in index.items)
        {
            var original = known[item.slot];
            if (original.Kind == ContentKind.Hud || original.Kind == ContentKind.Page)
            {
                var template = AssetDatabase.LoadAssetAtPath<GameObject>(item.path);
                if (template == null) throw new BuildFailedException("缺少扩展预制体 " + item.path);
                foreach (var component in AssetDatabase.LoadAssetAtPath<GameObject>(item.slot).GetComponents<MonoBehaviour>())
                    if (component == null || template.GetComponent(component.GetType()) == null)
                        throw new BuildFailedException("扩展界面缺少模板根组件 " + item.path);
                if (original.Kind == ContentKind.Hud) CombatHudMount.Validate(item.slot, template);
            }
            var type = original.Kind == ContentKind.Hud ? ContentKind.Page : original.Kind;
            yield return ("Ext" + original.Group, item.path, type);
        }
    }

    private static readonly string[] PreviewPrefabs =
    {
        "Assets/Resource/UI/UnifiedLobby/UnifiedHome.prefab",
        "Assets/Resource/UI/UnifiedLobby/UnifiedPartyRoomCard.prefab",
        "Assets/Resource/UI/Prefab/Mvc/CustomRoomPanel.prefab"
    };

    [MenuItem("Tools/FPS/Resource/Analyze Dependencies")]
    [MenuItem("Tools/FPS/Resource/Check Duplicate Assets")]
    public static void Analyze()
    {
        foreach (string path in PreviewPrefabs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab.GetComponentsInChildren<LobbyMapPreview>(true).Length != 1)
                throw new BuildFailedException("缺少唯一的地图预览绑定 " + path);
        }
        var roots = new System.Collections.Generic.List<string>(GameFlowBuildScenes.Get(false));
        foreach (string path in AssetDatabase.GetAllAssetPaths())
            if (path.StartsWith("Assets/", StringComparison.Ordinal) && path.Contains("/Resources/"))
                roots.Add(path);
        // 仅两个构建场景中的可视 HUD 实例会由 CombatHudSceneBuild 剥离。
        var remaining = new System.Collections.Generic.HashSet<string>(AssetDatabase.GetDependencies(
            roots.FindAll(p => !p.EndsWith("/GamePVP.unity") && !p.EndsWith("/TrainingRange.unity")).ToArray(), true));
        var embedded = new System.Collections.Generic.HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true));
        var pageDependencies = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
        foreach (var screen in PanelCatalog.Screens) pageDependencies.Add(screen.Path);
        pageDependencies.ExceptWith(AssetDatabase.GetDependencies(roots.FindAll(p => !p.EndsWith(".unity")).ToArray(), true));
        var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        foreach (var entry in Entries())
        {
            // 页面在 ClientScreenBuild 中从客户端场景副本剥离，不能再从 Resources 进入母包。
            bool embeddedPage = entry.Kind == ContentKind.Page && pageDependencies.Contains(entry.Path);
            if (!File.Exists(entry.Path) || (embedded.Contains(entry.Path) && !embeddedPage &&
                (entry.Kind != ContentKind.Hud || remaining.Contains(entry.Path))))
                throw new BuildFailedException("资源缺失或仍被场景/Resources 直接引用 " + entry.Path);
            if (!seen.Add(entry.Path)) throw new BuildFailedException("重复收集 " + entry.Path);
            Type expected = entry.Kind switch
            {
                ContentKind.Sprite => typeof(Sprite),
                ContentKind.Texture => typeof(Texture2D),
                ContentKind.Index => typeof(TextAsset),
                ContentKind.Text => typeof(TextAsset),
                ContentKind.Audio => typeof(AudioClip),
                ContentKind.Prefab => typeof(GameObject),
                ContentKind.Hud => typeof(GameObject),
                ContentKind.Page => typeof(GameObject),
                ContentKind.Casing => typeof(GameObject),
                _ => throw new BuildFailedException(entry.Path)
            };
            if (AssetDatabase.LoadAssetAtPath(entry.Path, expected) == null)
                throw new BuildFailedException("资源类型不符 " + entry.Path);
            if (entry.Kind == ContentKind.Hud)
            {
                var hud = AssetDatabase.LoadAssetAtPath<GameObject>(entry.Path);
                var view = CombatHudMount.Validate(entry.Path, hud);
                var serialized = new SerializedObject(view);
                string binding = entry.Path switch
                {
                    PanelCatalog.Board => "_headerTitleText",
                    PanelCatalog.Telemetry => "_telemetryValueText",
                    PanelCatalog.WeaponHud => "_activeCardRect",
                    PanelCatalog.MainHud => "_combatHudGroup",
                    PanelCatalog.Settings => "_stageRoot",
                    _ => throw new BuildFailedException(entry.Path)
                };
                if (serialized.FindProperty(binding)?.objectReferenceValue == null)
                    throw new BuildFailedException(entry.Path + " 缺少 " + binding);
                foreach (var node in hud.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) != 0)
                        throw new BuildFailedException(entry.Path + " 丢失脚本 " + node.name);
            }
            if (entry.Kind == ContentKind.Casing && !AssetDatabase.LoadAssetAtPath<GameObject>(entry.Path).TryGetComponent<Rigidbody>(out _))
                throw new BuildFailedException("弹壳缺少刚体 " + entry.Path);
            if (entry.Kind == ContentKind.Page)
            {
                var page = AssetDatabase.LoadAssetAtPath<GameObject>(entry.Path);
                foreach (var node in page.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) != 0)
                        throw new BuildFailedException(entry.Path + " 丢失脚本 " + node.name);
            }
            if (entry.Kind == ContentKind.Text)
                FPS.Update.DisplayConfig.Validate(entry.Path, File.ReadAllText(entry.Path));
            if (entry.Kind == ContentKind.Prefab &&
                AssetDatabase.LoadAssetAtPath<GameObject>(entry.Path).GetComponentInChildren<ParticleSystem>(true) == null)
                throw new BuildFailedException("特效缺少粒子 " + entry.Path);
            count++;
        }
        foreach (var path in AssetDatabase.GetDependencies(roots.ToArray(), true))
        {
            if (!path.EndsWith(".prefab", StringComparison.Ordinal) ||
                !(path.StartsWith(PanelCatalog.UI, StringComparison.Ordinal) ||
                  path.StartsWith("Assets/Resources/", StringComparison.Ordinal))) continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (var icons in prefab.GetComponentsInChildren<LobbyIcons>(true))
            {
                var items = new SerializedObject(icons).FindProperty("_bindings");
                for (int i = 0; i < items.arraySize; i++)
                {
                    var item = items.GetArrayElementAtIndex(i);
                    bool image = item.FindPropertyRelative("target").objectReferenceValue != null;
                    bool raw = item.FindPropertyRelative("raw").objectReferenceValue != null;
                    if (image == raw || !seen.Contains(item.FindPropertyRelative("path").stringValue))
                        throw new BuildFailedException($"图片绑定无效 {path} #{i}");
                }
            }
        }
        Debug.Log($"[FPS Patch] 已检查 {count} 个收集入口及其直接引用。共用依赖见客户端资源清单。");
        BundleCollectorSettingData.Setting.CheckPackageConfigError(GameResources.PACKAGE_NAME);
        Debug.Log("[FPS Patch] Preview bindings and dependencies OK.");
    }

    [MenuItem("Tools/FPS/Resource/Generate Asset Report")]
    public static void Report()
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/FPS-Assets.tsv", Fingerprint());
        Analyze();
        ClientContentInventory.Export();
    }

    // 可选视频使用独立签名文件，避免改动内置启动片或把大文件包进 UI Bundle。
    private const string VideoSource = "PatchContent/LoginBackground.mp4";

    internal static string Fingerprint()
    {
        var result = new System.Text.StringBuilder();
        result.AppendLine(AssetDatabase.GetAssetDependencyHash("Assets/BundleCollectorSetting.asset").ToString());
        foreach (var item in Entries())
            result.Append(item.Kind).Append('\t').Append(item.Group).Append('\t').Append(item.Path).Append('\t')
                .AppendLine(AssetDatabase.GetAssetDependencyHash(item.Path).ToString());
        if (File.Exists(VideoSource))
        {
            var video = new FPS.Update.PatchFile(VideoSource);
            result.AppendLine("Video\tLogin\t" + VideoSource + "\t" + video.Hash);
        }
        return result.ToString();
    }

    /// <summary>界面构建器保存前将本轮收集的图片转换为延迟绑定，保留其他界面配置。</summary>
    public static void BindIcons(GameObject root)
    {
        var paths = new System.Collections.Generic.HashSet<string>();
        foreach (var entry in PanelCatalog.Entries())
            if (entry.Kind == ContentKind.Sprite || entry.Path == PanelCatalog.Armory) paths.Add(entry.Path);
        var bindings = root.GetComponent<LobbyIcons>();
        SerializedObject serialized = bindings == null ? null : new SerializedObject(bindings);
        var profile = root.GetComponentInChildren<ProfilePanelView>(true);
        foreach (var image in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            if (image.sprite == null) continue;
            string path = AssetDatabase.GetAssetPath(image.sprite);
            if (!paths.Contains(path)) continue;
            // 头像和性别由账号数据决定，异步固定图片不能覆盖最新的选择。
            if (!path.StartsWith(PanelCatalog.UI + "ProfilePicture/", StringComparison.Ordinal) &&
                (profile == null || image != profile.genderIcon)) Bind(image, path, "target");
            image.sprite = null;
        }
        foreach (var raw in root.GetComponentsInChildren<UnityEngine.UI.RawImage>(true))
        {
            if (raw.texture == null) continue;
            string path = AssetDatabase.GetAssetPath(raw.texture);
            if (!paths.Contains(path)) continue;
            Bind(raw, path, "raw");
            raw.texture = null;
        }
        if (profile != null) profile.maleIcon = profile.femaleIcon = null;
        if (serialized == null) return;
        var items = serialized.FindProperty("_bindings");
        for (int i = items.arraySize - 1; i >= 0; i--)
        {
            var item = items.GetArrayElementAtIndex(i);
            if (item.FindPropertyRelative("target").objectReferenceValue == null &&
                item.FindPropertyRelative("raw").objectReferenceValue == null) items.DeleteArrayElementAtIndex(i);
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();

        void Bind(Component image, string path, string field)
        {
            serialized ??= new SerializedObject(root.AddComponent<LobbyIcons>());
            var array = serialized.FindProperty("_bindings");
            int index = 0;
            while (index < array.arraySize && array.GetArrayElementAtIndex(index).FindPropertyRelative(field).objectReferenceValue != image)
                index++;
            if (index == array.arraySize) array.arraySize++;
            var binding = array.GetArrayElementAtIndex(index);
            binding.FindPropertyRelative(field).objectReferenceValue = image;
            binding.FindPropertyRelative(field == "raw" ? "target" : "raw").objectReferenceValue = null;
            binding.FindPropertyRelative("path").stringValue = path;
        }
    }

    [MenuItem("Tools/FPS/Resource/Build Resources")]
    public static void BuildResources() => Build("1");

    internal static string Build(string version)
    {
        Analyze();
        string root = Path.GetFullPath("Library/FpsPatch/Resources");
        var parameters = new ScriptableBuildParameters
        {
            BuildOutputRoot = root + "/Bundles/" + Guid.NewGuid().ToString("N"),
            BundledFileRoot = root + "/Builtin",
            BuildPipeline = EBuildPipeline.ScriptableBuildPipeline.ToString(),
            BuildBundleType = (int)EBundleType.AssetBundle,
            BuildTarget = FpsPatchEnvironment.TARGET,
            PackageName = GameResources.PACKAGE_NAME,
            PackageVersion = version,
            VerifyBuildingResult = true,
            EnableSharePackRule = true,
            FileNameStyle = EFileNameStyle.HashName,
            BundledCopyOption = EBundledCopyOption.ClearAndCopyAll,
            CompressOption = ECompressOption.LZ4,
            BuiltinShadersBundleName = DefaultBundlePackRule.CreateShadersPackRuleResult()
                .GetBundleName(GameResources.PACKAGE_NAME, BundleCollectorSettingData.Setting.UniqueBundleName)
        };
        var result = new ScriptableBuildPipeline().Run(parameters, true);
        if (!result.Success) throw new BuildFailedException(result.FailedTask + " " + result.ErrorInfo);
        string directory = parameters.GetBundledRootDirectory();
        if (File.Exists(VideoSource))
        {
            using var stream = File.OpenRead(VideoSource);
            using var reader = new BinaryReader(stream);
            if (stream.Length < 32 || reader.ReadUInt32() == 0 || new string(reader.ReadChars(4)) != "ftyp")
                throw new BuildFailedException("登录视频需要有效的 MP4 容器");
            File.Copy(VideoSource, Path.Combine(directory, FPS.Update.PatchManifest.LoginVideo));
        }
        return directory;
    }
}

