using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>专用服开局前全员配装核验与组队匹配会话启动协调服务。</summary>
internal sealed class DedicatedMatchPreparationService
{
    private static readonly WaitForSecondsRealtime RETRY_WAIT_ONE_SEC = new WaitForSecondsRealtime(1f);

    private readonly HashSet<ulong> _waitingClients = new HashSet<ulong>();
    private readonly HashSet<ulong> _participants = new HashSet<ulong>();
    private Coroutine _preparationRoutine;
    private Coroutine _matchedStartRoutine;
    private string _preparationError;
    private int _preparationId;
    private bool _abortingMatchedSession;

    internal int ActivePreparationId => _preparationId;
    internal bool IsWaitingOnClient(ulong clientId) => _waitingClients.Contains(clientId);
    internal void MarkClientPrepared(ulong clientId, int preparationId) { if (preparationId > 0 && preparationId == _preparationId) _waitingClients.Remove(clientId); }

    public void NotifyParticipantDisconnected(LobbySessionStateStore state, ulong clientId)
    {
        if (state.CurrentLobby != null && state.CurrentLobby.PvpIsPreparingMatch.Value && _participants.Contains(clientId))
            _preparationError = "有玩家离开房间，开局已取消。请确认成员和队伍后重新开始。";
    }

    public void StartMatchedSessionIfNeeded(LobbyManager owner, LobbySessionStateStore state, Action dissolveRoom)
    {
        if (_matchedStartRoutine == null)
            _matchedStartRoutine = owner.StartCoroutine(RunMatchedSessionStartup(owner, state, dissolveRoom));
    }

    public IEnumerator NotifyMatchedServer(int gamePort, string eventName, string matchId, Action<bool> completed = null)
    {
        string error = string.Empty;
        for (int i = 0; i < 3; i++)
        {
            yield return AccountClient.SendMatchServerEvent(matchId, gamePort, eventName, message => error = message);
            if (string.IsNullOrEmpty(error)) { completed?.Invoke(true); yield break; }
            yield return RETRY_WAIT_ONE_SEC;
        }
        Debug.LogWarning("[PVP Matchmaking] 对局状态同步失败：" + error);
        completed?.Invoke(false);
    }

    public void HandleStartGameRequest(
        LobbyManager owner, LobbySessionStateStore state, PvpMatchSceneAndSpawnService sceneService, ulong requesterClientId)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        LobbyState lobby = state.CurrentLobby;
        if (!state.IsDedicatedPvpServer || networkManager == null || !networkManager.IsServer ||
            lobby == null || !lobby.IsRoomOwner(requesterClientId))
            return;

        int charCount = owner.PvpPlayerPrefabResourcePaths != null ? owner.PvpPlayerPrefabResourcePaths.Count : 0;
        if (!LobbyProtocolHelper.ValidateStartConditions(state, charCount, owner.IsLocalPvpProfileSyncInProgress, false, out string error))
        {
            lobby.SendStartGameResult(requesterClientId, error);
            return;
        }
        if (_preparationRoutine != null)
        {
            lobby.SendStartGameResult(requesterClientId, "全员角色与配装正在验证，请稍候。");
            return;
        }

