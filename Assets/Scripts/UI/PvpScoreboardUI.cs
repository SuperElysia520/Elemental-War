using System;
using System.Collections.Generic;
using FPS.Settings;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>绑定 GamePVP 场景计分板入口：驱动方案B深色毛玻璃 5v5 计分板，并在聊天输入或菜单展开时自动避让。</summary>
[DisallowMultipleComponent]
public class PvpScoreboardUI : MonoBehaviour
{
    public const string SCOREBOARD_PREFAB_PATH = "UI/PvpDarkScoreboard";
    private const float REFRESH_INTERVAL_SECONDS = 0.2f;
    private static readonly Comparison<PvpPlayerCombat> PlayerComparison = ComparePlayers;

    private readonly List<PvpPlayerCombat> _ownTeamPlayers = new List<PvpPlayerCombat>(LobbyState.PvpTeamCapacity);
    private readonly List<PvpPlayerCombat> _enemyTeamPlayers = new List<PvpPlayerCombat>(LobbyState.PvpTeamCapacity);
    private readonly InputAction _scoreboardAction = new InputAction("HudScoreboard", InputActionType.Button);

    private PvpPlayerRegistry _playerRegistry;
    private PvpDarkScoreboardView _darkBoardView;
    private CanvasGroup _legacyCanvasGroup;
    private string _boundPath = "<Keyboard>/tab";
    private bool _isVisible;
    private bool _toggleLatch;
    private bool _ownsBoardInstance;
    private float _nextRefreshTime;

    /// <summary>向场景计分板根节点挂载控制器并注入玩家注册表，由对局场景加载入口调用。</summary>
    public static PvpScoreboardUI AttachTo(GameObject recordPanel, PvpPlayerRegistry playerRegistry = null)
    {
        if (recordPanel == null)
        {
            Debug.LogError("[PVP 计分板] GamePVP 场景中没有找到 RecordPanel");
            return null;
        }
        if (!recordPanel.TryGetComponent(out PvpScoreboardUI scoreboard))
            scoreboard = recordPanel.AddComponent<PvpScoreboardUI>();

        PvpPlayerRegistry resolved = playerRegistry ?? (LobbyManager.Instance != null ? LobbyManager.Instance.Players : null);
        scoreboard.Bind(resolved);
        return scoreboard;
    }

    /// <summary>显式绑定对局玩家注册表，由组合根在挂载计分板时调用。</summary>
    public void Bind(PvpPlayerRegistry playerRegistry) => _playerRegistry = playerRegistry;

    private void Awake()
    {
        _scoreboardAction.AddBinding("<Keyboard>/tab");
        SuppressLegacyRecordPanelVisuals();
        ResolveOrCreateDarkScoreboard();
        SetVisible(false);
    }

    private void OnEnable()
    {
        ApplyBinding(GameSettingsService.Current);
        GameSettingsService.Changed += ApplyBinding;
        _scoreboardAction.Enable();
    }

    private void OnDisable()
    {
        GameSettingsService.Changed -= ApplyBinding;
        _scoreboardAction.Disable();
        _toggleLatch = false;
        SetVisible(false);
        _ownTeamPlayers.Clear();
        _enemyTeamPlayers.Clear();
    }

    private void OnDestroy()
    {
        _scoreboardAction.Dispose();
        if (_ownsBoardInstance && _darkBoardView != null)
            Destroy(_darkBoardView.gameObject);
    }

    private void ApplyBinding(GameSettingsData data)
    {
        if (data == null) return;
        _boundPath = data.kb_scoreboard;
        string overridePath = SettingsBindingRules.IsScrollBinding(_boundPath) ? string.Empty : _boundPath;
        _scoreboardAction.ApplyBindingOverride(0, overridePath);
        _toggleLatch = false;
    }

    private void Update()
    {
        int mode = GameSettingsService.Current != null ? GameSettingsService.Current.scoreboardMode : 0;
        bool shouldShow = EvaluateVisibility(mode);
        if (shouldShow != _isVisible)
            SetVisible(shouldShow);

        if (_isVisible && Time.unscaledTime >= _nextRefreshTime)
        {
            _nextRefreshTime = Time.unscaledTime + REFRESH_INTERVAL_SECONDS;
            RefreshRows();
        }
    }

