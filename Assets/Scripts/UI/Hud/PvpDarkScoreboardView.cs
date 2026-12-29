using System;
using System.Collections.Generic;
using System.Text;
using FPS.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>深色毛玻璃计分板单行 UI 节点序列化引用包（Data引用结构）。</summary>
[Serializable]
public struct PvpDarkScoreboardRowRefs
{
    public GameObject Root;
    public UnityEngine.UI.Image RowBg;
    public TMP_Text SlotText;
    public TMP_Text NameText;
    public TMP_Text KillsText;
    public TMP_Text DeathsText;
    public TMP_Text HeadshotText;
}

/// <summary>方案B深色毛玻璃 5v5 战术计分板视图（View层）：展示双方总分、10分钟倒计时与K/D/爆头率。</summary>
[DisallowMultipleComponent]
public sealed class PvpDarkScoreboardView : MonoBehaviour
{
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private TMP_Text _headerTitleText;
    [SerializeField] private TMP_Text _headerTimerAndKeyText;
    [SerializeField] private TMP_Text _ownTeamHeaderText;
    [SerializeField] private UnityEngine.UI.Image _ownTeamUnderline;
    [SerializeField] private TMP_Text _enemyTeamHeaderText;
    [SerializeField] private UnityEngine.UI.Image _enemyTeamUnderline;
    [SerializeField] private PvpDarkScoreboardRowRefs[] _ownRows = Array.Empty<PvpDarkScoreboardRowRefs>();
    [SerializeField] private PvpDarkScoreboardRowRefs[] _enemyRows = Array.Empty<PvpDarkScoreboardRowRefs>();

    private readonly StringBuilder _builder = new StringBuilder(64);

    public CanvasGroup RootGroup => _canvasGroup;

    private FPS.Contracts.DisplayLabels _labels;

    private void Awake()
    {
        _labels = ClientContentEvents.Labels;
        if (_canvasGroup == null || _ownRows.Length == 0 || _enemyRows.Length == 0)
            Debug.LogError("[PvpScoreboard] PvpDarkScoreboardView 缺少核心序列化字段: " + name, this);
        if (_headerTitleText != null)
            _headerTitleText.text = _builder.Clear().Append(_labels.ScoreTitle).Append(LobbyState.PvpKillTarget).Append(')').ToString();
        SetVisible(false);
    }

    /// <summary>切换深色计分板可见性（不拦截鼠标射线以保持视野交互顺畅），由 PvpScoreboardUI 调用。</summary>
    public void SetVisible(bool isVisible)
    {
        if (_canvasGroup == null) return;
        _canvasGroup.alpha = isVisible ? 1f : 0f;
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;
    }

    /// <summary>刷新顶栏倒计时、双方阵营总击杀与 5v5 成员战绩行，由 PvpScoreboardUI 降频调用，零GC。</summary>
    public void RenderBoard(
        LobbyState lobby, LobbyTeam localTeam,
        IReadOnlyList<PvpPlayerCombat> ownPlayers, IReadOnlyList<PvpPlayerCombat> enemyPlayers)
    {
        GameSettingsData settings = GameSettingsService.Current;
        bool anonSelf = settings != null && settings.priv_anonSelf;
        RefreshTopHeader(lobby, settings);
        RefreshTeamHeaders(lobby, localTeam);
        FillTeamSection(_ownRows, ownPlayers, anonSelf, true);
        FillTeamSection(_enemyRows, enemyPlayers, anonSelf, false);
    }

    /// <summary>隐藏两侧所有成员行（未入局或断开时兜底），由 PvpScoreboardUI 调用。</summary>
    public void HideAllRows()
    {
        for (int i = 0; i < _ownRows.Length; i++)
            if (_ownRows[i].Root != null && _ownRows[i].Root.activeSelf) _ownRows[i].Root.SetActive(false);
        for (int i = 0; i < _enemyRows.Length; i++)
            if (_enemyRows[i].Root != null && _enemyRows[i].Root.activeSelf) _enemyRows[i].Root.SetActive(false);
    }

