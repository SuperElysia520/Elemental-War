using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>方案B深色毛玻璃双槽战术武器 HUD 预制体构建器（规则 §1 例外：Editor UI 构建类）。</summary>
public static class PvpTacticalHudBuilder
{
    private const string OutputPrefabPath = "Assets/Resource/UI/PvpTacticalWeaponHud.prefab";

    /// <summary>生成方案B深色毛玻璃双槽战术武器 HUD 预制体并写入 Resource/UI。</summary>
    [MenuItem("Tools/FPS/PVP/Build Tactical Weapon HUD")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止运行模式再生成战术武器 HUD。");

        PvpDarkHudUiKit.EnsureAssetsReady();
        Texture2D[] silhouettes = BuildWhiteSilhouettes();

        GameObject root = null;
        try
        {
            root = PvpDarkHudUiKit.CreateOverlayCanvasRoot("PvpTacticalWeaponHud", 85, false);
            var view = root.AddComponent<PvpTacticalWeaponHudView>();
            var so = new SerializedObject(view);

            SerializedProperty silProp = so.FindProperty("_weaponSilhouettes");
            silProp.arraySize = silhouettes.Length;
            for (int i = 0; i < silhouettes.Length; i++)
                silProp.GetArrayElementAtIndex(i).objectReferenceValue = null;

            DesignReloadArc(root.transform, so);
            DesignBottomRightDock(root.transform, silhouettes, so);
            so.ApplyModifiedPropertiesWithoutUndo();

            FpsPatchAssets.BindIcons(root);
            if (!PrefabUtility.SaveAsPrefabAsset(root, OutputPrefabPath))
                throw new IOException("无法保存预制体: " + OutputPrefabPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PVP Tactical HUD] Built Dark Glass Weapon HUD: " + OutputPrefabPath);
        }
        finally
        {
            if (root != null) Object.DestroyImmediate(root);
        }
    }

    private static void DesignReloadArc(Transform parent, SerializedObject so)
    {
        var arcRoot = PvpDarkHudUiKit.NewRect("CrosshairReloadArc", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
        var track = PvpDarkHudUiKit.AddStretchImage("Track", arcRoot, PvpDarkHudUiKit.ReloadRingSprite, new Color(0.05f, 0.12f, 0.22f, 0.45f), UnityEngine.UI.Image.Type.Filled);
        track.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
        track.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Bottom;
        track.fillClockwise = false;
        track.fillAmount = 0.42f;
        track.rectTransform.localEulerAngles = new Vector3(0f, 0f, -15f);

        var fill = PvpDarkHudUiKit.AddStretchImage("Fill", arcRoot, PvpDarkHudUiKit.ReloadRingSprite, PvpDarkGlassTheme.AccentCyan, UnityEngine.UI.Image.Type.Filled);
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
        fill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Bottom;
        fill.fillClockwise = false;
        fill.fillAmount = 0.35f;
        fill.rectTransform.localEulerAngles = new Vector3(0f, 0f, -15f);

        so.FindProperty("_reloadArcRoot").objectReferenceValue = arcRoot.gameObject;
        so.FindProperty("_reloadArcFill").objectReferenceValue = fill;
        arcRoot.gameObject.SetActive(false);
    }

    private static void DesignBottomRightDock(Transform parent, Texture2D[] silhouettes, SerializedObject so)
    {
        var dock = PvpDarkHudUiKit.NewRect("TacticalWeaponDock", parent, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 28f), new Vector2(496f, 240f));

        // 1. Holstered Compact Card (Dark Glass)
        var inactive = PvpDarkHudUiKit.NewRect("InactiveSlotCard", dock, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 166f), new Vector2(346f, 68f));
        so.FindProperty("_inactiveCardRect").objectReferenceValue = inactive;
        PvpDarkHudUiKit.AddDarkGlassCardChrome(inactive, PvpDarkGlassTheme.GlassSoft, PvpDarkGlassTheme.BorderSubtle);

        var inStrip = PvpDarkHudUiKit.NewRect("SlotStrip", inactive, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(48f, 0f));
        PvpDarkHudUiKit.AddStretchImage("StripBg", inStrip, PvpDarkHudUiKit.SolidSprite, new Color32(24, 52, 92, 225));
        so.FindProperty("_inactiveSlotText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("SlotKey", inStrip, "[2]", 18f, FontStyles.Bold, PvpDarkGlassTheme.TextBlueTeam, TextAlignmentOptions.Center);

        var inNameRect = PvpDarkHudUiKit.NewRect("WeaponName", inactive, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(58f, 7f), new Vector2(116f, 22f));
        so.FindProperty("_inactiveWeaponName").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Label", inNameRect, "制式手枪", 14.5f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.MidlineLeft);

        var inSilRect = PvpDarkHudUiKit.NewRect("Silhouette", inactive, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(142f, 9f), new Vector2(96f, 46f));
        var inRaw = inSilRect.gameObject.AddComponent<RawImage>();
        inRaw.texture = null;
        inRaw.color = new Color32(198, 224, 255, 185);
        inRaw.raycastTarget = false;
        so.FindProperty("_inactiveSilhouette").objectReferenceValue = inRaw;

        var inAmmoRect = PvpDarkHudUiKit.NewRect("AmmoCount", inactive, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-74f, 1f), new Vector2(82f, 44f));
        so.FindProperty("_inactiveAmmoText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Mag", inAmmoRect, "12", 29f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineRight);

