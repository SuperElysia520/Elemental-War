using System;
using System.Collections.Generic;
using System.Text;
using FPS.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>左上角深色毛玻璃单条队友状态卡片引用包（Data引用结构）。</summary>
[Serializable]
public struct PvpDarkSquadRowRefs
{
    public GameObject Root;
    public UnityEngine.UI.Image CardBg;
    public UnityEngine.UI.Image LeftAccent;
    public UnityEngine.UI.Image SlotBadgeBg;
    public TMP_Text SlotNumberText;
    public TMP_Text PlayerNameText;
    public TMP_Text StatusNoteText;
    public UnityEngine.UI.Image HealthFill;
}

/// <summary>方案B深色毛玻璃主战斗 HUD 视图（View层，布局2）：驱动顶部比分与10分钟倒计时、左上5人小队栏与左下自身生命值卡片。</summary>
[DisallowMultipleComponent]
public sealed class PvpDarkMainHudView : MonoBehaviour
{
    private const int LOW_HEALTH_THRESHOLD = 30;
    private const int TIMER_WARNING_SECONDS = 60;

    [Header("Sub-Views")]
    [SerializeField] private CanvasGroup _combatHudGroup;
    [SerializeField] private PvpMatchChatView _chatView;
    [SerializeField] private PvpKillFeedHudView _killFeedView;
    [SerializeField] private PvpRespawnAndSettlementView _respawnAndSettlementView;

    [Header("Top Score & 10m Timer")]
    [SerializeField] private TMP_Text _blueKillsText;
    [SerializeField] private UnityEngine.UI.Image _blueProgressFill;
    [SerializeField] private TMP_Text _redKillsText;
    [SerializeField] private UnityEngine.UI.Image _redProgressFill;
    [SerializeField] private TMP_Text _matchTimerText;
    [SerializeField] private TMP_Text _killTargetText;

    [Header("Top-Left 5-Player Squad")]
    [SerializeField] private PvpDarkSquadRowRefs[] _squadRows = Array.Empty<PvpDarkSquadRowRefs>();

    [Header("Bottom-Left Self Health (Layout 2)")]
    [SerializeField] private UnityEngine.UI.Image _selfHealthAccent;
    [SerializeField] private UnityEngine.UI.Image _selfPlusBadgeBg;
    [SerializeField] private TMP_Text _selfHealthValueText;
    [SerializeField] private UnityEngine.UI.Image _selfHealthFill;
    [SerializeField] private UnityEngine.UI.Image _selfDamageTrailFill;

    private readonly StringBuilder _builder = new StringBuilder(32);
    private int _cachedBlue = -1, _cachedRed = -1, _cachedClockSec = -2, _cachedSelfHp = -1;
    private bool _cachedSuddenDeath;
    private float _currentTrailFill = 1f;

    public PvpMatchChatView ChatView => _chatView;
    public PvpKillFeedHudView KillFeedView => _killFeedView;
    public PvpRespawnAndSettlementView RespawnAndSettlementView => _respawnAndSettlementView;

    private FPS.Contracts.DisplayLabels _labels;

    private void Awake()
    {
        _labels = ClientContentEvents.Labels;
        if (_blueKillsText == null || _redKillsText == null || _matchTimerText == null || _selfHealthValueText == null)
            Debug.LogError("[PvpHud] PvpDarkMainHudView 缺少核心文本或进度条序列化字段: " + name, this);
        if (_killTargetText != null)
            _killTargetText.text = _builder.Clear().Append(_labels.Target).Append(LobbyState.PvpKillTarget).Append(_labels.Kills).ToString();
    }

    /// <summary>传递对局玩家注册表给局内聊天子视图，由 PvpGameHudUI 组合根调用。</summary>
    public void BindRegistry(PvpPlayerRegistry registry) => _chatView?.BindRegistry(registry);

    /// <summary>切换覆盖层展开时的主 HUD 压制显隐状态，由 PvpGameHudUI 每帧同步调用。</summary>
    public void SetOverlaySuppressed(bool isSuppressed)
    {
        if (_combatHudGroup == null) return;
        float targetAlpha = isSuppressed ? 0f : 1f;
        if (!Mathf.Approximately(_combatHudGroup.alpha, targetAlpha))
        {
            _combatHudGroup.alpha = targetAlpha;
            _combatHudGroup.blocksRaycasts = !isSuppressed;
        }
    }

