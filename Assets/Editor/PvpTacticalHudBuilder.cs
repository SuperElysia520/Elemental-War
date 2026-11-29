using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class PvpTacticalHudBuilder
{
    private const string UiArtFolder = "Assets/Resource/UI/TacticalHud";
    private const string OutputPrefabPath = "Assets/Resources/UI/PvpTacticalWeaponHud.prefab";

    private static TMP_FontAsset font;
    private static Sprite solidSprite;
    private static Sprite cardSprite;
    private static Sprite pillSprite;
    private static Sprite glowDotSprite;
    private static Sprite reloadRingSprite;

    [MenuItem("Tools/FPS/PVP/Build Tactical Weapon HUD")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止运行模式再生成战术 HUD。");

        Directory.CreateDirectory(UiArtFolder);
        Directory.CreateDirectory("Assets/Resources/UI");
        AssetDatabase.Refresh();

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resource/UI/UnifiedLobby/Fonts/UnifiedLobbyBody.asset");
        if (font == null) throw new InvalidOperationException("缺少字体资源 UnifiedLobbyBody.asset。");
        font.TryAddCharacters(
            "突击步枪狙制式手机械瞄具红点全息倍镜消音器标准无下挂激光开启关闭全自动单发半点射栓动检视换弹中空仓0123456789+/[]·BTF%",
            out _);
        EditorUtility.SetDirty(font);

        BuildProceduralSprites();
        Texture2D[] silhouettes = BuildWhiteSilhouettes();

        GameObject root = null;
        try
        {
            root = new GameObject("PvpTacticalWeaponHud",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup), typeof(PvpTacticalWeaponHudView));

            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 85;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var group = root.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            group.alpha = 1f;

            var view = root.GetComponent<PvpTacticalWeaponHudView>();
            view.weaponSilhouettes = silhouettes;

            DesignReloadArc(root.transform, view);
            DesignBottomRightDock(root.transform, view);

            if (!PrefabUtility.SaveAsPrefabAsset(root, OutputPrefabPath))
                throw new IOException("无法保存 " + OutputPrefabPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PVP Tactical HUD] Built " + OutputPrefabPath);
        }
        finally
        {
            if (root != null) Object.DestroyImmediate(root);
        }
    }

    private static void DesignReloadArc(Transform parent, PvpTacticalWeaponHudView view)
    {
        var arcRoot = NewRect("CrosshairReloadArc", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
        var track = AddImage("Track", arcRoot, reloadRingSprite, new Color(0.08f, 0.17f, 0.32f, 0.24f), Image.Type.Filled);
        track.fillMethod = Image.FillMethod.Radial360;
        track.fillOrigin = (int)Image.Origin360.Bottom;
        track.fillClockwise = false;
        track.fillAmount = 0.42f;
        track.rectTransform.localEulerAngles = new Vector3(0f, 0f, -15f);

        var fill = AddImage("Fill", arcRoot, reloadRingSprite, new Color32(74, 216, 255, 232), Image.Type.Filled);
        fill.fillMethod = Image.FillMethod.Radial360;
        fill.fillOrigin = (int)Image.Origin360.Bottom;
        fill.fillClockwise = false;
        fill.fillAmount = 0.35f;
        fill.rectTransform.localEulerAngles = new Vector3(0f, 0f, -15f);

        view.reloadArcRoot = arcRoot.gameObject;
        view.reloadArcFill = fill;
        arcRoot.gameObject.SetActive(false);
    }

    private static void DesignBottomRightDock(Transform parent, PvpTacticalWeaponHudView view)
    {
        var dock = NewRect("TacticalWeaponDock", parent, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 26f), new Vector2(496f, 240f));

        // 1. Top-Right Compact Inactive Slot Card (y: 164..232, width: 344)
        var inactive = NewRect("InactiveSlotCard", dock, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 166f), new Vector2(346f, 68f));
        view.inactiveCardRect = inactive;

        var inShadow = AddImage("Shadow", inactive, cardSprite, new Color(0.05f, 0.12f, 0.25f, 0.18f), Image.Type.Sliced);
        inShadow.rectTransform.anchoredPosition = new Vector2(3f, -4f);

        AddImage("BodyBg", inactive, cardSprite, new Color32(223, 236, 252, 232), Image.Type.Sliced);

        var inStrip = NewRect("SlotStrip", inactive, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(48f, 0f));
        AddImage("StripBg", inStrip, solidSprite, new Color32(106, 146, 206, 235));
        view.inactiveSlotText = AddText("SlotKey", inStrip, "[2]", 18f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);

        var inNameRect = NewRect("WeaponName", inactive, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(58f, 7f), new Vector2(116f, 22f));
        view.inactiveWeaponName = AddText("Label", inNameRect, "制式手枪", 14.5f, FontStyles.Bold, new Color32(25, 54, 102, 255), TextAlignmentOptions.MidlineLeft);

        var inSilRect = NewRect("Silhouette", inactive, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(138f, 9f), new Vector2(96f, 46f));
        var inRaw = inSilRect.gameObject.AddComponent<RawImage>();
        inRaw.texture = view.weaponSilhouettes[1];
        inRaw.color = new Color32(31, 66, 122, 245);
        inRaw.raycastTarget = false;
        view.inactiveSilhouette = inRaw;

        var inAmmoRect = NewRect("AmmoCount", inactive, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-74f, 1f), new Vector2(82f, 44f));
        view.inactiveAmmoText = AddText("Mag", inAmmoRect, "12", 29f, FontStyles.Bold, PvpTacticalWeaponHudView.InkNavy, TextAlignmentOptions.MidlineRight);

        var inResRect = NewRect("ReserveCount", inactive, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, -2f), new Vector2(58f, 34f));
        view.inactiveReserveText = AddText("Res", inResRect, "/ 200", 15.5f, FontStyles.Bold, PvpTacticalWeaponHudView.MutedBlue, TextAlignmentOptions.MidlineLeft);

        // 2. Main Active Weapon Hero Card (y: 42..156, width: 496, height: 114)
        var active = NewRect("ActiveHeroCard", dock, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 42f), new Vector2(496f, 114f));
        view.activeCardRect = active;

        var actShadow = AddImage("Shadow", active, cardSprite, new Color(0.04f, 0.11f, 0.24f, 0.26f), Image.Type.Sliced);
        actShadow.rectTransform.anchoredPosition = new Vector2(4f, -5f);

        AddImage("CardBg", active, cardSprite, new Color32(244, 249, 255, 246), Image.Type.Sliced);

        var topLine = NewRect("TopBorder", active, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f));
        AddImage("Line", topLine, solidSprite, new Color32(182, 208, 244, 255));

        var actStrip = NewRect("YellowSlotStrip", active, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(58f, 0f));
        view.activeAccentStrip = AddImage("AccentBg", actStrip, solidSprite, PvpTacticalWeaponHudView.SignalYellow);
        view.activeSlotText = AddText("SlotKey", actStrip, "[1]", 22f, FontStyles.Bold, PvpTacticalWeaponHudView.InkNavy, TextAlignmentOptions.Center);

        var actTitleRect = NewRect("WeaponTitle", active, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(72f, 32f), new Vector2(146f, 30f));
        view.activeWeaponName = AddText("Name", actTitleRect, "突击步枪", 22f, FontStyles.Bold, PvpTacticalWeaponHudView.InkNavy, TextAlignmentOptions.MidlineLeft);

        var actSubRect = NewRect("AttachmentSubtitle", active, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(72f, 10f), new Vector2(160f, 22f));
        view.activeAttachmentText = AddText("Sub", actSubRect, "红点 1", 14.5f, FontStyles.Bold, PvpTacticalWeaponHudView.MutedBlue, TextAlignmentOptions.MidlineLeft);

        var silBox = NewRect("SilhouetteBox", active, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(218f, 10f), new Vector2(164f, 84f));
        var actRaw = silBox.gameObject.AddComponent<RawImage>();
        actRaw.texture = view.weaponSilhouettes[0];
        actRaw.color = new Color32(19, 44, 86, 255);
        actRaw.raycastTarget = false;
        view.activeSilhouette = actRaw;

        view.opticDotRect = CreateGlowDot("OpticDot", silBox, out view.opticDotImage);
        view.muzzleDotRect = CreateGlowDot("MuzzleDot", silBox, out view.muzzleDotImage);
        view.underbarrelDotRect = CreateGlowDot("UnderbarrelDot", silBox, out view.underbarrelDotImage);

        var actAmmoRect = NewRect("ActiveMagCount", active, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-94f, -1f), new Vector2(108f, 68f));
        view.activeAmmoText = AddText("Mag", actAmmoRect, "30", 46f, FontStyles.Bold, PvpTacticalWeaponHudView.InkNavy, TextAlignmentOptions.MidlineRight);

        var plusOneRect = NewRect("ChamberPlusOnePill", active, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -15f), new Vector2(40f, 23f));
        AddImage("PillBg", plusOneRect, pillSprite, PvpTacticalWeaponHudView.SignalYellow, Image.Type.Sliced);
        AddText("PlusOneLabel", plusOneRect, "+1", 14f, FontStyles.Bold, PvpTacticalWeaponHudView.InkNavy, TextAlignmentOptions.Center);
        view.chamberPlusOnePill = plusOneRect.gameObject;

        var actResRect = NewRect("ActiveReserveCount", active, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 18f), new Vector2(78f, 32f));
        view.activeReserveText = AddText("Res", actResRect, "/ 180", 19.5f, FontStyles.Bold, PvpTacticalWeaponHudView.MutedBlue, TextAlignmentOptions.MidlineLeft);

        // 3. Bottom Tactical Action Strip (y: 0..34, width: 496)
        var actionStrip = NewRect("TacticalActionStrip", dock, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 34f));

        // 3a. Fire Mode Pill (left, width 206)
        var firePill = NewRect("FireModeBadge", actionStrip, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(206f, 0f));
        AddImage("Bg", firePill, pillSprite, new Color32(17, 38, 72, 222), Image.Type.Sliced);

        var selGroup = NewRect("SelectiveGroup", firePill, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        view.selectiveFireGroup = selGroup.gameObject;
        var bKeyRect = NewRect("KeyB", selGroup, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(34f, 0f));
        AddText("KeyLabel", bKeyRect, "[B]", 14f, FontStyles.Bold, new Color32(215, 232, 255, 255), TextAlignmentOptions.Center);

        var autoRect = NewRect("AutoPill", selGroup, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(78f, 24f));
        view.autoModeBg = AddImage("AutoBg", autoRect, pillSprite, PvpTacticalWeaponHudView.SignalYellow, Image.Type.Sliced);
        view.autoModeText = AddText("AutoText", autoRect, "全自动", 14f, FontStyles.Bold, PvpTacticalWeaponHudView.InkNavy, TextAlignmentOptions.Center);

        var semiRect = NewRect("SemiPill", selGroup, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(126f, 0f), new Vector2(72f, 24f));
        view.semiModeBg = AddImage("SemiBg", semiRect, pillSprite, new Color(1f, 1f, 1f, 0f), Image.Type.Sliced);
        view.semiModeText = AddText("SemiText", semiRect, "单发", 14f, FontStyles.Bold, new Color32(168, 193, 228, 255), TextAlignmentOptions.Center);

        var fixedGroup = NewRect("FixedGroup", firePill, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        view.fixedFireGroup = fixedGroup.gameObject;
        view.fixedFireText = AddText("FixedText", fixedGroup, "半自动点射", 14f, FontStyles.Bold, new Color32(215, 232, 255, 255), TextAlignmentOptions.Center);
        fixedGroup.gameObject.SetActive(false);

        // 3b. Tactical Laser Pill (middle, x: 213, width: 168)
        var laserPill = NewRect("LaserBadge", actionStrip, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(213f, 0f), new Vector2(168f, 0f));
        AddImage("Bg", laserPill, pillSprite, new Color32(17, 38, 72, 222), Image.Type.Sliced);
        view.laserBadgeGroup = laserPill.gameObject.AddComponent<CanvasGroup>();

        var laserDotRect = NewRect("LaserStatusDot", laserPill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(9f, 9f));
        view.laserDotImage = AddImage("Dot", laserDotRect, glowDotSprite, PvpTacticalWeaponHudView.MintGlow);

        var laserTextRect = NewRect("LaserLabel", laserPill, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(8f, 0f), new Vector2(-16f, 0f));
        view.laserBadgeText = AddText("Text", laserTextRect, "[T] 激光开启", 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);

        // 3c. Inspect Pill (right, width: 108)
        var inspectPill = NewRect("InspectBadge", actionStrip, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(108f, 0f));
        view.inspectBadgeBg = AddImage("Bg", inspectPill, pillSprite, new Color32(17, 38, 72, 222), Image.Type.Sliced);
        view.inspectBadgeText = AddText("Text", inspectPill, "[F] 检视", 14f, FontStyles.Bold, new Color32(224, 236, 255, 255), TextAlignmentOptions.Center);
    }

    private static RectTransform CreateGlowDot(string name, Transform parent, out Image image)
    {
        var rect = NewRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
        image = AddImage("Dot", rect, glowDotSprite, PvpTacticalWeaponHudView.SignalYellow);
        return rect;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;
        return rect;
    }

    private static Image AddImage(string name, RectTransform parent, Sprite sprite, Color color, Image.Type type = Image.Type.Simple)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.type = type;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text AddText(string name, RectTransform parent, string value, float size, FontStyles style, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.text = value;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void BuildProceduralSprites()
    {
        solidSprite = SaveSprite(UiArtFolder + "/HudSolid.png", 8, 8, Vector4.zero, (x, y, w, h) => Color.white);

        // Tactical slanted card with 12px bottom-right chamfer & 4px rounded corners
        cardSprite = SaveSprite(UiArtFolder + "/HudSlantedCard.png", 128, 64, new Vector4(18f, 18f, 18f, 18f), (x, y, w, h) =>
        {
            float px = x + 0.5f, py = y + 0.5f;
            float chamfer = (px - (w - 14f)) + ((14f) - py); // bottom-right chamfer
            if (chamfer > 0f)
            {
                float alpha = Mathf.Clamp01(1f - chamfer * 0.7f);
                return new Color(1f, 1f, 1f, alpha);
            }
            return Color.white;
        });

        // Smooth 9-slice rounded pill
        pillSprite = SaveSprite(UiArtFolder + "/HudRoundedPill.png", 64, 64, new Vector4(16f, 16f, 16f, 16f), (x, y, w, h) =>
        {
            float r = 10f;
            float cx = Mathf.Clamp(x + 0.5f, r, w - r);
            float cy = Mathf.Clamp(y + 0.5f, r, h - r);
            float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            float alpha = Mathf.Clamp01(r - dist + 0.5f);
            return new Color(1f, 1f, 1f, alpha);
        });

        // Glowing attachment indicator dot (bright solid core + soft halo)
        glowDotSprite = SaveSprite(UiArtFolder + "/HudGlowDot.png", 64, 64, Vector4.zero, (x, y, w, h) =>
        {
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) / (w * 0.5f);
            if (dist >= 1f) return Color.clear;
            float core = Mathf.Clamp01((0.52f - dist) * 8f);
            float halo = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.2f) * 0.65f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(core, halo)));
        });

        // Crisp thin crosshair reload ring
        reloadRingSprite = SaveSprite(UiArtFolder + "/HudReloadRing.png", 160, 160, Vector4.zero, (x, y, w, h) =>
        {
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
            float radius = w * 0.43f;
            float halfThickness = 2.4f;
            float alpha = Mathf.Clamp01(halfThickness - Mathf.Abs(dist - radius) + 0.6f);
            return new Color(1f, 1f, 1f, alpha);
        });
    }

    private static Texture2D[] BuildWhiteSilhouettes()
    {
        var result = new Texture2D[3];
        for (int i = 0; i < 3; i++)
        {
            string srcPath = "Assets/Resource/UI/Arsenal/Weapon-" + i + ".png";
            string dstPath = UiArtFolder + "/HudWeapon-" + i + ".png";
            if (!File.Exists(srcPath))
                throw new FileNotFoundException("请先运行 WeaponArsenalBuilder 生成枪械缩略图：" + srcPath);

            var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            srcTex.LoadImage(File.ReadAllBytes(srcPath));
            Color32[] pixels = srcTex.GetPixels32();
            for (int p = 0; p < pixels.Length; p++)
            {
                byte a = pixels[p].a;
                pixels[p] = new Color32(255, 255, 255, a);
            }
            var outTex = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false);
            outTex.SetPixels32(pixels);
            outTex.Apply();
            File.WriteAllBytes(dstPath, outTex.EncodeToPNG());
            Object.DestroyImmediate(srcTex);
            Object.DestroyImmediate(outTex);

            AssetDatabase.ImportAsset(dstPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(dstPath);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();

            result[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(dstPath);
        }
        return result;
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
