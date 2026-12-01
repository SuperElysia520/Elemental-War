using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>绑定场景中的 GamePanel，驱动计分条、队友状态、退出入口与双槽战术武器 HUD。</summary>
[DisallowMultipleComponent]
public class PvpGameHudUI : MonoBehaviour
{
    private static readonly Comparison<PvpPlayerCombat> TeamNumberComparison = CompareTeamNumber;
    private readonly List<HudTeammateRow> _teammateRows = new List<HudTeammateRow>(LobbyState.PvpTeamCapacity);
    private readonly List<PvpPlayerCombat> _teamPlayers = new List<PvpPlayerCombat>(LobbyState.PvpTeamCapacity);

    private PvpPlayerRegistry _playerRegistry;
    private Image _blueProgressBar, _redProgressBar, _selfHealthBar;
    private Text _blueKillCount, _redKillCount, _totalKillCount, _selfHealthNumber;
    private PvpGameHudOverlay _overlay;
    private PvpTacticalWeaponHudView _tacticalWeaponHud;
    private PvpPlayerCombat _localPlayer;
    private PvpLoadoutCombat _localLoadout;
    private PvpWeaponRig _localRig;
    private PvpFullBodyController _localBody;
    private PlayerNetworkSync _localNetworkSync;
    private PlayerModel _localPlayerModel;
    private int _cachedBlueKills = -1, _cachedRedKills = -1, _cachedSelfHealth = -1;
    private float _nextRosterRefreshTime;

    public PvpTacticalWeaponHudView TacticalWeaponHud => _tacticalWeaponHud;

    /// <summary>向场景中的 GamePanel 挂载对局 HUD 并注入玩家注册表，由对局场景加载入口调用。</summary>
    public static PvpGameHudUI AttachTo(GameObject gamePanel, PvpPlayerRegistry playerRegistry = null)
    {
        if (gamePanel == null) { Debug.LogError("[PVP HUD] GamePVP 场景中没有找到 GamePanel"); return null; }
        if (!gamePanel.TryGetComponent(out PvpGameHudUI hud)) hud = gamePanel.AddComponent<PvpGameHudUI>();
        hud.Bind(playerRegistry ?? (LobbyManager.Instance != null ? LobbyManager.Instance.Players : null));
        return hud;
    }

    /// <summary>显式绑定对局玩家注册表，由组合根在挂载 HUD 时调用。</summary>
    public void Bind(PvpPlayerRegistry playerRegistry) => _playerRegistry = playerRegistry;

    private static int CompareTeamNumber(PvpPlayerCombat left, PvpPlayerCombat right) => left.TeamNumber.CompareTo(right.TeamNumber);

    private void Awake()
    {
        _blueProgressBar = PvpGameHudOverlay.FindImage(transform, "ScoringPanel/BlueProgressBar");
        _blueKillCount = PvpGameHudOverlay.FindText(transform, "ScoringPanel/BlueProgressBar/KillCount");
        _totalKillCount = PvpGameHudOverlay.FindText(transform, "ScoringPanel/TotalKillCount") ?? PvpGameHudOverlay.FindText(transform, "ScoringPanel/TotaKillCount");
        _redProgressBar = PvpGameHudOverlay.FindImage(transform, "ScoringPanel/RedProgressBar");
        _redKillCount = PvpGameHudOverlay.FindText(transform, "ScoringPanel/RedProgressBar/KillCount");
        _selfHealthBar = PvpGameHudOverlay.FindImage(transform, "SelfHealthBarPanel/Health");
        _selfHealthNumber = PvpGameHudOverlay.FindText(transform, "SelfHealthBarPanel/HealthNumber");
        BindTeammateRows();
        if (!HasRequiredBindings())
        {
            Debug.LogError("[PVP HUD] GamePanel 层级不完整，请保持 ScoringPanel、SelfHealthBarPanel、TeamLifePanel 命名");
            enabled = false;
            return;
        }
        _totalKillCount.text = LobbyState.PvpKillTarget.ToString();
        SetScore(0, 0); SetSelfHealth(null);
        for (int i = 0; i < _teammateRows.Count; i++) _teammateRows[i].Root.SetActive(false);
        _overlay = new PvpGameHudOverlay(transform, _selfHealthNumber.font);
        CreateTacticalWeaponHud();
    }

