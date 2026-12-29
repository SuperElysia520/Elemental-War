using System;
using System.Collections.Generic;
using FPS.Settings;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>方案 C 房间列表预制体（RoomsPanel.prefab）与 GameLobby 场景挂载尺寸原位升级构建器。</summary>
public static class RoomListPanelBuilder
{
    public const string ROOMS_PREFAB_PATH = "Assets/Resource/UI/Prefab/Mvc/RoomsPanel.prefab";
    public const string LOBBY_SCENE_PATH = "Assets/Scenes/GameLobby.unity";

    /// <summary>生成双列房间大卡片与全屏方案 C 房间列表预制体，并同步 GameLobby 场景内实例全屏铺开。</summary>
    [MenuItem("Tools/FPS/Lobby/Apply Scheme C Room List")]
    public static void BuildSchemeCRoomList()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止 Play Mode 再构建房间列表预制体。");

        RoomEntryUI cardPrefab = RoomCardPrefabBuilder.BuildAndSaveCardPrefab();
        RebuildRoomsPanelPrefab(cardPrefab);
        UpdateLobbySceneRoomPanelRect();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[RoomList Builder] 方案 C 房间列表预制体与 GameLobby 全屏挂载更新完成。");
    }

    private static void RebuildRoomsPanelPrefab(RoomEntryUI cardPrefab)
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ROOMS_PREFAB_PATH);
        try
        {
            PreparePrefabRoot(prefabRoot);
            RectTransform stage = BuildStageAndBackdrop(prefabRoot.transform);
            UnifiedLobbyLayout scalerLayout = prefabRoot.GetComponent<UnifiedLobbyLayout>() ?? prefabRoot.AddComponent<UnifiedLobbyLayout>();
            scalerLayout.stage = stage;

            RoomListChromeBuilder.HeaderRefs headerRefs = RoomListChromeBuilder.BuildHeaderBar(stage);
            RoomListToolbarView toolbar = RoomListChromeBuilder.BuildToolbar(stage, in headerRefs, out UnityEngine.UI.Button refreshButton);
            Transform gridContent = BuildTwoColumnScrollGrid(stage, out GameObject emptyRoot, out TMP_Text emptyLabel, out UnityEngine.UI.Button emptyCreateBtn);
            RoomCreateModalView createModal = RoomListModalsBuilder.BuildCreateModal(stage);
            RoomPasswordModalView passwordModal = RoomListModalsBuilder.BuildPasswordModal(stage);

            RoomListView listView = prefabRoot.GetComponent<RoomListView>() ?? prefabRoot.AddComponent<RoomListView>();
            listView.page = LobbyPage.Rooms;
            listView.buttons = new[]
            {
                new LobbyButtonBinding { button = headerRefs.BackButton, action = LobbyAction.Back },
                new LobbyButtonBinding { button = refreshButton, action = LobbyAction.RefreshRooms }
            };

            var so = new SerializedObject(listView);
            so.FindProperty("status").objectReferenceValue = null;
            so.FindProperty("_content").objectReferenceValue = gridContent;
            so.FindProperty("_entryPrefab").objectReferenceValue = cardPrefab;
            so.FindProperty("_empty").objectReferenceValue = emptyLabel;
            so.FindProperty("_toolbar").objectReferenceValue = toolbar;
            so.FindProperty("_emptyStateRoot").objectReferenceValue = emptyRoot;
            so.FindProperty("_emptyCreateButton").objectReferenceValue = emptyCreateBtn;
            so.FindProperty("_createModal").objectReferenceValue = createModal;
            so.FindProperty("_passwordModal").objectReferenceValue = passwordModal;
            so.ApplyModifiedPropertiesWithoutUndo();

            RoomListUiKit.SetLayerRecursive(prefabRoot.transform, 5);
            FpsPatchAssets.BindIcons(prefabRoot);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, ROOMS_PREFAB_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static void PreparePrefabRoot(GameObject prefabRoot)
    {
        var oldImage = prefabRoot.GetComponent<UnityEngine.UI.Image>();
        if (oldImage != null) Object.DestroyImmediate(oldImage);
        if (prefabRoot.GetComponent<CanvasGroup>() == null) prefabRoot.AddComponent<CanvasGroup>();

        var children = new List<GameObject>();
        for (int i = 0; i < prefabRoot.transform.childCount; i++)
            children.Add(prefabRoot.transform.GetChild(i).gameObject);
        for (int i = 0; i < children.Count; i++)
            Object.DestroyImmediate(children[i]);

        RoomListUiKit.StretchFull(prefabRoot.GetComponent<RectTransform>());
    }

    private static RectTransform BuildStageAndBackdrop(Transform prefabRoot)
    {
        SettingsShape bleed = RoomListUiKit.CreateShape(prefabRoot, "FullBleedBackdrop", new Rect(0f, 0f, 1920f, 1080f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.BackdropTop, IsRaycastTarget = true });
        bleed.gradient = true;
        bleed.verticalGradient = true;
        bleed.endColor = RoomListThemePalette.BackdropBottom;
        RoomListUiKit.StretchFull(bleed.rectTransform);

        var stage = new GameObject("Stage", typeof(RectTransform)).GetComponent<RectTransform>();
        stage.SetParent(prefabRoot, false);
        stage.anchorMin = stage.anchorMax = stage.pivot = new Vector2(0.5f, 0.5f);
        stage.anchoredPosition = Vector2.zero;
        stage.sizeDelta = new Vector2(1920f, 1080f);

        SettingsShape grid = RoomListUiKit.CreateShape(stage, "TacticalGrid", new Rect(0f, 88f, 1920f, 992f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Grid, FillColor = RoomListThemePalette.BackdropGrid });
        grid.stroke = 1f;
        return stage;
    }

    private static Transform BuildTwoColumnScrollGrid(
        RectTransform stage, out GameObject emptyRoot, out TMP_Text emptyLabel, out UnityEngine.UI.Button emptyCreateBtn)
    {
        RectTransform scrollRoot = RoomListUiKit.CreateRect(stage, "RoomScrollView", new Rect(48f, 188f, 1824f, 856f));
        UnityEngine.UI.ScrollRect scroll = scrollRoot.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 42f;

        RectTransform viewport = RoomListUiKit.CreateRect(scrollRoot, "Viewport", new Rect(0f, 0f, 1806f, 856f));
        UnityEngine.UI.Image vpImage = viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
        vpImage.color = Color.clear;
        vpImage.raycastTarget = true;
        viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

        RectTransform content = CreateGridContentNode(viewport);
        UnityEngine.UI.Scrollbar bar = BuildVerticalScrollbar(scrollRoot);
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.AutoHide;

        emptyRoot = BuildEmptyStateCard(scrollRoot, out emptyLabel, out emptyCreateBtn);
        return content;
    }

    private static RectTransform CreateGridContentNode(RectTransform viewport)
    {
        var content = new GameObject("Content", typeof(RectTransform), typeof(UnityEngine.UI.GridLayoutGroup), typeof(UnityEngine.UI.ContentSizeFitter)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        var grid = content.GetComponent<UnityEngine.UI.GridLayoutGroup>();
        grid.padding = new RectOffset(4, 4, 4, 16);
        grid.cellSize = new Vector2(RoomCardPrefabBuilder.CARD_WIDTH, RoomCardPrefabBuilder.CARD_HEIGHT);
        grid.spacing = new Vector2(26f, 20f);
        grid.startCorner = UnityEngine.UI.GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = UnityEngine.UI.GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;

        var fitter = content.GetComponent<UnityEngine.UI.ContentSizeFitter>();
        fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        return content;
    }

    private static GameObject BuildEmptyStateCard(RectTransform scrollRoot, out TMP_Text emptyLabel, out UnityEngine.UI.Button emptyCreateBtn)
    {
        SettingsShape emptyCard = RoomListUiKit.CreateShape(scrollRoot, "EmptyState", new Rect(522f, 196f, 780f, 360f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.CardSurface, Bevel = 20f, HasOutline = true, OutlineColor = RoomListThemePalette.CardBorder });
        var iconGo = RoomListUiKit.CreateRect(emptyCard.transform, "RoomsIcon", new Rect(356f, 52f, 68f, 68f)).gameObject.AddComponent<UnifiedLobbyIcon>();
        iconGo.symbol = UnifiedLobbyIcon.Symbol.Rooms;
        iconGo.color = RoomListThemePalette.PrimaryBlue;
        iconGo.raycastTarget = false;

        emptyLabel = RoomListUiKit.CreateLabel(emptyCard.transform, "EmptyTip", new Rect(40f, 138f, 700f, 48f),
            new RoomListUiKit.LabelSpec { Text = "暂无已创建的队伍", FontSize = 30, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.Center, IsBold = true });
        RoomListUiKit.CreateLabel(emptyCard.transform, "EmptySub", new Rect(60f, 192f, 660f, 36f),
            new RoomListUiKit.LabelSpec { Text = "点击下方按钮立即组建战术小队，可自定义房间名、地图与密码", FontSize = 19, TextColor = RoomListThemePalette.MutedSlate, Alignment = TextAlignmentOptions.Center });
        emptyCreateBtn = RoomListChromeBuilder.BuildIconActionButton(emptyCard.transform, new RoomListChromeBuilder.IconButtonSpec
        {
            Name = "EmptyCreateBtn", Bounds = new Rect(274f, 258f, 232f, 56f), Text = "立即创建房间", IconKind = RoomCardVectorIcon.IconKind.Plus, IsPrimary = true
        });
        return emptyCard.gameObject;
    }

    private static UnityEngine.UI.Scrollbar BuildVerticalScrollbar(RectTransform scrollRoot)
    {
        SettingsShape track = RoomListUiKit.CreateShape(scrollRoot, "VerticalScrollbar", new Rect(1816f, 4f, 6f, 848f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = new Color(0.16f, 0.45f, 0.78f, 0.08f), Bevel = 3f, IsRaycastTarget = true });
        var slidingArea = new GameObject("SlidingArea", typeof(RectTransform)).GetComponent<RectTransform>();
        slidingArea.SetParent(track.transform, false);
        RoomListUiKit.StretchFull(slidingArea);
        SettingsShape handle = RoomListUiKit.CreateShape(slidingArea, "Handle", new Rect(0f, 0f, 6f, 120f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = new Color(0.22f, 0.54f, 0.86f, 0.42f), Bevel = 3f, IsRaycastTarget = true });
        RoomListUiKit.StretchFull(handle.rectTransform);

        UnityEngine.UI.Scrollbar bar = track.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();
        bar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        return bar;
    }

    private static void UpdateLobbySceneRoomPanelRect()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        bool openedTemp = activeScene.path != LOBBY_SCENE_PATH;
        Scene lobbyScene = openedTemp ? EditorSceneManager.OpenScene(LOBBY_SCENE_PATH, OpenSceneMode.Additive) : activeScene;
        try
        {
            LobbyUIRoot lobbyRoot = FindLobbyRootInScene(lobbyScene);
            if (lobbyRoot == null || lobbyRoot.roomsView == null)
                throw new InvalidOperationException("GameLobby.unity 中未找到 LobbyUIRoot.roomsView。");

            var roomRect = (RectTransform)lobbyRoot.roomsView.transform;
            RoomListUiKit.StretchFull(roomRect);
            roomRect.localScale = Vector3.one;
            lobbyRoot.roomsView.gameObject.SetActive(false);

            EditorUtility.SetDirty(roomRect);
            EditorSceneManager.MarkSceneDirty(lobbyScene);
            EditorSceneManager.SaveScene(lobbyScene);
        }
        finally
        {
            if (openedTemp) EditorSceneManager.CloseScene(lobbyScene, true);
        }
    }

    private static LobbyUIRoot FindLobbyRootInScene(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            LobbyUIRoot found = roots[i].GetComponentInChildren<LobbyUIRoot>(true);
            if (found != null) return found;
        }
        return null;
    }
}
