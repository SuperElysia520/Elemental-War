using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class TacticalHudFormatting
{
    public static readonly Vector2[] OpticAnchors = { new Vector2(0.45f, 0.75f), new Vector2(0.61f, 0.77f), new Vector2(0.51f, 0.69f) };
    public static readonly Vector2[] MuzzleAnchors = { new Vector2(0.09f, 0.65f), new Vector2(0.24f, 0.68f), new Vector2(0.06f, 0.60f) };
    public static readonly Vector2[] UnderbarrelAnchors = { new Vector2(0.32f, 0.58f), new Vector2(0.35f, 0.55f), new Vector2(0.34f, 0.53f) };
    private static readonly string[] SuppressedSightLabels = BuildSuppressedSightLabels();
    private static readonly string[] CachedNumberStrings = BuildNumberStrings(301);

    public static Vector2 SafeAnchor(Vector2[] anchors, byte weaponId) => weaponId < anchors.Length ? anchors[weaponId] : anchors[0];

    public static void PlaceDot(RectTransform dotRect, Image dotImage, Vector2 normAnchor, Color color, float size)
    {
        if (dotRect == null || dotImage == null) return;
        dotRect.anchorMin = dotRect.anchorMax = normAnchor;
        dotRect.anchoredPosition = Vector2.zero;
        dotRect.sizeDelta = new Vector2(size, size);
        dotImage.color = color;
    }

    public static string SightAttachmentLabel(byte sightId, byte muzzleId)
    {
        if (muzzleId == 1) return sightId < SuppressedSightLabels.Length ? SuppressedSightLabels[sightId] : "机瞄 · 消音";
        return sightId < WeaponLoadoutRules.SightShortNames.Length ? WeaponLoadoutRules.SightShortNames[sightId] : "机瞄";
    }

    public static string NumberText(int value, StringBuilder builder)
    {
        if ((uint)value < (uint)CachedNumberStrings.Length) return CachedNumberStrings[value];
        return builder.Clear().Append(value).ToString();
    }

    public static string ReserveText(int reserve, StringBuilder builder) => builder.Clear().Append("/ ").Append(reserve).ToString();

    public static string ChamberedAmmoText(int ammo, int magCap, StringBuilder builder)
        => ammo <= magCap ? NumberText(ammo, builder) : builder.Clear().Append(magCap).Append("+1").ToString();

    private static string[] BuildSuppressedSightLabels()
    {
        string[] source = WeaponLoadoutRules.SightShortNames;
        var labels = new string[source.Length];
        for (int i = 0; i < source.Length; i++) labels[i] = string.Concat(source[i], " · 消音");
        return labels;
    }

    private static string[] BuildNumberStrings(int count)
    {
        var table = new string[count];
        for (int i = 0; i < count; i++) table[i] = i.ToString();
        return table;
    }
}

/// <summary>蓝白黄双槽战术武器 HUD 视图与准心换弹进度弧渲染器。</summary>
[DisallowMultipleComponent]
public sealed class PvpTacticalWeaponHudView : MonoBehaviour
{
    public static readonly Color InkNavy = new Color32(19, 43, 84, 255);
    public static readonly Color Cobalt = new Color32(31, 103, 210, 255);
    public static readonly Color MutedBlue = new Color32(74, 114, 172, 255);
    public static readonly Color SignalYellow = new Color32(255, 220, 60, 255);
    public static readonly Color LowAmmoCoral = new Color32(229, 69, 69, 255);
    public static readonly Color CyanGlow = new Color32(60, 232, 255, 255);
    public static readonly Color MintGlow = new Color32(72, 242, 184, 255);
    public static readonly Color AmberWarn = new Color32(255, 186, 76, 255);

    [Header("Assets")] public Texture2D[] weaponSilhouettes;
    [Header("Inactive Holstered Card")] public RectTransform inactiveCardRect;
    public TMP_Text inactiveSlotText, inactiveWeaponName, inactiveAmmoText, inactiveReserveText;
    public RawImage inactiveSilhouette;

