using System;
using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using UnityEngine;

/// <summary>客户端连接握手序列化载体（JSON Wire 协议结构，字段名严禁改动）。</summary>
[Serializable]
internal struct LobbyConnectionPayload
{
    public string playerName;
    public byte gameMode;
    public byte operation;
    public string roomName;
    public string clientVersion;
    public int protocolVersion;
    public string gameTicket;
    public CustomRoomRules rules;
}

/// <summary>客户端连接专用服时的房间操作枚举（保留序号稳定）。</summary>
internal enum LobbyConnectionOperation : byte
{
    LanJoin = 0,
    CreateDedicatedPvp = 1,
    JoinDedicatedPvp = 2,
    JoinMatchedPvp = 3,
}

/// <summary>大厅协议编解码、服务器条目校验与开局前置条件纯逻辑工具。</summary>
internal static class LobbyProtocolHelper
{
    public static byte[] EncodePayload(
        string playerName, LobbyGameMode mode, LobbyConnectionOperation operation, string roomName, string ticket, CustomRoomRules rules)
    {
        LobbyConnectionPayload payload = new LobbyConnectionPayload
        {
            playerName = playerName,
            gameMode = (byte)mode,
            operation = (byte)operation,
            roomName = roomName,
            clientVersion = Application.version,
            protocolVersion = LanDiscovery.AccountProtocolVersion,
            gameTicket = ticket,
            rules = rules,
        };
        return Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
    }

    public static LobbyConnectionPayload DecodePayload(byte[] rawBytes)
    {
        if (rawBytes == null || rawBytes.Length == 0) return CreateFallbackPayload();
        try
        {
            LobbyConnectionPayload decoded = JsonUtility.FromJson<LobbyConnectionPayload>(Encoding.UTF8.GetString(rawBytes));
            if (string.IsNullOrWhiteSpace(decoded.playerName)) decoded.playerName = "玩家";
            return decoded;
        }
        catch
        {
            return CreateFallbackPayload();
        }
    }

    public static void ConfigureNetworkForLobby(NetworkManager networkManager, bool usesAccountApproval)
    {
        networkManager.NetworkConfig.ConnectionApproval = true;
        networkManager.NetworkConfig.EnableSceneManagement = true;
        if (usesAccountApproval)
        {
            networkManager.NetworkConfig.ClientConnectionBufferTimeout =
                Mathf.Max(networkManager.NetworkConfig.ClientConnectionBufferTimeout, 45);
        }
    }

    public static void RejectConnection(NetworkManager.ConnectionApprovalResponse response, string reason)
    {
        response.Approved = false;
        response.CreatePlayerObject = false;
        response.Reason = reason;
    }

    public static bool ValidateDedicatedServerEntry(LanDiscovery.RoomEntry room, bool forCreate, out string message)
    {
        message = string.Empty;
        if (room == null || room.hostEndPoint == null || !room.isDedicatedPvp || room.gameMode != LobbyGameMode.PVP)
        {
            message = "PVP 服务器信息无效，请刷新房间列表";
            return false;
        }
        if (!string.Equals(room.serverVersion, Application.version, StringComparison.Ordinal))
        {
            string serverVersion = string.IsNullOrWhiteSpace(room.serverVersion) ? "未知/旧版" : room.serverVersion;
            message = "PVP版本不一致：客户端 " + Application.version + "，服务器 " + serverVersion;
            return false;
        }
        if (room.accountProtocolVersion != LanDiscovery.AccountProtocolVersion)
        {
            message = "PVP 服务器尚未更新为当前账号版本，请同时更新客户端与专用服务器。";
            return false;
        }
        return forCreate ? ValidateCreateSlot(room, out message) : ValidateJoinSlot(room, out message);
    }

    public static bool ValidateStartConditions(
        LobbySessionStateStore state, int characterOptionCount, bool localProfileSyncing, bool preparationComplete, out string message)
    {
        message = string.Empty;
        LobbyState lobby = state.CurrentLobby;
        if (lobby == null) { message = "房间尚未就绪"; return false; }
        if (lobby.IsStarted.Value) { message = "对局已经开始"; return false; }
        if (state.IsDedicatedRoomResetting || state.IsPvpMatchLoading) { message = "场景正在切换，请稍后再开始游戏"; return false; }
        if (lobby.PvpIsPreparingMatch.Value && !preparationComplete) { message = "全员角色与配装正在验证，请稍候"; return false; }
        bool accountBusy = !state.IsDedicatedPvpServer && AccountClient.Instance != null && AccountClient.Instance.IsBusy;
        if (lobby.GameMode == LobbyGameMode.PVP && (state.ProfileValidationRequests.Count > 0 || localProfileSyncing || accountBusy))
        {
            message = "角色或配装正在同步，请同步完成后再开始游戏";
            return false;
        }
        return lobby.GameMode != LobbyGameMode.PVP || ValidatePvpRosterReady(state, lobby, characterOptionCount, out message);
    }

