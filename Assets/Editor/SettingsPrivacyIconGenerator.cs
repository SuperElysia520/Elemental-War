using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>编辑器专用：生成高采样抗锯齿白色透明盾牌图标精灵（与设置面板其余 5 个图标资产一致）。</summary>
internal static class SettingsPrivacyIconGenerator
{
    public const string PRIVACY_ICON_PATH = SettingsPanelBuilder.Folder + "/PrivacyIcon.png";
    private const int ICON_SIZE = 256;

    public static Sprite EnsurePrivacyShieldSprite()
    {
        if (!File.Exists(PRIVACY_ICON_PATH)) WriteShieldIconPng(PRIVACY_ICON_PATH);
        var importer = AssetImporter.GetAtPath(PRIVACY_ICON_PATH) as TextureImporter;
        if (importer == null)
        {
            AssetDatabase.ImportAsset(PRIVACY_ICON_PATH, ImportAssetOptions.ForceSynchronousImport);
            importer = AssetImporter.GetAtPath(PRIVACY_ICON_PATH) as TextureImporter;
        }
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(PRIVACY_ICON_PATH);
    }

    private static void WriteShieldIconPng(string path)
    {
        var tex = new Texture2D(ICON_SIZE, ICON_SIZE, TextureFormat.RGBA32, false);
        var pixels = new Color32[ICON_SIZE * ICON_SIZE];
        for (int py = 0; py < ICON_SIZE; py++)
        {
            for (int px = 0; px < ICON_SIZE; px++)
            {
                float coverage = SampleShieldCoverage(px, py);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(coverage) * 255f);
                pixels[py * ICON_SIZE + px] = new Color32(255, 255, 255, alpha);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
    }

    private static float SampleShieldCoverage(int px, int py)
    {
        int hits = 0;
        for (int sy = 0; sy < 4; sy++)
        {
            for (int sx = 0; sx < 4; sx++)
            {
                float nx = (px + (sx + 0.5f) * 0.25f) / ICON_SIZE * 2f - 1f;
                float ny = (py + (sy + 0.5f) * 0.25f) / ICON_SIZE * 2f - 1f;
                if (IsInsideShield(nx, ny) && !IsInsideCheckCutout(nx, ny)) hits++;
            }
        }
        return hits / 16f;
    }

    private static bool IsInsideShield(float x, float y)
    {
        if (y > 0.80f || y < -0.84f) return false;
        float topArch = 0.80f - 0.14f * (x * x) / 0.52f;
        if (y > topArch) return false;
        float halfWidth = y >= 0.05f
            ? Mathf.Lerp(0.72f, 0.68f, (y - 0.05f) / 0.75f)
            : 0.72f * Mathf.Pow(Mathf.Clamp01((y + 0.84f) / 0.89f), 0.68f);
        return Mathf.Abs(x) <= halfWidth;
    }

    private static bool IsInsideCheckCutout(float x, float y)
    {
        var p = new Vector2(x, y);
        var a = new Vector2(-0.26f, 0.02f);
        var b = new Vector2(-0.05f, -0.20f);
        var c = new Vector2(0.30f, 0.22f);
        return DistanceToSegment(p, a, b) < 0.085f || DistanceToSegment(p, b, c) < 0.085f;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
