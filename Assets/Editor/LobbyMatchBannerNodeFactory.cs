using FPS.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>大厅匹配状态栏预制体子节点与控件工厂，供 LobbyMatchBannerBuilder 构建层级使用。</summary>
internal static class LobbyMatchBannerNodeFactory
{
    private const int BANNER_SORTING_ORDER = 220;
    private const float BANNER_WIDTH = 436f;
    private const float BANNER_HEIGHT = 82f;
    private const float BANNER_BOTTOM_INSET = 64f;
    private const float DIVIDER_OFFSET_X = 112f;
    private const float BUTTON_OFFSET_X = 142f;

    private static readonly Color BANNER_BG_COLOR = new Color32(7, 20, 45, 248);
    private static readonly Color LEFT_DIVIDER_COLOR = new Color32(118, 132, 154, 155);
    private static readonly Color RIGHT_DIVIDER_COLOR = new Color32(58, 74, 100, 82);
    private static readonly Color HOME_ICON_COLOR = new Color32(154, 165, 180, 255);
    private static readonly Color CANCEL_ICON_COLOR = new Color32(222, 90, 86, 255);
    private static readonly Color ELAPSED_TEXT_COLOR = new Color32(242, 245, 250, 255);
    private static readonly Color ESTIMATED_TEXT_COLOR = new Color32(204, 182, 106, 255);

    internal struct BannerNodes
    {
        public GameObject BannerRoot;
        public Button HomeButton;
        public Graphic HomeIcon;
        public Button CancelButton;
        public Graphic CancelIcon;
        public GameObject RightDivider;
        public TMP_Text ElapsedText;
        public TMP_Text EstimatedText;
    }