    /// <summary>每帧刷新比分、10分钟倒计时、小队5人状态、左下血条及重生/结算浮层，热路径零GC。</summary>
    public void RefreshHud(LobbyState lobby, PvpPlayerCombat localPlayer, IReadOnlyList<PvpPlayerCombat> teamPlayers)
    {
        RefreshScoreAndClock(lobby);
        RefreshSelfHealth(localPlayer);
        RefreshSquadRows(teamPlayers);
        if (_respawnAndSettlementView != null)
            _respawnAndSettlementView.Refresh(localPlayer, lobby);
    }

    private int _shownTarget;
    private void RefreshScoreAndClock(LobbyState lobby)
    {
        bool validPvp = lobby != null && lobby.GameMode == LobbyGameMode.PVP;
        int target = validPvp ? lobby.Rules.Value.target : LobbyState.PvpKillTarget;
        if (_shownTarget != target && _killTargetText != null)
        {
            _shownTarget = target;
            _killTargetText.text = _builder.Clear().Append(_labels.Target).Append(target).Append(_labels.Kills).ToString();
        }
        int blue = validPvp ? Mathf.Clamp(lobby.BlueKills.Value, 0, target) : 0;
        int red = validPvp ? Mathf.Clamp(lobby.RedKills.Value, 0, target) : 0;

        if (_cachedBlue != blue) { _cachedBlue = blue; if (_blueKillsText != null) _blueKillsText.text = PvpHudFormattingLogic.IntToText(blue, _builder); }
        if (_cachedRed != red) { _cachedRed = red; if (_redKillsText != null) _redKillsText.text = PvpHudFormattingLogic.IntToText(red, _builder); }
        if (_blueProgressFill != null) _blueProgressFill.fillAmount = target > 0 ? (float)blue / target : 0f;
        if (_redProgressFill != null) _redProgressFill.fillAmount = target > 0 ? (float)red / target : 0f;

        int remSec = validPvp ? lobby.GetPvpMatchSecondsRemaining() : LobbyState.PvpMatchDurationSeconds;
        bool suddenDeath = validPvp && lobby.IsPvpSuddenDeath.Value && !lobby.IsPvpMatchOver;
        if (_cachedClockSec == remSec && _cachedSuddenDeath == suddenDeath) return;
        _cachedClockSec = remSec;
        _cachedSuddenDeath = suddenDeath;
        if (_matchTimerText == null) return;
        _matchTimerText.text = PvpHudFormattingLogic.FormatMatchClock(remSec, suddenDeath, validPvp && lobby.IsPvpMatchOver, _builder);
        _matchTimerText.color = suddenDeath
            ? PvpDarkGlassTheme.AccentGold
            : (remSec <= TIMER_WARNING_SECONDS && remSec > 0 ? PvpDarkGlassTheme.AccentRed : PvpDarkGlassTheme.TextPrimary);
    }

    private void RefreshSelfHealth(PvpPlayerCombat player)
    {
        bool isAlive = player != null && !player.IsDead.Value;
        float maxHp = player != null ? Mathf.Max(1f, player.MaxHealth) : 100f;
        float hp = isAlive ? Mathf.Clamp(player.CurrentHealth.Value, 0f, maxHp) : 0f;
        float fill = hp / maxHp;
        _currentTrailFill = isAlive ? PvpHudFormattingLogic.StepDamageTrail(_currentTrailFill, fill, Time.unscaledDeltaTime) : 0f;

        if (_selfHealthFill != null) _selfHealthFill.fillAmount = fill;
        if (_selfDamageTrailFill != null) _selfDamageTrailFill.fillAmount = _currentTrailFill;

        int displayHp = Mathf.CeilToInt(hp);
        if (_cachedSelfHp == displayHp) return;
        _cachedSelfHp = displayHp;
        bool isLow = isAlive && displayHp <= LOW_HEALTH_THRESHOLD;
        Color stateAccent = isLow ? PvpDarkGlassTheme.AccentRed : PvpDarkGlassTheme.AccentCyan;
        if (_selfHealthValueText != null)
        {
            _selfHealthValueText.text = PvpHudFormattingLogic.IntToText(displayHp, _builder);
            _selfHealthValueText.color = isLow ? PvpDarkGlassTheme.TextRedTeam : PvpDarkGlassTheme.TextPrimary;
        }
        if (_selfHealthFill != null) _selfHealthFill.color = stateAccent;
        if (_selfHealthAccent != null) _selfHealthAccent.color = stateAccent;
        if (_selfPlusBadgeBg != null) _selfPlusBadgeBg.color = stateAccent;
    }

