using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>NGO NetworkManager 与 NetworkSceneManager 生命周期回调成对绑定器。</summary>
internal sealed class LobbyNetworkCallbackBinder
{
    private NetworkManager _boundNetworkManager;
    private NetworkSceneManager _clientSceneManager;
    private NetworkSceneManager _serverSceneManager;
    private bool _registered;

    public void EnsureCallbacks(
        LobbySessionStateStore state,
        Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> approval,
        Action<ulong> onConnected, Action<ulong> onDisconnected, Action onPreShutdown,
        NetworkSceneManager.OnEventCompletedDelegateHandler onLoadCompleted,
        NetworkSceneManager.SceneEventDelegate onClientSceneEvent)
    {
        NetworkManager net = NetworkManager.Singleton;
        if (net == null) return;
        if (!_registered)
        {
            _boundNetworkManager = net;
            net.ConnectionApprovalCallback = approval;
            net.OnClientConnectedCallback -= onConnected; net.OnClientConnectedCallback += onConnected;
            net.OnClientDisconnectCallback -= onDisconnected; net.OnClientDisconnectCallback += onDisconnected;
            net.OnPreShutdown -= onPreShutdown; net.OnPreShutdown += onPreShutdown;
            _registered = true;
        }
        if (net.SceneManager == null) return;
        if (net.IsServer && (state.IsDedicatedPvpServer || state.IsInLobby)) BindServerSceneEvents(net, onLoadCompleted);
        else if (!net.IsServer && state.IsDedicatedPvpSession && net.IsConnectedClient) BindClientSceneEvents(net, onClientSceneEvent);
    }

    public void BindServerSceneEvents(NetworkManager net, NetworkSceneManager.OnEventCompletedDelegateHandler onLoadCompleted)
    {
        if (_serverSceneManager != null) { _serverSceneManager.OnLoadEventCompleted -= onLoadCompleted; _serverSceneManager = null; }
        if (net != null && net.SceneManager != null)
        {
            _serverSceneManager = net.SceneManager;
            _serverSceneManager.OnLoadEventCompleted -= onLoadCompleted;
            _serverSceneManager.OnLoadEventCompleted += onLoadCompleted;
        }
    }

    public void BindClientSceneEvents(NetworkManager net, NetworkSceneManager.SceneEventDelegate onClientSceneEvent)
    {
        if (_clientSceneManager != null || net == null || net.SceneManager == null) return;
        _clientSceneManager = net.SceneManager;
        _clientSceneManager.OnSceneEvent -= onClientSceneEvent;
        _clientSceneManager.OnSceneEvent += onClientSceneEvent;
    }

    public void RemoveCallbacks(
        LobbySessionStateStore state,
        Action<NetworkManager.ConnectionApprovalRequest, NetworkManager.ConnectionApprovalResponse> approval,
        Action<ulong> onConnected, Action<ulong> onDisconnected, Action onPreShutdown, Action onServerStarted,
        NetworkSceneManager.OnEventCompletedDelegateHandler onLoadCompleted,
        NetworkSceneManager.SceneEventDelegate onClientSceneEvent)
    {
        if (_clientSceneManager != null) { _clientSceneManager.OnSceneEvent -= onClientSceneEvent; _clientSceneManager = null; }
        if (_serverSceneManager != null) { _serverSceneManager.OnLoadEventCompleted -= onLoadCompleted; _serverSceneManager = null; }
        state.IsClientPvpSceneLoading = false;

        NetworkManager net = !ReferenceEquals(_boundNetworkManager, null) ? _boundNetworkManager : NetworkManager.Singleton;
        _boundNetworkManager = null;
        if (ReferenceEquals(net, null)) { _registered = false; return; }
        net.OnServerStarted -= onServerStarted;
        if (net.SceneManager != null) net.SceneManager.OnLoadEventCompleted -= onLoadCompleted;
        if (!_registered) return;
        if (net.ConnectionApprovalCallback == approval) net.ConnectionApprovalCallback = null;
        net.OnClientConnectedCallback -= onConnected;
        net.OnClientDisconnectCallback -= onDisconnected;
        net.OnPreShutdown -= onPreShutdown;
        _registered = false;
    }
}

/// <summary>大厅运行期内核协调器：持有全部子服务实例并驱动 NGO 连接、断线、切场景与结算事件分发。</summary>
internal sealed class LobbyRuntimeCoordinator
{
    internal readonly LobbySessionStateStore State = new LobbySessionStateStore();
    internal readonly LobbyConnectionApprovalService Approval = new LobbyConnectionApprovalService();
    internal readonly DedicatedServerSessionHandler Server = new DedicatedServerSessionHandler();
    internal readonly DedicatedMatchPreparationService MatchPrep = new DedicatedMatchPreparationService();
    internal readonly LobbyClientSessionCoordinator Client = new LobbyClientSessionCoordinator();
    internal readonly LobbyLocalProfileSyncService ProfileSync = new LobbyLocalProfileSyncService();
    internal readonly PvpMatchSceneAndSpawnService SceneSpawn = new PvpMatchSceneAndSpawnService();
    internal readonly PvpCareerSettlementService Career = new PvpCareerSettlementService();
    internal readonly LobbyNetworkCallbackBinder Callbacks = new LobbyNetworkCallbackBinder();

    private LobbyManager _owner;
    private Action _refreshStatusCached;
    private Action _handleLobbyChangedCached;

    public void BindOwner(LobbyManager owner)
    {
        _owner = owner;
        if (_refreshStatusCached == null) _refreshStatusCached = () => State.RefreshDedicatedDiscoveryStatus(_owner);
        if (_handleLobbyChangedCached == null) _handleLobbyChangedCached = HandleCurrentLobbyChanged;
    }

