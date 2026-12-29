using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>客户端房间内已保存外观与武器配装增量同步代理，不替换入房时的认证账号身份。</summary>
internal sealed class LobbyLocalProfileSyncService
{
    private AccountClient _profileAccount;
    private Action<PlayerProfileData> _profileChangedHandler;
    private LobbyManager _boundOwner;
    private LobbySessionStateStore _boundState;
    private Coroutine _refreshRoutine;
    private string _localPvpAccountId;
    private int _requestId;
    private int _localStartPreparationId;
    private bool _refreshRequested;
    private bool _validationPending;

    public bool IsSyncInProgress => _refreshRoutine != null || _validationPending;

    public void SetSessionAccountId(string accountId) => _localPvpAccountId = accountId;

    public void Bind(LobbyManager owner, LobbySessionStateStore state)
    {
        if (_profileAccount != null || state.IsDedicatedPvpServer) return;
        _boundOwner = owner;
        _boundState = state;
        _profileAccount = AccountClient.EnsureInstance();
        if (_profileChangedHandler == null) _profileChangedHandler = OnAccountProfileChanged;
        _profileAccount.ProfileChanged += _profileChangedHandler;
    }

    public void Unbind(LobbyManager owner)
    {
        if (!ReferenceEquals(_profileAccount, null) && _profileChangedHandler != null)
            _profileAccount.ProfileChanged -= _profileChangedHandler;
        _profileAccount = null;
        _localPvpAccountId = null;
        _refreshRequested = false;
        _validationPending = false;
        _localStartPreparationId = 0;
        _requestId++;
        if (_refreshRoutine != null && owner != null) owner.StopCoroutine(_refreshRoutine);
        _refreshRoutine = null;
    }

