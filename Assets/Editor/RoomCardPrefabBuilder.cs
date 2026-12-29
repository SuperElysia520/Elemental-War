using FPS.Settings;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>方案 C 双列横向房间大卡片预制体（UnifiedPartyRoomCard.prefab）构建器。</summary>
internal static class RoomCardPrefabBuilder
{
    public const string CARD_PREFAB_PATH = "Assets/Resource/UI/UnifiedLobby/UnifiedPartyRoomCard.prefab";
    public const float CARD_WIDTH = 886f;
    public const float CARD_HEIGHT = 258f;

    private struct CardNodeRefs
    {
        public TMP_Text RoomName;
        public TMP_Text MapName;
        public TMP_Text RoomState;
        public TMP_Text ModeBadgeLabel;
        public TMP_Text SubCaptionLabel;
        public GameObject LockBadgeRoot;
        public TMP_Text PingLabel;
        public UnityEngine.UI.Graphic PingDot;
        public UnityEngine.UI.Graphic StatePill;
        public UnityEngine.UI.Button JoinButton;
        public UnityEngine.UI.Graphic JoinButtonShape;
        public TMP_Text JoinButtonLabel;
        public PlayerAvatarView[] Avatars;
        public GameObject[] OccupiedRoots;
        public GameObject[] EmptyRoots;
        public GameObject[] LockedSlotRoots;
    }

    public static RoomEntryUI BuildAndSaveCardPrefab()
    {
        RoomListUiKit.EnsureFont();
        var rootGo = new GameObject("UnifiedPartyRoomCard", typeof(RectTransform), typeof(CanvasRenderer));
        try
        {
            RectTransform rootRect = rootGo.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(CARD_WIDTH, CARD_HEIGHT);

            BuildCardBackground(rootRect);
            var refs = new CardNodeRefs
            {
                Avatars = new PlayerAvatarView[RoomListConstants.AVATAR_SLOT_COUNT],
                OccupiedRoots = new GameObject[RoomListConstants.AVATAR_SLOT_COUNT],
                EmptyRoots = new GameObject[RoomListConstants.AVATAR_SLOT_COUNT],
                LockedSlotRoots = new GameObject[RoomListConstants.AVATAR_SLOT_COUNT]
            };

            BuildLeftMapCover(rootRect, ref refs);
            BuildRightRosterSection(rootRect, ref refs);

            RoomEntryUI entry = rootGo.AddComponent<RoomEntryUI>();
            BindEntrySerializedFields(entry, in refs);
            RoomListUiKit.SetLayerRecursive(rootGo.transform, 5);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(rootGo, CARD_PREFAB_PATH);
            return saved.GetComponent<RoomEntryUI>();
        }
        finally
        {
            Object.DestroyImmediate(rootGo);
        }
    }

    private static void BuildCardBackground(RectTransform rootRect)
    {
        SettingsShape surface = RoomListUiKit.CreateShape(rootRect, "CardSurface", new Rect(0f, 0f, CARD_WIDTH, CARD_HEIGHT),
            new RoomListUiKit.ShapeSpec
            {
                Kind = SettingsShape.ShapeKind.Panel,
                FillColor = RoomListThemePalette.CardSurface,
                Bevel = 18f,
                HasOutline = true,
                OutlineColor = RoomListThemePalette.CardBorder,
                OutlineStroke = 1.8f,
                IsRaycastTarget = true
            });
        RoomListUiKit.StretchFull(surface.rectTransform);
    }