    private bool EvaluateVisibility(int mode)
    {
        if (InMatchOverlayRegistry.IsOverlayOpen || InMatchOverlayRegistry.IsChatInputOpen)
        {
            _toggleLatch = false;
            return false;
        }
        bool isScroll = SettingsBindingRules.IsScrollBinding(_boundPath);
        if (mode == 0)
        {
            _toggleLatch = false;
            if (!isScroll) return _scoreboardAction.IsPressed();
            return Mouse.current != null && SettingsBindingRules.IsScrollTriggered(_boundPath, Mouse.current.scroll.ReadValue().y);
        }
        bool wasTriggered = isScroll
            ? (Mouse.current != null && SettingsBindingRules.IsScrollTriggered(_boundPath, Mouse.current.scroll.ReadValue().y))
            : _scoreboardAction.WasPressedThisFrame();
        if (wasTriggered) _toggleLatch = !_toggleLatch;
        return _toggleLatch;
    }

    private void SetVisible(bool isVisible)
    {
        _isVisible = isVisible;
        if (_darkBoardView != null)
            _darkBoardView.SetVisible(isVisible);
        if (!isVisible) return;

        _nextRefreshTime = Time.unscaledTime + REFRESH_INTERVAL_SECONDS;
        RefreshRows();
    }

    private void RefreshRows()
    {
        if (_darkBoardView == null) return;
        if (_playerRegistry == null && LobbyManager.Instance != null)
            _playerRegistry = LobbyManager.Instance.Players;
        if (_playerRegistry == null)
        {
            _darkBoardView.HideAllRows();
            return;
        }
        _playerRegistry.SyncWithNetwork(NetworkManager.Singleton);
        if (!_playerRegistry.TryGetLocalPlayer(out PvpPlayerCombat localPlayer) ||
            (localPlayer.Team != LobbyTeam.Red && localPlayer.Team != LobbyTeam.Blue))
        {
            _darkBoardView.HideAllRows();
            return;
        }

        PartitionTeams(localPlayer.Team);
        _ownTeamPlayers.Sort(PlayerComparison);
        _enemyTeamPlayers.Sort(PlayerComparison);
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        _darkBoardView.RenderBoard(lobby, localPlayer.Team, _ownTeamPlayers, _enemyTeamPlayers);
    }

    private void PartitionTeams(LobbyTeam localTeam)
    {
        _ownTeamPlayers.Clear();
        _enemyTeamPlayers.Clear();
        IReadOnlyList<PvpPlayerCombat> allPlayers = _playerRegistry.Players;
        for (int i = 0; i < allPlayers.Count; i++)
        {
            PvpPlayerCombat player = allPlayers[i];
            if (player == null || !player.IsSpawned) continue;
            if (player.Team == localTeam) _ownTeamPlayers.Add(player);
            else if (player.Team == LobbyTeam.Red || player.Team == LobbyTeam.Blue) _enemyTeamPlayers.Add(player);
        }
    }

    private void SuppressLegacyRecordPanelVisuals()
    {
        if (!TryGetComponent(out _legacyCanvasGroup))
            _legacyCanvasGroup = gameObject.AddComponent<CanvasGroup>();
        _legacyCanvasGroup.alpha = 0f;
        _legacyCanvasGroup.interactable = false;
        _legacyCanvasGroup.blocksRaycasts = false;
        for (int i = 0; i < transform.childCount; i++)
            transform.GetChild(i).gameObject.SetActive(false);
    }

    private void ResolveOrCreateDarkScoreboard()
    {
        Scene hostScene = gameObject.scene.IsValid() ? gameObject.scene : SceneManager.GetActiveScene();
        GameObject[] roots = hostScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            _darkBoardView = roots[i].GetComponentInChildren<PvpDarkScoreboardView>(true);
            if (_darkBoardView != null) { _ownsBoardInstance = false; return; }
        }
        PvpDarkScoreboardView prefab = Resources.Load<PvpDarkScoreboardView>(SCOREBOARD_PREFAB_PATH);
        if (prefab == null) return;
        _darkBoardView = Instantiate(prefab);
        _darkBoardView.name = "PvpDarkScoreboard";
        _ownsBoardInstance = true;
    }

    private static int ComparePlayers(PvpPlayerCombat left, PvpPlayerCombat right)
    {
        int killComparison = right.Kills.Value.CompareTo(left.Kills.Value);
        return killComparison != 0 ? killComparison : left.TeamNumber.CompareTo(right.TeamNumber);
    }
}
