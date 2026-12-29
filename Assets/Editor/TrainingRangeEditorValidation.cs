using System;
using System.Reflection;
using FPS.Settings;
using FPS.Training;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>训练靶场场景、Build Settings、URP 材质、字体字形与大厅统一深色毛玻璃弹窗自动化验收器。</summary>
public static class TrainingRangeEditorValidation
{
    private const string LOBBY_SCENE_PATH = "Assets/Scenes/GameLobby.unity";
    private const string FONT_CHECK_CHARS =
        "请先离开当前队伍/房间系统提示操作确认取消训练靶场练枪遥测移动靶慢速常冲刺5m/s命中率爆头实时DPS单发躯干伤害武器整备台·：[]0123456789%";

    /// <summary>对训练靶场场景引用、靶标组件、URP 材质、字体覆盖及大厅统一弹窗执行全量静态与资产验收。</summary>
    [MenuItem("Tools/FPS/Training Range/Validate Training Range & Unified Dialogs")]
    public static void ValidateAll()
    {
        ValidateBuildScenesAndDialogs();
        ValidateLobbyDialogBindings();
        ValidateTrainingRangeScene();
        Debug.Log("[TrainingRangeValidation] ALL_CHECKS_PASSED: 靶场场景、四大靶区、URP 材质、字形图集与大厅深色毛玻璃弹窗全部通过验收。");
    }

    private static void ValidateBuildScenesAndDialogs()
    {
        string[] clientScenes = GameFlowBuildScenes.Get(false);
        string[] serverScenes = GameFlowBuildScenes.Get(true);
        AssertCondition(Array.Exists(clientScenes, path => path.EndsWith("TrainingRange.unity")), "Client BuildSettings 未包含 TrainingRange");
        AssertCondition(!Array.Exists(serverScenes, path => path.EndsWith("TrainingRange.unity")), "DedicatedServer 不应包含单机 TrainingRange");

        VerifyDialogPrefab(UnifiedDarkDialogBuilder.MESSAGE_DIALOG_PATH, false);
        VerifyDialogPrefab(UnifiedDarkDialogBuilder.CONFIRM_DIALOG_PATH, true);
    }

    private static void VerifyDialogPrefab(string path, bool expectCancel)
    {
        GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        AssertCondition(root != null && root.TryGetComponent(out LobbyDialogView view), "弹窗预制体缺失 LobbyDialogView: " + path);
        root.TryGetComponent(out LobbyDialogView dialog);
        AssertCondition(dialog.confirmButton != null && dialog.tmpMessage != null, "弹窗核心按钮或 TMP 文本未绑定: " + path);
        AssertCondition(expectCancel ? dialog.cancelButton != null : dialog.cancelButton == null, "弹窗取消按钮形态不匹配: " + path);
        AssertCondition(root.transform.Find(LobbyDialogStyleFactory.CARD_ROOT_NAME) != null, "弹窗未升级为 DarkGlassModalCard: " + path);
        AssertCondition(dialog.tmpMessage.font != null && dialog.tmpMessage.font.HasCharacters(FONT_CHECK_CHARS, out _, true, true),
            "弹窗字体缺少必需中文字形: " + path);
    }

    private static void ValidateLobbyDialogBindings()
    {
        Scene lobbyScene = EditorSceneManager.OpenScene(LOBBY_SCENE_PATH, OpenSceneMode.Single);
        LobbyUIRoot uiRoot = FindInScene<LobbyUIRoot>(lobbyScene);
        AssertCondition(uiRoot != null && uiRoot.messageDialog != null && uiRoot.confirmDialog != null,
            "GameLobby LobbyUIRoot 的 messageDialog 或 confirmDialog 绑定丢失");
        AssertCondition(uiRoot.messageDialog.transform.Find(LobbyDialogStyleFactory.CARD_ROOT_NAME) != null &&
                        uiRoot.confirmDialog.transform.Find(LobbyDialogStyleFactory.CARD_ROOT_NAME) != null,
            "GameLobby 中的 TipMenu / ExitMenu 未同步深色毛玻璃预制体层级");
    }

    private static void ValidateTrainingRangeScene()
    {
        Scene rangeScene = EditorSceneManager.OpenScene(TrainingRangeSceneBuilder.TRAINING_SCENE_PATH, OpenSceneMode.Single);
        AssertNoMissingScriptsAndUrpMaterials(rangeScene);

        InputSystemUIInputModule uiModule = FindInScene<InputSystemUIInputModule>(rangeScene);
        AssertCondition(uiModule != null && uiModule.point != null && uiModule.leftClick != null,
            "TrainingRange EventSystem 缺少 InputSystemUIInputModule 默认动作绑定");

        TrainingRangeBootstrap boot = FindInScene<TrainingRangeBootstrap>(rangeScene);
        AssertCondition(boot != null, "TrainingRange 缺少 TrainingRangeBootstrap 组合根");
        VerifyBootstrapFields(boot);
    }

