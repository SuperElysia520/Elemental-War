using System.Collections.Generic;
using FPS.Settings;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>方案 C 房间列表编辑器构建用 uGUI 组件工厂与字体准备工具。</summary>
internal static class RoomListUiKit
{
    private const string UNIFIED_FONT_PATH = "Assets/Resource/UI/UnifiedLobby/Fonts/UnifiedLobbyBody.asset";
    private const string SOURCE_TTF_PATH = "Assets/Resource/UI/Fonts/锐字云字库粗圆体GBK_爱给网_aigei_com.ttf";
    private const string FALLBACK_FONT_PATH = "Assets/Resource/UI/Fonts/Mvc/LobbyCjkFallback.asset";
    private const string PREWARM_CHARS =
        "房间列表返回大厅当前在线全部等待中仅看可加入输入或队长昵称搜索快速刷新创建战术小车内战娱乐对抗狙击切磋专场萌新开黑冲分都市站攻防演练团队竞技匹配已满锁定加密测试地图人数上限选填留空公开为位字母数字不设确认取消加入请重试错误暂无队伍没有找到符合筛选条件点击下方按钮立即组建一支邀请好友招募友1234567890ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz /:·…+-×•*";

    internal struct ShapeSpec
    {
        public SettingsShape.ShapeKind Kind;
        public Color FillColor;
        public float Bevel;
        public bool HasOutline;
        public Color OutlineColor;
        public float OutlineStroke;
        public bool IsRaycastTarget;
    }

    internal struct LabelSpec
    {
        public string Text;
        public int FontSize;
        public Color TextColor;
        public TextAlignmentOptions Alignment;
        public bool EnableWrapping;
        public bool IsBold;
    }

    internal struct ButtonSpec
    {
        public string Caption;
        public int FontSize;
        public Color FillColor;
        public Color TextColor;
        public Color BorderColor;
        public float Bevel;
        public bool IsBold;
    }

    internal struct InputSpec
    {
        public string Placeholder;
        public int MaxLength;
        public int FontSize;
        public float LeftPadding;
        public float RightPadding;
    }

    private static TMP_FontAsset _cachedFont;