    private bool HasRequiredBindings() =>
        _blueProgressBar != null && _blueKillCount != null && _totalKillCount != null &&
        _redProgressBar != null && _redKillCount != null && _selfHealthBar != null &&
        _selfHealthNumber != null && _teammateRows.Count == LobbyState.PvpTeamCapacity;

    private void CreateTacticalWeaponHud()
    {
        PvpTacticalWeaponHudView prefab = Resources.Load<PvpTacticalWeaponHudView>("UI/PvpTacticalWeaponHud");
        if (prefab == null) return;
        _tacticalWeaponHud = Instantiate(prefab);
        _tacticalWeaponHud.name = "PvpTacticalWeaponHud";
        _tacticalWeaponHud.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        if (_overlay?.LeaveButton != null) { _overlay.LeaveButton.onClick.RemoveListener(HandleLeaveClicked); _overlay.LeaveButton.onClick.AddListener(HandleLeaveClicked); }
        if (_tacticalWeaponHud != null && _localPlayer != null && !_localPlayer.IsDead.Value) _tacticalWeaponHud.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        if (_overlay?.LeaveButton != null) _overlay.LeaveButton.onClick.RemoveListener(HandleLeaveClicked);
        if (_tacticalWeaponHud != null) _tacticalWeaponHud.gameObject.SetActive(false);
        _teamPlayers.Clear();
    }

    private void OnDestroy() { if (_tacticalWeaponHud != null) Destroy(_tacticalWeaponHud.gameObject); }
    private void HandleLeaveClicked() => _overlay?.OnLeaveClicked();

    private void Update()
    {
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (lobby == null || lobby.GameMode != LobbyGameMode.PVP) SetScore(0, 0);
        else SetScore(lobby.BlueKills.Value, lobby.RedKills.Value);
        _overlay?.UpdateSettlement(lobby);
        if (_localPlayer == null || Time.unscaledTime >= _nextRosterRefreshTime) { RefreshTeamRoster(); _nextRosterRefreshTime = Time.unscaledTime + 0.25f; }
        SetSelfHealth(_localPlayer);
        UpdateTeammateRows();
        UpdateWeaponHud();
        _overlay?.UpdateLeaveInteractable();
    }

    private void BindTeammateRows()
    {
        Transform panel = transform.Find("TeamLifePanel");
        if (panel == null) return;
        int rowCount = Mathf.Min(panel.childCount, LobbyState.PvpTeamCapacity);
        for (int i = 0; i < rowCount; i++)
        {
            Transform rowRoot = panel.GetChild(i);
            var row = new HudTeammateRow { Root = rowRoot.gameObject, Number = PvpGameHudOverlay.FindText(rowRoot, "Serial Number/number"), HealthBar = PvpGameHudOverlay.FindImage(rowRoot, "HealthBar"), PlayerName = PvpGameHudOverlay.FindText(rowRoot, "Name") };
            if (row.IsValid) _teammateRows.Add(row);
        }
    }

    private void SetScore(int blueKills, int redKills)
    {
        int target = LobbyState.PvpKillTarget;
        blueKills = Mathf.Clamp(blueKills, 0, target); redKills = Mathf.Clamp(redKills, 0, target);
        if (_cachedBlueKills != blueKills) { _cachedBlueKills = blueKills; _blueKillCount.text = blueKills.ToString(); }
        if (_cachedRedKills != redKills) { _cachedRedKills = redKills; _redKillCount.text = redKills.ToString(); }
        _blueProgressBar.fillAmount = target > 0 ? (float)blueKills / target : 0f;
        _redProgressBar.fillAmount = target > 0 ? (float)redKills / target : 0f;
    }

