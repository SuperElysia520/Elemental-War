using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>专用服赛后回厅、房间解散与槽位清空协调器。</summary>
internal sealed class DedicatedServerReturnCoordinator
{
    private static readonly WaitForSecondsRealtime SCENE_POLL_WAIT = new WaitForSecondsRealtime(0.2f);
    private Coroutine _returnRoutine;

    public void DissolveDedicatedRoom(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService,
        Action unbindCurrentLobby, Action notifyLobbyChanged)
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network == null || !network.IsServer) return;
        state.IsDedicatedRoomResetting = true;
        if (state.CurrentLobby != null) state.CurrentLobby.SetRoomOwner(LobbyState.NoRoomOwner);
        List<ulong> clients = new List<ulong>(network.ConnectedClientsIds);
        for (int i = 0; i < clients.Count; i++)
        {
            ulong clientId = clients[i];
            if (clientId != NetworkManager.ServerClientId && network.ConnectedClients.ContainsKey(clientId))
                network.DisconnectClient(clientId, "队伍或房间已解散，请返回大厅重新组队。");
        }
        if (state.CurrentLobby != null)
            ResetDedicatedPvpRoom(owner, state, prepService, unbindCurrentLobby, notifyLobbyChanged);
    }

    public void ResetDedicatedPvpRoom(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService,
        Action unbindCurrentLobby, Action notifyLobbyChanged)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (!state.IsDedicatedPvpServer || networkManager == null || !networkManager.IsServer) return;
        LobbyState lobby = state.CurrentLobby;
        if (state.MatchedAdmission != null)
            owner.StartCoroutine(prepService.NotifyMatchedServer(owner.GetGamePort(), "failed", state.MatchedAdmission.matchId));
        if (lobby != null)
        {
            unbindCurrentLobby?.Invoke();
            if (lobby.NetworkObject != null && lobby.NetworkObject.IsSpawned) lobby.NetworkObject.Despawn(true);
            else UnityEngine.Object.Destroy(lobby.gameObject);
        }
        state.ResetSessionCollections();
        state.MatchedAdmission = null;
        state.PendingDedicatedCreatorClientId = LobbyState.NoRoomOwner;
        state.IsInLobby = false;
        RequestReturnToLobby(owner, state, prepService, notifyLobbyChanged);
        state.RefreshDedicatedDiscoveryStatus(owner);
        Debug.Log("[Dedicated PVP] 房间已清空，服务器恢复为空闲状态");
        notifyLobbyChanged?.Invoke();
    }

    public void RequestReturnToLobby(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService, Action notifyLobbyChanged)
    {
        state.IsDedicatedRoomResetting = true;
        state.RefreshDedicatedDiscoveryStatus(owner);
        if (_returnRoutine == null && !state.DedicatedLobbyReturnLoadPending)
            _returnRoutine = owner.StartCoroutine(ReturnServerToLobbyRoutine(owner, state, prepService, notifyLobbyChanged));
    }

    public void CompleteLobbyReturn(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService, Action notifyLobbyChanged)
    {
        state.DedicatedLobbyReturnLoadPending = false;
        state.IsPvpMatchLoading = false;
        state.IsPvpMatchReturning = false;
        state.IsDedicatedRoomResetting = false;
        if (state.CurrentLobby != null && state.CurrentLobby.IsSpawned)
            state.CurrentLobby.ResetPvpMatchForLobby();
        if (state.CurrentLobby != null && state.CurrentLobby.IsMatchmaking && state.MatchedAdmission != null)
            owner.StartCoroutine(prepService.NotifyMatchedServer(owner.GetGamePort(), "completed", state.MatchedAdmission.matchId));
        state.RefreshDedicatedDiscoveryStatus(owner);
        notifyLobbyChanged?.Invoke();
        Debug.Log("[Dedicated PVP] GameLobby 已就绪，保留房间=" + (state.CurrentLobby != null));
    }

    private IEnumerator ReturnServerToLobbyRoutine(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService, Action notifyLobbyChanged)
    {
        yield return null;
        try
        {
            NetworkManager net = NetworkManager.Singleton;
            while (state.IsPvpMatchLoading && net != null && net.IsServer && net.IsListening && !state.IsApplicationQuitting)
                yield return null;
            if (net == null || !net.IsServer || !net.IsListening || state.IsApplicationQuitting) yield break;
            if (!GameFlowScenes.TryValidateSceneAvailable(GameFlowScenes.MultiplayerLobby, out string message) || net.SceneManager == null)
            {
                Debug.LogError("[Dedicated PVP] " + (string.IsNullOrEmpty(message) ? "网络场景管理器未就绪，无法返回 GameLobby。" : message));
                state.CurrentLobby?.MarkPvpReturnUnavailable();
                yield break;
            }
            if (SceneManager.GetActiveScene().name == GameFlowScenes.MultiplayerLobby)
            {
                CompleteLobbyReturn(owner, state, prepService, notifyLobbyChanged);
                yield break;
            }
            PvpMatchSceneAndSpawnService.DespawnPvpMatchPlayers(net);
            while (!state.IsApplicationQuitting && net.IsServer && net.IsListening)
            {
                SceneEventProgressStatus status = net.SceneManager.LoadScene(GameFlowScenes.MultiplayerLobby, LoadSceneMode.Single);
                if (status == SceneEventProgressStatus.Started)
                {
                    state.DedicatedLobbyReturnLoadPending = true;
                    Debug.Log("[Dedicated PVP] 正在返回 GameLobby，保留房间=" + (state.CurrentLobby != null));
                    yield break;
                }
                if (status != SceneEventProgressStatus.SceneEventInProgress)
                {
                    Debug.LogError("[Dedicated PVP] 返回 GameLobby 失败：" + status);
                    state.CurrentLobby?.MarkPvpReturnUnavailable();
                    yield break;
                }
                yield return SCENE_POLL_WAIT;
            }
        }
        finally { _returnRoutine = null; }
    }
}

