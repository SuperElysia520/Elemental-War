using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Blue-white-yellow anime tactical dual-slot weapon HUD & crosshair reload arc.</summary>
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

    [Header("Assets")]
    public Texture2D[] weaponSilhouettes;

    [Header("Inactive Holstered Card")]
    public RectTransform inactiveCardRect;
    public TMP_Text inactiveSlotText;
    public RawImage inactiveSilhouette;
    public TMP_Text inactiveWeaponName;
    public TMP_Text inactiveAmmoText;
    public TMP_Text inactiveReserveText;

    [Header("Active Equipped Hero Card")]
    public RectTransform activeCardRect;
    public Image activeAccentStrip;
    public TMP_Text activeSlotText;
    public TMP_Text activeWeaponName;
    public TMP_Text activeAttachmentText;
    public RawImage activeSilhouette;
    public RectTransform opticDotRect;
    public Image opticDotImage;
    public RectTransform muzzleDotRect;
    public Image muzzleDotImage;
    public RectTransform underbarrelDotRect;
    public Image underbarrelDotImage;
    public TMP_Text activeAmmoText;
    public GameObject chamberPlusOnePill;
    public TMP_Text activeReserveText;

    [Header("Tactical Action Strip")]
    public GameObject selectiveFireGroup;
    public Image autoModeBg;
    public TMP_Text autoModeText;
    public Image semiModeBg;
    public TMP_Text semiModeText;
    public GameObject fixedFireGroup;
    public TMP_Text fixedFireText;

    public CanvasGroup laserBadgeGroup;
    public Image laserDotImage;
    public TMP_Text laserBadgeText;

    public Image inspectBadgeBg;
    public TMP_Text inspectBadgeText;

    [Header("Crosshair Reload Arc")]
    public GameObject reloadArcRoot;
    public Image reloadArcFill;

    private int cachedActiveHash = int.MinValue;
    private int cachedInactiveHash = int.MinValue;
    private int cachedActionHash = int.MinValue;
    private byte lastSlot = 255;
    private float slotSwitchAnim;

    // Normalized anchor coordinates on the left-pointing weapon silhouette textures (Weapon-0..2).
    private static readonly Vector2[] OpticAnchors =
    {
        new Vector2(0.45f, 0.75f), // 0: Assault Rifle
        new Vector2(0.61f, 0.77f), // 1: Pistol
        new Vector2(0.51f, 0.69f)  // 2: Sniper
    };

    private static readonly Vector2[] MuzzleAnchors =
    {
        new Vector2(0.09f, 0.65f), // 0: Assault Rifle
        new Vector2(0.24f, 0.68f), // 1: Pistol
        new Vector2(0.06f, 0.60f)  // 2: Sniper
    };

    private static readonly Vector2[] UnderbarrelAnchors =
    {
        new Vector2(0.32f, 0.58f), // 0: Assault Rifle
        new Vector2(0.35f, 0.55f), // 1: Pistol
        new Vector2(0.34f, 0.53f)  // 2: Sniper
    };

    public void Refresh(PvpLoadoutCombat loadout, PvpWeaponRig rig, PvpFullBodyController body)
    {
        if (loadout == null) return;

        byte activeSlot = loadout.ActiveSlot;
        byte inactiveSlot = activeSlot == 0 ? (byte)1 : (byte)0;

        if (lastSlot != activeSlot)
        {
            if (lastSlot != 255) slotSwitchAnim = 1f;
            lastSlot = activeSlot;
        }
        if (slotSwitchAnim > 0f)
        {
            slotSwitchAnim = Mathf.Max(0f, slotSwitchAnim - Time.unscaledDeltaTime * 7f);
            float scale = 1f + Mathf.Sin(slotSwitchAnim * Mathf.PI) * 0.035f;
            if (activeCardRect != null) activeCardRect.localScale = new Vector3(scale, scale, 1f);
        }
        else if (activeCardRect != null && activeCardRect.localScale != Vector3.one)
        {
            activeCardRect.localScale = Vector3.one;
        }

        bool reloading = loadout.IsReloading || (rig != null && rig.IsReloading);
        float reloadProgress = rig != null && rig.IsReloading ? rig.ReloadProgress : 0f;
        bool laserOn = body == null || body.IsLaserEnabled;
        bool inspecting = rig != null && rig.IsInspecting;

        UpdateActiveCard(loadout, activeSlot, reloading, laserOn);
        UpdateInactiveCard(loadout, inactiveSlot);
        UpdateActionStrip(loadout, activeSlot, laserOn, inspecting);
        UpdateReloadArc(reloading, reloadProgress);
    }

    private void UpdateActiveCard(PvpLoadoutCombat loadout, byte slot, bool reloading, bool laserOn)
    {
        PvpWeaponDefinition def = loadout.GetSlotDefinition(slot);
        byte weaponId = def != null ? def.weaponId : (slot == 1 ? (byte)1 : (byte)0);
        byte sightId = loadout.GetSlotSightId(slot);
        byte muzzleId = loadout.GetSlotMuzzleId(slot);
        byte underId = loadout.GetSlotUnderbarrelId(slot);
        int ammo = loadout.GetSlotAmmo(slot);
        int reserve = loadout.GetSlotReserve(slot);
        int magCap = def != null ? Mathf.Max(1, def.magazineCapacity) : 30;

        int hash = slot | (weaponId << 2) | (sightId << 5) | (muzzleId << 9) | (underId << 11) |
                   ((reloading ? 1 : 0) << 13) | ((laserOn ? 1 : 0) << 14) | (ammo << 15) ^ (reserve * 397);
        if (hash == cachedActiveHash) return;
        cachedActiveHash = hash;

        if (activeSlotText != null) activeSlotText.text = slot == 0 ? "[1]" : "[2]";
        if (activeWeaponName != null) activeWeaponName.text = WeaponLoadoutRules.WeaponName(weaponId);

        if (activeAttachmentText != null)
        {
            string sightLabel = sightId < WeaponLoadoutRules.SightShortNames.Length
                ? WeaponLoadoutRules.SightShortNames[sightId]
                : "机瞄";
            if (muzzleId == 1) sightLabel += " · 消音";
            activeAttachmentText.text = sightLabel;
        }

        if (activeSilhouette != null && weaponSilhouettes != null && weaponId < weaponSilhouettes.Length && weaponSilhouettes[weaponId] != null)
        {
            activeSilhouette.texture = weaponSilhouettes[weaponId];
        }

        PlaceDot(opticDotRect, opticDotImage, SafeAnchor(OpticAnchors, weaponId),
            sightId > 0 ? SignalYellow : new Color(0.45f, 0.58f, 0.78f, 0.26f), sightId > 0 ? 13f : 8f);
        PlaceDot(muzzleDotRect, muzzleDotImage, SafeAnchor(MuzzleAnchors, weaponId),
            muzzleId > 0 ? CyanGlow : new Color(0.45f, 0.58f, 0.78f, 0.22f), muzzleId > 0 ? 12f : 7f);
        Color underColor = underId == 0
            ? new Color(0.45f, 0.58f, 0.78f, 0.20f)
            : (laserOn ? MintGlow : AmberWarn);
        PlaceDot(underbarrelDotRect, underbarrelDotImage, SafeAnchor(UnderbarrelAnchors, weaponId),
            underColor, underId > 0 ? 12f : 7f);

        bool hasChamberBonus = !reloading && ammo > magCap;
        if (chamberPlusOnePill != null && chamberPlusOnePill.activeSelf != hasChamberBonus)
            chamberPlusOnePill.SetActive(hasChamberBonus);

        if (activeAmmoText != null)
        {
            if (reloading)
            {
                activeAmmoText.text = "换弹中";
                activeAmmoText.fontSize = 27f;
                activeAmmoText.color = Cobalt;
            }
            else
            {
                int mainMag = hasChamberBonus ? magCap : ammo;
                activeAmmoText.text = mainMag.ToString();
                activeAmmoText.fontSize = 46f;
                activeAmmoText.color = ammo <= Mathf.Max(1, magCap / 4) ? LowAmmoCoral : InkNavy;
            }
        }

        if (activeReserveText != null)
            activeReserveText.text = "/ " + reserve;

        if (activeAccentStrip != null)
            activeAccentStrip.color = reloading ? new Color32(105, 198, 255, 255) : SignalYellow;
    }

    private void UpdateInactiveCard(PvpLoadoutCombat loadout, byte slot)
    {
        PvpWeaponDefinition def = loadout.GetSlotDefinition(slot);
        byte weaponId = def != null ? def.weaponId : (slot == 1 ? (byte)1 : (byte)0);
        int ammo = loadout.GetSlotAmmo(slot);
        int reserve = loadout.GetSlotReserve(slot);
        int magCap = def != null ? Mathf.Max(1, def.magazineCapacity) : 12;

        int hash = slot | (weaponId << 2) | (ammo << 6) ^ (reserve * 397);
        if (hash == cachedInactiveHash) return;
        cachedInactiveHash = hash;

        if (inactiveSlotText != null) inactiveSlotText.text = slot == 0 ? "[1]" : "[2]";
        if (inactiveWeaponName != null) inactiveWeaponName.text = WeaponLoadoutRules.WeaponName(weaponId);
        if (inactiveSilhouette != null && weaponSilhouettes != null && weaponId < weaponSilhouettes.Length && weaponSilhouettes[weaponId] != null)
            inactiveSilhouette.texture = weaponSilhouettes[weaponId];

        if (inactiveAmmoText != null)
        {
            inactiveAmmoText.text = ammo > magCap ? magCap + "+1" : ammo.ToString();
            inactiveAmmoText.color = ammo == 0 ? LowAmmoCoral : InkNavy;
        }
        if (inactiveReserveText != null)
            inactiveReserveText.text = "/ " + reserve;
    }

    private void UpdateActionStrip(PvpLoadoutCombat loadout, byte slot, bool laserOn, bool inspecting)
    {
        PvpWeaponDefinition def = loadout.GetSlotDefinition(slot);
        bool selective = def != null && def.selectiveFire;
        bool isAuto = loadout.IsAutomatic;
        byte underId = loadout.GetSlotUnderbarrelId(slot);
        byte weaponId = def != null ? def.weaponId : (byte)0;

        int hash = (selective ? 1 : 0) | ((isAuto ? 1 : 0) << 1) | (underId << 2) |
                   ((laserOn ? 1 : 0) << 4) | ((inspecting ? 1 : 0) << 5) | (weaponId << 6);
        if (hash == cachedActionHash) return;
        cachedActionHash = hash;

        if (selectiveFireGroup != null && selectiveFireGroup.activeSelf != selective)
            selectiveFireGroup.SetActive(selective);
        if (fixedFireGroup != null && fixedFireGroup.activeSelf == selective)
            fixedFireGroup.SetActive(!selective);

        if (selective)
        {
            if (autoModeBg != null) autoModeBg.color = isAuto ? SignalYellow : new Color(1f, 1f, 1f, 0f);
            if (autoModeText != null) autoModeText.color = isAuto ? InkNavy : new Color32(168, 193, 228, 255);
            if (semiModeBg != null) semiModeBg.color = !isAuto ? SignalYellow : new Color(1f, 1f, 1f, 0f);
            if (semiModeText != null) semiModeText.color = !isAuto ? InkNavy : new Color32(168, 193, 228, 255);
        }
        else if (fixedFireText != null)
        {
            fixedFireText.text = weaponId == 2 ? "栓动单发" : "半自动点射";
        }

        if (laserBadgeGroup != null)
            laserBadgeGroup.alpha = underId > 0 ? 1f : 0.52f;
        if (laserDotImage != null)
        {
            laserDotImage.gameObject.SetActive(underId > 0);
            if (underId > 0) laserDotImage.color = laserOn ? MintGlow : AmberWarn;
        }
        if (laserBadgeText != null)
        {
            laserBadgeText.text = underId == 0 ? "[T] 无下挂" : (laserOn ? "[T] 激光开启" : "[T] 激光关闭");
            laserBadgeText.color = underId > 0 && laserOn ? Color.white : new Color32(178, 198, 226, 255);
        }

        if (inspectBadgeBg != null)
            inspectBadgeBg.color = inspecting ? SignalYellow : new Color32(17, 38, 72, 218);
        if (inspectBadgeText != null)
            inspectBadgeText.color = inspecting ? InkNavy : new Color32(224, 236, 255, 255);
    }

    private void UpdateReloadArc(bool reloading, float progress)
    {
        if (reloadArcRoot == null) return;
        if (reloadArcRoot.activeSelf != reloading)
            reloadArcRoot.SetActive(reloading);
        if (reloading && reloadArcFill != null)
            reloadArcFill.fillAmount = Mathf.Clamp01(progress > 0.001f ? progress : 0.15f);
    }

    private static Vector2 SafeAnchor(Vector2[] list, byte weaponId) =>
        weaponId < list.Length ? list[weaponId] : list[0];

    private static void PlaceDot(RectTransform dotRect, Image dotImage, Vector2 normAnchor, Color color, float size)
    {
        if (dotRect == null || dotImage == null) return;
        dotRect.anchorMin = dotRect.anchorMax = normAnchor;
        dotRect.anchoredPosition = Vector2.zero;
        dotRect.sizeDelta = new Vector2(size, size);
        dotImage.color = color;
    }
}
