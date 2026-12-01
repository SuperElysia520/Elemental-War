using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed class ScoreboardRowCache
{
    public GameObject Root;
    public Text PlayerName;
    public Text Kills;
    public Text Deaths;
    public Text HeadshotRate;
    public string CachedName;
    public int CachedKills = int.MinValue;
    public int CachedDeaths = int.MinValue;
    public int CachedHeadshotPercent = int.MinValue;

    public bool IsValid => Root != null && PlayerName != null && Kills != null &&
                           Deaths != null && HeadshotRate != null;

    public void Apply(PvpPlayerCombat player)
    {
        string displayName = string.IsNullOrWhiteSpace(player.DisplayName) ? "玩家" : player.DisplayName;
        if (CachedName != displayName) { CachedName = displayName; PlayerName.text = displayName; }

        int kills = player.Kills.Value;
        if (CachedKills != kills) { CachedKills = kills; Kills.text = kills.ToString(); }

        int deaths = player.Deaths.Value;
        if (CachedDeaths != deaths) { CachedDeaths = deaths; Deaths.text = deaths.ToString(); }

        int headshotPercent = Mathf.RoundToInt(player.HeadshotRate);
        if (CachedHeadshotPercent != headshotPercent)
        {
            CachedHeadshotPercent = headshotPercent;
            HeadshotRate.text = headshotPercent.ToString();
        }
    }
}

internal sealed class ScoreboardTeamSection
{
    public readonly List<ScoreboardRowCache> Rows = new List<ScoreboardRowCache>(LobbyState.PvpTeamCapacity);
    public bool IsValid => Rows.Count == LobbyState.PvpTeamCapacity;

    public static ScoreboardTeamSection Bind(Transform root, string sectionName)
    {
        var section = new ScoreboardTeamSection();
        Transform list = root.Find(sectionName + "/List");
        if (list == null) return section;

        int rowCount = Mathf.Min(list.childCount, LobbyState.PvpTeamCapacity);
        for (int i = 0; i < rowCount; i++)
        {
            Transform rowTransform = list.GetChild(i);
            var row = new ScoreboardRowCache
            {
                Root = rowTransform.gameObject,
                PlayerName = FindText(rowTransform, "name"),
                Kills = FindText(rowTransform, "kill"),
                Deaths = FindText(rowTransform, "die"),
                HeadshotRate = FindText(rowTransform, "headshot"),
            };
            if (row.IsValid) section.Rows.Add(row);
        }
        return section;
    }

    public void Fill(List<PvpPlayerCombat> players)
    {
        for (int i = 0; i < Rows.Count; i++)
        {
            ScoreboardRowCache row = Rows[i];
            bool hasPlayer = i < players.Count;
            if (row.Root.activeSelf != hasPlayer) row.Root.SetActive(hasPlayer);
            if (hasPlayer) row.Apply(players[i]);
        }
    }

    public void HideAll()
    {
        for (int i = 0; i < Rows.Count; i++)
        {
            if (Rows[i].Root.activeSelf) Rows[i].Root.SetActive(false);
        }
    }

    private static Text FindText(Transform row, string childName)
    {
        Transform child = row.Find(childName);
        return child != null && child.TryGetComponent(out Text text) ? text : null;
    }
}

/// <summary>绑定 GamePVP 场景中的 RecordPanel；按住 Tab 显示实时战绩，松开隐藏。</summary>
[DisallowMultipleComponent]
public class PvpScoreboardUI : MonoBehaviour
{
    private const float RefreshIntervalSeconds = 0.2f;
    private static readonly Comparison<PvpPlayerCombat> PlayerComparison = ComparePlayers;

    private readonly List<PvpPlayerCombat> _ownTeamPlayers =
        new List<PvpPlayerCombat>(LobbyState.PvpTeamCapacity);
    private readonly List<PvpPlayerCombat> _enemyTeamPlayers =
        new List<PvpPlayerCombat>(LobbyState.PvpTeamCapacity);

    private PvpPlayerRegistry _playerRegistry;
    private CanvasGroup _canvasGroup;
    private ScoreboardTeamSection _ownTeamSection;
    private ScoreboardTeamSection _enemyTeamSection;
    private bool _isVisible;
    private float _nextRefreshTime;

