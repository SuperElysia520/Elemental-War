using System.Text;
using FPS.UI;
using FPS.Resource;
using FPS.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>方案B深色毛玻璃双槽战术武器 HUD 视图与准心换弹进度弧渲染器（View层）。</summary>
[DisallowMultipleComponent]
public sealed class PvpTacticalWeaponHudView : MonoBehaviour
{
    public static readonly Color InkNavy = PvpDarkGlassTheme.TextDarkInk, Cobalt = PvpDarkGlassTheme.AccentCyan, MutedBlue = PvpDarkGlassTheme.TextSecondary;
    public static readonly Color SignalYellow = PvpDarkGlassTheme.AccentGold, LowAmmoCoral = PvpDarkGlassTheme.AccentRed, CyanGlow = PvpDarkGlassTheme.AccentCyan;
    public static readonly Color MintGlow = PvpDarkGlassTheme.AccentMint, AmberWarn = PvpDarkGlassTheme.AccentAmber;

    [Header("Assets"), SerializeField, FormerlySerializedAs("weaponSilhouettes")] private Texture2D[] _weaponSilhouettes;
    [Header("Holstered Card"), SerializeField, FormerlySerializedAs("inactiveCardRect")] private RectTransform _inactiveCardRect;
    [SerializeField, FormerlySerializedAs("inactiveSlotText")] private TMP_Text _inactiveSlotText;
    [SerializeField, FormerlySerializedAs("inactiveWeaponName")] private TMP_Text _inactiveWeaponName;
    [SerializeField, FormerlySerializedAs("inactiveAmmoText")] private TMP_Text _inactiveAmmoText;
    [SerializeField, FormerlySerializedAs("inactiveReserveText")] private TMP_Text _inactiveReserveText;
    [SerializeField, FormerlySerializedAs("inactiveSilhouette")] private RawImage _inactiveSilhouette;

    [Header("Active Card"), SerializeField, FormerlySerializedAs("activeCardRect")] private RectTransform _activeCardRect;
    [SerializeField, FormerlySerializedAs("activeAccentStrip")] private UnityEngine.UI.Image _activeAccentStrip;
    [SerializeField, FormerlySerializedAs("opticDotImage")] private UnityEngine.UI.Image _opticDotImage;
    [SerializeField, FormerlySerializedAs("muzzleDotImage")] private UnityEngine.UI.Image _muzzleDotImage;
    [SerializeField, FormerlySerializedAs("underbarrelDotImage")] private UnityEngine.UI.Image _underbarrelDotImage;
    [SerializeField, FormerlySerializedAs("activeSlotText")] private TMP_Text _activeSlotText;
    [SerializeField, FormerlySerializedAs("activeWeaponName")] private TMP_Text _activeWeaponName;
    [SerializeField, FormerlySerializedAs("activeAttachmentText")] private TMP_Text _activeAttachmentText;
    [SerializeField, FormerlySerializedAs("activeAmmoText")] private TMP_Text _activeAmmoText;
    [SerializeField, FormerlySerializedAs("activeReserveText")] private TMP_Text _activeReserveText;
    [SerializeField, FormerlySerializedAs("activeSilhouette")] private RawImage _activeSilhouette;
    [SerializeField, FormerlySerializedAs("opticDotRect")] private RectTransform _opticDotRect;
    [SerializeField, FormerlySerializedAs("muzzleDotRect")] private RectTransform _muzzleDotRect;
    [SerializeField, FormerlySerializedAs("underbarrelDotRect")] private RectTransform _underbarrelDotRect;
    [SerializeField, FormerlySerializedAs("chamberPlusOnePill")] private GameObject _chamberPlusOnePill;