    private void RefreshTeamRoster()
    {
        if (_playerRegistry == null && LobbyManager.Instance != null) _playerRegistry = LobbyManager.Instance.Players;
        if (_playerRegistry == null) { CacheLocalPlayer(null); _teamPlayers.Clear(); return; }
        _playerRegistry.SyncWithNetwork(NetworkManager.Singleton);
        _playerRegistry.TryGetLocalPlayer(out PvpPlayerCombat foundLocal);
        if (foundLocal != _localPlayer) CacheLocalPlayer(foundLocal);
        _teamPlayers.Clear();
        if (_localPlayer == null) return;
        IReadOnlyList<PvpPlayerCombat> allPlayers = _playerRegistry.Players;
        for (int i = 0; i < allPlayers.Count; i++)
            if (allPlayers[i] != null && allPlayers[i].IsSpawned && allPlayers[i].Team == _localPlayer.Team) _teamPlayers.Add(allPlayers[i]);
        _teamPlayers.Sort(TeamNumberComparison);
    }

    private void CacheLocalPlayer(PvpPlayerCombat player)
    {
        _localPlayer = player;
        if (player == null) { _localLoadout = null; _localRig = null; _localBody = null; _localNetworkSync = null; _localPlayerModel = null; return; }
        player.TryGetComponent(out _localLoadout); player.TryGetComponent(out _localRig);
        player.TryGetComponent(out _localBody); player.TryGetComponent(out _localNetworkSync); player.TryGetComponent(out _localPlayerModel);
    }

    private void SetSelfHealth(PvpPlayerCombat player)
    {
        float health = player != null && !player.IsDead.Value ? player.CurrentHealth.Value : 0f;
        _selfHealthBar.fillAmount = Mathf.Clamp01(health / (player != null ? Mathf.Max(1f, player.maxHealth) : 1f));
        int displayHealth = Mathf.CeilToInt(Mathf.Max(0f, health));
        if (_cachedSelfHealth != displayHealth) { _cachedSelfHealth = displayHealth; _selfHealthNumber.text = displayHealth.ToString(); }
    }

    private void UpdateTeammateRows()
    {
        for (int i = 0; i < _teammateRows.Count; i++)
        {
            bool hasPlayer = i < _teamPlayers.Count && _teamPlayers[i] != null;
            if (_teammateRows[i].Root.activeSelf != hasPlayer) _teammateRows[i].Root.SetActive(hasPlayer);
            if (hasPlayer) _teammateRows[i].Apply(_teamPlayers[i]);
        }
    }

    private void UpdateWeaponHud()
    {
        if (_localPlayer == null) { if (_tacticalWeaponHud != null && _tacticalWeaponHud.gameObject.activeSelf) _tacticalWeaponHud.gameObject.SetActive(false); return; }
        if (_localLoadout != null)
        {
            if (_tacticalWeaponHud != null)
            {
                _overlay.SetLegacyWeaponVisible(false);
                bool show = isActiveAndEnabled && gameObject.activeInHierarchy && !_localPlayer.IsDead.Value;
                if (_tacticalWeaponHud.gameObject.activeSelf != show) _tacticalWeaponHud.gameObject.SetActive(show);
                if (show) _tacticalWeaponHud.Refresh(_localLoadout, _localRig, _localBody);
                return;
            }
            _overlay.RefreshLoadoutFallback(_localLoadout, _localRig);
            return;
        }
        if (_tacticalWeaponHud != null && _tacticalWeaponHud.gameObject.activeSelf) _tacticalWeaponHud.gameObject.SetActive(false);
        PlayerWeapon weapon = _localNetworkSync != null && _localNetworkSync.playerModel != null ? _localNetworkSync.playerModel.weapon : _localPlayerModel?.weapon;
        _overlay.RefreshLegacyWeapon(weapon);
    }
}
