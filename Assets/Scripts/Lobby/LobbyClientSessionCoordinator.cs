using System;
using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>客户端断线退房、等待 NGO 停机后安全回载大厅场景与对局 HUD 挂载协调器。</summary>
internal sealed class LobbyClientReturnCoordinator
{
    public void LeaveRoom(LobbyManager owner, LobbySessionStateStore state, LobbyLocalProfileSyncService profileSync)
    {
        if (state.IsDedicatedPvpServer) { Debug.LogWarning("[Dedicated PVP] 服务器进程不能通过玩家离开流程关闭"); return; }
        ReturnClientToLobbyIfNeeded(owner, state, "leave-request");
        state.Players.Clear();
        ResetLocalConnectionState(owner, state, profileSync, string.Empty);
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager != null && networkManager.IsListening) networkManager.Shutdown();
        state.ConnectionStatus = string.Empty;
        owner.RaiseLobbyChanged();
    }

    public void HandleClientDisconnected(LobbyManager owner, LobbySessionStateStore state, LobbyLocalProfileSyncService profileSync)
    {
        state.PvpDisconnectedDuringLoad |= state.IsClientPvpSceneLoading;
        ReturnClientToLobbyIfNeeded(owner, state, "client-disconnected");
        string fallback = string.IsNullOrWhiteSpace(state.ConnectionStatus) ? "连接已断开，请重新加入房间。" : state.ConnectionStatus;
        ResetLocalConnectionState(owner, state, profileSync, fallback);
    }

    public void HandleClientPreShutdown(LobbyManager owner, LobbySessionStateStore state, LobbyLocalProfileSyncService profileSync, NetworkManager networkManager)
    {
        state.PvpDisconnectedDuringLoad |= state.IsClientPvpSceneLoading;
        ReturnClientToLobbyIfNeeded(owner, state, "network-shutdown");
        string reason = networkManager.DisconnectReason;
        ResetLocalConnectionState(owner, state, profileSync, string.IsNullOrWhiteSpace(reason) ? "连接已断开，请重新加入房间。" : reason);
        owner.RaiseLobbyChanged();
    }

    public void OnLocalSceneLoaded(LobbyManager owner, LobbySessionStateStore state, Scene scene)
    {
        if (state.IsDedicatedPvpServer || DedicatedServerBootstrap.IsDedicatedServerProcess) return;
        if (scene.name == GameFlowScenes.MultiplayerLobby)
        {
            state.Players.Clear();
            state.PvpDisconnectedDuringLoad = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            owner.RaiseLobbyChanged();
            return;
        }
        if (scene.name == GameFlowScenes.PvpMatch && state.PvpDisconnectedDuringLoad)
        {
            state.PvpDisconnectedDuringLoad = false;
            ReturnClientToLobbyIfNeeded(owner, state, "disconnected-during-scene-load");
            return;
        }
        if (scene.name == GameFlowScenes.PvpMatch) state.IsClientPvpSceneLoading = false;
        if (scene.name != GameFlowScenes.PvpMatch || state.CurrentLobby == null || state.CurrentLobby.GameMode != LobbyGameMode.PVP)
            return;

        PvpGameHudUI.AttachTo(SceneHierarchyLookup.FindInScene(scene, "GamePanel"));
        PvpScoreboardUI.AttachTo(SceneHierarchyLookup.FindInScene(scene, "RecordPanel"), state.Players);
    }

    public void LogReturnState(LobbyManager owner, LobbySessionStateStore state, string stage)
    {
        NetworkManager net = NetworkManager.Singleton;
        Debug.Log("[PVP Exit] " + stage + " scene=" + SceneManager.GetActiveScene().name +
                  " dedicated=" + state.IsDedicatedPvpServer + " session=" + state.IsDedicatedPvpSession +
                  " returning=" + state.IsReturningToLobby + " active=" + owner.isActiveAndEnabled +
                  " listening=" + (net != null && net.IsListening) + " shutdown=" + (net != null && net.ShutdownInProgress));
    }

    private void ReturnClientToLobbyIfNeeded(LobbyManager owner, LobbySessionStateStore state, string source)
    {
        if (SceneManager.GetActiveScene().name == GameFlowScenes.PvpMatch && !state.IsApplicationQuitting)
            LogReturnState(owner, state, source);
        if (state.IsApplicationQuitting || state.IsReturningToLobby || state.IsDedicatedPvpServer ||
            SceneManager.GetActiveScene().name != GameFlowScenes.PvpMatch)
            return;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer) return;
        state.IsReturningToLobby = true;
        owner.StartCoroutine(ReturnClientToLobbyRoutine(owner, state));
    }

    private IEnumerator ReturnClientToLobbyRoutine(LobbyManager owner, LobbySessionStateStore state)
    {
        yield return WaitUntilNetworkStopped(owner, state);
        if (state.IsApplicationQuitting) yield break;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (!GameFlowScenes.TryValidateSceneAvailable(GameFlowScenes.MultiplayerLobby, out string message))
        {
            state.ConnectionStatus = message;
            Debug.LogError("[PVP Exit] " + message);
            state.IsReturningToLobby = false;
            owner.RaiseLobbyChanged();
            yield break;
        }
        if (SceneManager.GetActiveScene().name != GameFlowScenes.MultiplayerLobby)
        {
            LogReturnState(owner, state, "loading-" + GameFlowScenes.MultiplayerLobby);
            yield return SceneManager.LoadSceneAsync(GameFlowScenes.MultiplayerLobby, LoadSceneMode.Single);
        }
        state.IsReturningToLobby = false;
        LogReturnState(owner, state, "return-complete");
        owner.RaiseLobbyChanged();
    }

    private IEnumerator WaitUntilNetworkStopped(LobbyManager owner, LobbySessionStateStore state)
    {
        yield return null;
        float nextDiagnostic = Time.realtimeSinceStartup + 2f;
        while (!state.IsApplicationQuitting && NetworkManager.Singleton != null &&
               (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.ShutdownInProgress))
        {
            if (Time.realtimeSinceStartup >= nextDiagnostic)
            {
                LogReturnState(owner, state, "waiting-for-network-shutdown");
                nextDiagnostic = Time.realtimeSinceStartup + 2f;
            }
            yield return null;
        }
    }

    private static void ResetLocalConnectionState(
        LobbyManager owner, LobbySessionStateStore state, LobbyLocalProfileSyncService profileSync, string status)
    {
        profileSync.Unbind(owner);
        state.ConnectionAttempt++;
        state.RequestingTicket = false;
        state.IsConnecting = false;
        state.IsInLobby = false;
        state.IsDedicatedPvpSession = false;
        state.ConnectionStatus = status;
        owner.UnbindCurrentLobbyReference();
        state.ResetSessionCollections();
    }
}