    /// <summary>向场景中的计分板根节点挂载组件并注入玩家注册表，由对局场景加载入口调用。</summary>
    public static PvpScoreboardUI AttachTo(GameObject recordPanel, PvpPlayerRegistry playerRegistry = null)
    {
        if (recordPanel == null)
        {
            Debug.LogError("[PVP 计分板] GamePVP 场景中没有找到 RecordPanel");
            return null;
        }

        if (!recordPanel.TryGetComponent(out PvpScoreboardUI scoreboard))
            scoreboard = recordPanel.AddComponent<PvpScoreboardUI>();

        PvpPlayerRegistry resolvedRegistry = playerRegistry ??
            (LobbyManager.Instance != null ? LobbyManager.Instance.Players : null);
        scoreboard.Bind(resolvedRegistry);
        return scoreboard;
    }

    /// <summary>显式绑定对局玩家注册表，由组合根在挂载计分板时调用。</summary>
    public void Bind(PvpPlayerRegistry playerRegistry) => _playerRegistry = playerRegistry;

    private void Awake()
    {
        if (!TryGetComponent(out _canvasGroup))
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();

        _ownTeamSection = ScoreboardTeamSection.Bind(transform, "BlueTeam");
        _enemyTeamSection = ScoreboardTeamSection.Bind(transform, "RedTeam");
        if (!_ownTeamSection.IsValid || !_enemyTeamSection.IsValid)
        {
            Debug.LogError(
                "[PVP 计分板] RecordPanel 层级不完整。需要 BlueTeam/RedTeam -> List -> " +
                "5 个 Member，每个 Member 下包含 name、kill、die、headshot 普通 Text");
            enabled = false;
            return;
        }

        SetVisible(false);
        _ownTeamSection.HideAll();
        _enemyTeamSection.HideAll();
    }

    private void OnDisable()
    {
        _isVisible = false;
        if (_canvasGroup != null) _canvasGroup.alpha = 0f;
        _ownTeamPlayers.Clear();
        _enemyTeamPlayers.Clear();
    }

    private void Update()
    {
        bool shouldShow = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
        if (shouldShow != _isVisible)
            SetVisible(shouldShow);

        if (_isVisible && Time.unscaledTime >= _nextRefreshTime)
        {
            _nextRefreshTime = Time.unscaledTime + RefreshIntervalSeconds;
            RefreshRows();
        }
    }

    private void SetVisible(bool visible)
    {
        _isVisible = visible;
        _canvasGroup.alpha = visible ? 1f : 0f;
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;
        if (!visible) return;

        _nextRefreshTime = Time.unscaledTime + RefreshIntervalSeconds;
        RefreshRows();
    }

    private void RefreshRows()
    {
        if (_playerRegistry == null)
        {
            _ownTeamSection?.HideAll();
            _enemyTeamSection?.HideAll();
            return;
        }

        _playerRegistry.SyncWithNetwork(NetworkManager.Singleton);
        if (!_playerRegistry.TryGetLocalPlayer(out PvpPlayerCombat localPlayer) ||
            (localPlayer.Team != LobbyTeam.Red && localPlayer.Team != LobbyTeam.Blue))
        {
            _ownTeamSection.HideAll();
            _enemyTeamSection.HideAll();
            return;
        }

        PartitionTeams(localPlayer.Team);
        _ownTeamPlayers.Sort(PlayerComparison);
        _enemyTeamPlayers.Sort(PlayerComparison);
        _ownTeamSection.Fill(_ownTeamPlayers);
        _enemyTeamSection.Fill(_enemyTeamPlayers);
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

            if (player.Team == localTeam)
                _ownTeamPlayers.Add(player);
            else if (player.Team == LobbyTeam.Red || player.Team == LobbyTeam.Blue)
                _enemyTeamPlayers.Add(player);
        }
    }

    private static int ComparePlayers(PvpPlayerCombat left, PvpPlayerCombat right)
    {
        int killComparison = right.Kills.Value.CompareTo(left.Kills.Value);
        return killComparison != 0 ? killComparison : left.TeamNumber.CompareTo(right.TeamNumber);
    }
}
