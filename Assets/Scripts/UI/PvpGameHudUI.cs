using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>对局 HUD 组合根：隐藏旧版占位面板，组装并驱动方案B深色毛玻璃主 HUD、局内聊天、双槽武器栏与局内设置。</summary>
[DisallowMultipleComponent]
public class PvpGameHudUI : MonoBehaviour
{
    public const string MAIN_HUD_PREFAB_PATH = "UI/PvpDarkTacticalHud";
    public const string WEAPON_HUD_PREFAB_PATH = "UI/PvpTacticalWeaponHud";
    private const float ROSTER_REFRESH_INTERVAL = 0.25f;

    private static readonly Comparison<PvpPlayerCombat> TeamNumberComparison = CompareTeamNumber;
    private static readonly string[] LegacyHiddenChildNames =
    {
        "ScoringPanel", "SelfHealthBarPanel", "TeamLifePanel", "WeaponPanel", "SettlementPanel"
    };

    private readonly List<PvpPlayerCombat> _teamPlayers = new List<PvpPlayerCombat>(LobbyState.PvpTeamCapacity);
    private readonly FPS.Settings.PvpInMatchUiBootstrap _inMatchSettingsUi = new FPS.Settings.PvpInMatchUiBootstrap();

    private PvpPlayerRegistry _playerRegistry;
    private PvpDarkMainHudView _darkMainHud;
    private PvpTacticalWeaponHudView _tacticalWeaponHud;
    private PvpPlayerCombat _localPlayer;
    private PvpLoadoutCombat _localLoadout;
    private PvpWeaponRig _localRig;
    private PvpFullBodyController _localBody;
    private bool _ownsMainHudInstance;
    private bool _ownsWeaponHudInstance;
    private float _nextRosterRefreshTime;

    public PvpDarkMainHudView DarkMainHud => _darkMainHud;
    public PvpMatchChatView ChatView => _darkMainHud != null ? _darkMainHud.ChatView : null;
    public PvpTacticalWeaponHudView TacticalWeaponHud => _tacticalWeaponHud;
    public FPS.Settings.PvpInMatchSettingsView InMatchSettingsView => _inMatchSettingsUi.SettingsView;
    public FPS.Settings.PvpMatchTelemetryHudView TelemetryHud => _inMatchSettingsUi.TelemetryHud;

    /// <summary>向场景中的 GamePanel 挂载对局 HUD 组合根并注入玩家注册表，由对局场景加载入口调用。</summary>
    public static PvpGameHudUI AttachTo(GameObject gamePanel, PvpPlayerRegistry playerRegistry = null)
    {
        if (gamePanel == null)
        {
            Debug.LogError("[PVP HUD] GamePVP 场景中没有找到 GamePanel");
            return null;
        }
        if (!gamePanel.TryGetComponent(out PvpGameHudUI hud))
            hud = gamePanel.AddComponent<PvpGameHudUI>();

        PvpPlayerRegistry resolved = playerRegistry ?? (LobbyManager.Instance != null ? LobbyManager.Instance.Players : null);
        hud.Bind(resolved);
        return hud;
    }

    /// <summary>显式绑定对局玩家注册表并同步给设置与聊天子模块，由组合根调用。</summary>
    public void Bind(PvpPlayerRegistry playerRegistry)
    {
        _playerRegistry = playerRegistry;
        _inMatchSettingsUi.UpdatePlayerRegistry(playerRegistry);
        _darkMainHud?.BindRegistry(playerRegistry);
    }

    private static int CompareTeamNumber(PvpPlayerCombat left, PvpPlayerCombat right) =>
        left.TeamNumber.CompareTo(right.TeamNumber);

    private void Awake()
    {
        HideLegacyChildren();
        Scene hostScene = gameObject.scene.IsValid() ? gameObject.scene : SceneManager.GetActiveScene();
        ResolveMainHud(hostScene);
        ResolveWeaponHud(hostScene);
        _inMatchSettingsUi.Install(gameObject, _playerRegistry, null);
    }

