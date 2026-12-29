using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>匹配成功后从 HTTP 队伍状态向 NGO 专用对战服切换与超时回退跟踪器。</summary>
internal sealed class PartyMatchHandoffTracker
{
    private const float MATCH_CONNECT_TIMEOUT_SECONDS = 3f;

    private string _attemptedMatchId;
    private float _connectionStartedAt;
    private bool _matchWasStarted;

    /// <summary>账号切换或登出时清空历史匹配连接状态，无外部副作用。</summary>
    public void Reset()
    {
        _attemptedMatchId = null;
        _connectionStartedAt = 0f;
        _matchWasStarted = false;
    }

    /// <summary>根据最新队伍匹配信息推进专用服连接或回退释放，由队伍轮询完成后调用。</summary>
    public void FollowMatch(
        PartyData currentParty,
        bool isClientBusy,
        Action onReportFail,
        Action<string> onConnectionRejected)
    {
        LobbyManager lobby = LobbyManager.Instance;
        if (lobby == null) return;
        if (lobby.CurrentLobby != null && lobby.CurrentLobby.IsMatchmaking && lobby.CurrentLobby.IsStarted.Value)
            _matchWasStarted = true;

        if (currentParty == null || currentParty.match == null)
        {
            CleanupCompletedMatch(lobby);
            return;
        }
        if (_attemptedMatchId == currentParty.match.matchId)
        {
            CheckPendingTimeout(lobby, isClientBusy, onReportFail);
            return;
        }

        AccountClient account = AccountClient.EnsureInstance();
        if (account.IsBusy || lobby.IsConnecting || lobby.IsInLobby) return;
        BeginConnection(lobby, currentParty.match, onReportFail, onConnectionRejected);
    }

    private void CleanupCompletedMatch(LobbyManager lobby)
    {
        bool canRelease = _attemptedMatchId != null &&
                          SceneManager.GetActiveScene().name != GameFlowScenes.PvpMatch &&
                          !lobby.IsReturningToLobby &&
                          (lobby.CurrentLobby == null || !lobby.CurrentLobby.IsStarted.Value);
        if (!canRelease) return;
        if (lobby.IsInLobby || lobby.IsConnecting) lobby.LeaveRoom();
        Reset();
    }

    private void CheckPendingTimeout(LobbyManager lobby, bool isClientBusy, Action onReportFail)
    {
        bool hasTimedOut = !_matchWasStarted && !lobby.IsConnecting && !lobby.IsInLobby &&
                           Time.unscaledTime - _connectionStartedAt > MATCH_CONNECT_TIMEOUT_SECONDS && !isClientBusy;
        if (hasTimedOut) onReportFail?.Invoke();
    }

    private void BeginConnection(
        LobbyManager lobby,
        PartyMatchData match,
        Action onReportFail,
        Action<string> onConnectionRejected)
    {
        _attemptedMatchId = match.matchId;
        _connectionStartedAt = Time.unscaledTime;
        _matchWasStarted = false;
        string address = string.IsNullOrWhiteSpace(match.serverAddress)
            ? lobby.DedicatedServerAddress
            : match.serverAddress;
        if (!lobby.TryJoinMatchedPvp(address, match.serverPort, out string errorMessage))
        {
            onConnectionRejected?.Invoke(errorMessage);
            onReportFail?.Invoke();
        }
    }
}
