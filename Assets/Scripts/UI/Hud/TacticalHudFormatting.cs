using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>双槽战术武器 HUD 配件发光锚点与备弹/膛内弹药字符串格式化纯逻辑器。</summary>
internal static class TacticalHudFormatting
{
    public static readonly Vector2[] OpticAnchors = { new Vector2(0.45f, 0.75f), new Vector2(0.61f, 0.77f), new Vector2(0.51f, 0.69f) };
    public static readonly Vector2[] MuzzleAnchors = { new Vector2(0.09f, 0.65f), new Vector2(0.24f, 0.68f), new Vector2(0.06f, 0.60f) };
    public static readonly Vector2[] UnderbarrelAnchors = { new Vector2(0.32f, 0.58f), new Vector2(0.35f, 0.55f), new Vector2(0.34f, 0.53f) };

    private static readonly string[] SuppressedSightLabels = BuildSuppressedSightLabels();

    public static Vector2 SafeAnchor(Vector2[] anchors, byte weaponId) =>
        weaponId < anchors.Length ? anchors[weaponId] : anchors[0];

    public static void PlaceDot(RectTransform dotRect, UnityEngine.UI.Image dotImage, Vector2 normAnchor, Color color, float size)
    {
        if (dotRect == null || dotImage == null) return;
        dotRect.anchorMin = dotRect.anchorMax = normAnchor;
        dotRect.anchoredPosition = Vector2.zero;
        dotRect.sizeDelta = new Vector2(size, size);
        dotImage.color = color;
    }

    public static string SightAttachmentLabel(byte sightId, byte muzzleId)
    {
        if (muzzleId == 1)
            return sightId < SuppressedSightLabels.Length ? SuppressedSightLabels[sightId] : "机瞄 · 消音";
        return sightId < WeaponLoadoutRules.SightShortNames.Length ? WeaponLoadoutRules.SightShortNames[sightId] : "机瞄";
    }

    public static string ReserveText(int reserve, StringBuilder builder) =>
        builder.Clear().Append("/ ").Append(reserve).ToString();

    public static string ChamberedAmmoText(int ammo, int magCap, StringBuilder builder) =>
        ammo <= magCap ? PvpHudFormattingLogic.IntToText(ammo, builder) : builder.Clear().Append(magCap).Append("+1").ToString();

    public static bool TryFindInScene<T>(Scene scene, out T found) where T : Component
    {
        found = null;
        if (!scene.IsValid() || !scene.isLoaded) return false;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            found = roots[i].GetComponentInChildren<T>(true);
            if (found != null) return true;
        }
        return false;
    }

    private static string[] BuildSuppressedSightLabels()
    {
        string[] source = WeaponLoadoutRules.SightShortNames;
        var labels = new string[source.Length];
        for (int i = 0; i < source.Length; i++)
            labels[i] = string.Concat(source[i], " · 消音");
        return labels;
    }
}
