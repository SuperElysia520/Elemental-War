using System;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>构建独立的大厅顶部匹配状态栏预制体并仅在 GameLobby 场景组合根下挂载，不修改任何其他现有预制体。</summary>
public static class LobbyMatchBannerBuilder
{
    public const string PREFAB_PATH = "Assets/Resource/UI/UnifiedLobby/LobbyMatchBanner.prefab";
    public const string BODY_FONT_PATH = "Assets/Resource/UI/UnifiedLobby/Fonts/UnifiedLobbyBody.asset";
    public const string LOBBY_SCENE_PATH = "Assets/Scenes/GameLobby.unity";

    /// <summary>生成或更新 LobbyMatchBanner.prefab 并将其挂载绑定至当前打开的 GameLobby 场景组合根。</summary>
    [MenuItem("Tools/FPS/Lobby/Build Matchmaking Top Banner")]
    public static void BuildAndWireScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("请先停止 Play Mode 再构建匹配状态栏。");
        }

        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.path != LOBBY_SCENE_PATH)
        {
            activeScene = EditorSceneManager.OpenScene(LOBBY_SCENE_PATH, OpenSceneMode.Single);
        }

        LobbyUIRoot uiRoot = Object.FindObjectOfType<LobbyUIRoot>(true);
        if (uiRoot == null)
        {
            throw new InvalidOperationException("GameLobby 场景缺少 LobbyUIRoot 组合根节点。");
        }

        TMP_FontAsset fontAsset = ResolveLobbyFont(uiRoot);
        GameObject prefabAsset = CreateOrReplacePrefab(fontAsset);
        MountPrefabOnRoot(uiRoot, prefabAsset, activeScene);
    }

    private static TMP_FontAsset ResolveLobbyFont(LobbyUIRoot uiRoot)
    {
        TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BODY_FONT_PATH);
        if (fontAsset == null && uiRoot.homeView != null && uiRoot.homeView.playerName != null)
        {
            fontAsset = uiRoot.homeView.playerName.font;
        }

        if (fontAsset == null)
        {
            throw new InvalidOperationException("未找到大厅字体资产: " + BODY_FONT_PATH);
        }

        return fontAsset;
    }

    private static GameObject CreateOrReplacePrefab(TMP_FontAsset fontAsset)
    {
        GameObject tempRoot = LobbyMatchBannerNodeFactory.BuildHierarchy(
            fontAsset,
            out LobbyMatchBannerNodeFactory.BannerNodes nodes);
        try
        {
            LobbyMatchBannerView bannerView = tempRoot.GetComponent<LobbyMatchBannerView>();
            BindSerializedFields(bannerView, in nodes);
            nodes.BannerRoot.SetActive(false);
            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, PREFAB_PATH, out bool succeeded);
            if (!succeeded || savedPrefab == null)
            {
                throw new InvalidOperationException("保存预制体失败: " + PREFAB_PATH);
            }

            AssetDatabase.SaveAssets();
            return savedPrefab;
        }
        finally
        {
            Object.DestroyImmediate(tempRoot);
        }
    }

    private static void BindSerializedFields(
        LobbyMatchBannerView view,
        in LobbyMatchBannerNodeFactory.BannerNodes nodes)
    {
        SerializedObject serialized = new SerializedObject(view);
        serialized.FindProperty("_bannerRoot").objectReferenceValue = nodes.BannerRoot;
        serialized.FindProperty("_homeButton").objectReferenceValue = nodes.HomeButton;
        serialized.FindProperty("_homeIconGraphic").objectReferenceValue = nodes.HomeIcon;
        serialized.FindProperty("_cancelButton").objectReferenceValue = nodes.CancelButton;
        serialized.FindProperty("_cancelIconGraphic").objectReferenceValue = nodes.CancelIcon;
        serialized.FindProperty("_rightDivider").objectReferenceValue = nodes.RightDivider;
        serialized.FindProperty("_elapsedText").objectReferenceValue = nodes.ElapsedText;
        serialized.FindProperty("_estimatedText").objectReferenceValue = nodes.EstimatedText;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void MountPrefabOnRoot(LobbyUIRoot uiRoot, GameObject prefabAsset, Scene scene)
    {
        LobbyMatchBannerView[] existing = uiRoot.GetComponentsInChildren<LobbyMatchBannerView>(true);
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i] != null) Object.DestroyImmediate(existing[i].gameObject);
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, uiRoot.transform);
        instance.name = "LobbyMatchBanner";
        LobbyMatchBannerView bannerView = instance.GetComponent<LobbyMatchBannerView>();

        SerializedObject rootSerialized = new SerializedObject(uiRoot);
        rootSerialized.FindProperty("_matchBanner").objectReferenceValue = bannerView;
        rootSerialized.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(uiRoot);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            throw new InvalidOperationException("保存 GameLobby 场景失败。");
        }
    }
}