/// <summary>专用服进程启动、LobbyState 生成与客户端进出归属权管理处理器。</summary>
internal sealed class DedicatedServerSessionHandler
{
    internal readonly DedicatedServerReturnCoordinator ReturnCoordinator = new DedicatedServerReturnCoordinator();

    public bool StartServer(
        LobbyManager owner, LobbySessionStateStore state, UnityTransport transport,
        Action ensureCallbacks, Action onServerStarted, int portOverride)
    {
        if (SceneManager.GetActiveScene().name != GameFlowScenes.MultiplayerLobby ||
            !GameFlowScenes.TryValidateSceneAvailable(GameFlowScenes.MultiplayerLobby, out _))
        {
            Debug.LogError("[Dedicated PVP] 必须先载入已制作且加入 Build Settings 的 GameLobby 场景，再启动服务器。");
            return false;
        }
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || networkManager.IsListening) return false;
        if (transport == null) { Debug.LogError("[Dedicated PVP] 未找到 UnityTransport"); return false; }

        int requestedPort = portOverride > 0 ? portOverride : owner.DedicatedServerPort;
        ushort port = (ushort)Mathf.Clamp(requestedPort, 1, ushort.MaxValue - LanDiscovery.DedicatedDiscoveryPortOffset);
        ensureCallbacks?.Invoke();
        state.ResetSessionCollections();
        state.IsDedicatedPvpServer = true;
        state.IsDedicatedPvpSession = true;
        state.IsInLobby = false;
        state.IsDedicatedRoomResetting = false;
        state.PendingDedicatedCreatorClientId = LobbyState.NoRoomOwner;
        owner.Discovery?.StopDedicatedPvpDiscovery();

        transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
        LobbyProtocolHelper.ConfigureNetworkForLobby(networkManager, true);
        networkManager.OnServerStarted -= onServerStarted;
        networkManager.OnServerStarted += onServerStarted;
        if (!networkManager.StartServer())
        {
            networkManager.OnServerStarted -= onServerStarted;
            state.IsDedicatedPvpServer = false;
            state.IsDedicatedPvpSession = false;
            Debug.LogError("[Dedicated PVP] StartServer 返回 false");
            return false;
        }
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
        return true;
    }

    public void OnServerStarted(LobbyManager owner, LobbySessionStateStore state)
    {
        if (owner.Discovery != null)
        {
            owner.Discovery.StartDedicatedPvpResponder(owner.GetGamePort(), Mathf.Max(2, owner.PvpMaxPlayers));
            state.RefreshDedicatedDiscoveryStatus(owner);
        }
        Debug.Log("[Dedicated PVP] 服务器已启动，版本 " + Application.version + "，监听 0.0.0.0:" + owner.GetGamePort() + "，等待玩家创建房间");
    }

    public void HandleServerClientConnected(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService, ulong clientId)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || !networkManager.IsServer ||
            !state.PendingConnections.TryGetValue(clientId, out LobbyConnectionPayload payload))
            return;

        state.PendingConnections.Remove(clientId);
        LobbyConnectionOperation operation = (LobbyConnectionOperation)payload.operation;
        bool shouldCreateRoom = state.IsDedicatedPvpServer &&
                                (operation == LobbyConnectionOperation.CreateDedicatedPvp ||
                                 (operation == LobbyConnectionOperation.JoinMatchedPvp && state.CurrentLobby == null));
        if (shouldCreateRoom && !TryCreateLobbyForCreator(owner, state, networkManager, clientId, payload))
            return;
        if (state.CurrentLobby == null) { networkManager.DisconnectClient(clientId, "房间状态不存在"); return; }
        if (state.IsDedicatedPvpServer && (state.CurrentLobby.IsStarted.Value || state.CurrentLobby.PvpIsPreparingMatch.Value))
        {
            networkManager.DisconnectClient(clientId, "对局已经开始，请等待下一局");
            return;
        }
        RegisterConnectedPvpPlayer(owner, state, prepService, clientId, payload, operation);
    }

    public void HandleServerClientDisconnected(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService,
        Action unbindCurrentLobby, Action notifyLobbyChanged, ulong clientId)
    {
        if (state.CurrentLobby == null || !state.CurrentLobby.IsSpawned) return;
        prepService.NotifyParticipantDisconnected(state, clientId);
        bool wasRoomOwner = state.CurrentLobby.IsRoomOwner(clientId);
        state.ClientNames.Remove(clientId);
        state.JoinOrder.Remove(clientId);
        state.CurrentLobby.RemovePvpPlayer(clientId);

        if (!state.IsDedicatedPvpServer || state.CurrentLobby.GameMode != LobbyGameMode.PVP) return;
        if (state.CurrentLobby.PlayerCount == 0 && state.PendingConnections.Count == 0)
            ReturnCoordinator.ResetDedicatedPvpRoom(owner, state, prepService, unbindCurrentLobby, notifyLobbyChanged);
        else if (wasRoomOwner)
            state.CurrentLobby.SetRoomOwner(state.JoinOrder.Count > 0 ? state.JoinOrder[0] : LobbyState.NoRoomOwner);
    }

    private static bool TryCreateLobbyForCreator(
        LobbyManager owner, LobbySessionStateStore state, NetworkManager networkManager,
        ulong creatorClientId, LobbyConnectionPayload payload)
    {
        LobbyState lobby = SpawnLobbyState(owner, state);
        state.PendingDedicatedCreatorClientId = LobbyState.NoRoomOwner;
        if (lobby == null)
        {
            state.RefreshDedicatedDiscoveryStatus(owner);
            networkManager.DisconnectClient(creatorClientId, "创建 PVP 房间失败");
            return false;
        }
        string roomName = string.IsNullOrWhiteSpace(payload.roomName) ? "PVP公开房间" : payload.roomName.Trim();
        lobby.Initialize(roomName, LobbyGameMode.PVP);
        if (!lobby.IsMatchmaking)
        {
            lobby.RoomCode.Value = UnityEngine.Random.Range(1000, 10000) * 100 + owner.GetGamePort() % 100;
            lobby.Rules.Value = payload.rules;
            lobby.PasswordKey = state.ClientProfiles[creatorClientId].roomAccess.passwordKey;
        }
        lobby.SetRoomOwner(creatorClientId);
        state.RefreshDedicatedDiscoveryStatus(owner);
        Debug.Log("[Dedicated PVP] 房间已创建：" + roomName + "，owner=" + creatorClientId);
        return true;
    }

    private static LobbyState SpawnLobbyState(LobbyManager owner, LobbySessionStateStore state)
    {
        if (!state.IsDedicatedPvpServer || state.CurrentLobby != null || owner.LobbyStatePrefab == null)
        {
            if (owner.LobbyStatePrefab == null) Debug.LogError("[Lobby] 未配置 LobbyState 预制体");
            return null;
        }
        GameObject go = UnityEngine.Object.Instantiate(owner.LobbyStatePrefab);
        if (!go.TryGetComponent(out LobbyState lobby) || !go.TryGetComponent(out NetworkObject networkObject))
        {
            Debug.LogError("[Lobby] LobbyState 预制体必须同时包含 LobbyState 与 NetworkObject");
            UnityEngine.Object.Destroy(go);
            return null;
        }
        lobby.GameModeValue.Reset((byte)LobbyGameMode.PVP);
        if (state.MatchedAdmission != null)
            lobby.MatchedSessionId.Reset(new FixedString64Bytes(state.MatchedAdmission.matchId));
        networkObject.Spawn();
        return lobby;
    }

    private void RegisterConnectedPvpPlayer(
        LobbyManager owner, LobbySessionStateStore state, DedicatedMatchPreparationService prepService,
        ulong clientId, LobbyConnectionPayload payload, LobbyConnectionOperation operation)
    {
        string name = string.IsNullOrWhiteSpace(payload.playerName) ? "玩家" : payload.playerName;
        state.ClientNames[clientId] = name;
        PlayerProfileData profile = state.ClientProfiles.TryGetValue(clientId, out PlayerProfileData found) ? found : null;
        if (profile != null) profile.roomAccess = null;
        state.CurrentLobby.AddPvpPlayer(clientId, name, profile);
        if (!state.JoinOrder.Contains(clientId)) state.JoinOrder.Add(clientId);
        if (state.IsDedicatedPvpServer && !state.CurrentLobby.HasRoomOwner) state.CurrentLobby.SetRoomOwner(clientId);

        if (operation == LobbyConnectionOperation.JoinMatchedPvp && state.MatchedAdmission != null && profile != null)
        {
            for (int i = 0; i < state.MatchedAdmission.roster.Length; i++)
            {
                MatchRosterMemberData member = state.MatchedAdmission.roster[i];
                if (member.accountId == profile.accountId) state.CurrentLobby.SetMatchedTeam(clientId, (LobbyTeam)member.team);
            }
            prepService.StartMatchedSessionIfNeeded(owner, state,
                () => ReturnCoordinator.DissolveDedicatedRoom(owner, state, prepService, owner.UnbindCurrentLobbyReference, owner.RaiseLobbyChanged));
        }
        if (state.IsDedicatedPvpServer) state.RefreshDedicatedDiscoveryStatus(owner);
    }
}