/// <summary>客户端专用服房间查询、账号票据请求与 NGO 客户端入房连接协调器。</summary>
internal sealed class LobbyClientSessionCoordinator
{
    internal readonly LobbyClientReturnCoordinator ReturnFlow = new LobbyClientReturnCoordinator();

    public bool StartDiscovery(LobbyManager owner, out string message)
    {
        message = string.Empty;
        if (owner.Discovery == null) { message = "未找到房间发现组件"; return false; }
        string address = owner.NormalizeDedicatedServerAddress();
        if (string.IsNullOrEmpty(address)) { message = "尚未配置 PVP 专用服务器地址"; return false; }
        if (!owner.Discovery.StartDedicatedPvpDiscovery(address, owner.GetDedicatedServerPort(), owner.DedicatedPvpRoomCount))
        {
            message = "无法启动 PVP 房间查询";
            return false;
        }
        message = "正在查询 PVP 服务器 ";
        return true;
    }

    public bool TryCreateRoom(
        LobbyManager owner, LobbySessionStateStore state, LobbyLocalProfileSyncService profileSync,
        UnityTransport transport, Action ensureCallbacks, string roomName, out string message)
    {
        if (owner.Discovery == null || !owner.Discovery.TryGetIdleDedicatedPvpServer(out LanDiscovery.RoomEntry server))
        {
            message = owner.Discovery != null && owner.Discovery.DedicatedPvpServerCount > 0
                ? "所有 PVP 房间槽位都已被占用"
                : "尚未发现可用的 PVP 服务器，请先刷新房间列表";
            return false;
        }
        return TryCreateRoomOnServer(owner, state, profileSync, transport, ensureCallbacks, roomName, server, out message);
    }

    public bool TryCreateRoomOnServer(
        LobbyManager owner, LobbySessionStateStore state, LobbyLocalProfileSyncService profileSync,
        UnityTransport transport, Action ensureCallbacks, string roomName, LanDiscovery.RoomEntry server, out string message, CustomRoomRules? rules = null, string password = null)
    {
        if (!LobbyProtocolHelper.ValidateDedicatedServerEntry(server, true, out message)) return false;
        string normalized = string.IsNullOrWhiteSpace(roomName) ? "PVP公开房间" : roomName.Trim();
        if (normalized.Length > 32) normalized = normalized.Substring(0, 32);
        return TryConnect(owner, state, profileSync, transport, ensureCallbacks,
            LobbyConnectionOperation.CreateDedicatedPvp, normalized, server.hostEndPoint.Address.ToString(), server.gamePort, out message,
            new RoomTicketRequest { password = password }, rules ?? CustomRoomRules.Default);
    }

    public bool TryJoinAnyRoom(
        LobbyManager owner, LobbySessionStateStore state, LobbyLocalProfileSyncService profileSync,
        UnityTransport transport, Action ensureCallbacks, out string message)
    {
        owner.Discovery?.RefreshRoomList();
        if (owner.Discovery != null)
        {
            foreach (LanDiscovery.RoomEntry room in owner.Discovery.Rooms)
            {
                if (room.isDedicatedPvp && room.hasRoom && !room.isStarted && room.currentPlayers < room.maxPlayers)
                    return TryJoinRoom(owner, state, profileSync, transport, ensureCallbacks, room, out message);
            }
        }
        message = "请先从房间列表选择一个可加入的 PVP 房间";
        return false;
    }