    [Header("Action Strip"), SerializeField, FormerlySerializedAs("selectiveFireGroup")] private GameObject _selectiveFireGroup;
    [SerializeField, FormerlySerializedAs("fixedFireGroup")] private GameObject _fixedFireGroup;
    [SerializeField, FormerlySerializedAs("autoModeBg")] private UnityEngine.UI.Image _autoModeBg;
    [SerializeField, FormerlySerializedAs("semiModeBg")] private UnityEngine.UI.Image _semiModeBg;
    [SerializeField, FormerlySerializedAs("laserDotImage")] private UnityEngine.UI.Image _laserDotImage;
    [SerializeField, FormerlySerializedAs("inspectBadgeBg")] private UnityEngine.UI.Image _inspectBadgeBg;
    [SerializeField, FormerlySerializedAs("autoModeText")] private TMP_Text _autoModeText;
    [SerializeField, FormerlySerializedAs("semiModeText")] private TMP_Text _semiModeText;
    [SerializeField, FormerlySerializedAs("fixedFireText")] private TMP_Text _fixedFireText;
    [SerializeField, FormerlySerializedAs("laserBadgeText")] private TMP_Text _laserBadgeText;
    [SerializeField, FormerlySerializedAs("inspectBadgeText")] private TMP_Text _inspectBadgeText;
    [SerializeField] private TMP_Text _fireModeKeyText;
    [SerializeField, FormerlySerializedAs("laserBadgeGroup")] private CanvasGroup _laserBadgeGroup;
    [Header("Reload Arc"), SerializeField, FormerlySerializedAs("reloadArcRoot")] private GameObject _reloadArcRoot;
    [SerializeField, FormerlySerializedAs("reloadArcFill")] private UnityEngine.UI.Image _reloadArcFill;

    private readonly StringBuilder _textBuilder = new StringBuilder(32);
    private int _cachedActiveHash = int.MinValue, _cachedInactiveHash = int.MinValue, _cachedActionHash = int.MinValue;
    private string _laserKeyName = "T", _inspectKeyName = "F";
    private byte _lastSlot = 255;
    private float _slotSwitchAnim;

    public TMP_Text activeSlotText => _activeSlotText; public TMP_Text activeWeaponName => _activeWeaponName;
    public TMP_Text activeAttachmentText => _activeAttachmentText; public TMP_Text activeAmmoText => _activeAmmoText;
    public TMP_Text inactiveSlotText => _inactiveSlotText; public TMP_Text inactiveWeaponName => _inactiveWeaponName;
    public TMP_Text inactiveAmmoText => _inactiveAmmoText; public GameObject reloadArcRoot => _reloadArcRoot;
    public UnityEngine.UI.Image reloadArcFill => _reloadArcFill; public GameObject chamberPlusOnePill => _chamberPlusOnePill;
    public TMP_Text laserBadgeText => _laserBadgeText; public GameObject selectiveFireGroup => _selectiveFireGroup;
    public GameObject fixedFireGroup => _fixedFireGroup; public UnityEngine.UI.Image semiModeBg => _semiModeBg;
    public UnityEngine.UI.Image autoModeBg => _autoModeBg;

    private string[] _suppressed;
    private FPS.Contracts.DisplayLabels _labels;

    private void Awake()
    {
        _labels = ClientContentEvents.Labels;
        _suppressed = TacticalHudFormatting.BuildSuppressedSightLabels(_labels.Suppressed);
        if (_activeCardRect == null || _inactiveCardRect == null || _activeAmmoText == null) Debug.LogError("[PvpWeaponHud] 缺少核心引用: " + name, this);
    }
    private PanelAssets _images;
#if FPS_TEST_PLAYER && !UNITY_SERVER
    internal bool SilhouettesReady => _weaponSilhouettes != null && _weaponSilhouettes.Length == PanelCatalog.WeaponCount
        && _weaponSilhouettes[0] != null && _weaponSilhouettes[1] != null && _weaponSilhouettes[2] != null;
#endif

    private async void OnEnable()
    {
        ApplyKeyLabels(GameSettingsService.Current);
        GameSettingsService.Changed += ApplyKeyLabels;
        var images = _images = new PanelAssets();
        try
        {
            if (_weaponSilhouettes == null || _weaponSilhouettes.Length != PanelCatalog.WeaponCount)
                _weaponSilhouettes = new Texture2D[PanelCatalog.WeaponCount];
            for (int i = 0; i < _weaponSilhouettes.Length; i++)
            {
                var texture = await images.LoadAsync<Texture2D>(PanelCatalog.Silhouette(i));
                if (images.Closed) return;
                _weaponSilhouettes[i] = texture;
            }
        }
        catch (System.ObjectDisposedException) when (images.Closed) { return; }
        catch (System.Exception error) { Debug.LogException(error, this); }
    }

