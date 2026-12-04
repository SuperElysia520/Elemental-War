using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>编辑器深色毛玻璃 HUD 构建工具箱（规则 §1 例外：Editor UI 构建辅助类）。</summary>
internal static class PvpDarkHudUiKit
{
    public const string ArtFolder = "Assets/Resource/UI/TacticalHud";
    public const string FontAssetPath = "Assets/Resource/UI/UnifiedLobby/Fonts/UnifiedLobbyBody.asset";

    public static TMP_FontAsset Font { get; private set; }
    public static Sprite SolidSprite { get; private set; }
    public static Sprite CardSprite { get; private set; }
    public static Sprite CardBorderSprite { get; private set; }
    public static Sprite PillSprite { get; private set; }
    public static Sprite GlowDotSprite { get; private set; }
    public static Sprite ReloadRingSprite { get; private set; }

    public static void EnsureAssetsReady()
    {
        Directory.CreateDirectory(ArtFolder);
        Directory.CreateDirectory("Assets/Resources/UI");

        Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (Font == null)
            throw new InvalidOperationException("缺少 TMP 字体资源: " + FontAssetPath);

        Font.TryAddCharacters(
            "蓝队红己方敌目标杀加时一击制胜生命值消息记录滚轮翻阅收起小全部系统打开聊天输入内容切换频道已被败者等待部署秒后重生期间可正常使用局内战术计分板团队歼灭剩余时间关闭干员昵称死亡爆头率对局结束获胜全员返回房间大厅突步枪狙式手机瞄点息倍镜消音无下挂激光开启自动单半射栓检视换弹中已屏蔽0123456789+/[]():·⇄⊕%ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz",
            out _);
        EditorUtility.SetDirty(Font);
        EnsureSprites();
    }

    public static GameObject CreateOverlayCanvasRoot(string name, int sortingOrder, bool interactive)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        if (interactive) root.AddComponent<GraphicRaycaster>();

        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = interactive;
        group.blocksRaycasts = interactive;
        return root;
    }

    public static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        return rect;
    }

    public static UnityEngine.UI.Image AddStretchImage(string name, Transform parent, Sprite sprite, Color color, UnityEngine.UI.Image.Type type = UnityEngine.UI.Image.Type.Simple)
    {
        var rect = NewRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        var img = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        img.sprite = sprite;
        img.color = color;
        img.type = type;
        img.raycastTarget = false;
        return img;
    }

    public static UnityEngine.UI.Image AddFilledBar(string name, Transform parent, Color color, float initialFill)
    {
        var img = AddStretchImage(name, parent, SolidSprite, color, UnityEngine.UI.Image.Type.Filled);
        img.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
        img.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
        img.fillAmount = initialFill;
        return img;
    }

    public static TMP_Text AddTmp(
        string name, Transform parent, string text, float size,
        FontStyles style, Color color, TextAlignmentOptions align, bool wrap = false)
    {
        var rect = NewRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.font = Font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.enableWordWrapping = wrap;
        tmp.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;
        return tmp;
    }

    public static void AddDarkGlassCardChrome(RectTransform card, Color bgColor, Color borderColor)
    {
        var shadow = AddStretchImage("Shadow", card, CardSprite, new Color(0f, 0.02f, 0.06f, 0.48f), UnityEngine.UI.Image.Type.Sliced);
        shadow.rectTransform.anchoredPosition = new Vector2(3f, -4f);
        AddStretchImage("GlassBg", card, CardSprite, bgColor, UnityEngine.UI.Image.Type.Sliced);
        AddStretchImage("GlassBorder", card, CardBorderSprite, borderColor, UnityEngine.UI.Image.Type.Sliced);
    }

    private static void EnsureSprites()
    {
        SolidSprite = SaveSprite(ArtFolder + "/HudSolid.png", 8, 8, Vector4.zero, (x, y, w, h) => Color.white);
        CardSprite = SaveSprite(ArtFolder + "/HudSlantedCard.png", 128, 64, new Vector4(18f, 18f, 18f, 18f), EvalChamferCard);
        CardBorderSprite = SaveSprite(ArtFolder + "/HudSlantedBorder.png", 128, 64, new Vector4(18f, 18f, 18f, 18f), EvalChamferBorder);
        PillSprite = SaveSprite(ArtFolder + "/HudRoundedPill.png", 64, 64, new Vector4(16f, 16f, 16f, 16f), EvalRoundedPill);
        GlowDotSprite = SaveSprite(ArtFolder + "/HudGlowDot.png", 64, 64, Vector4.zero, EvalGlowDot);
        ReloadRingSprite = SaveSprite(ArtFolder + "/HudReloadRing.png", 160, 160, Vector4.zero, EvalReloadRing);
    }

    private static Color EvalChamferCard(int x, int y, int w, int h)
    {
        float chamfer = (x + 0.5f - (w - 14f)) + (14f - (y + 0.5f));
        return chamfer > 0f ? new Color(1f, 1f, 1f, Mathf.Clamp01(1f - chamfer * 0.7f)) : Color.white;
    }

    private static Color EvalChamferBorder(int x, int y, int w, int h)
    {
        float px = x + 0.5f, py = y + 0.5f;
        float chamfer = (px - (w - 14f)) + (14f - py);
        if (chamfer > 0.8f) return Color.clear;
        bool onOuterEdge = x <= 1 || x >= w - 2 || y <= 1 || y >= h - 2 || chamfer >= -1.8f;
        return onOuterEdge ? Color.white : Color.clear;
    }

    private static Color EvalRoundedPill(int x, int y, int w, int h)
    {
        float r = 10f;
        float cx = Mathf.Clamp(x + 0.5f, r, w - r), cy = Mathf.Clamp(y + 0.5f, r, h - r);
        float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
        return new Color(1f, 1f, 1f, Mathf.Clamp01(r - dist + 0.5f));
    }

    private static Color EvalGlowDot(int x, int y, int w, int h)
    {
        float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(w * 0.5f, h * 0.5f)) / (w * 0.5f);
        if (dist >= 1f) return Color.clear;
        float core = Mathf.Clamp01((0.52f - dist) * 8f);
        float halo = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.2f) * 0.65f;
        return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(core, halo)));
    }

    private static Color EvalReloadRing(int x, int y, int w, int h)
    {
        float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(w * 0.5f, h * 0.5f));
        return new Color(1f, 1f, 1f, Mathf.Clamp01(2.4f - Mathf.Abs(dist - w * 0.43f) + 0.6f));
    }

    private static Sprite SaveSprite(string path, int width, int height, Vector4 border, Func<int, int, int, int, Color> pixelFunc)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var colors = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                colors[y * width + x] = pixelFunc(x, y, width, height);
        tex.SetPixels(colors);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spriteBorder = border;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
