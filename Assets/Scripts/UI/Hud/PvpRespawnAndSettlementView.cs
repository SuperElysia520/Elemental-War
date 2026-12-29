using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>中央深色毛玻璃 5秒阵亡重生倒计时面板与对局结束结算面板视图（View层）。</summary>
[DisallowMultipleComponent]
public sealed class PvpRespawnAndSettlementView : MonoBehaviour
{
    private const float DEFAULT_TOTAL_RESPAWN_SECONDS = 5f;

    [Header("5s Respawn Countdown Panel")]
    [SerializeField] private GameObject _respawnRoot;
    [SerializeField] private TMP_Text _killerInfoText;
    [SerializeField] private TMP_Text _respawnTimerText;
    [SerializeField] private UnityEngine.UI.Image _respawnProgressFill;

    [Header("Match Settlement Panel")]
    [SerializeField] private GameObject _settlementRoot;
    [SerializeField] private UnityEngine.UI.Image _settlementTopBorder;
    [SerializeField] private TMP_Text _settlementWinnerText;
    [SerializeField] private TMP_Text _settlementBlueScoreText;
    [SerializeField] private TMP_Text _settlementRedScoreText;
    [SerializeField] private TMP_Text _settlementReturnText;

    private readonly StringBuilder _builder = new StringBuilder(96);
    private string _cachedKillerSummary = "已被击败 · 等待部署";
    private int _lastReturnSeconds = -2;
    private LobbyTeam _lastWinnerTeam;
    private bool _lastReturnUnavailable;

    private void Awake()
    {
        if (_respawnRoot == null || _settlementRoot == null)
            Debug.LogError("[PvpHud] PvpRespawnAndSettlementView 缺少重生或结算面板引用: " + name, this);
        if (_respawnRoot != null) _respawnRoot.SetActive(false);
        if (_settlementRoot != null) _settlementRoot.SetActive(false);
    }

    private void OnEnable()
    {
        PvpMatchEventBus.KillFeedReceived += HandleKillFeedReceived;
    }

    private void OnDisable()
    {
        PvpMatchEventBus.KillFeedReceived -= HandleKillFeedReceived;
        if (_respawnRoot != null) _respawnRoot.SetActive(false);
        if (_settlementRoot != null) _settlementRoot.SetActive(false);
    }

    /// <summary>每帧刷新本地玩家阵亡 5秒重生面板与对局结束结算面板，由主对局 HUD 调用，零GC。</summary>
    public void Refresh(PvpPlayerCombat localPlayer, LobbyState lobby)
    {
        bool isMatchOver = lobby != null && lobby.GameMode == LobbyGameMode.PVP && lobby.IsPvpMatchOver;
        RefreshSettlementPanel(lobby, isMatchOver);
        RefreshRespawnPanel(localPlayer, isMatchOver);
    }

    private void RefreshRespawnPanel(PvpPlayerCombat localPlayer, bool isMatchOver)
    {
        if (_respawnRoot == null) return;
        bool shouldShow = !isMatchOver && localPlayer != null && localPlayer.IsDead.Value;
        if (_respawnRoot.activeSelf != shouldShow)
        {
            _respawnRoot.SetActive(shouldShow);
            if (shouldShow && _killerInfoText != null)
                _killerInfoText.text = _cachedKillerSummary;
        }
        if (!shouldShow) return;

        float totalDelay = Mathf.Max(0.5f, localPlayer.RespawnDelay > 0.1f ? localPlayer.RespawnDelay : DEFAULT_TOTAL_RESPAWN_SECONDS);
        float remaining = Mathf.Clamp(localPlayer.RespawnSecondsRemaining, 0f, totalDelay);
        if (_respawnTimerText != null)
        {
            string secStr = PvpHudFormattingLogic.FormatTenthsSeconds(remaining, false, _builder);
            _respawnTimerText.text = _builder.Clear().Append(secStr).Append(" <size=20><color=#9CC0E8>秒后重生</color></size>").ToString();
        }
        if (_respawnProgressFill != null)
            _respawnProgressFill.fillAmount = Mathf.Clamp01(1f - (remaining / totalDelay));
    }

    private void RefreshSettlementPanel(LobbyState lobby, bool isMatchOver)
    {
        if (_settlementRoot == null) return;
        if (_settlementRoot.activeSelf != isMatchOver)
            _settlementRoot.SetActive(isMatchOver);
        if (!isMatchOver)
        {
            _lastWinnerTeam = LobbyTeam.None;
            _lastReturnSeconds = -2;
            return;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        int seconds = lobby.GetPvpReturnSecondsRemaining();
        bool isUnavailable = lobby.PvpReturnToLobbyAtServerTime.Value < 0d;
        if (_lastWinnerTeam == lobby.WinnerTeam && _lastReturnSeconds == seconds && _lastReturnUnavailable == isUnavailable)
            return;

        _lastWinnerTeam = lobby.WinnerTeam;
        _lastReturnSeconds = seconds;
        _lastReturnUnavailable = isUnavailable;
        ApplySettlementTexts(lobby, seconds, isUnavailable);
    }

    private void ApplySettlementTexts(LobbyState lobby, int seconds, bool isUnavailable)
    {
        bool isBlueWin = lobby.WinnerTeam == LobbyTeam.Blue;
        if (_settlementTopBorder != null)
            _settlementTopBorder.color = isBlueWin ? PvpDarkGlassTheme.AccentCyan : PvpDarkGlassTheme.AccentRed;
        if (_settlementWinnerText != null)
        {
            _settlementWinnerText.text = isBlueWin ? ClientContentEvents.Labels.BlueWin : ClientContentEvents.Labels.RedWin;
            _settlementWinnerText.color = isBlueWin ? PvpDarkGlassTheme.TextBlueTeam : PvpDarkGlassTheme.TextRedTeam;
        }
        if (_settlementBlueScoreText != null)
            _settlementBlueScoreText.text = PvpHudFormattingLogic.IntToText(lobby.BlueKills.Value, _builder);
        if (_settlementRedScoreText != null)
            _settlementRedScoreText.text = PvpHudFormattingLogic.IntToText(lobby.RedKills.Value, _builder);
        if (_settlementReturnText == null) return;

        if (isUnavailable)
            _settlementReturnText.text = ClientContentEvents.Labels.ReturnFailure;
        else if (seconds > 0)
            _settlementReturnText.text = _builder.Clear().Append(seconds).Append(ClientContentEvents.Labels.ReturnCountdown).ToString();
        else
            _settlementReturnText.text = ClientContentEvents.Labels.Returning;
    }

    private void HandleKillFeedReceived(PvpKillFeedEvent evt)
    {
        if (NetworkManager.Singleton == null || evt.VictimClientId != NetworkManager.Singleton.LocalClientId)
            return;
        string killer = string.IsNullOrWhiteSpace(evt.KillerName.ToString()) ? ClientContentEvents.Labels.EnemyAgent : evt.KillerName.ToString();
        _builder.Clear().Append(ClientContentEvents.Labels.DefeatedBy).Append(killer).Append(" (").Append(WeaponLoadoutRules.WeaponName(evt.WeaponId));
        if (evt.IsHeadshot) _builder.Append(ClientContentEvents.Labels.HeadshotTag);
        _builder.Append(')');
        _cachedKillerSummary = _builder.ToString();
        if (_respawnRoot != null && _respawnRoot.activeSelf && _killerInfoText != null)
            _killerInfoText.text = _cachedKillerSummary;
    }
}
