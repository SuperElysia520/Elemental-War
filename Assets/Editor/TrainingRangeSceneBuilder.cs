using System;
using System.Collections.Generic;
using FPS.Settings;
using FPS.Training;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>训练靶场场景与统一深色毛玻璃弹窗一键总装构建器。</summary>
public static class TrainingRangeSceneBuilder
{
    public const string TRAINING_SCENE_PATH = "Assets/Scenes/TrainingRange.unity";
    private const string NET_PREFABS_PATH = "Assets/DefaultNetworkPrefabs.asset";
    private const string LOBBY_STATE_PREFAB_PATH = "Assets/Resource/Lobby/LobbyState.prefab";
    private const string HUD_PATH = "Assets/Resource/UI/TrainingRange/TrainingRangeHudCanvas.prefab";
    private const string WEAPON_PATH = "Assets/Resource/UI/PvpTacticalWeaponHud.prefab";
    private const string TELEMETRY_PATH = FPS.Resource.PanelCatalog.Telemetry;
    private const string SETTINGS_PATH = FPS.Resource.PanelCatalog.Settings;
    private const string TRAINING_REQUIRED_CHARS =
        "训练靶场练枪遥测移动靶已暂停慢速常冲刺命中率爆头实时单发伤害躯干等待射击快捷换枪靶速重置弹孔清零靠近武器整备台按自由切换枪械与配件组合" +
        "仅当前单机靶场会话临时生效不会覆盖大厅已保存的云端武器配装返回主副型号突击步枪狙击手持光学瞄具机瞄械红点全息倍镜枪口装置标准制退器战术消音器" +
        "下挂无激光指示器操作制式手枪快速套用预设还原恢复携带的初始特勤假人近中远距静态掩体头皮侧探高台横移跟枪过提前量压枪弹道墙槽试" +
        "·：，。？！/|:+-[]()—_%0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz ";

    /// <summary>一键升级大厅深色毛玻璃通用弹窗、将 TrainingRange 注册入 Build Settings 并完整搭建保存靶场场景。</summary>
    [MenuItem("Tools/FPS/Training Range/Build Training Range & Unified Dialogs")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止 Play Mode 再执行训练靶场与统一弹窗构建。");

        UnifiedDarkDialogBuilder.UpgradeLobbyDialogs();
        EnsureSceneInBuildSettings();
        TMP_FontAsset font = UnifiedDarkDialogBuilder.LoadAndWarmFont(TRAINING_REQUIRED_CHARS);
        BuildAndSaveTrainingScene(font);
        AssetDatabase.SaveAssets();
        Debug.Log("[TrainingRange] 训练靶场场景、Build Settings 注册与大厅统一深色毛玻璃弹窗已全部构建完成。");
    }