    public static TMP_FontAsset EnsureFont()
    {
        _cachedFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UNIFIED_FONT_PATH);
        if (_cachedFont == null)
        {
            Font source = AssetDatabase.LoadAssetAtPath<Font>(SOURCE_TTF_PATH);
            _cachedFont = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            _cachedFont.name = "UnifiedLobbyBody";
            TMP_FontAsset fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FALLBACK_FONT_PATH);
            _cachedFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (fallback != null) _cachedFont.fallbackFontAssetTable.Add(fallback);
            AssetDatabase.CreateAsset(_cachedFont, UNIFIED_FONT_PATH);
            foreach (Texture2D tex in _cachedFont.atlasTextures) AssetDatabase.AddObjectToAsset(tex, _cachedFont);
            AssetDatabase.AddObjectToAsset(_cachedFont.material, _cachedFont);
        }
        _cachedFont.TryAddCharacters(PREWARM_CHARS, out _);
        EditorUtility.SetDirty(_cachedFont);
        return _cachedFont;
    }

    public static RectTransform CreateRect(Transform parent, string name, Rect bounds)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        PlaceTopLeft(rect, bounds);
        return rect;
    }

    public static void PlaceTopLeft(RectTransform rect, Rect bounds)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(bounds.x, -bounds.y);
        rect.sizeDelta = new Vector2(bounds.width, bounds.height);
    }

    public static void StretchFull(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    public static SettingsShape CreateShape(Transform parent, string name, Rect bounds, ShapeSpec spec)
    {
        RectTransform rect = CreateRect(parent, name, bounds);
        SettingsShape graphic = rect.gameObject.AddComponent<SettingsShape>();
        graphic.shape = spec.Kind;
        graphic.bevel = spec.Bevel;
        graphic.color = spec.FillColor;
        graphic.raycastTarget = spec.IsRaycastTarget;
        graphic.outline = false;

        if (spec.HasOutline)
        {
            var outlineRect = new GameObject("Outline", typeof(RectTransform)).GetComponent<RectTransform>();
            outlineRect.SetParent(rect, false);
            StretchFull(outlineRect);
            SettingsShape border = outlineRect.gameObject.AddComponent<SettingsShape>();
            border.shape = spec.Kind;
            border.bevel = spec.Bevel;
            border.color = spec.OutlineColor;
            border.outline = true;
            border.stroke = spec.OutlineStroke > 0f ? spec.OutlineStroke : 1.6f;
            border.raycastTarget = false;
        }
        return graphic;
    }

    public static TextMeshProUGUI CreateLabel(Transform parent, string name, Rect bounds, LabelSpec spec)
    {
        RectTransform rect = CreateRect(parent, name, bounds);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = EnsureFont();
        text.text = spec.Text ?? string.Empty;
        text.fontSize = spec.FontSize;
        text.fontStyle = spec.IsBold ? FontStyles.Bold : FontStyles.Normal;
        text.color = spec.TextColor;
        text.alignment = spec.Alignment;
        text.enableWordWrapping = spec.EnableWrapping;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.richText = false;
        text.raycastTarget = false;
        return text;
    }

    public static UnityEngine.UI.Button CreateButton(Transform parent, string name, Rect bounds, ButtonSpec spec)
    {
        SettingsShape fill = CreateShape(parent, name, bounds, new ShapeSpec
        {
            Kind = SettingsShape.ShapeKind.Panel,
            FillColor = spec.FillColor,
            Bevel = spec.Bevel,
            HasOutline = spec.BorderColor.a > 0.01f,
            OutlineColor = spec.BorderColor,
            OutlineStroke = 1.6f,
            IsRaycastTarget = true
        });
        UnityEngine.UI.Button button = AttachStandardButton(fill);
        if (!string.IsNullOrEmpty(spec.Caption))
        {
            TextMeshProUGUI label = CreateLabel(fill.transform, "Label", new Rect(0f, 0f, bounds.width, bounds.height), new LabelSpec
            {
                Text = spec.Caption,
                FontSize = spec.FontSize,
                TextColor = spec.TextColor,
                Alignment = TextAlignmentOptions.Center,
                IsBold = spec.IsBold
            });
            StretchFull(label.rectTransform, 4f);
        }
        return button;
    }

    public static UnityEngine.UI.Button AttachStandardButton(UnityEngine.UI.Graphic targetGraphic)
    {
        targetGraphic.raycastTarget = true;
        UnityEngine.UI.Button button = targetGraphic.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = targetGraphic;
        UnityEngine.UI.ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.96f, 1f, 1f);
        colors.pressedColor = new Color(0.78f, 0.88f, 1f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.84f, 0.88f, 0.92f, 0.78f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        var nav = button.navigation;
        nav.mode = UnityEngine.UI.Navigation.Mode.None;
        button.navigation = nav;
        return button;
    }

    public static RoomCardVectorIcon CreateVectorIcon(Transform parent, string name, Rect bounds, RoomCardVectorIcon.IconKind kind)
    {
        RectTransform rect = CreateRect(parent, name, bounds);
        RoomCardVectorIcon icon = rect.gameObject.AddComponent<RoomCardVectorIcon>();
        icon.Kind = kind;
        icon.raycastTarget = false;
        return icon;
    }

    public static TMP_InputField CreateInputField(Transform parent, string name, Rect bounds, InputSpec spec)
    {
        SettingsShape box = CreateShape(parent, name, bounds, new ShapeSpec
        {
            Kind = SettingsShape.ShapeKind.RoundedPanel,
            FillColor = RoomListThemePalette.PureWhite,
            Bevel = 11f,
            HasOutline = true,
            OutlineColor = RoomListThemePalette.CardBorder,
            OutlineStroke = 1.6f,
            IsRaycastTarget = true
        });
        TMP_InputField input = box.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = box;
        var viewport = new GameObject("TextArea", typeof(RectTransform), typeof(UnityEngine.UI.RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(box.transform, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(spec.LeftPadding, 4f);
        viewport.offsetMax = new Vector2(-spec.RightPadding, -4f);

        TextMeshProUGUI placeholder = CreateLabel(viewport, "Placeholder", new Rect(0, 0, 100, 40), new LabelSpec
        {
            Text = spec.Placeholder, FontSize = spec.FontSize, TextColor = RoomListThemePalette.MutedSlate, Alignment = TextAlignmentOptions.MidlineLeft
        });
        StretchFull(placeholder.rectTransform);
        TextMeshProUGUI textComp = CreateLabel(viewport, "Text", new Rect(0, 0, 100, 40), new LabelSpec
        {
            Text = string.Empty, FontSize = spec.FontSize, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft
        });
        textComp.overflowMode = TextOverflowModes.Overflow;
        StretchFull(textComp.rectTransform);

        input.textViewport = viewport;
        input.textComponent = textComp;
        input.placeholder = placeholder;
        input.characterLimit = spec.MaxLength;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.richText = false;
        return input;
    }

    public static void SetLayerRecursive(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        for (int i = 0; i < root.childCount; i++) SetLayerRecursive(root.GetChild(i), layer);
    }
}