    [Header("Active Equipped Hero Card")] public RectTransform activeCardRect;
    public Image activeAccentStrip, opticDotImage, muzzleDotImage, underbarrelDotImage;
    public TMP_Text activeSlotText, activeWeaponName, activeAttachmentText, activeAmmoText, activeReserveText;
    public RawImage activeSilhouette;
    public RectTransform opticDotRect, muzzleDotRect, underbarrelDotRect;
    public GameObject chamberPlusOnePill;

    [Header("Tactical Action Strip")] public GameObject selectiveFireGroup, fixedFireGroup;
    public Image autoModeBg, semiModeBg, laserDotImage, inspectBadgeBg;
    public TMP_Text autoModeText, semiModeText, fixedFireText, laserBadgeText, inspectBadgeText;
    public CanvasGroup laserBadgeGroup;

    [Header("Crosshair Reload Arc")] public GameObject reloadArcRoot;
    public Image reloadArcFill;

    private readonly StringBuilder _textBuilder = new StringBuilder(24);
    private int _cachedActiveHash = int.MinValue, _cachedInactiveHash = int.MinValue, _cachedActionHash = int.MinValue;
    private byte _lastSlot = 255;
    private float _slotSwitchAnim;

    /// <summary>按本地玩家武器槽位、弹药与战术状态刷新双槽卡片及换弹进度弧，由 PvpGameHudUI 每帧调用。</summary>
    public void Refresh(PvpLoadoutCombat loadout, PvpWeaponRig rig, PvpFullBodyController body)
    {
        if (loadout == null) return;
        byte activeSlot = loadout.ActiveSlot;
        byte inactiveSlot = activeSlot == 0 ? (byte)1 : (byte)0;
        UpdateSlotSwitchPulse(activeSlot);

        bool reloading = loadout.IsReloading || (rig != null && rig.IsReloading);
        float reloadProgress = rig != null && rig.IsReloading ? rig.ReloadProgress : 0f;
        bool laserOn = body == null || body.IsLaserEnabled;
        bool inspecting = rig != null && rig.IsInspecting;

        UpdateActiveCard(loadout, activeSlot, reloading, laserOn);
        UpdateInactiveCard(loadout, inactiveSlot);
        UpdateActionStrip(loadout, activeSlot, laserOn, inspecting);
        UpdateReloadArc(reloading, reloadProgress);
    }

    private void UpdateSlotSwitchPulse(byte activeSlot)
    {
        if (_lastSlot != activeSlot) { if (_lastSlot != 255) _slotSwitchAnim = 1f; _lastSlot = activeSlot; }
        if (_slotSwitchAnim > 0f)
        {
            _slotSwitchAnim = Mathf.Max(0f, _slotSwitchAnim - Time.unscaledDeltaTime * 7f);
            float scale = 1f + Mathf.Sin(_slotSwitchAnim * Mathf.PI) * 0.035f;
            if (activeCardRect != null) activeCardRect.localScale = new Vector3(scale, scale, 1f);
        }
        else if (activeCardRect != null && activeCardRect.localScale != Vector3.one)
            activeCardRect.localScale = Vector3.one;
    }

    private void UpdateActiveCard(PvpLoadoutCombat loadout, byte slot, bool reloading, bool laserOn)
    {
        PvpWeaponDefinition def = loadout.GetSlotDefinition(slot);
        byte weaponId = def != null ? def.weaponId : (slot == 1 ? (byte)1 : (byte)0);
        byte sightId = loadout.GetSlotSightId(slot), muzzleId = loadout.GetSlotMuzzleId(slot), underId = loadout.GetSlotUnderbarrelId(slot);
        int ammo = loadout.GetSlotAmmo(slot), reserve = loadout.GetSlotReserve(slot);
        int magCap = def != null ? Mathf.Max(1, def.magazineCapacity) : 30;
        int hash = slot | (weaponId << 2) | (sightId << 5) | (muzzleId << 9) | (underId << 11) |
                   ((reloading ? 1 : 0) << 13) | ((laserOn ? 1 : 0) << 14) | (ammo << 15) ^ (reserve * 397);
        if (hash == _cachedActiveHash) return;
        _cachedActiveHash = hash;
        ApplyActiveHeaderAndDots(slot, weaponId, sightId, muzzleId, underId, laserOn);
        ApplyActiveAmmoDisplay(ammo, reserve, magCap, reloading);
    }