    internal static GameObject BuildHierarchy(TMP_FontAsset fontAsset, out BannerNodes nodes)
    {
        GameObject rootObject = new GameObject(
            "LobbyMatchBanner",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(LobbyMatchBannerView));
        ConfigureCanvas(rootObject);

        RectTransform stage = CreatePointRect("Stage", rootObject.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        stage.anchorMin = Vector2.zero;
        stage.anchorMax = Vector2.one;
        stage.offsetMin = Vector2.zero;
        stage.offsetMax = Vector2.zero;
        RectTransform bannerRect = CreateBannerBackground(stage);
        nodes = PopulateBannerChildren(bannerRect, fontAsset);
        SetUiLayerRecursive(rootObject.transform);
        return rootObject;
    }

    private static RectTransform CreateBannerBackground(RectTransform stage)
    {
        Vector2 topCenter = new Vector2(0.5f, 1f);
        RectTransform bannerRect = CreatePointRect("BannerRoot", stage, topCenter, topCenter);
        bannerRect.anchoredPosition = Vector2.zero;
        bannerRect.sizeDelta = new Vector2(BANNER_WIDTH, BANNER_HEIGHT);
        LobbyMatchBannerGraphic bgGraphic = bannerRect.gameObject.AddComponent<LobbyMatchBannerGraphic>();
        bgGraphic.Configure(LobbyMatchBannerGraphic.GraphicKind.InvertedTrapezoid, BANNER_BOTTOM_INSET);
        bgGraphic.color = BANNER_BG_COLOR;
        bgGraphic.raycastTarget = true;
        return bannerRect;
    }

    private static BannerNodes PopulateBannerChildren(RectTransform bannerRect, TMP_FontAsset fontAsset)
    {
        Button homeButton = CreateIconButton("HomeButton", bannerRect, new Vector2(-BUTTON_OFFSET_X, 1f), LobbyMatchBannerGraphic.GraphicKind.HomeIcon);
        Graphic homeIcon = homeButton.targetGraphic;
        homeIcon.rectTransform.sizeDelta = new Vector2(30f, 28f);
        homeIcon.color = HOME_ICON_COLOR;
        CreateDivider("DividerLeft", bannerRect, -DIVIDER_OFFSET_X, LEFT_DIVIDER_COLOR);
        GameObject rightDivider = CreateDivider("DividerRight", bannerRect, DIVIDER_OFFSET_X, RIGHT_DIVIDER_COLOR);
        Button cancelButton = CreateIconButton("CancelButton", bannerRect, new Vector2(BUTTON_OFFSET_X, 1f), LobbyMatchBannerGraphic.GraphicKind.CloseCrossIcon);
        Graphic cancelIcon = cancelButton.targetGraphic;
        cancelIcon.rectTransform.sizeDelta = new Vector2(28f, 28f);
        cancelIcon.color = CANCEL_ICON_COLOR;
        RectTransform centerRect = CreateCenteredRect("CenterInfo", bannerRect, Vector2.zero, new Vector2(216f, 74f));
        return new BannerNodes
        {
            BannerRoot = bannerRect.gameObject,
            HomeButton = homeButton,
            HomeIcon = homeIcon,
            CancelButton = cancelButton,
            CancelIcon = cancelIcon,
            RightDivider = rightDivider,
            ElapsedText = CreateLabel("ElapsedText", centerRect, new Vector2(0f, 13f), fontAsset),
            EstimatedText = CreateSecondaryLabel(centerRect, fontAsset)
        };
    }

    private static void ConfigureCanvas(GameObject rootObject)
    {
        Canvas canvas = rootObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = BANNER_SORTING_ORDER;
        CanvasScaler scaler = rootObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    private static Button CreateIconButton(string objectName, Transform parent, Vector2 anchoredPos, LobbyMatchBannerGraphic.GraphicKind iconKind)
    {
        RectTransform buttonRect = CreateCenteredRect(objectName, parent, anchoredPos, new Vector2(52f, 56f));
        Image hitZone = buttonRect.gameObject.AddComponent<Image>();
        hitZone.color = Color.clear;
        hitZone.raycastTarget = true;
        RectTransform iconRect = CreateCenteredRect("Icon", buttonRect, Vector2.zero, new Vector2(28f, 28f));
        LobbyMatchBannerGraphic iconGraphic = iconRect.gameObject.AddComponent<LobbyMatchBannerGraphic>();
        iconGraphic.Configure(iconKind, 0f);
        iconGraphic.raycastTarget = false;
        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = iconGraphic;
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color32(196, 210, 232, 255);
        colors.selectedColor = Color.white;
        colors.disabledColor = Color.white;
        colors.fadeDuration = 0.1f;
        button.colors = colors;
        return button;
    }

    private static GameObject CreateDivider(string objectName, Transform parent, float offsetX, Color dividerColor)
    {
        RectTransform rect = CreateCenteredRect(objectName, parent, new Vector2(offsetX, 0f), new Vector2(1.5f, 62f));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = dividerColor;
        image.raycastTarget = false;
        return rect.gameObject;
    }

    private static TMP_Text CreateLabel(string objectName, Transform parent, Vector2 anchoredPos, TMP_FontAsset fontAsset)
    {
        RectTransform rect = CreateCenteredRect(objectName, parent, anchoredPos, new Vector2(216f, 36f));
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = fontAsset;
        text.text = "匹配中: 00:00";
        text.fontSize = 28f;
        text.fontStyle = FontStyles.Bold;
        text.characterSpacing = -1.5f;
        text.color = ELAPSED_TEXT_COLOR;
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static TMP_Text CreateSecondaryLabel(Transform parent, TMP_FontAsset fontAsset)
    {
        TMP_Text label = CreateLabel("EstimatedText", parent, new Vector2(0f, -20f), fontAsset);
        label.rectTransform.sizeDelta = new Vector2(216f, 24f);
        label.text = "预计匹配时间: 00:45";
        label.fontSize = 16.5f;
        label.fontStyle = FontStyles.Normal;
        label.characterSpacing = 0f;
        label.color = ESTIMATED_TEXT_COLOR;
        return label;
    }

    private static RectTransform CreateCenteredRect(string objectName, Transform parent, Vector2 pos, Vector2 size)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);
        RectTransform rect = CreatePointRect(objectName, parent, center, center);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        return rect;
    }

    private static RectTransform CreatePointRect(string objectName, Transform parent, Vector2 anchor, Vector2 pivot)
    {
        RectTransform rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        return rect;
    }

    private static void SetUiLayerRecursive(Transform root)
    {
        root.gameObject.layer = 5;
        foreach (Transform child in root) SetUiLayerRecursive(child);
    }
}