    private static void VerifyBootstrapFields(TrainingRangeBootstrap boot)
    {
        Type type = typeof(TrainingRangeBootstrap);
        BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Transform playerSpawn = type.GetField("_playerSpawnPoint", flags)?.GetValue(boot) as Transform;
        Transform armoryAnchor = type.GetField("_armoryStationAnchor", flags)?.GetValue(boot) as Transform;
        var bots = type.GetField("_botSpawnPoints", flags)?.GetValue(boot) as TrainingBotSpawnPoint[];
        var flips = type.GetField("_flipTargets", flags)?.GetValue(boot) as TrainingFlipTargetView[];
        var walls = type.GetField("_recoilWalls", flags)?.GetValue(boot) as TrainingRecoilWallView[];
        AssertCondition(playerSpawn != null && armoryAnchor != null, "玩家出生点或整备台锚点为空");
        AssertCondition(bots != null && bots.Length == 9, "人形假人出生点数量应为 9（5 静态 + 4 移动）");
        AssertCondition(flips != null && flips.Length == 5, "机械翻转靶数量应为 5");
        AssertCondition(walls != null && walls.Length == 2, "压枪弹道墙数量应为 2");
        VerifyHudPrefabs(boot);
        for (int i = 0; i < flips.Length; i++)
            AssertCondition(flips[i].GetComponentInChildren<Collider>(true) != null && flips[i].GetComponentInChildren<Animation>(true) != null,
                "机械翻转靶缺少子节点碰撞体或动画组件: " + flips[i].name);
    }

    private static void VerifyHudPrefabs(TrainingRangeBootstrap boot)
    {
        var fields = new SerializedObject(boot);
        foreach (string field in new[] { "_statsCardView", "_armoryOverlayView", "_weaponHudView", "_telemetryHudView", "_settingsView" })
        {
            var view = fields.FindProperty(field).objectReferenceValue as Component;
            bool isBound = view != null && view.gameObject.scene == boot.gameObject.scene && PrefabUtility.IsPartOfPrefabInstance(view);
            AssertCondition(isBound, $"靶场 {field} 必须绑定到当前场景的预制体实例");
        }

        var armory = (TrainingArmoryOverlayView)fields.FindProperty("_armoryOverlayView").objectReferenceValue;
        var buttons = new SerializedObject(armory).FindProperty("_choiceButtons");
        var choices = armory.GetComponentsInChildren<TrainingArmoryChoiceButtonView>(true);
        AssertCondition(buttons.arraySize > 0 && buttons.arraySize == choices.Length, "整备台按钮数量与绑定数量不一致");
        for (int i = 0; i < buttons.arraySize; i++)
            AssertCondition(buttons.GetArrayElementAtIndex(i).objectReferenceValue != null, $"整备台选项 {i} 引用为空");

        var crosshair = Resources.Load<SettingsGameplayCrosshair>("UI/ConfiguredCrosshairCanvas");
        AssertCondition(crosshair != null && new SerializedObject(crosshair).FindProperty("_graphic").objectReferenceValue != null,
            "游戏准星预制体或 _graphic 引用缺失");
    }

    private static void AssertNoMissingScriptsAndUrpMaterials(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform[] nodes = roots[i].GetComponentsInChildren<Transform>(true);
            for (int j = 0; j < nodes.Length; j++)
                AssertCondition(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(nodes[j].gameObject) == 0,
                    "存在丢失脚本节点: " + nodes[j].name);

            MeshRenderer[] renderers = roots[i].GetComponentsInChildren<MeshRenderer>(true);
            for (int k = 0; k < renderers.Length; k++)
            {
                if (renderers[k].TryGetComponent(out TMP_Text _)) continue;
                Material mat = renderers[k].sharedMaterial;
                AssertCondition(mat != null && mat.shader != null && mat.shader.name.StartsWith("Universal Render Pipeline"),
                    $"节点 '{renderers[k].name}' 材质未使用 URP Shader: {(mat != null && mat.shader != null ? mat.shader.name : "null")}");
            }
        }
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            T comp = roots[i].GetComponentInChildren<T>(true);
            if (comp != null) return comp;
        }
        return null;
    }

    private static void AssertCondition(bool condition, string failureMessage)
    {
        if (!condition)
            throw new InvalidOperationException("[TrainingRangeValidation] " + failureMessage);
    }
}