    private void ApplyActiveHeaderAndDots(byte slot, byte weaponId, byte sightId, byte muzzleId, byte underId, bool laserOn)
    {
        if (activeSlotText != null) activeSlotText.text = slot == 0 ? "[1]" : "[2]";
        if (activeWeaponName != null) activeWeaponName.text = WeaponLoadoutRules.WeaponName(weaponId);
        if (activeAttachmentText != null) activeAttachmentText.text = TacticalHudFormatting.SightAttachmentLabel(sightId, muzzleId);
        if (activeSilhouette != null && weaponSilhouettes != null && weaponId < weaponSilhouettes.Length && weaponSilhouettes[weaponId] != null)
            activeSilhouette.texture = weaponSilhouettes[weaponId];

        TacticalHudFormatting.PlaceDot(opticDotRect, opticDotImage, TacticalHudFormatting.SafeAnchor(TacticalHudFormatting.OpticAnchors, weaponId),
            sightId > 0 ? SignalYellow : new Color(0.45f, 0.58f, 0.78f, 0.26f), sightId > 0 ? 13f : 8f);
        TacticalHudFormatting.PlaceDot(muzzleDotRect, muzzleDotImage, TacticalHudFormatting.SafeAnchor(TacticalHudFormatting.MuzzleAnchors, weaponId),
            muzzleId > 0 ? CyanGlow : new Color(0.45f, 0.58f, 0.78f, 0.22f), muzzleId > 0 ? 12f : 7f);
        Color underColor = underId == 0 ? new Color(0.45f, 0.58f, 0.78f, 0.20f) : (laserOn ? MintGlow : AmberWarn);
        TacticalHudFormatting.PlaceDot(underbarrelDotRect, underbarrelDotImage, TacticalHudFormatting.SafeAnchor(TacticalHudFormatting.UnderbarrelAnchors, weaponId),
            underColor, underId > 0 ? 12f : 7f);
    }

    private void ApplyActiveAmmoDisplay(int ammo, int reserve, int magCap, bool reloading)
    {
        bool hasChamberBonus = !reloading && ammo > magCap;
        if (chamberPlusOnePill != null && chamberPlusOnePill.activeSelf != hasChamberBonus)
            chamberPlusOnePill.SetActive(hasChamberBonus);
        if (activeAmmoText != null)
        {
            activeAmmoText.text = reloading ? "换弹中" : TacticalHudFormatting.NumberText(hasChamberBonus ? magCap : ammo, _textBuilder);
            activeAmmoText.fontSize = reloading ? 27f : 46f;
            activeAmmoText.color = reloading ? Cobalt : (ammo <= Mathf.Max(1, magCap / 4) ? LowAmmoCoral : InkNavy);
        }
        if (activeReserveText != null) activeReserveText.text = TacticalHudFormatting.ReserveText(reserve, _textBuilder);
        if (activeAccentStrip != null) activeAccentStrip.color = reloading ? new Color32(105, 198, 255, 255) : SignalYellow;
    }

    private void UpdateInactiveCard(PvpLoadoutCombat loadout, byte slot)
    {
        PvpWeaponDefinition def = loadout.GetSlotDefinition(slot);
        byte weaponId = def != null ? def.weaponId : (slot == 1 ? (byte)1 : (byte)0);
        int ammo = loadout.GetSlotAmmo(slot), reserve = loadout.GetSlotReserve(slot);
        int magCap = def != null ? Mathf.Max(1, def.magazineCapacity) : 12;
        int hash = slot | (weaponId << 2) | (ammo << 6) ^ (reserve * 397);
        if (hash == _cachedInactiveHash) return;
        _cachedInactiveHash = hash;

        if (inactiveSlotText != null) inactiveSlotText.text = slot == 0 ? "[1]" : "[2]";
        if (inactiveWeaponName != null) inactiveWeaponName.text = WeaponLoadoutRules.WeaponName(weaponId);
        if (inactiveSilhouette != null && weaponSilhouettes != null && weaponId < weaponSilhouettes.Length && weaponSilhouettes[weaponId] != null)
            inactiveSilhouette.texture = weaponSilhouettes[weaponId];
        if (inactiveAmmoText != null)
        {
            inactiveAmmoText.text = TacticalHudFormatting.ChamberedAmmoText(ammo, magCap, _textBuilder);
            inactiveAmmoText.color = ammo == 0 ? LowAmmoCoral : InkNavy;
        }
        if (inactiveReserveText != null) inactiveReserveText.text = TacticalHudFormatting.ReserveText(reserve, _textBuilder);
    }