    private void RefreshSquadRows(IReadOnlyList<PvpPlayerCombat> teamPlayers)
    {
        if (_squadRows == null) return;
        bool anonSelf = GameSettingsService.Current != null && GameSettingsService.Current.priv_anonSelf;
        int count = teamPlayers != null ? teamPlayers.Count : 0;
        for (int i = 0; i < _squadRows.Length; i++)
        {
            bool hasMember = i < count && teamPlayers[i] != null;
            if (_squadRows[i].Root != null && _squadRows[i].Root.activeSelf != hasMember)
                _squadRows[i].Root.SetActive(hasMember);
            if (hasMember)
                ApplySquadMemberRow(ref _squadRows[i], teamPlayers[i], anonSelf);
        }
    }

    private void ApplySquadMemberRow(ref PvpDarkSquadRowRefs row, PvpPlayerCombat member, bool anonSelf)
    {
        bool isDead = member.IsDead.Value;
        bool isSelf = member.IsOwner;
        float fill = isDead ? 0f : Mathf.Clamp01(member.CurrentHealth.Value / Mathf.Max(1f, member.MaxHealth));
        int slotNum = Mathf.Clamp(member.TeamNumber, 1, LobbyState.PvpTeamCapacity);

        if (row.CardBg != null) row.CardBg.color = isDead ? PvpDarkGlassTheme.GlassDeadRow : PvpDarkGlassTheme.GlassSoft;
        if (row.LeftAccent != null) row.LeftAccent.color = isDead ? PvpDarkGlassTheme.BorderSubtle : (isSelf ? PvpDarkGlassTheme.AccentGold : PvpDarkGlassTheme.AccentCyan);
        if (row.SlotBadgeBg != null) row.SlotBadgeBg.color = isSelf ? PvpDarkGlassTheme.AccentGold : PvpDarkGlassTheme.BorderSubtle;
        if (row.SlotNumberText != null)
        {
            row.SlotNumberText.text = PvpHudFormattingLogic.IntToText(slotNum, _builder);
            row.SlotNumberText.color = isSelf ? PvpDarkGlassTheme.TextDarkInk : PvpDarkGlassTheme.TextBlueTeam;
        }
        if (row.PlayerNameText != null)
        {
            row.PlayerNameText.text = PvpHudFormattingLogic.ResolveDisplayName(member.OwnerClientId, member.DisplayName, isSelf, anonSelf);
            row.PlayerNameText.color = isDead ? PvpDarkGlassTheme.TextMuted : PvpDarkGlassTheme.TextPrimary;
        }
        if (row.HealthFill != null)
        {
            row.HealthFill.fillAmount = fill;
            row.HealthFill.color = fill <= 0.35f ? PvpDarkGlassTheme.AccentRed : PvpDarkGlassTheme.AccentCyan;
        }
        UpdateSquadNote(ref row, member, isDead, isSelf);
    }

    private void UpdateSquadNote(ref PvpDarkSquadRowRefs row, PvpPlayerCombat member, bool isDead, bool isSelf)
    {
        if (row.StatusNoteText == null) return;
        if (isDead)
        {
            row.StatusNoteText.text = PvpHudFormattingLogic.FormatTenthsSeconds(member.RespawnSecondsRemaining, true, _builder);
            row.StatusNoteText.color = PvpDarkGlassTheme.TextRedTeam;
            return;
        }
        bool isMuted = !isSelf && SquadCommsService.GetMemberState(member.OwnerClientId).IsChatMuted;
        row.StatusNoteText.text = isMuted ? "已屏蔽" : PvpHudFormattingLogic.IntToText(Mathf.CeilToInt(member.CurrentHealth.Value), _builder);
        row.StatusNoteText.color = isMuted ? PvpDarkGlassTheme.AccentAmber : PvpDarkGlassTheme.TextSecondary;
    }
}