    private void OnDisable()
    {
        GameSettingsService.Changed -= ApplyKeyLabels;
        if (_activeSilhouette != null) _activeSilhouette.texture = null;
        if (_inactiveSilhouette != null) _inactiveSilhouette.texture = null;
        if (_weaponSilhouettes != null) System.Array.Clear(_weaponSilhouettes, 0, _weaponSilhouettes.Length);
        _images?.Dispose();
        _images = null;
    }

    private void ApplyKeyLabels(GameSettingsData data)
    {
        if (data == null) return;
        if (_fireModeKeyText != null) _fireModeKeyText.text = _textBuilder.Clear().Append('[').Append(SettingsBindingRules.FormatDisplayName(data.kb_fireMode)).Append(']').ToString();
        _laserKeyName = SettingsBindingRules.FormatDisplayName(data.kb_laser);
        _inspectKeyName = SettingsBindingRules.FormatDisplayName(data.kb_inspect);
        _cachedActionHash = int.MinValue;
    }

    /// <summary>按本地玩家武器槽位、弹药与战术状态刷新深色毛玻璃双槽卡片及换弹弧，由 PvpGameHudUI 每帧调用，零GC。</summary>
    public void Refresh(PvpLoadoutCombat loadout, PvpWeaponRig rig, PvpFullBodyController body)
    {
        if (loadout == null) return;
        byte activeSlot = loadout.ActiveSlot, inactiveSlot = activeSlot == 0 ? (byte)1 : (byte)0;
        UpdateSlotSwitchPulse(activeSlot);
        bool reloading = loadout.IsReloading || (rig != null && rig.IsReloading);
        float reloadProgress = rig != null && rig.IsReloading ? rig.ReloadProgress : 0f;
        bool laserOn = body == null || body.IsLaserEnabled;
        UpdateActiveCard(loadout, activeSlot, reloading, laserOn);
        UpdateInactiveCard(loadout, inactiveSlot);
        UpdateActionStrip(loadout, activeSlot, laserOn, rig != null && rig.IsInspecting);
        UpdateReloadArc(reloading, reloadProgress);
    }

    private void UpdateSlotSwitchPulse(byte activeSlot)
    {
        if (_lastSlot != activeSlot) { if (_lastSlot != 255) _slotSwitchAnim = 1f; _lastSlot = activeSlot; }
        if (_slotSwitchAnim > 0f)
        {
            _slotSwitchAnim = Mathf.Max(0f, _slotSwitchAnim - Time.unscaledDeltaTime * 7f);
            if (_activeCardRect != null) _activeCardRect.localScale = new Vector3(1f + Mathf.Sin(_slotSwitchAnim * Mathf.PI) * 0.035f, 1f + Mathf.Sin(_slotSwitchAnim * Mathf.PI) * 0.035f, 1f);
        }
        else if (_activeCardRect != null && _activeCardRect.localScale != Vector3.one) _activeCardRect.localScale = Vector3.one;
    }

    private void UpdateActiveCard(PvpLoadoutCombat loadout, byte slot, bool reloading, bool laserOn)
    {
        PvpWeaponDefinition def = loadout.GetSlotDefinition(slot);
        byte weaponId = def != null ? def.weaponId : (slot == 1 ? (byte)1 : (byte)0);
        byte sightId = loadout.GetSlotSightId(slot), muzzleId = loadout.GetSlotMuzzleId(slot), underId = loadout.GetSlotUnderbarrelId(slot);
        int ammo = loadout.GetSlotAmmo(slot), reserve = loadout.GetSlotReserve(slot), magCap = def != null ? Mathf.Max(1, def.magazineCapacity) : 30;
        int hash = slot | (weaponId << 2) | (sightId << 5) | (muzzleId << 9) | (underId << 11) | ((reloading ? 1 : 0) << 13) | ((laserOn ? 1 : 0) << 14) | (ammo << 15) ^ (reserve * 397);
        if (hash == _cachedActiveHash) return;
        _cachedActiveHash = hash;
        ApplyActiveHeaderAndDots(slot, weaponId, sightId, muzzleId, underId, laserOn);
        ApplyActiveAmmoDisplay(ammo, reserve, magCap, reloading);
    }