    private void UpdateActionStrip(PvpLoadoutCombat loadout, byte slot, bool laserOn, bool inspecting)
    {
        PvpWeaponDefinition def = loadout.GetSlotDefinition(slot);
        bool selective = def != null && def.selectiveFire;
        bool isAuto = loadout.IsAutomatic;
        byte underId = loadout.GetSlotUnderbarrelId(slot), weaponId = def != null ? def.weaponId : (byte)0;
        int hash = (selective ? 1 : 0) | ((isAuto ? 1 : 0) << 1) | (underId << 2) |
                   ((laserOn ? 1 : 0) << 4) | ((inspecting ? 1 : 0) << 5) | (weaponId << 6);
        if (hash == _cachedActionHash) return;
        _cachedActionHash = hash;
        ApplyFireModeBadges(selective, isAuto, weaponId);
        ApplyTacticalBadges(underId, laserOn, inspecting);
    }

    private void ApplyFireModeBadges(bool selective, bool isAuto, byte weaponId)
    {
        if (selectiveFireGroup != null && selectiveFireGroup.activeSelf != selective) selectiveFireGroup.SetActive(selective);
        if (fixedFireGroup != null && fixedFireGroup.activeSelf == selective) fixedFireGroup.SetActive(!selective);
        if (selective)
        {
            if (autoModeBg != null) autoModeBg.color = isAuto ? SignalYellow : new Color(1f, 1f, 1f, 0f);
            if (autoModeText != null) autoModeText.color = isAuto ? InkNavy : new Color32(168, 193, 228, 255);
            if (semiModeBg != null) semiModeBg.color = !isAuto ? SignalYellow : new Color(1f, 1f, 1f, 0f);
            if (semiModeText != null) semiModeText.color = !isAuto ? InkNavy : new Color32(168, 193, 228, 255);
        }
        else if (fixedFireText != null) fixedFireText.text = weaponId == 2 ? "栓动单发" : "半自动点射";
    }

    private void ApplyTacticalBadges(byte underId, bool laserOn, bool inspecting)
    {
        if (laserBadgeGroup != null) laserBadgeGroup.alpha = underId > 0 ? 1f : 0.52f;
        if (laserDotImage != null) { laserDotImage.gameObject.SetActive(underId > 0); if (underId > 0) laserDotImage.color = laserOn ? MintGlow : AmberWarn; }
        if (laserBadgeText != null)
        {
            laserBadgeText.text = underId == 0 ? "[T] 无下挂" : (laserOn ? "[T] 激光开启" : "[T] 激光关闭");
            laserBadgeText.color = underId > 0 && laserOn ? Color.white : new Color32(178, 198, 226, 255);
        }
        if (inspectBadgeBg != null) inspectBadgeBg.color = inspecting ? SignalYellow : new Color32(17, 38, 72, 218);
        if (inspectBadgeText != null) inspectBadgeText.color = inspecting ? InkNavy : new Color32(224, 236, 255, 255);
    }

    private void UpdateReloadArc(bool reloading, float progress)
    {
        if (reloadArcRoot == null) return;
        if (reloadArcRoot.activeSelf != reloading) reloadArcRoot.SetActive(reloading);
        if (reloading && reloadArcFill != null) reloadArcFill.fillAmount = Mathf.Clamp01(progress > 0.001f ? progress : 0.15f);
    }
}
