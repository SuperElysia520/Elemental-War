using FPS.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>RectTransform 锚点框与坐标尺寸配置包（控制参数 ≤ 4 个）。</summary>
    public readonly struct RectPlacementSpec
    {
        public Vector2 AnchorMin { get; }
        public Vector2 AnchorMax { get; }
        public Vector2 AnchoredPosition { get; }
        public Vector2 SizeDelta { get; }

        public RectPlacementSpec(Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            AnchorMin = anchorMin;
            AnchorMax = anchorMax;
            AnchoredPosition = anchoredPosition;
            SizeDelta = sizeDelta;
        }
    }

    /// <summary>TextMeshPro 文本排版参数包（控制参数 ≤ 4 个）。</summary>
    public readonly struct TmpTextSpec
    {
        public float FontSize { get; }
        public Color TextColor { get; }
        public TextAlignmentOptions Alignment { get; }
        public bool IsBold { get; }

        public TmpTextSpec(float fontSize, Color textColor, TextAlignmentOptions alignment, bool isBold = false)
        {
            FontSize = fontSize;
            TextColor = textColor;
            Alignment = alignment;
            IsBold = isBold;
        }
    }

    /// <summary>深色毛玻璃战术按钮布局与主次状态参数包（控制参数 ≤ 4 个）。</summary>
    public readonly struct TacticalButtonSpec
    {
        public string Name { get; }
        public string Caption { get; }
        public Rect BottomCenterBox { get; }
        public bool IsPrimary { get; }

        public TacticalButtonSpec(string name, string caption, Rect bottomCenterBox, bool isPrimary)
        {
            Name = name;
            Caption = caption;
            BottomCenterBox = bottomCenterBox;
            IsPrimary = isPrimary;
        }
    }

    /// <summary>深色毛玻璃 uGUI 矢量圆角图形、按钮与 TMP 文本构建原语库，供弹窗与靶场视图组装复用。</summary>
    public static class DarkGlassRuntimeUiPrimitives
    {
        private const float DEFAULT_BUTTON_RADIUS = 10f;

        /// <summary>在指定父节点下创建居中枢轴的 RectTransform 子节点并设置锚点与尺寸，供界面组装调用。</summary>
        public static RectTransform CreateRect(string name, Transform parent, in RectPlacementSpec placement)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = placement.AnchorMin;
            rect.anchorMax = placement.AnchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = placement.AnchoredPosition;
            rect.sizeDelta = placement.SizeDelta;
            return rect;
        }

        /// <summary>为目标节点挂载纯平矢量圆角或矩形底板图形组件（负圆角半径表示开启射线检测），供面板绘制调用。</summary>
        public static SettingsShape AddShape(GameObject target, SettingsShape.ShapeKind kind, Color color, Vector2 bevelAndRaycastFlag)
        {
            SettingsShape shape = target.AddComponent<SettingsShape>();
            shape.shape = kind;
            shape.color = color;
            shape.bevel = Mathf.Max(0f, bevelAndRaycastFlag.x);
            shape.outline = false;
            shape.gradient = false;
            shape.raycastTarget = bevelAndRaycastFlag.y > 0.5f;
            return shape;
        }

        /// <summary>为目标父节点叠加一层全尺寸拉伸的矢量圆角细描边，供毛玻璃卡片与按钮边框调用。</summary>
        public static SettingsShape AddOutlineBorder(RectTransform parent, Color borderColor, float radius, float stroke)
        {
            RectPlacementSpec stretch = new RectPlacementSpec(Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform borderRect = CreateRect("Border", parent, in stretch);
            SettingsShape border = AddShape(borderRect.gameObject, SettingsShape.ShapeKind.RoundedPanel, borderColor, new Vector2(radius, 0f));
            border.outline = true;
            border.stroke = stroke;
            return border;
        }

        /// <summary>为目标节点挂载关闭射线检测的 TextMeshProUGUI 文本组件，供标题与标签创建调用。</summary>
        public static TMP_Text AddTmpText(GameObject target, TMP_FontAsset font, string text, in TmpTextSpec spec)
        {
            TextMeshProUGUI tmp = target.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = spec.FontSize;
            tmp.fontStyle = spec.IsBold ? FontStyles.Bold : FontStyles.Normal;
            tmp.color = spec.TextColor;
            tmp.alignment = spec.Alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>创建带悬停/按下色彩过渡与细边框的深色毛玻璃战术按钮，供弹窗与靶场面板复用。</summary>
        public static Button BuildTacticalButton(RectTransform parent, TMP_FontAsset font, in TacticalButtonSpec spec)
        {
            Vector2 bottomCenter = new Vector2(0.5f, 0f);
            Rect box = spec.BottomCenterBox;
            Vector2 centerPos = new Vector2(box.x, box.y + box.height * 0.5f);
            RectPlacementSpec rectSpec = new RectPlacementSpec(bottomCenter, bottomCenter, centerPos, new Vector2(box.width, box.height));
            RectTransform rect = CreateRect(spec.Name, parent, in rectSpec);

            Color fillColor = spec.IsPrimary ? PvpDarkGlassTheme.AccentCyan : PvpDarkGlassTheme.GlassSoft;
            SettingsShape fill = AddShape(rect.gameObject, SettingsShape.ShapeKind.RoundedPanel, fillColor, new Vector2(DEFAULT_BUTTON_RADIUS, 1f));
            Color borderColor = spec.IsPrimary ? PvpDarkGlassTheme.BorderCyan : PvpDarkGlassTheme.BorderSubtle;
            AddOutlineBorder(rect, borderColor, DEFAULT_BUTTON_RADIUS, 1.4f);

            RectPlacementSpec stretch = new RectPlacementSpec(Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform labelRect = CreateRect("Label", rect, in stretch);
            Color textColor = spec.IsPrimary ? PvpDarkGlassTheme.TextDarkInk : PvpDarkGlassTheme.TextPrimary;
            AddTmpText(labelRect.gameObject, font, spec.Caption, new TmpTextSpec(21f, textColor, TextAlignmentOptions.Center, true));

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            ApplyButtonColorTint(button, spec.IsPrimary);
            return button;
        }

        /// <summary>为按钮应用标准的深色毛玻璃悬停增亮与按压反馈色块，供交互控件初始化调用。</summary>
        public static void ApplyButtonColorTint(Button button, bool isPrimary)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = isPrimary ? new Color(0.88f, 0.98f, 1f, 1f) : new Color(1.22f, 1.28f, 1.38f, 1f);
            colors.pressedColor = new Color(0.76f, 0.84f, 0.92f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.fadeDuration = 0.1f;
            button.colors = colors;
        }
    }
}
