using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

internal sealed class HudTeammateRow
{
    public GameObject Root;
    public Text Number;
    public Text PlayerName;
    public Image HealthBar;
    public int CachedNumber = -1;
    public string CachedName;

    public bool IsValid => Root != null && Number != null && PlayerName != null && HealthBar != null;

    public void Apply(PvpPlayerCombat player)
    {
        float health = player.IsDead.Value ? 0f : player.CurrentHealth.Value;
        int number = Mathf.Clamp(player.TeamNumber, 1, LobbyState.PvpTeamCapacity);
        if (CachedNumber != number)
        {
            CachedNumber = number;
            Number.text = number.ToString();
        }

        string name = string.IsNullOrWhiteSpace(player.DisplayName) ? "玩家" : player.DisplayName;
        if (CachedName != name)
        {
            CachedName = name;
            PlayerName.text = name;
        }

        HealthBar.fillAmount = Mathf.Clamp01(health / Mathf.Max(1f, player.maxHealth));
    }
}

/// <summary>管理对局 HUD 运行期附加节点（退出对局按钮、结算提示与旧版武器栏兜底）。</summary>
internal sealed class PvpGameHudOverlay
{
    private readonly GameObject _legacyWeaponRoot;
    private readonly Text _remainingBullets;
    private readonly Text _scopeDescription;
    private readonly Image _weaponIcon;
    private readonly StringBuilder _builder = new StringBuilder(128);
    private Text _weaponName;
    private Text _settlementText;
    private Text _leaveLabel;
    private Button _leaveButton;
    private int _lastLegacyBullets = -1;
    private int _lastSettlementSeconds = -1;
    private LobbyTeam _lastSettlementWinner;
    private bool _lastSettlementUnavailable;

    public Button LeaveButton => _leaveButton;

    public PvpGameHudOverlay(Transform root, Font fallbackFont)
    {
        Transform panel = root.Find("WeaponPanel");
        _legacyWeaponRoot = panel != null ? panel.gameObject : null;
        _remainingBullets = FindText(root, "WeaponPanel/RemainingBullets");
        _scopeDescription = FindText(root, "WeaponPanel/ScopeMagnification");
        _weaponIcon = FindImage(root, "WeaponPanel/WeaponIcon");
        BuildLeaveButton(root, fallbackFont);
        BuildSettlementLabel(root, fallbackFont);
    }

    public void SetLegacyWeaponVisible(bool visible)
    {
        if (_legacyWeaponRoot != null && _legacyWeaponRoot.activeSelf != visible)
            _legacyWeaponRoot.SetActive(visible);
    }

    public void OnLeaveClicked()
    {
        if (LobbyManager.Instance == null || LobbyManager.Instance.IsReturningToLobby) return;
        if (_leaveButton != null) _leaveButton.interactable = false;
        if (_leaveLabel != null) _leaveLabel.text = "正在返回大厅…";
        LobbyManager.Instance.LeaveRoom();
    }

    public void UpdateLeaveInteractable()
    {
        if (_leaveButton == null) return;
        _leaveButton.interactable = Cursor.lockState != CursorLockMode.Locked &&
            LobbyManager.Instance != null && !LobbyManager.Instance.IsReturningToLobby;
    }