    private void ApplyActiveHeaderAndDots(byte slot, byte weaponId, byte sightId, byte muzzleId, byte underId, bool laserOn)
    {
        if (_activeSlotText != null) _activeSlotText.text = slot == 0 ? "[1]" : "[2]";
        if (_activeWeaponName != null) _activeWeaponName.text = WeaponLoadoutRules.WeaponName(weaponId);
        if (_activeAttachmentText != null) _activeAttachmentText.text = TacticalHudFormatting.SightAttachmentLabel(sightId, muzzleId, _suppressed);
        if (_activeSilhouette != null && _weaponSilhouettes != null && weaponId < _weaponSilhouettes.Length && _weaponSilhouettes[weaponId] != null) _activeSilhouette.texture = _weaponSilhouettes[weaponId];
        Color idle = new Color(0.55f, 0.72f, 0.92f, 0.25f);
        TacticalHudFormatting.PlaceDot(_opticDotRect, _opticDotImage, TacticalHudFormatting.SafeAnchor(TacticalHudFormatting.OpticAnchors, weaponId), sightId > 0 ? SignalYellow : idle, sightId > 0 ? 13f : 8f);
        TacticalHudFormatting.PlaceDot(_muzzleDotRect, _muzzleDotImage, TacticalHudFormatting.SafeAnchor(TacticalHudFormatting.MuzzleAnchors, weaponId), muzzleId > 0 ? CyanGlow : idle, muzzleId > 0 ? 12f : 7f);
        TacticalHudFormatting.PlaceDot(_underbarrelDotRect, _underbarrelDotImage, TacticalHudFormatting.SafeAnchor(TacticalHudFormatting.UnderbarrelAnchors, weaponId), underId == 0 ? idle : (laserOn ? MintGlow : AmberWarn), underId > 0 ? 12f : 7f);
    }

    private void ApplyActiveAmmoDisplay(int ammo, int reserve, int magCap, bool reloading)
    {
        bool hasBonus = !reloading && ammo > magCap;
        if (_chamberPlusOnePill != null && _chamberPlusOnePill.activeSelf != hasBonus) _chamberPlusOnePill.SetActive(hasBonus);
        if (_activeAmmoText != null)
        {
            _activeAmmoText.text = reloading ? _labels.Reload : PvpHudFormattingLogic.IntToText(hasBonus ? magCap : ammo, _textBuilder);
            _activeAmmoText.fontSize = reloading ? 26f : 46f;
            _activeAmmoText.color = reloading ? CyanGlow : (ammo <= Mathf.Max(1, magCap / 4) ? LowAmmoCoral : PvpDarkGlassTheme.TextPrimary);
        }
        if (_activeReserveText != null) _activeReserveText.text = TacticalHudFormatting.ReserveText(reserve, _textBuilder);
        if (_activeAccentStrip != null) _activeAccentStrip.color = reloading ? SignalYellow : CyanGlow;
    }

    private void UpdateInactiveCard(PvpLoadoutCombat loadout, byte slot)
    {
        PvpWeaponDefinition def = loadout.GetSlotDefinition(slot);
        byte weaponId = def != null ? def.weaponId : (slot == 1 ? (byte)1 : (byte)0);
        int ammo = loadout.GetSlotAmmo(slot), reserve = loadout.GetSlotReserve(slot), magCap = def != null ? Mathf.Max(1, def.magazineCapacity) : 12;
        int hash = slot | (weaponId << 2) | (ammo << 6) ^ (reserve * 397);
        if (hash == _cachedInactiveHash) return;
        _cachedInactiveHash = hash;
        if (_inactiveSlotText != null) _inactiveSlotText.text = slot == 0 ? "[1]" : "[2]";
        if (_inactiveWeaponName != null) _inactiveWeaponName.text = WeaponLoadoutRules.WeaponName(weaponId);
        if (_inactiveSilhouette != null && _weaponSilhouettes != null && weaponId < _weaponSilhouettes.Length && _weaponSilhouettes[weaponId] != null) _inactiveSilhouette.texture = _weaponSilhouettes[weaponId];
        if (_inactiveAmmoText != null) { _inactiveAmmoText.text = TacticalHudFormatting.ChamberedAmmoText(ammo, magCap, _textBuilder); _inactiveAmmoText.color = ammo == 0 ? LowAmmoCoral : PvpDarkGlassTheme.TextPrimary; }
        if (_inactiveReserveText != null) _inactiveReserveText.text = TacticalHudFormatting.ReserveText(reserve, _textBuilder);
    }