    private static void BuildLeftMapCover(RectTransform rootRect, ref CardNodeRefs refs)
    {
        RectTransform cover = RoomListUiKit.CreateRect(rootRect, "MapCover", new Rect(16f, 16f, 342f, 226f));
        cover.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

        var mapImage = RoomListUiKit.CreateRect(cover, "MapPreviewImage", new Rect(0f, 0f, 342f, 226f))
            .gameObject.AddComponent<UnityEngine.UI.RawImage>();
        RoomListUiKit.StretchFull(mapImage.rectTransform);
        mapImage.gameObject.AddComponent<LobbyMapPreview>();
        mapImage.color = Color.white;
        mapImage.raycastTarget = false;

        SettingsShape modeBadge = RoomListUiKit.CreateShape(cover, "ModeBadge", new Rect(10f, 10f, 74f, 32f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.PrimaryBlue, Bevel = 8f });
        refs.ModeBadgeLabel = RoomListUiKit.CreateLabel(modeBadge.transform, "ModeText", new Rect(0f, 0f, 74f, 32f),
            new RoomListUiKit.LabelSpec { Text = "5V5", FontSize = 19, TextColor = Color.white, Alignment = TextAlignmentOptions.Center, IsBold = true });
        RoomListUiKit.StretchFull(refs.ModeBadgeLabel.rectTransform);

        SettingsShape lockBadge = RoomListUiKit.CreateShape(cover, "LockBadge", new Rect(296f, 10f, 36f, 34f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = RoomListThemePalette.DarkOverlayBadge, Bevel = 8f });
        RoomCardVectorIcon lockIcon = RoomListUiKit.CreateVectorIcon(lockBadge.transform, "LockIcon", new Rect(8f, 7f, 20f, 20f), RoomCardVectorIcon.IconKind.Lock);
        lockIcon.color = Color.white;
        refs.LockBadgeRoot = lockBadge.gameObject;
        refs.LockBadgeRoot.SetActive(false);

        SettingsShape footer = RoomListUiKit.CreateShape(cover, "MapFooter", new Rect(0f, 186f, 342f, 40f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.DarkOverlayBadge, Bevel = 0f });
        refs.MapName = RoomListUiKit.CreateLabel(footer.transform, "MapName", new Rect(12f, 4f, 196f, 32f),
            new RoomListUiKit.LabelSpec { Text = "测试地图1", FontSize = 18, TextColor = Color.white, Alignment = TextAlignmentOptions.MidlineLeft });

        SettingsShape pingDot = RoomListUiKit.CreateShape(footer.transform, "PingDot", new Rect(236f, 15f, 10f, 10f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = RoomListThemePalette.PingGood, Bevel = 5f });
        refs.PingDot = pingDot;
        refs.PingLabel = RoomListUiKit.CreateLabel(footer.transform, "PingText", new Rect(252f, 4f, 78f, 32f),
            new RoomListUiKit.LabelSpec { Text = "24ms", FontSize = 17, TextColor = Color.white, Alignment = TextAlignmentOptions.MidlineRight });

        SettingsShape frameOutline = RoomListUiKit.CreateShape(cover, "CoverOutline", new Rect(0f, 0f, 342f, 226f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = Color.clear, HasOutline = true, OutlineColor = RoomListThemePalette.CardBorder, OutlineStroke = 1.4f });
        RoomListUiKit.StretchFull(frameOutline.rectTransform);
    }

    private static void BuildRightRosterSection(RectTransform rootRect, ref CardNodeRefs refs)
    {
        RectTransform right = RoomListUiKit.CreateRect(rootRect, "RightContent", new Rect(378f, 18f, 490f, 222f));

        refs.RoomName = RoomListUiKit.CreateLabel(right, "RoomName", new Rect(0f, 2f, 330f, 40f),
            new RoomListUiKit.LabelSpec { Text = "星野的战术车队", FontSize = 27, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft, IsBold = true });

        SettingsShape pill = RoomListUiKit.CreateShape(right, "StatePill", new Rect(342f, 4f, 148f, 36f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = RoomListThemePalette.StateWaitingFill, Bevel = 9f });
        refs.StatePill = pill;
        refs.RoomState = RoomListUiKit.CreateLabel(pill.transform, "StateTip", new Rect(0f, 0f, 148f, 36f),
            new RoomListUiKit.LabelSpec { Text = "等待中 1/5", FontSize = 18, TextColor = Color.white, Alignment = TextAlignmentOptions.Center, IsBold = true });
        RoomListUiKit.StretchFull(refs.RoomState.rectTransform);

        RectTransform avatarRow = RoomListUiKit.CreateRect(right, "AvatarGroup", new Rect(0f, 60f, 440f, 78f));
        for (int i = 0; i < RoomListConstants.AVATAR_SLOT_COUNT; i++)
        {
            BuildSingleAvatarSlot(avatarRow, i, ref refs);
        }

        refs.SubCaptionLabel = RoomListUiKit.CreateLabel(right, "ModeSubCaption", new Rect(2f, 174f, 290f, 30f),
            new RoomListUiKit.LabelSpec { Text = "团队对抗 · 5人公开小队", FontSize = 17, TextColor = RoomListThemePalette.MutedSlate, Alignment = TextAlignmentOptions.MidlineLeft });

        UnityEngine.UI.Button joinBtn = RoomListUiKit.CreateButton(right, "JoinBtn", new Rect(332f, 162f, 158f, 56f),
            new RoomListUiKit.ButtonSpec
            {
                Caption = "加入",
                FontSize = 23,
                FillColor = RoomListThemePalette.PrimaryYellow,
                TextColor = RoomListThemePalette.NavyInk,
                BorderColor = Color.clear,
                Bevel = 12f,
                IsBold = true
            });
        refs.JoinButton = joinBtn;
        refs.JoinButtonShape = joinBtn.targetGraphic;
        refs.JoinButtonLabel = joinBtn.transform.Find("Label").GetComponent<TMP_Text>();
    }