        int prepId = ++_preparationId;
        _preparationError = null;
        _waitingClients.Clear();
        _participants.Clear();
        foreach (LobbyPlayerData player in lobby.GetPlayers())
        {
            _waitingClients.Add(player.ClientId);
            _participants.Add(player.ClientId);
        }
        lobby.PvpIsPreparingMatch.Value = true;
        _preparationRoutine = owner.StartCoroutine(PrepareMatchProfilesRoutine(owner, state, sceneService, lobby, prepId, requesterClientId));
        lobby.SendStartGameResult(requesterClientId, "正在验证全员最新角色与配装…");
        lobby.PrepareMatchProfilesClientRpc(prepId);
    }

    public void HandlePreparationFailure(LobbySessionStateStore state, ulong clientId, int preparationId, string error)
    {
        if (!state.IsDedicatedPvpServer || state.CurrentLobby == null || !state.CurrentLobby.PvpIsPreparingMatch.Value ||
            preparationId != _preparationId || !_waitingClients.Contains(clientId))
            return;
        string detail = string.IsNullOrWhiteSpace(error) ? "账号或档案验证失败。" : error;
        if (detail.Length > 240) detail = detail.Substring(0, 240);
        _preparationError = "有玩家的角色与配装验证失败，开局已取消：" + detail;
    }

    private IEnumerator PrepareMatchProfilesRoutine(
        LobbyManager owner, LobbySessionStateStore state, PvpMatchSceneAndSpawnService sceneService,
        LobbyState lobby, int preparationId, ulong requesterClientId)
    {
        yield return null;
        float timeoutAt = Time.realtimeSinceStartup + 90f;
        try
        {
            while (state.CurrentLobby == lobby && lobby != null && lobby.IsSpawned && _waitingClients.Count > 0 &&
                   string.IsNullOrEmpty(_preparationError) && Time.realtimeSinceStartup < timeoutAt && !state.IsApplicationQuitting)
                yield return null;
            if (state.IsApplicationQuitting || state.CurrentLobby != lobby || lobby == null || !lobby.IsSpawned)
                yield break;

            string message = _preparationError;
            if (string.IsNullOrEmpty(message) && _waitingClients.Count > 0)
                message = "全员角色与配装验证超时，开局已取消。请重新登录或加入房间后重试。";
            if (string.IsNullOrEmpty(message) && lobby.IsMatchmaking)
            {
                bool confirmed = false;
                yield return NotifyMatchedServer(owner.GetGamePort(), "started", lobby.MatchedSessionId.Value.ToString(), ok => confirmed = ok);
                if (!confirmed) message = "匹配已取消或匹配服务不可用，请重新准备。";
            }
            if (string.IsNullOrEmpty(message))
                sceneService.TryStartGameOnServer(owner, state, owner.IsLocalPvpProfileSyncInProgress, true, out message);

            ulong recipient = lobby.IsRoomOwner(requesterClientId) ? requesterClientId : lobby.RoomOwnerClientId.Value;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.ConnectedClients.ContainsKey(recipient))
                lobby.SendStartGameResult(recipient, message);
        }
        finally
        {
            if (lobby != null && lobby.IsSpawned && !state.IsApplicationQuitting)
            {
                lobby.PvpIsPreparingMatch.Value = false;
                lobby.CancelMatchPreparationClientRpc(preparationId);
            }
            _waitingClients.Clear();
            _participants.Clear();
            _preparationRoutine = null;
        }
    }

    private IEnumerator RunMatchedSessionStartup(LobbyManager owner, LobbySessionStateStore state, Action dissolveRoom)
    {
        yield return null;
        string matchId = state.MatchedAdmission != null ? state.MatchedAdmission.matchId : string.Empty;
        bool started = false;
        try
        {
            float deadline = Time.unscaledTime + 50f;
            while (ShouldKeepWaitingForMatchedRoster(state, deadline)) yield return null;
            if (!IsMatchedRosterReady(state)) yield break;

            bool extended = false;
            yield return NotifyMatchedServer(owner.GetGamePort(), "connected", matchId, ok => extended = ok);
            if (!extended || state.CurrentLobby == null) yield break;

            owner.HandleDedicatedStartGameRequest(state.CurrentLobby.RoomOwnerClientId.Value);
            while (_preparationRoutine != null && !_abortingMatchedSession) yield return null;
            started = state.CurrentLobby != null && state.CurrentLobby.IsStarted.Value;
            if (started) yield return NotifyMatchedServer(owner.GetGamePort(), "started", matchId);
        }
        finally
        {
            _matchedStartRoutine = null;
            if (!started && !string.IsNullOrEmpty(matchId) && !state.IsApplicationQuitting && !_abortingMatchedSession)
                owner.StartCoroutine(AbortMatchedSessionRoutine(owner.GetGamePort(), matchId, dissolveRoom));
        }
    }

    private bool ShouldKeepWaitingForMatchedRoster(LobbySessionStateStore state, float deadline) =>
        !_abortingMatchedSession && state.CurrentLobby != null && state.MatchedAdmission != null &&
        state.CurrentLobby.PlayerCount < state.MatchedAdmission.roster.Length && Time.unscaledTime < deadline;

    private bool IsMatchedRosterReady(LobbySessionStateStore state) =>
        !_abortingMatchedSession && state.CurrentLobby != null && state.MatchedAdmission != null &&
        state.CurrentLobby.PlayerCount == state.MatchedAdmission.roster.Length;

    private IEnumerator AbortMatchedSessionRoutine(int gamePort, string matchId, Action dissolveRoom)
    {
        if (_abortingMatchedSession) yield break;
        _abortingMatchedSession = true;
        yield return NotifyMatchedServer(gamePort, "failed", matchId);
        dissolveRoom?.Invoke();
        _abortingMatchedSession = false;
    }
}

/// <summary>专用服房间内客户端配装票据核验器，校验账号一致性与修订号单调性。</summary>
internal static class DedicatedProfileRefreshVerifier
{
    public static void HandleRefreshRequest(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService,
        Action notifyLobbyChanged, ulong clientId, string gameTicket, int requestId, int preparationId)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        LobbyState lobby = state.CurrentLobby;
        if (!state.IsDedicatedPvpServer || networkManager == null || !networkManager.IsServer || lobby == null)
            return;