        var inResRect = PvpDarkHudUiKit.NewRect("ReserveCount", inactive, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, -2f), new Vector2(58f, 34f));
        so.FindProperty("_inactiveReserveText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Res", inResRect, "/ 200", 15.5f, FontStyles.Bold, PvpDarkGlassTheme.TextMuted, TextAlignmentOptions.MidlineLeft);

        // 2. Active Hero Card (Dark Glass + Cyan Strip)
        var active = PvpDarkHudUiKit.NewRect("ActiveHeroCard", dock, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 42f), new Vector2(496f, 114f));
        so.FindProperty("_activeCardRect").objectReferenceValue = active;
        PvpDarkHudUiKit.AddDarkGlassCardChrome(active, PvpDarkGlassTheme.GlassPanel, PvpDarkGlassTheme.BorderCyan);

        var actStrip = PvpDarkHudUiKit.NewRect("CyanSlotStrip", active, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(58f, 0f));
        so.FindProperty("_activeAccentStrip").objectReferenceValue = PvpDarkHudUiKit.AddStretchImage("AccentBg", actStrip, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.AccentCyan);
        so.FindProperty("_activeSlotText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("SlotKey", actStrip, "[1]", 22f, FontStyles.Bold, PvpDarkGlassTheme.TextDarkInk, TextAlignmentOptions.Center);

        var actTitleRect = PvpDarkHudUiKit.NewRect("WeaponTitle", active, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(72f, 34f), new Vector2(146f, 30f));
        so.FindProperty("_activeWeaponName").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Name", actTitleRect, "突击步枪", 22f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);

        var actSubRect = PvpDarkHudUiKit.NewRect("AttachmentSubtitle", active, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(72f, 10f), new Vector2(160f, 22f));
        so.FindProperty("_activeAttachmentText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Sub", actSubRect, "红点 1 · 消音", 14.5f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.MidlineLeft);

        var silBox = PvpDarkHudUiKit.NewRect("SilhouetteBox", active, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(224f, 10f), new Vector2(164f, 84f));
        var actRaw = silBox.gameObject.AddComponent<RawImage>();
        actRaw.texture = null;
        actRaw.color = new Color32(236, 246, 255, 240);
        actRaw.raycastTarget = false;
        so.FindProperty("_activeSilhouette").objectReferenceValue = actRaw;

        CreateGlowDot("OpticDot", silBox, so, "_opticDotRect", "_opticDotImage");
        CreateGlowDot("MuzzleDot", silBox, so, "_muzzleDotRect", "_muzzleDotImage");
        CreateGlowDot("UnderbarrelDot", silBox, so, "_underbarrelDotRect", "_underbarrelDotImage");

        var actAmmoRect = PvpDarkHudUiKit.NewRect("ActiveMagCount", active, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-94f, -1f), new Vector2(108f, 68f));
        so.FindProperty("_activeAmmoText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Mag", actAmmoRect, "30", 46f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineRight);

        var plusOneRect = PvpDarkHudUiKit.NewRect("ChamberPlusOnePill", active, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -15f), new Vector2(40f, 23f));
        PvpDarkHudUiKit.AddStretchImage("PillBg", plusOneRect, PvpDarkHudUiKit.PillSprite, PvpDarkGlassTheme.AccentGold, UnityEngine.UI.Image.Type.Sliced);
        PvpDarkHudUiKit.AddTmp("PlusOneLabel", plusOneRect, "+1", 14f, FontStyles.Bold, PvpDarkGlassTheme.TextDarkInk, TextAlignmentOptions.Center);
        so.FindProperty("_chamberPlusOnePill").objectReferenceValue = plusOneRect.gameObject;

        var actResRect = PvpDarkHudUiKit.NewRect("ActiveReserveCount", active, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 18f), new Vector2(78f, 32f));
        so.FindProperty("_activeReserveText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Res", actResRect, "/ 180", 19.5f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.MidlineLeft);

        DesignActionStrip(dock, so);
    }

    private static void DesignActionStrip(RectTransform dock, SerializedObject so)
    {
        var strip = PvpDarkHudUiKit.NewRect("TacticalActionStrip", dock, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 34f));

        var firePill = PvpDarkHudUiKit.NewRect("FireModeBadge", strip, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(206f, 0f));
        PvpDarkHudUiKit.AddStretchImage("Bg", firePill, PvpDarkHudUiKit.PillSprite, PvpDarkGlassTheme.GlassDeep, UnityEngine.UI.Image.Type.Sliced);

        var selGroup = PvpDarkHudUiKit.NewRect("SelectiveGroup", firePill, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        so.FindProperty("_selectiveFireGroup").objectReferenceValue = selGroup.gameObject;
        var vKeyRect = PvpDarkHudUiKit.NewRect("KeyFireMode", selGroup, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(36f, 0f));
        so.FindProperty("_fireModeKeyText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("KeyLabel", vKeyRect, "[V]", 14f, FontStyles.Bold, PvpDarkGlassTheme.TextBlueTeam, TextAlignmentOptions.Center);

        var autoRect = PvpDarkHudUiKit.NewRect("AutoPill", selGroup, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(78f, 24f));
        so.FindProperty("_autoModeBg").objectReferenceValue = PvpDarkHudUiKit.AddStretchImage("AutoBg", autoRect, PvpDarkHudUiKit.PillSprite, PvpDarkGlassTheme.AccentCyan, UnityEngine.UI.Image.Type.Sliced);
        so.FindProperty("_autoModeText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("AutoText", autoRect, "全自动", 14f, FontStyles.Bold, PvpDarkGlassTheme.TextDarkInk, TextAlignmentOptions.Center);

        var semiRect = PvpDarkHudUiKit.NewRect("SemiPill", selGroup, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(126f, 0f), new Vector2(72f, 24f));
        so.FindProperty("_semiModeBg").objectReferenceValue = PvpDarkHudUiKit.AddStretchImage("SemiBg", semiRect, PvpDarkHudUiKit.PillSprite, new Color(1f, 1f, 1f, 0f), UnityEngine.UI.Image.Type.Sliced);
        so.FindProperty("_semiModeText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("SemiText", semiRect, "单发", 14f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.Center);

        var fixedGroup = PvpDarkHudUiKit.NewRect("FixedGroup", firePill, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        so.FindProperty("_fixedFireGroup").objectReferenceValue = fixedGroup.gameObject;
        so.FindProperty("_fixedFireText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("FixedText", fixedGroup, "半自动点射", 14f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.Center);
        fixedGroup.gameObject.SetActive(false);

        var laserPill = PvpDarkHudUiKit.NewRect("LaserBadge", strip, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(213f, 0f), new Vector2(168f, 0f));
        PvpDarkHudUiKit.AddStretchImage("Bg", laserPill, PvpDarkHudUiKit.PillSprite, PvpDarkGlassTheme.GlassDeep, UnityEngine.UI.Image.Type.Sliced);
        so.FindProperty("_laserBadgeGroup").objectReferenceValue = laserPill.gameObject.AddComponent<CanvasGroup>();
        var dotRect = PvpDarkHudUiKit.NewRect("LaserStatusDot", laserPill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(9f, 9f));
        so.FindProperty("_laserDotImage").objectReferenceValue = PvpDarkHudUiKit.AddStretchImage("Dot", dotRect, PvpDarkHudUiKit.GlowDotSprite, PvpDarkGlassTheme.AccentMint);
        var laserTextRect = PvpDarkHudUiKit.NewRect("LaserLabel", laserPill, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(8f, 0f), new Vector2(-16f, 0f));
        so.FindProperty("_laserBadgeText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Text", laserTextRect, "[T] 激光开启", 14f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.Center);

        var inspectPill = PvpDarkHudUiKit.NewRect("InspectBadge", strip, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(108f, 0f));
        so.FindProperty("_inspectBadgeBg").objectReferenceValue = PvpDarkHudUiKit.AddStretchImage("Bg", inspectPill, PvpDarkHudUiKit.PillSprite, PvpDarkGlassTheme.GlassDeep, UnityEngine.UI.Image.Type.Sliced);
        so.FindProperty("_inspectBadgeText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Text", inspectPill, "[F] 检视", 14f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.Center);
    }

    private static void CreateGlowDot(string name, Transform parent, SerializedObject so, string rectField, string imgField)
    {
        var rect = PvpDarkHudUiKit.NewRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
        so.FindProperty(rectField).objectReferenceValue = rect;
        so.FindProperty(imgField).objectReferenceValue = PvpDarkHudUiKit.AddStretchImage("Dot", rect, PvpDarkHudUiKit.GlowDotSprite, PvpDarkGlassTheme.AccentGold);
    }

    private static Texture2D[] BuildWhiteSilhouettes()
    {
        var result = new Texture2D[3];
        for (int i = 0; i < 3; i++)
        {
            string dstPath = PvpDarkHudUiKit.ArtFolder + "/HudWeapon-" + i + ".png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(dstPath);
            if (existing != null) { result[i] = existing; continue; }

            string srcPath = "Assets/Resource/UI/Arsenal/Weapon-" + i + ".png";
            if (!File.Exists(srcPath)) throw new FileNotFoundException("缺少枪械缩略图：" + srcPath);
            var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            srcTex.LoadImage(File.ReadAllBytes(srcPath));
            Color32[] pixels = srcTex.GetPixels32();
            for (int p = 0; p < pixels.Length; p++) pixels[p] = new Color32(255, 255, 255, pixels[p].a);
            var outTex = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false);
            outTex.SetPixels32(pixels); outTex.Apply();
            File.WriteAllBytes(dstPath, outTex.EncodeToPNG());
            Object.DestroyImmediate(srcTex); Object.DestroyImmediate(outTex);
            AssetDatabase.ImportAsset(dstPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(dstPath);
            importer.textureType = TextureImporterType.Default; importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
            result[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(dstPath);
        }
        return result;
    }
}