    private static void EnsureSceneInBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path != TRAINING_SCENE_PATH) continue;
            if (!scenes[i].enabled)
            {
                scenes[i].enabled = true;
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            return;
        }
        scenes.Add(new EditorBuildSettingsScene(TRAINING_SCENE_PATH, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void BuildAndSaveTrainingScene(TMP_FontAsset font)
    {
        Scene previousActive = SceneManager.GetActiveScene();
        bool isAlreadyActive = previousActive.path == TRAINING_SCENE_PATH;
        Scene targetScene = isAlreadyActive
            ? previousActive
            : EditorSceneManager.OpenScene(TRAINING_SCENE_PATH, OpenSceneMode.Additive);
        try
        {
            PopulateAndSaveOpenScene(targetScene, font);
        }
        finally
        {
            RestorePreviousActiveScene(targetScene, previousActive, isAlreadyActive);
        }
    }

    private static void PopulateAndSaveOpenScene(Scene targetScene, TMP_FontAsset font)
    {
        SceneManager.SetActiveScene(targetScene);
        ClearAuthoredRootsExceptCameraAndLight(targetScene);
        ConfigureCameraAndSun(targetScene);
        ConfigureAmbientAndReflectionProbe(targetScene);
        EnsureSceneEventSystem(targetScene);

        TrainingRangeArenaGeometryBuilder.BuiltArenaNodes arena =
            TrainingRangeArenaGeometryBuilder.BuildArena(targetScene, font);
        BuildHudAndBootstrap(targetScene, in arena);

        EditorSceneManager.MarkSceneDirty(targetScene);
        if (!EditorSceneManager.SaveScene(targetScene))
            throw new InvalidOperationException("保存训练靶场场景失败: " + TRAINING_SCENE_PATH);
    }

    private static void RestorePreviousActiveScene(Scene targetScene, Scene previousActive, bool wasAlreadyActive)
    {
        if (wasAlreadyActive) return;
        if (previousActive.IsValid() && previousActive.isLoaded)
            SceneManager.SetActiveScene(previousActive);
        EditorSceneManager.CloseScene(targetScene, true);
    }

    private static void ClearAuthoredRootsExceptCameraAndLight(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            GameObject root = roots[i];
            bool canKeep = root.TryGetComponent(out Camera _) || root.TryGetComponent(out Light _);
            if (!canKeep) Object.DestroyImmediate(root);
        }
    }

    private static void ConfigureCameraAndSun(Scene scene)
    {
        Light sun = null;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].TryGetComponent(out Camera cam))
            {
                cam.transform.SetPositionAndRotation(new Vector3(0f, 1.62f, -3.6f), Quaternion.identity);
                cam.fieldOfView = 75f;
                cam.nearClipPlane = 0.03f;
            }
            if (roots[i].TryGetComponent(out Light light) && light.type == LightType.Directional)
                sun = light;
        }
        if (sun == null) return;
        sun.transform.localRotation = Quaternion.Euler(50f, -35f, 0f);
        sun.color = Color.white;
        sun.intensity = 1.25f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.72f;
        RenderSettings.sun = sun;
    }

    private static void ConfigureAmbientAndReflectionProbe(Scene scene)
    {
        RenderSettings.skybox = RenderSettings.skybox ?? AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.68f, 0.74f, 0.84f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.52f, 0.55f, 0.60f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.38f, 0.38f, 0.40f, 1f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

        GameObject probeObj = new GameObject("EnvironmentReflectionProbe", typeof(ReflectionProbe));
        SceneManager.MoveGameObjectToScene(probeObj, scene);
        ReflectionProbe probe = probeObj.GetComponent<ReflectionProbe>();
        probe.transform.position = new Vector3(0f, 10f, 15f);
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;
        probe.cullingMask = 0;
        probe.size = new Vector3(500f, 200f, 500f);
    }

    private static void EnsureSceneEventSystem(Scene scene)
    {
        GameObject esObj = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        SceneManager.MoveGameObjectToScene(esObj, scene);
        InputSystemUIInputModule uiModule = esObj.GetComponent<InputSystemUIInputModule>();
        uiModule.AssignDefaultActions();
        EditorUtility.SetDirty(uiModule);
    }

    private static void BuildHudAndBootstrap(Scene scene, in TrainingRangeArenaGeometryBuilder.BuiltArenaNodes arena)
    {
        GameObject bootObj = new GameObject("TrainingRangeBootstrap", typeof(TrainingRangeBootstrap));
        SceneManager.MoveGameObjectToScene(bootObj, scene);
        var bootstrap = bootObj.GetComponent<TrainingRangeBootstrap>();
        GameObject hud = InstantiateHud(scene, HUD_PATH);
        var refs = new TrainingSceneAuthoringRefs
        {
            FallbackNetworkPrefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NET_PREFABS_PATH),
            FallbackLobbyStatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LOBBY_STATE_PREFAB_PATH),
            PlayerSpawnPoint = arena.PlayerSpawn,
            ArmoryStationAnchor = arena.ArmoryAnchor,
            BotSpawnPoints = arena.BotPoints,
            FlipTargets = arena.FlipTargets,
            RecoilWalls = arena.RecoilWalls,
            StatsCardView = hud.GetComponentInChildren<TrainingStatsCardView>(true),
            ArmoryOverlayView = hud.GetComponentInChildren<TrainingArmoryOverlayView>(true),
            WeaponHudView = InstantiateHud(scene, WEAPON_PATH).GetComponent<PvpTacticalWeaponHudView>(),
            TelemetryHudView = InstantiateHud(scene, TELEMETRY_PATH).GetComponent<PvpMatchTelemetryHudView>(),
            SettingsView = InstantiateHud(scene, SETTINGS_PATH).GetComponent<PvpInMatchSettingsView>()
        };
        bootstrap.BindSceneAuthoring(in refs);
        EditorUtility.SetDirty(bootstrap);
    }

    private static GameObject InstantiateHud(Scene scene, string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) throw new InvalidOperationException("缺少靶场 UI 预制体 " + path);
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
    }
}