    public bool TryJoinRoom(
        LobbyManager owner, LobbySessionStateStore state, LobbyLocalProfileSyncService profileSync,
        UnityTransport transport, Action ensureCallbacks, LanDiscovery.RoomEntry room, out string message, string password = null, string inviter = null)
    {
        if (!LobbyProtocolHelper.ValidateDedicatedServerEntry(room, false, out message)) return false;
        return TryConnect(owner, state, profileSync, transport, ensureCallbacks,
            LobbyConnectionOperation.JoinDedicatedPvp, string.Empty, room.hostEndPoint.Address.ToString(), room.gamePort, out message,
            new RoomTicketRequest { code = room.code, password = password, inviter = inviter });
    }

    public bool TryConnect(
        LobbyManager owner, LobbySessionStateStore state, LobbyLocalProfileSyncService profileSync,
        UnityTransport transport, Action ensureCallbacks,
        LobbyConnectionOperation operation, string roomName, string serverAddress, int serverPort, out string message,
        RoomTicketRequest roomRequest = null, CustomRoomRules rules = default)
    {
        if (!ValidateConnectPreconditions(state, transport, serverAddress, out AccountClient account, out NetworkManager net, out message))
            return false;

        ushort port = (ushort)Mathf.Clamp(serverPort, 1, ushort.MaxValue);
        ensureCallbacks?.Invoke();
        state.ResetSessionCollections();
        state.IsDedicatedPvpServer = false;
        state.IsDedicatedPvpSession = true;
        state.PvpDisconnectedDuringLoad = false;
        profileSync.SetSessionAccountId(account.Profile.accountId);

        transport.SetConnectionData(serverAddress.Trim(), port);
        LobbyProtocolHelper.ConfigureNetworkForLobby(net, true);
        int attempt = ++state.ConnectionAttempt;
        state.RequestingTicket = true;
        state.IsConnecting = true;
        state.ConnectionStatus = message = "正在验证账号并连接 PVP 房间…";

        void Connect(string ticket, string error) =>
            CompleteTicketAndStartClient(owner, state, net, attempt, operation, roomName, ticket, error, rules);
        if (operation == LobbyConnectionOperation.JoinMatchedPvp) account.RequestMatchedGameTicket(Connect);
        else account.RequestRoomTicket(roomRequest, Connect);
        message = state.ConnectionStatus;
        return state.IsConnecting || state.IsInLobby;
    }

    private static bool ValidateConnectPreconditions(
        LobbySessionStateStore state, UnityTransport transport, string serverAddress,
        out AccountClient account, out NetworkManager networkManager, out string message)
    {
        account = null; networkManager = null;
        if (!GameFlowScenes.TryValidateSceneAvailable(GameFlowScenes.MultiplayerLobby, out message)) return false;
        account = AccountClient.EnsureInstance();
        if (!account.IsAuthenticated) { message = "请先在角色页面登录账号。"; return false; }
        if (state.IsConnecting || state.RequestingTicket) { message = "正在验证账号并连接，请稍候。"; return false; }
        if (account.IsBusy) { message = "账号正在同步，请稍候再加入房间。"; return false; }
        networkManager = NetworkManager.Singleton;
        if (networkManager == null) { message = "NetworkManager 尚未就绪"; return false; }
        if (networkManager.IsListening) { message = "当前已经在一个联机房间中"; return false; }
        if (transport == null) { message = "未找到 UnityTransport"; return false; }
        if (string.IsNullOrWhiteSpace(serverAddress)) { message = "尚未配置 PVP 专用服务器地址"; return false; }
        return true;
    }

    private static void CompleteTicketAndStartClient(
        LobbyManager owner, LobbySessionStateStore state, NetworkManager net, int attempt,
        LobbyConnectionOperation operation, string roomName, string ticket, string error, CustomRoomRules rules)
    {
        if (owner == null || attempt != state.ConnectionAttempt) return;
        state.RequestingTicket = false;
        if (string.IsNullOrEmpty(ticket) || net == null || net.IsListening || net.ShutdownInProgress)
        {
            state.IsConnecting = false;
            state.IsDedicatedPvpSession = false;
            state.ConnectionStatus = ResolveTicketFailureReason(ticket, error);
            owner.RaiseLobbyChanged();
            return;
        }
        net.NetworkConfig.ConnectionData = LobbyProtocolHelper.EncodePayload(owner.PlayerName, LobbyGameMode.PVP, operation, roomName, ticket, rules);
        if (!net.StartClient())
        {
            state.IsConnecting = false;
            state.IsDedicatedPvpSession = false;
            state.ConnectionStatus = ClientContentEvents.Labels.ConnectionFailure;
        }
        else
        {
            state.IsInLobby = true;
            owner.StopDedicatedPvpRoomDiscovery();
            state.ConnectionStatus = "正在连接 PVP 房间…";
        }
        owner.RaiseLobbyChanged();
    }

    private static string ResolveTicketFailureReason(string ticket, string error)
    {
        if (!string.IsNullOrEmpty(ticket)) return "网络状态已改变，请重新加入房间。";
        return string.IsNullOrEmpty(error) ? "账号验证失败，请重新登录。" : error;
    }
}