    private int _shownTarget;
    private void RefreshTopHeader(LobbyState lobby, GameSettingsData settings)
    {
        if (lobby != null && _headerTitleText != null && _shownTarget != lobby.Rules.Value.target)
        {
            _shownTarget = lobby.Rules.Value.target;
            _headerTitleText.text = _builder.Clear().Append(_labels.ScoreTitle).Append(_shownTarget).Append(')').ToString();
        }
        if (_headerTimerAndKeyText == null) return;
        int remSec = lobby != null ? lobby.GetPvpMatchSecondsRemaining() : LobbyState.PvpMatchDurationSeconds;
        bool sudden = lobby != null && lobby.IsPvpSuddenDeath.Value && !lobby.IsPvpMatchOver;
        bool over = lobby != null && lobby.IsPvpMatchOver;
        string timeText = PvpHudFormattingLogic.FormatMatchClock(remSec, sudden, over, _builder);
        string keyLabel = SettingsBindingRules.FormatDisplayName(settings != null ? settings.kb_scoreboard : "<Keyboard>/tab");
        _headerTimerAndKeyText.text = _builder.Clear()
            .Append(sudden ? string.Empty : _labels.Remaining).Append(timeText)
            .Append("  ·  [").Append(keyLabel).Append("] 关闭").ToString();
    }

    private void RefreshTeamHeaders(LobbyState lobby, LobbyTeam localTeam)
    {
        bool ownIsBlue = localTeam != LobbyTeam.Red;
        int blueKills = lobby != null ? lobby.BlueKills.Value : 0;
        int redKills = lobby != null ? lobby.RedKills.Value : 0;
        int ownKills = ownIsBlue ? blueKills : redKills;
        int enemyKills = ownIsBlue ? redKills : blueKills;

        Color ownColor = ownIsBlue ? PvpDarkGlassTheme.TextBlueTeam : PvpDarkGlassTheme.TextRedTeam;
        Color enemyColor = ownIsBlue ? PvpDarkGlassTheme.TextRedTeam : PvpDarkGlassTheme.TextBlueTeam;

        if (_ownTeamHeaderText != null)
        {
            _ownTeamHeaderText.text = _builder.Clear().Append(ownIsBlue ? _labels.BlueOwn : _labels.RedOwn).Append(ownKills).ToString();
            _ownTeamHeaderText.color = ownColor;
        }
        if (_ownTeamUnderline != null) _ownTeamUnderline.color = ownColor;

        if (_enemyTeamHeaderText != null)
        {
            _enemyTeamHeaderText.text = _builder.Clear().Append(ownIsBlue ? _labels.RedOther : _labels.BlueOther).Append(enemyKills).ToString();
            _enemyTeamHeaderText.color = enemyColor;
        }
        if (_enemyTeamUnderline != null) _enemyTeamUnderline.color = enemyColor;
    }

    private void FillTeamSection(PvpDarkScoreboardRowRefs[] rows, IReadOnlyList<PvpPlayerCombat> players, bool anonSelf, bool isOwnSide)
    {
        int count = players != null ? players.Count : 0;
        for (int i = 0; i < rows.Length; i++)
        {
            bool hasPlayer = i < count && players[i] != null;
            if (rows[i].Root != null && rows[i].Root.activeSelf != hasPlayer)
                rows[i].Root.SetActive(hasPlayer);
            if (hasPlayer)
                PopulateRow(ref rows[i], players[i], anonSelf, isOwnSide);
        }
    }

    private void PopulateRow(ref PvpDarkScoreboardRowRefs row, PvpPlayerCombat player, bool anonSelf, bool isOwnSide)
    {
        bool isSelf = player.IsOwner;
        bool isDead = player.IsDead.Value;
        if (row.RowBg != null)
        {
            row.RowBg.color = isSelf
                ? new Color32(60, 232, 255, 42)
                : (isOwnSide ? new Color32(255, 255, 255, 10) : new Color32(255, 255, 255, 6));
        }
        if (row.SlotText != null)
            row.SlotText.text = PvpHudFormattingLogic.IntToText(Mathf.Clamp(player.TeamNumber, 1, LobbyState.PvpTeamCapacity), _builder);

        if (row.NameText != null)
        {
            string baseName = PvpHudFormattingLogic.ResolveDisplayName(player.OwnerClientId, player.DisplayName, isSelf, anonSelf);
            _builder.Clear().Append(baseName);
            if (isSelf) _builder.Append(_labels.Self);
            if (isDead) _builder.Append(_labels.Dead);
            row.NameText.text = _builder.ToString();
            row.NameText.color = isDead ? PvpDarkGlassTheme.TextMuted : (isSelf ? PvpDarkGlassTheme.AccentGold : PvpDarkGlassTheme.TextPrimary);
        }
        if (row.KillsText != null) row.KillsText.text = PvpHudFormattingLogic.IntToText(player.Kills.Value, _builder);
        if (row.DeathsText != null) row.DeathsText.text = PvpHudFormattingLogic.IntToText(player.Deaths.Value, _builder);
        if (row.HeadshotText != null)
            row.HeadshotText.text = _builder.Clear().Append(Mathf.RoundToInt(player.HeadshotRate)).Append('%').ToString();
    }
}