    private static bool ValidatePvpRosterReady(LobbySessionStateStore state, LobbyState lobby, int characterCount, out string message)
    {
        message = string.Empty;
        if (lobby.IsMatchmaking && state.IsDedicatedPvpServer &&
            (state.MatchedAdmission == null || lobby.PlayerCount != state.MatchedAdmission.roster.Length))
        {
            message = "正在等待匹配名单中的全部玩家连接。";
            return false;
        }
        if (!lobby.HasMinimumPvpTeams()) { message = "红队和蓝队都至少需要 1 名玩家"; return false; }
        foreach (LobbyPlayerData player in lobby.GetPlayers())
        {
            if (player.Team == LobbyTeam.None) { message = "还有玩家未选择队伍"; return false; }
            if (characterCount <= 0 || player.CharacterIndex >= characterCount) { message = "还有玩家未选择角色"; return false; }
        }
        return true;
    }

    private static bool ValidateCreateSlot(LanDiscovery.RoomEntry room, out string message)
    {
        message = room.canCreate ? string.Empty : "这个服务器槽位已被占用，请刷新后重试";
        return room.canCreate;
    }

    private static bool ValidateJoinSlot(LanDiscovery.RoomEntry room, out string message)
    {
        if (!room.hasRoom) { message = "该服务器槽位还没有创建房间"; return false; }
        if (room.isStarted) { message = "该房间已经开始游戏"; return false; }
        if (room.currentPlayers >= room.maxPlayers) { message = "该房间已满"; return false; }
        message = string.Empty;
        return true;
    }

    private static LobbyConnectionPayload CreateFallbackPayload()
    {
        return new LobbyConnectionPayload
        {
            playerName = "玩家",
            gameMode = (byte)LobbyGameMode.PVP,
            operation = (byte)LobbyConnectionOperation.LanJoin,
        };
    }
}

/// <summary>大厅客户端与专用服务器运行期共享会话状态表。</summary>
internal sealed class LobbySessionStateStore
{
    public readonly Dictionary<ulong, LobbyConnectionPayload> PendingConnections = new Dictionary<ulong, LobbyConnectionPayload>();
    public readonly Dictionary<ulong, string> ClientNames = new Dictionary<ulong, string>();
    public readonly List<ulong> JoinOrder = new List<ulong>();
    public readonly Dictionary<ulong, PlayerProfileData> ClientProfiles = new Dictionary<ulong, PlayerProfileData>();
    public readonly Dictionary<ulong, int> ProfileValidationRequests = new Dictionary<ulong, int>();
    public readonly Dictionary<ulong, NetworkManager.ConnectionApprovalResponse> AuthenticatingClients =
        new Dictionary<ulong, NetworkManager.ConnectionApprovalResponse>();
    public readonly PvpPlayerRegistry Players = new PvpPlayerRegistry();

    public LobbyState CurrentLobby;
    public MatchAdmissionData MatchedAdmission;
    public ulong PendingDedicatedCreatorClientId = LobbyState.NoRoomOwner;
    public string ConnectionStatus = string.Empty;
    public int ConnectionAttempt;
    public bool RequestingTicket;
    public bool IsConnecting;
    public bool IsInLobby;
    public bool IsReturningToLobby;
    public bool IsApplicationQuitting;
    public bool IsDedicatedPvpServer;
    public bool IsDedicatedPvpSession;
    public bool IsDedicatedRoomResetting;
    public bool IsPvpMatchLoading;
    public bool IsPvpMatchReturning;
    public bool DedicatedLobbyReturnLoadPending;
    public bool IsClientPvpSceneLoading;
    public bool PvpDisconnectedDuringLoad;

    public void ResetSessionCollections()
    {
        ProfileValidationRequests.Clear();
        PendingConnections.Clear();
        ClientNames.Clear();
        JoinOrder.Clear();
        ClientProfiles.Clear();
        foreach (NetworkManager.ConnectionApprovalResponse response in AuthenticatingClients.Values)
        {
            LobbyProtocolHelper.RejectConnection(response, "房间状态已改变，请重新加入。");
            response.Pending = false;
        }
        AuthenticatingClients.Clear();
    }

    public int GetTeamSlotIndex(ulong clientId, LobbyTeam team)
    {
        int teamSlot = 0;
        for (int i = 0; i < JoinOrder.Count; i++)
        {
            ulong joinedId = JoinOrder[i];
            if (joinedId == clientId) return teamSlot;
            if (CurrentLobby != null && CurrentLobby.GetPlayerTeam(joinedId) == team) teamSlot++;
        }
        return teamSlot;
    }

    public void RefreshDedicatedDiscoveryStatus(LobbyManager owner)
    {
        if (!IsDedicatedPvpServer || owner.Discovery == null) return;
        bool hasRoom = CurrentLobby != null && CurrentLobby.GameMode == LobbyGameMode.PVP;
        bool canCreate = !hasRoom && MatchedAdmission == null && !IsDedicatedRoomResetting &&
                         PendingDedicatedCreatorClientId == LobbyState.NoRoomOwner;
        owner.Discovery.UpdateDedicatedPvpStatus(
            hasRoom ? CurrentLobby.GetRoomName() : string.Empty,
            hasRoom ? CurrentLobby.PlayerCount : 0,
            Mathf.Max(2, owner.PvpMaxPlayers),
            hasRoom && (CurrentLobby.IsStarted.Value || CurrentLobby.PvpIsPreparingMatch.Value),
            hasRoom,
            canCreate,
            hasRoom ? CurrentLobby.RoomCode.Value : 0,
            hasRoom ? CurrentLobby.Rules.Value : default);
    }
}