    private void OnEnable()
    {
        _inMatchSettingsUi.SetHudVisible(true);
        if (_darkMainHud != null && !_darkMainHud.gameObject.activeSelf)
            _darkMainHud.gameObject.SetActive(true);
        if (_tacticalWeaponHud != null && _localPlayer != null && !_localPlayer.IsDead.Value)
            _tacticalWeaponHud.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        _inMatchSettingsUi.SetHudVisible(false);
        if (_darkMainHud != null) _darkMainHud.gameObject.SetActive(false);
        if (_tacticalWeaponHud != null) _tacticalWeaponHud.gameObject.SetActive(false);
        _teamPlayers.Clear();
    }

    private void OnDestroy()
    {
        _inMatchSettingsUi.Dispose();
        if (_ownsMainHudInstance && _darkMainHud != null) Destroy(_darkMainHud.gameObject);
        if (_ownsWeaponHudInstance && _tacticalWeaponHud != null) Destroy(_tacticalWeaponHud.gameObject);
    }

    private void Update()
    {
        if (_localPlayer == null || Time.unscaledTime >= _nextRosterRefreshTime)
        {
            RefreshTeamRoster();
            _nextRosterRefreshTime = Time.unscaledTime + ROSTER_REFRESH_INTERVAL;
        }

        bool isOverlayOpen = _inMatchSettingsUi.EvaluateAndSuppressHostHud();
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (_darkMainHud != null)
        {
            _darkMainHud.SetOverlaySuppressed(isOverlayOpen);
            _darkMainHud.RefreshHud(lobby, _localPlayer, _teamPlayers);
        }
        UpdateWeaponHud(isOverlayOpen);
    }

    private void HideLegacyChildren()
    {
        for (int i = 0; i < LegacyHiddenChildNames.Length; i++)
        {
            Transform child = transform.Find(LegacyHiddenChildNames[i]);
            if (child != null && child.gameObject.activeSelf)
                child.gameObject.SetActive(false);
        }
    }

    private void ResolveMainHud(Scene scene)
    {
        if (TacticalHudFormatting.TryFindInScene(scene, out _darkMainHud)) { _ownsMainHudInstance = false; _darkMainHud.BindRegistry(_playerRegistry); return; }
        PvpDarkMainHudView prefab = Resources.Load<PvpDarkMainHudView>(MAIN_HUD_PREFAB_PATH);
        if (prefab == null) return;
        _darkMainHud = Instantiate(prefab); _darkMainHud.name = "PvpDarkTacticalHud";
        _ownsMainHudInstance = true; _darkMainHud.BindRegistry(_playerRegistry);
    }

    private void ResolveWeaponHud(Scene scene)
    {
        if (TacticalHudFormatting.TryFindInScene(scene, out _tacticalWeaponHud)) { _ownsWeaponHudInstance = false; _tacticalWeaponHud.gameObject.SetActive(false); return; }
        PvpTacticalWeaponHudView prefab = Resources.Load<PvpTacticalWeaponHudView>(WEAPON_HUD_PREFAB_PATH);
        if (prefab == null) return;
        _tacticalWeaponHud = Instantiate(prefab); _tacticalWeaponHud.name = "PvpTacticalWeaponHud";
        _ownsWeaponHudInstance = true; _tacticalWeaponHud.gameObject.SetActive(false);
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
        IReadOnlyList<PvpPlayerCombat> all = _playerRegistry.Players;
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && all[i].IsSpawned && all[i].Team == _localPlayer.Team) _teamPlayers.Add(all[i]);
        _teamPlayers.Sort(TeamNumberComparison);
    }

    private void CacheLocalPlayer(PvpPlayerCombat player)
    {
        _localPlayer = player;
        if (player == null) { _localLoadout = null; _localRig = null; _localBody = null; return; }
        player.TryGetComponent(out _localLoadout); player.TryGetComponent(out _localRig); player.TryGetComponent(out _localBody);
    }

    private void UpdateWeaponHud(bool isOverlayOpen)
    {
        if (_tacticalWeaponHud == null) return;
        bool canShow = !isOverlayOpen && isActiveAndEnabled && gameObject.activeInHierarchy && _localPlayer != null && _localLoadout != null && !_localPlayer.IsDead.Value;
        if (_tacticalWeaponHud.gameObject.activeSelf != canShow) _tacticalWeaponHud.gameObject.SetActive(canShow);
        if (canShow) _tacticalWeaponHud.Refresh(_localLoadout, _localRig, _localBody);
    }
}
