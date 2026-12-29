using FPS.Settings;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>方案 C 房间列表顶栏（Header）与筛选搜索工具栏（Toolbar）节点构建器。</summary>
internal static class RoomListChromeBuilder
{
    internal struct HeaderRefs
    {
        public UnityEngine.UI.Button BackButton;
        public TMP_Text OnlineCountText;
        public TMP_Text HeaderPingText;
        public UnityEngine.UI.Graphic HeaderPingDot;
    }

    internal struct IconButtonSpec
    {
        public string Name;
        public Rect Bounds;
        public string Text;
        public RoomCardVectorIcon.IconKind IconKind;
        public bool IsPrimary;
    }

    public static HeaderRefs BuildHeaderBar(RectTransform stage)
    {
        SettingsShape wideHeader = RoomListUiKit.CreateShape(stage, "HeaderBleed", new Rect(-740f, 0f, 3400f, 88f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.HeaderStart });
        wideHeader.gradient = true;
        wideHeader.endColor = RoomListThemePalette.HeaderEnd;
        RoomListUiKit.CreateShape(stage, "HeaderRule", new Rect(-740f, 87f, 3400f, 2f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = new Color(1f, 1f, 1f, 0.85f) });

        RectTransform header = RoomListUiKit.CreateRect(stage, "Header", new Rect(0f, 0f, 1920f, 88f));
        SettingsShape blueRibbon = RoomListUiKit.CreateShape(header, "RibbonBlue", new Rect(1364f, 0f, 22f, 88f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Slanted, FillColor = new Color(0.26f, 0.62f, 0.96f, 0.35f), Bevel = 16f });
        SettingsShape goldRibbon = RoomListUiKit.CreateShape(header, "RibbonGold", new Rect(1396f, 0f, 14f, 88f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Slanted, FillColor = new Color(1f, 0.89f, 0.30f, 0.55f), Bevel = 16f });
        blueRibbon.raycastTarget = false;
        goldRibbon.raycastTarget = false;

        UnityEngine.UI.Button backBtn = RoomListUiKit.CreateButton(header, "BackButton", new Rect(26f, 15f, 198f, 58f),
            new RoomListUiKit.ButtonSpec { Caption = string.Empty, FillColor = new Color(1f, 1f, 1f, 0.12f), BorderColor = new Color(1f, 1f, 1f, 0.65f), Bevel = 10f });
        RoomCardVectorIcon backIcon = RoomListUiKit.CreateVectorIcon(backBtn.transform, "BackIcon", new Rect(16f, 15f, 26f, 28f), RoomCardVectorIcon.IconKind.BackChevron);
        backIcon.color = Color.white;
        RoomListUiKit.CreateLabel(backBtn.transform, "BackText", new Rect(50f, 0f, 136f, 58f),
            new RoomListUiKit.LabelSpec { Text = "返回大厅", FontSize = 27, TextColor = Color.white, Alignment = TextAlignmentOptions.MidlineLeft, IsBold = true });

        SettingsShape slash = RoomListUiKit.CreateShape(header, "Slash", new Rect(252f, 24f, 9f, 40f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.PrimaryYellow });
        slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -20f);

        RoomListUiKit.CreateLabel(header, "Title", new Rect(284f, 13f, 250f, 60f),
            new RoomListUiKit.LabelSpec { Text = "房间列表", FontSize = 45, TextColor = Color.white, Alignment = TextAlignmentOptions.MidlineLeft, IsBold = true });
        RoomListUiKit.CreateLabel(header, "Subtitle", new Rect(498f, 34f, 320f, 26f),
            new RoomListUiKit.LabelSpec { Text = "SQUAD LOBBY / 5V5", FontSize = 18, TextColor = new Color(0.76f, 0.88f, 1f), Alignment = TextAlignmentOptions.MidlineLeft });

        TMP_Text onlineCount = RoomListUiKit.CreateLabel(header, "OnlineCount", new Rect(1436f, 24f, 264f, 40f),
            new RoomListUiKit.LabelSpec { Text = "当前在线房间: 0", FontSize = 22, TextColor = Color.white, Alignment = TextAlignmentOptions.MidlineRight, IsBold = true });