    private void RefreshProfile(LobbyManager owner, LobbySessionStateStore state)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (state.IsDedicatedPvpServer || !state.IsDedicatedPvpSession || networkManager == null ||
            !networkManager.IsConnectedClient || state.CurrentLobby == null || state.CurrentLobby.IsStarted.Value ||
            SceneManager.GetActiveScene().name != GameFlowScenes.MultiplayerLobby || state.CurrentLobby.PvpIsPreparingMatch.Value)
            return;
        _refreshRequested = true;
        if (_refreshRoutine == null)
            _refreshRoutine = owner.StartCoroutine(RunRefreshRoutine(owner, state));
    }

    public void PrepareMatchProfile(LobbyManager owner, LobbySessionStateStore state, int preparationId)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (state.IsDedicatedPvpServer || preparationId <= 0 || networkManager == null ||
            !networkManager.IsConnectedClient || state.CurrentLobby == null || state.CurrentLobby.IsStarted.Value)
            return;
        _localStartPreparationId = preparationId;
        _refreshRequested = true;
        if (_refreshRoutine == null)
            _refreshRoutine = owner.StartCoroutine(RunRefreshRoutine(owner, state));
    }

    public void CancelMatchPreparation(int preparationId)
    {
        if (preparationId == _localStartPreparationId) _localStartPreparationId = 0;
    }

    public void CompleteRefresh(LobbySessionStateStore state, Action notifyChanged, int requestId, string error)
    {
        if (requestId != _requestId || !_validationPending) return;
        _validationPending = false;
        state.ConnectionStatus = string.IsNullOrEmpty(error) ? "角色与配装已同步到当前房间。" : error;
        notifyChanged?.Invoke();
    }

    public void CheckLobbySnapshotDrift(LobbyManager owner, LobbySessionStateStore state)
    {
        if (state.IsDedicatedPvpServer || state.CurrentLobby == null || state.CurrentLobby.GameMode != LobbyGameMode.PVP ||
            state.CurrentLobby.IsStarted.Value || _profileAccount == null || !_profileAccount.IsAuthenticated ||
            !string.Equals(_profileAccount.Profile.accountId, _localPvpAccountId, StringComparison.Ordinal))
            return;

        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null) return;
        CharacterAppearanceData localApp = _profileAccount.Profile.appearance.Sanitized();
        PvpLoadoutData localLoadout = _profileAccount.Profile.loadout.Sanitized();
        foreach (LobbyPlayerData player in state.CurrentLobby.GetPlayers())
        {
            if (player.ClientId != networkManager.LocalClientId) continue;
            if (!player.Appearance.Equals(localApp) || !player.Loadout.Equals(localLoadout))
                RefreshProfile(owner, state);
            break;
        }
    }

    private void OnAccountProfileChanged(PlayerProfileData profile)
    {
        if (_boundOwner == null || _boundState == null) return;
        if (profile == null || !string.Equals(profile.accountId, _localPvpAccountId, StringComparison.Ordinal))
        {
            _boundState.ConnectionStatus = "房间身份仍是入房账号。请退出房间后再使用另一个账号加入。";
            _boundOwner.RaiseLobbyChanged();
            return;
        }
        if (_boundState.CurrentLobby != null && !_boundState.CurrentLobby.IsStarted.Value)
            RefreshProfile(_boundOwner, _boundState);
    }

    private IEnumerator RunRefreshRoutine(LobbyManager owner, LobbySessionStateStore state)
    {
        yield return null;
        try
        {
            while (_refreshRequested)
            {
                _refreshRequested = false;
                while (_profileAccount != null && _profileAccount.IsBusy) yield return null;
                if (!ValidateSessionStillEligible(owner, state)) yield break;
                yield return ExecuteSingleTicketSync(owner, state);
            }
        }
        finally
        {
            _validationPending = false;
            _refreshRoutine = null;
            owner.RaiseLobbyChanged();
        }
    }

    private bool ValidateSessionStillEligible(LobbyManager owner, LobbySessionStateStore state)
    {
        LobbyState lobby = state.CurrentLobby;
        if (_profileAccount == null || !_profileAccount.IsAuthenticated ||
            !string.Equals(_profileAccount.Profile.accountId, _localPvpAccountId, StringComparison.Ordinal))
        {
            state.ConnectionStatus = "请使用入房时的账号同步配装；换账号需要先退出房间。";
            if (_localStartPreparationId > 0 && lobby != null && lobby.IsSpawned)
                lobby.FailMatchPreparationServerRpc(_localStartPreparationId, state.ConnectionStatus);
            owner.RaiseLobbyChanged();
            return false;
        }
        NetworkManager net = NetworkManager.Singleton;
        return net != null && net.IsConnectedClient && lobby != null && lobby.IsSpawned &&
               !lobby.IsStarted.Value && SceneManager.GetActiveScene().name == GameFlowScenes.MultiplayerLobby;
    }

    private IEnumerator ExecuteSingleTicketSync(LobbyManager owner, LobbySessionStateStore state)
    {
        LobbyState lobby = state.CurrentLobby;
        int requestId = ++_requestId, prepId = _localStartPreparationId, attempt = state.ConnectionAttempt;
        _refreshRequested = false;
        string ticket = null, ticketError = null;
        bool finished = false;
        state.ConnectionStatus = "正在同步已保存的角色与配装…";
        owner.RaiseLobbyChanged();
        _profileAccount.RequestGameTicket((val, err) => { if (owner != null && attempt == state.ConnectionAttempt && requestId == _requestId) { ticket = val; ticketError = err; finished = true; } });
        while (!finished) yield return null;
        if (string.IsNullOrEmpty(ticket)) { ReportSyncFailure(owner, state, lobby, prepId, string.IsNullOrEmpty(ticketError) ? "配装同步失败，请重新登录后重试。" : ticketError); yield break; }
        if (state.CurrentLobby != lobby || !lobby.IsSpawned || lobby.IsStarted.Value || (prepId > 0 && prepId != _localStartPreparationId))
            yield break;

        _validationPending = true;
        lobby.RequestRefreshProfileServerRpc(ticket, requestId, prepId);
        float timeoutAt = Time.realtimeSinceStartup + 60f;
        while (_validationPending && Time.realtimeSinceStartup < timeoutAt) yield return null;
        if (_validationPending) { _validationPending = false; ReportSyncFailure(owner, state, lobby, prepId, "服务器同步配装超时，请重试或重新加入房间。"); }
    }

    private static void ReportSyncFailure(LobbyManager owner, LobbySessionStateStore state, LobbyState lobby, int prepId, string reason)
    {
        state.ConnectionStatus = reason;
        if (prepId > 0 && lobby != null && lobby.IsSpawned) lobby.FailMatchPreparationServerRpc(prepId, reason);
        owner.RaiseLobbyChanged();
    }
}