        string precheckError = ValidatePreconditions(state, prepService, networkManager, lobby, clientId, gameTicket, requestId, preparationId);
        if (precheckError != null)
        {
            lobby.SendProfileRefreshResult(clientId, requestId, precheckError);
            if (preparationId > 0) prepService.HandlePreparationFailure(state, clientId, preparationId, precheckError);
            return;
        }

        string expectedAccountId = state.ClientProfiles[clientId].accountId;
        state.ProfileValidationRequests[clientId] = requestId;
        owner.StartCoroutine(AccountClient.RedeemServerTicket(gameTicket, (profile, validationError) =>
            CompleteRedeem(owner, state, prepService, notifyLobbyChanged, networkManager, lobby, clientId, expectedAccountId, requestId, preparationId, profile, validationError)));
    }

    private static string ValidatePreconditions(
        LobbySessionStateStore state, DedicatedMatchPreparationService prepService,
        NetworkManager networkManager, LobbyState lobby, ulong clientId, string gameTicket, int requestId, int preparationId)
    {
        if (state.IsDedicatedRoomResetting || lobby.IsStarted.Value || SceneManager.GetActiveScene().name != GameFlowScenes.MultiplayerLobby)
            return "当前对局已开始或场景正在切换，请在大厅重新同步。";
        if (!networkManager.ConnectedClients.ContainsKey(clientId) || !state.ClientProfiles.ContainsKey(clientId) || lobby.GetPlayerCharacterIndex(clientId) == byte.MaxValue)
            return "房间身份不存在，请重新加入房间。";
        if (requestId <= 0 || string.IsNullOrEmpty(gameTicket) || gameTicket.Length > 512)
            return "无效的配装验证凭证。";
        if (state.ProfileValidationRequests.ContainsKey(clientId))
            return "服务器正在同步此玩家的配装，请稍候。";
        if (preparationId > 0 && (!lobby.PvpIsPreparingMatch.Value || preparationId != prepService.ActivePreparationId || !prepService.IsWaitingOnClient(clientId)))
            return "本次开局验证已取消，请在大厅重试。";
        return null;
    }

    private static void CompleteRedeem(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService,
        Action notifyLobbyChanged, NetworkManager networkManager, LobbyState lobby, ulong clientId,
        string expectedAccountId, int requestId, int preparationId, PlayerProfileData profile, string validationError)
    {
        if (owner == null || !state.ProfileValidationRequests.TryGetValue(clientId, out int pendingId) || pendingId != requestId)
            return;
        state.ProfileValidationRequests.Remove(clientId);
        if (state.CurrentLobby != lobby || !lobby.IsSpawned || !networkManager.ConnectedClients.ContainsKey(clientId) ||
            !state.ClientProfiles.TryGetValue(clientId, out PlayerProfileData previousProfile))
            return;

        string finalError = EvaluateRedeemed(state, prepService, lobby, clientId, expectedAccountId, preparationId, previousProfile, profile, validationError);
        lobby.SendProfileRefreshResult(clientId, requestId, finalError);
        if (!string.IsNullOrEmpty(finalError) && preparationId > 0)
            prepService.HandlePreparationFailure(state, clientId, preparationId, finalError);
        notifyLobbyChanged?.Invoke();
    }

    private static string EvaluateRedeemed(
        LobbySessionStateStore state, DedicatedMatchPreparationService prepService, LobbyState lobby,
        ulong clientId, string expectedAccountId, int preparationId,
        PlayerProfileData previousProfile, PlayerProfileData profile, string validationError)
    {
        if (profile == null) return string.IsNullOrEmpty(validationError) ? "服务器无法验证已保存的配装。" : validationError;
        if (!string.Equals(profile.accountId, expectedAccountId, StringComparison.Ordinal) ||
            !string.Equals(previousProfile.accountId, expectedAccountId, StringComparison.Ordinal))
            return "配装账号与入房账号不一致，请退出后重新加入。";
        if (state.IsDedicatedRoomResetting || lobby.IsStarted.Value || SceneManager.GetActiveScene().name != GameFlowScenes.MultiplayerLobby)
            return "对局状态已改变，请返回大厅后重试同步。";
        if (preparationId > 0 && (!lobby.PvpIsPreparingMatch.Value || preparationId != prepService.ActivePreparationId))
            return "本次开局验证已取消，请在大厅重试。";
        if (profile.revision < previousProfile.revision) return "配装档案已更新，请重新同步。";
        if (!lobby.UpdatePvpPlayerProfile(clientId, profile)) return "未找到当前房间中的玩家，请重新加入。";

        state.ClientProfiles[clientId] = profile;
        state.ClientNames[clientId] = profile.DisplayName;
        prepService.MarkClientPrepared(clientId, preparationId);
        return string.Empty;
    }
}