        SettingsShape pingPill = RoomListUiKit.CreateShape(header, "HeaderPingPill", new Rect(1722f, 22f, 152f, 44f),
            new RoomListUiKit.ShapeSpec
            {
                Kind = SettingsShape.ShapeKind.RoundedPanel,
                FillColor = RoomListThemePalette.DarkOverlayBadge,
                Bevel = 11f,
                HasOutline = true,
                OutlineColor = new Color(0.72f, 0.88f, 1f, 0.55f)
            });
        SettingsShape pingDot = RoomListUiKit.CreateShape(pingPill.transform, "PingDot", new Rect(16f, 16f, 12f, 12f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = RoomListThemePalette.PingGood, Bevel = 6f });
        TMP_Text pingText = RoomListUiKit.CreateLabel(pingPill.transform, "PingText", new Rect(36f, 4f, 102f, 36f),
            new RoomListUiKit.LabelSpec { Text = "-- ms", FontSize = 19, TextColor = Color.white, Alignment = TextAlignmentOptions.MidlineRight });

        return new HeaderRefs { BackButton = backBtn, OnlineCountText = onlineCount, HeaderPingText = pingText, HeaderPingDot = pingDot };
    }

    public static RoomListToolbarView BuildToolbar(RectTransform stage, in HeaderRefs headerRefs, out UnityEngine.UI.Button refreshButton)
    {
        RectTransform bar = RoomListUiKit.CreateRect(stage, "Toolbar", new Rect(48f, 108f, 1824f, 64f));

        UnityEngine.UI.Button tabAll = RoomListUiKit.CreateButton(bar, "TabAll", new Rect(0f, 6f, 144f, 52f),
            new RoomListUiKit.ButtonSpec { Caption = "全部", FontSize = 23, FillColor = RoomListThemePalette.PrimaryYellow, TextColor = RoomListThemePalette.NavyInk, BorderColor = RoomListThemePalette.CardAccentBorder, Bevel = 10f, IsBold = true });
        UnityEngine.UI.Button tabWaiting = RoomListUiKit.CreateButton(bar, "TabWaiting", new Rect(158f, 6f, 156f, 52f),
            new RoomListUiKit.ButtonSpec { Caption = "等待中", FontSize = 23, FillColor = Color.white, TextColor = RoomListThemePalette.NavyInk, BorderColor = RoomListThemePalette.CardBorder, Bevel = 10f });

        UnityEngine.UI.Button onlyJoinableBtn = BuildOnlyJoinableToggle(bar, new Rect(336f, 8f, 198f, 48f), out GameObject checkmarkGo);

        TMP_InputField searchInput = RoomListUiKit.CreateInputField(bar, "SearchBox", new Rect(872f, 6f, 376f, 52f),
            new RoomListUiKit.InputSpec { Placeholder = "输入房间名或队长昵称...", MaxLength = 24, FontSize = 20, LeftPadding = 44f, RightPadding = 40f });
        RoomCardVectorIcon searchIcon = RoomListUiKit.CreateVectorIcon(searchInput.transform, "SearchIcon", new Rect(14f, 15f, 22f, 22f), RoomCardVectorIcon.IconKind.Search);
        searchIcon.color = RoomListThemePalette.MutedSlate;
        UnityEngine.UI.Button clearBtn = RoomListUiKit.CreateButton(searchInput.transform, "ClearSearch", new Rect(338f, 11f, 30f, 30f),
            new RoomListUiKit.ButtonSpec { Caption = "×", FontSize = 22, FillColor = RoomListThemePalette.EmptySlotSurface, TextColor = RoomListThemePalette.NavyInk, BorderColor = Color.clear, Bevel = 8f });
        clearBtn.gameObject.SetActive(false);

        UnityEngine.UI.Button quickJoinBtn = BuildIconActionButton(bar, new IconButtonSpec
        {
            Name = "QuickJoinBtn", Bounds = new Rect(1264f, 6f, 170f, 52f), Text = "快速加入", IconKind = RoomCardVectorIcon.IconKind.Bolt, IsPrimary = false
        });
        refreshButton = BuildIconActionButton(bar, new IconButtonSpec
        {
            Name = "RefreshBtn", Bounds = new Rect(1448f, 6f, 170f, 52f), Text = "刷新列表", IconKind = RoomCardVectorIcon.IconKind.Refresh, IsPrimary = false
        });
        UnityEngine.UI.Button createBtn = BuildIconActionButton(bar, new IconButtonSpec
        {
            Name = "CreateRoomBtn", Bounds = new Rect(1632f, 6f, 192f, 52f), Text = "创建房间", IconKind = RoomCardVectorIcon.IconKind.Plus, IsPrimary = true
        });

        RoomListToolbarView toolbarView = bar.gameObject.AddComponent<RoomListToolbarView>();
        var so = new SerializedObject(toolbarView);
        so.FindProperty("_onlineCountText").objectReferenceValue = headerRefs.OnlineCountText;
        so.FindProperty("_headerPingText").objectReferenceValue = headerRefs.HeaderPingText;
        so.FindProperty("_headerPingDot").objectReferenceValue = headerRefs.HeaderPingDot;
        so.FindProperty("_tabAllButton").objectReferenceValue = tabAll;
        so.FindProperty("_tabWaitingButton").objectReferenceValue = tabWaiting;
        so.FindProperty("_tabAllBackground").objectReferenceValue = tabAll.targetGraphic;
        so.FindProperty("_tabWaitingBackground").objectReferenceValue = tabWaiting.targetGraphic;
        so.FindProperty("_onlyJoinableButton").objectReferenceValue = onlyJoinableBtn;
        so.FindProperty("_onlyJoinableCheckmark").objectReferenceValue = checkmarkGo;
        so.FindProperty("_searchInput").objectReferenceValue = searchInput;
        so.FindProperty("_clearSearchButton").objectReferenceValue = clearBtn;
        so.FindProperty("_quickJoinButton").objectReferenceValue = quickJoinBtn;
        so.FindProperty("_createRoomButton").objectReferenceValue = createBtn;
        so.ApplyModifiedPropertiesWithoutUndo();
        return toolbarView;
    }

    public static UnityEngine.UI.Button BuildIconActionButton(Transform parent, IconButtonSpec spec)
    {
        UnityEngine.UI.Button btn = RoomListUiKit.CreateButton(parent, spec.Name, spec.Bounds, new RoomListUiKit.ButtonSpec
        {
            Caption = string.Empty,
            FillColor = spec.IsPrimary ? RoomListThemePalette.PrimaryYellow : Color.white,
            TextColor = RoomListThemePalette.NavyInk,
            BorderColor = spec.IsPrimary ? Color.clear : RoomListThemePalette.CardAccentBorder,
            Bevel = 10f
        });
        RoomCardVectorIcon icon = RoomListUiKit.CreateVectorIcon(btn.transform, "Icon", new Rect(18f, 15f, 22f, 22f), spec.IconKind);
        icon.color = spec.IsPrimary ? RoomListThemePalette.NavyInk : RoomListThemePalette.PrimaryBlue;
        RoomListUiKit.CreateLabel(btn.transform, "Label", new Rect(46f, 0f, spec.Bounds.width - 54f, spec.Bounds.height),
            new RoomListUiKit.LabelSpec { Text = spec.Text, FontSize = 22, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft, IsBold = spec.IsPrimary });
        return btn;
    }

    private static UnityEngine.UI.Button BuildOnlyJoinableToggle(Transform parent, Rect bounds, out GameObject checkmarkGo)
    {
        SettingsShape hitArea = RoomListUiKit.CreateShape(parent, "OnlyJoinableToggle", bounds,
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = Color.clear, IsRaycastTarget = true });
        UnityEngine.UI.Button btn = RoomListUiKit.AttachStandardButton(hitArea);

        SettingsShape checkBox = RoomListUiKit.CreateShape(hitArea.transform, "CheckBox", new Rect(4f, 10f, 28f, 28f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = Color.white, Bevel = 6f, HasOutline = true, OutlineColor = RoomListThemePalette.CardAccentBorder });
        SettingsShape checkFill = RoomListUiKit.CreateShape(checkBox.transform, "Checked", new Rect(2f, 2f, 24f, 24f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = RoomListThemePalette.PrimaryYellow, Bevel = 5f });
        RoomCardVectorIcon mark = RoomListUiKit.CreateVectorIcon(checkFill.transform, "Mark", new Rect(3f, 3f, 18f, 18f), RoomCardVectorIcon.IconKind.Checkmark);
        mark.color = RoomListThemePalette.NavyInk;
        checkmarkGo = checkFill.gameObject;
        checkmarkGo.SetActive(false);

        RoomListUiKit.CreateLabel(hitArea.transform, "Caption", new Rect(42f, 0f, 152f, 48f),
            new RoomListUiKit.LabelSpec { Text = "仅看可加入", FontSize = 22, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft });
        return btn;
    }
}