    private static void BuildSingleAvatarSlot(RectTransform parent, int index, ref CardNodeRefs refs)
    {
        float x = index * 86f;
        SettingsShape slotBg = RoomListUiKit.CreateShape(parent, "Slot" + (index + 1), new Rect(x, 0f, 76f, 76f),
            new RoomListUiKit.ShapeSpec
            {
                Kind = SettingsShape.ShapeKind.Panel,
                FillColor = RoomListThemePalette.EmptySlotSurface,
                Bevel = 8f,
                HasOutline = true,
                OutlineColor = RoomListThemePalette.CardBorder,
                OutlineStroke = 1.2f
            });

        TextMeshProUGUI emptyPlus = RoomListUiKit.CreateLabel(slotBg.transform, "EmptyPlus", new Rect(0f, 0f, 76f, 76f),
            new RoomListUiKit.LabelSpec { Text = "+", FontSize = 40, TextColor = RoomListThemePalette.EmptySlotPlus, Alignment = TextAlignmentOptions.Center });
        RoomListUiKit.StretchFull(emptyPlus.rectTransform);
        refs.EmptyRoots[index] = emptyPlus.gameObject;

        TextMeshProUGUI closedDash = RoomListUiKit.CreateLabel(slotBg.transform, "ClosedCapacity", new Rect(0f, 0f, 76f, 76f),
            new RoomListUiKit.LabelSpec { Text = "—", FontSize = 26, TextColor = RoomListThemePalette.DisabledButtonText, Alignment = TextAlignmentOptions.Center });
        RoomListUiKit.StretchFull(closedDash.rectTransform);
        closedDash.gameObject.SetActive(false);
        refs.LockedSlotRoots[index] = closedDash.gameObject;

        RectTransform occupiedRect = RoomListUiKit.CreateRect(slotBg.transform, "Occupied", new Rect(3f, 3f, 70f, 70f));
        UnityEngine.UI.Image portrait = occupiedRect.gameObject.AddComponent<UnityEngine.UI.Image>();
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        PlayerAvatarView avatarView = occupiedRect.gameObject.AddComponent<PlayerAvatarView>();
        avatarView.image = portrait;
        occupiedRect.gameObject.SetActive(false);

        refs.OccupiedRoots[index] = occupiedRect.gameObject;
        refs.Avatars[index] = avatarView;
    }

    private static void BindEntrySerializedFields(RoomEntryUI entry, in CardNodeRefs refs)
    {
        var so = new SerializedObject(entry);
        so.FindProperty("_roomName").objectReferenceValue = refs.RoomName;
        so.FindProperty("_mapName").objectReferenceValue = refs.MapName;
        so.FindProperty("_roomState").objectReferenceValue = refs.RoomState;
        so.FindProperty("_joinButton").objectReferenceValue = refs.JoinButton;
        so.FindProperty("_modeBadgeLabel").objectReferenceValue = refs.ModeBadgeLabel;
        so.FindProperty("_subCaptionLabel").objectReferenceValue = refs.SubCaptionLabel;
        so.FindProperty("_lockBadgeRoot").objectReferenceValue = refs.LockBadgeRoot;
        so.FindProperty("_pingLabel").objectReferenceValue = refs.PingLabel;
        so.FindProperty("_pingDotGraphic").objectReferenceValue = refs.PingDot;
        so.FindProperty("_statePillGraphic").objectReferenceValue = refs.StatePill;
        so.FindProperty("_joinButtonGraphic").objectReferenceValue = refs.JoinButtonShape;
        so.FindProperty("_joinButtonLabel").objectReferenceValue = refs.JoinButtonLabel;
        AssignObjectArray(so.FindProperty("_avatars"), refs.Avatars);
        AssignObjectArray(so.FindProperty("_occupiedSlotRoots"), refs.OccupiedRoots);
        AssignObjectArray(so.FindProperty("_emptySlotRoots"), refs.EmptyRoots);
        AssignObjectArray(so.FindProperty("_lockedCapacitySlotRoots"), refs.LockedSlotRoots);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AssignObjectArray<T>(SerializedProperty arrayProp, T[] items) where T : Object
    {
        arrayProp.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}