    public void EnsureCallbacks() =>
        Callbacks.EnsureCallbacks(State, ApprovalCheck, OnClientConnected, OnClientDisconnected, OnPreShutdown, OnLoadEventCompleted, OnClientNetworkSceneEvent);

    public void RemoveCallbacks() =>
        Callbacks.RemoveCallbacks(State, ApprovalCheck, OnClientConnected, OnClientDisconnected, OnPreShutdown, OnDedicatedServerStarted, OnLoadEventCompleted, OnClientNetworkSceneEvent);

    public void OnDedicatedServerStarted()
    {
        NetworkManager net = NetworkManager.Singleton;
        if (net != null) { net.OnServerStarted -= OnDedicatedServerStarted; Callbacks.BindServerSceneEvents(net, OnLoadEventCompleted); }
        Server.OnServerStarted(_owner, State);
    }

    public void TickSettlement(float settlementDuration)
    {
        if (Career.TickServerSettlement(State, _owner.gameObject, _owner.GetGamePort(), settlementDuration))
            Server.ReturnCoordinator.RequestReturnToLobby(_owner, State, MatchPrep, _owner.RaiseLobbyChanged);
    }

    public void RegisterLobby(LobbyState lobby)
    {
        if (State.CurrentLobby == lobby) return;
        UnbindCurrentLobbyReference();
        State.CurrentLobby = lobby;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsClient)
        {
            State.IsConnecting = false;
            State.IsInLobby = true;
            State.ConnectionStatus = "已加入房间。";
        }
        if (lobby != null) lobby.OnChanged += _handleLobbyChangedCached;
        State.RefreshDedicatedDiscoveryStatus(_owner);
        _owner.RaiseLobbyChanged();
    }

    public void UnbindCurrentLobbyReference()
    {
        if (!ReferenceEquals(State.CurrentLobby, null))
        {
            if (_handleLobbyChangedCached != null) State.CurrentLobby.OnChanged -= _handleLobbyChangedCached;
            State.CurrentLobby = null;
        }
    }

    public bool ExecuteTryStartGame(int characterOptionCount, out string message)
    {
        if (State.CurrentLobby == null || !_owner.CanManageRoom) { message = "只有房主可以开始游戏"; return false; }
        if (!LobbyProtocolHelper.ValidateStartConditions(State, characterOptionCount, ProfileSync.IsSyncInProgress, false, out message))
            return false;
        if (State.IsDedicatedPvpSession && !_owner.IsHost)
        {
            State.CurrentLobby.RequestStartPvpGameServerRpc();
            message = "正在请求服务器开始游戏...";
            return true;
        }
        return SceneSpawn.TryStartGameOnServer(_owner, State, ProfileSync.IsSyncInProgress, false, out message);
    }

    private void ApprovalCheck(NetworkManager.ConnectionApprovalRequest req, NetworkManager.ConnectionApprovalResponse res) =>
        Approval.HandleApprovalCheck(_owner, State, _refreshStatusCached, req, res);

    private void OnClientNetworkSceneEvent(SceneEvent evt)
    {
        if (evt.SceneEventType == SceneEventType.Load && evt.SceneName == GameFlowScenes.PvpMatch)
            State.IsClientPvpSceneLoading = true;
    }

    private void OnPreShutdown()
    {
        NetworkManager net = NetworkManager.Singleton;
        if (net != null && !net.IsServer) Client.ReturnFlow.HandleClientPreShutdown(_owner, State, ProfileSync, net);
        RemoveCallbacks();
    }

    private void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
    {
        if (SceneSpawn.HandleServerLoadCompleted(_owner, State, Career, sceneName, timedOut))
            Server.ReturnCoordinator.CompleteLobbyReturn(_owner, State, MatchPrep, _owner.RaiseLobbyChanged);
    }

    private void HandleCurrentLobbyChanged()
    {
        ProfileSync.CheckLobbySnapshotDrift(_owner, State);
        State.RefreshDedicatedDiscoveryStatus(_owner);
        _owner.RaiseLobbyChanged();
    }

    private void OnClientConnected(ulong clientId)
    {
        NetworkManager net = NetworkManager.Singleton;
        if (net != null && !net.IsServer && clientId == net.LocalClientId)
        {
            State.IsConnecting = false;
            State.IsInLobby = true;
            State.ConnectionStatus = State.CurrentLobby != null ? "已加入房间。" : "已连接，正在同步房间…";
            if (State.IsDedicatedPvpSession) { ProfileSync.Bind(_owner, State); Callbacks.BindClientSceneEvents(net, OnClientNetworkSceneEvent); }
        }
        Server.HandleServerClientConnected(_owner, State, MatchPrep, clientId);
        _owner.RaiseLobbyChanged();
    }

    private void OnClientDisconnected(ulong clientId)
    {
        State.AuthenticatingClients.Remove(clientId);
        State.ClientProfiles.Remove(clientId);
        State.ProfileValidationRequests.Remove(clientId);
        NetworkManager net = NetworkManager.Singleton;
        if (net != null && !net.IsServer) State.ConnectionStatus = net.DisconnectReason;
        bool isServer = net != null && net.IsServer;
        State.PendingConnections.Remove(clientId);
        if (clientId == State.PendingDedicatedCreatorClientId) State.PendingDedicatedCreatorClientId = LobbyState.NoRoomOwner;

        if (isServer) Server.HandleServerClientDisconnected(_owner, State, MatchPrep, UnbindCurrentLobbyReference, _owner.RaiseLobbyChanged, clientId);
        else Client.ReturnFlow.HandleClientDisconnected(_owner, State, ProfileSync);
        if (isServer && State.IsDedicatedPvpServer) State.RefreshDedicatedDiscoveryStatus(_owner);
        _owner.RaiseLobbyChanged();
    }
}