    public void UpdateSettlement(LobbyState lobby)
    {
        if (_settlementText == null) return;
        bool hasResult = lobby != null && lobby.GameMode == LobbyGameMode.PVP && lobby.IsPvpMatchOver;
        if (_settlementText.gameObject.activeSelf != hasResult) _settlementText.gameObject.SetActive(hasResult);
        if (!hasResult) { _lastSettlementWinner = LobbyTeam.None; _lastSettlementSeconds = -1; return; }

        int seconds = lobby.GetPvpReturnSecondsRemaining();
        bool unavailable = lobby.PvpReturnToLobbyAtServerTime.Value < 0d;
        if (_lastSettlementWinner == lobby.WinnerTeam && _lastSettlementSeconds == seconds && _lastSettlementUnavailable == unavailable)
            return;

        _lastSettlementWinner = lobby.WinnerTeam;
        _lastSettlementSeconds = seconds;
        _lastSettlementUnavailable = unavailable;
        _builder.Clear().Append(lobby.WinnerTeam == LobbyTeam.Red ? "红队获胜   " : "蓝队获胜   ")
            .Append(lobby.RedKills.Value).Append(" : ").Append(lobby.BlueKills.Value).Append('\n');
        if (unavailable) _builder.Append("无法返回大厅，请检查 GameLobby 场景配置。");
        else if (seconds > 0) _builder.Append(seconds).Append(" 秒后全员返回大厅（保留原房间）");
        else _builder.Append("正在返回大厅…");
        _settlementText.text = _builder.ToString();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void RefreshLoadoutFallback(PvpLoadoutCombat loadout, PvpWeaponRig rig)
    {
        if (_remainingBullets == null) return;
        PvpWeaponDefinition def = loadout.ActiveDefinition;
        int ammo = loadout.CurrentAmmo;
        int cap = def != null ? def.magazineCapacity : ammo;
        _builder.Clear();
        if (loadout.IsReloading) _builder.Append("换弹中");
        else if (def != null && ammo > cap) _builder.Append(cap).Append("+1 / ").Append(loadout.ReserveAmmo);
        else _builder.Append(ammo).Append(" / ").Append(loadout.ReserveAmmo);
        string ammoText = _builder.ToString();
        if (_remainingBullets.text != ammoText) _remainingBullets.text = ammoText;
        UpdateFallbackScopeAndName(loadout, rig, def);
    }

    public void RefreshLegacyWeapon(PlayerWeapon weapon)
    {
        SetLegacyWeaponVisible(true);
        if (_remainingBullets == null || weapon == null || weapon.CurrentAmmo == _lastLegacyBullets) return;
        _lastLegacyBullets = weapon.CurrentAmmo;
        _remainingBullets.text = _builder.Clear().Append(_lastLegacyBullets).Append(" / 无限").ToString();
    }

    private void UpdateFallbackScopeAndName(PvpLoadoutCombat loadout, PvpWeaponRig rig, PvpWeaponDefinition def)
    {
        if (_scopeDescription != null && def != null && rig != null)
        {
            PvpSightDefinition sight = def.GetSight(rig.ActiveSightId);
            _builder.Clear().Append(sight != null ? sight.displayName : "机瞄");
            if (def.selectiveFire) _builder.Append(loadout.IsAutomatic ? " · 全自动" : " · 单发");
            string desc = _builder.ToString();
            if (_scopeDescription.text != desc) _scopeDescription.text = desc;
        }
        if (_weaponIcon != null && _weaponName == null && _remainingBullets != null)
        {
            _weaponIcon.enabled = false;
            _weaponName = CreateStretchedText("EquippedWeaponName", _weaponIcon.transform, _remainingBullets.font, 24);
        }
        if (_weaponName != null && def != null)
            _weaponName.text = def.weaponId == 0 ? "突击步枪" : def.weaponId == 1 ? "手枪" : "狙击枪";
    }

    private void BuildLeaveButton(Transform parent, Font font)
    {
        RectTransform rect = CreatePanelChild("LeavePvpMatch", parent, Vector2.one, new Vector2(-24f, -24f), new Vector2(238f, 44f), typeof(Image), typeof(Button));
        var bg = rect.GetComponent<Image>();
        bg.color = new Color(0.075f, 0.1f, 0.15f, 0.92f);
        _leaveButton = rect.GetComponent<Button>();
        _leaveButton.targetGraphic = bg;
        _leaveButton.interactable = false;
        _leaveLabel = CreateStretchedText("Label", rect, font, 18);
        _leaveLabel.text = "退出对局（Esc 解锁鼠标）";
    }

    private void BuildSettlementLabel(Transform parent, Font font)
    {
        _settlementText = FindText(parent, "SettlementPanel/ResultText");
        if (_settlementText == null)
        {
            RectTransform rect = CreatePanelChild("PvpSettlementResult", parent, new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(780f, 90f), typeof(Text), typeof(Outline));
            _settlementText = ConfigureText(rect.GetComponent<Text>(), font, 26);
            rect.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        }
        _settlementText.gameObject.SetActive(false);
    }

    private static RectTransform CreatePanelChild(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, params Type[] extra)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        for (int i = 0; i < extra.Length; i++) obj.AddComponent(extra[i]);
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        return rect;
    }

    private static Text CreateStretchedText(string name, Transform parent, Font font, int fontSize)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return ConfigureText(obj.GetComponent<Text>(), font, fontSize);
    }

    private static Text ConfigureText(Text label, Font font, int fontSize)
    {
        label.font = font;
        label.fontSize = fontSize;
        label.color = Color.white;
        label.alignment = TextAnchor.MiddleCenter;
        label.raycastTarget = false;
        return label;
    }

    internal static Image FindImage(Transform root, string path)
        => root.Find(path) is Transform child && child.TryGetComponent(out Image image) ? image : null;

    internal static Text FindText(Transform root, string path)
        => root.Find(path) is Transform child && child.TryGetComponent(out Text text) ? text : null;
}