    private void UpdateActionStrip(PvpLoadoutCombat loadout, byte slot, bool laserOn, bool inspecting)
    {
        PvpWeaponDefinition def = loadout.GetSlotDefinition(slot);
        bool selective = def != null && def.selectiveFire, isAuto = loadout.IsAutomatic;
        byte underId = loadout.GetSlotUnderbarrelId(slot), weaponId = def != null ? def.weaponId : (byte)0;
        int hash = (selective ? 1 : 0) | ((isAuto ? 1 : 0) << 1) | (underId << 2) | ((laserOn ? 1 : 0) << 4) | ((inspecting ? 1 : 0) << 5) | (weaponId << 6);
        if (hash == _cachedActionHash) return;
        _cachedActionHash = hash;
        ApplyFireModeBadges(selective, isAuto, weaponId);
        ApplyTacticalBadges(underId, laserOn, inspecting);
    }

    private void ApplyFireModeBadges(bool selective, bool isAuto, byte weaponId)
    {
        if (_selectiveFireGroup != null && _selectiveFireGroup.activeSelf != selective) _selectiveFireGroup.SetActive(selective);
        if (_fixedFireGroup != null && _fixedFireGroup.activeSelf == selective) _fixedFireGroup.SetActive(!selective);
        if (!selective) { if (_fixedFireText != null) _fixedFireText.text = weaponId == 2 ? _labels.Bolt : _labels.Semi; return; }
        if (_autoModeBg != null) _autoModeBg.color = isAuto ? CyanGlow : new Color(1f, 1f, 1f, 0f);
        if (_autoModeText != null) _autoModeText.color = isAuto ? InkNavy : PvpDarkGlassTheme.TextSecondary;
        if (_semiModeBg != null) _semiModeBg.color = !isAuto ? SignalYellow : new Color(1f, 1f, 1f, 0f);
        if (_semiModeText != null) _semiModeText.color = !isAuto ? InkNavy : PvpDarkGlassTheme.TextSecondary;
    }

    private void ApplyTacticalBadges(byte underId, bool laserOn, bool inspecting)
    {
        if (_laserBadgeGroup != null) _laserBadgeGroup.alpha = underId > 0 ? 1f : 0.48f;
        if (_laserDotImage != null) { _laserDotImage.gameObject.SetActive(underId > 0); if (underId > 0) _laserDotImage.color = laserOn ? MintGlow : AmberWarn; }
        if (_laserBadgeText != null) { _laserBadgeText.text = _textBuilder.Clear().Append('[').Append(_laserKeyName).Append(']').Append(underId == 0 ? _labels.NoRail : (laserOn ? _labels.LaserOn : _labels.LaserOff)).ToString(); _laserBadgeText.color = underId > 0 && laserOn ? PvpDarkGlassTheme.TextPrimary : PvpDarkGlassTheme.TextSecondary; }
        if (_inspectBadgeBg != null) _inspectBadgeBg.color = inspecting ? CyanGlow : PvpDarkGlassTheme.GlassDeep;
        if (_inspectBadgeText != null) { _inspectBadgeText.text = _textBuilder.Clear().Append('[').Append(_inspectKeyName).Append("] 检视").ToString(); _inspectBadgeText.color = inspecting ? InkNavy : PvpDarkGlassTheme.TextPrimary; }
    }

    private void UpdateReloadArc(bool reloading, float progress)
    {
        if (_reloadArcRoot == null) return;
        if (_reloadArcRoot.activeSelf != reloading) _reloadArcRoot.SetActive(reloading);
        if (reloading && _reloadArcFill != null) _reloadArcFill.fillAmount = Mathf.Clamp01(progress > 0.001f ? progress : 0.15f);
    }
}
