using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;

/// <summary>房间与对局权威状态同步核心：管理分队、可配置击杀目标与时限、加时一击制胜及局内聊天转发。</summary>
public partial class LobbyState : NetworkBehaviour
{
    public const int PvpTeamCapacity = 5;
    public const int PvpCharacterCount = 1;
    public const int PvpKillTarget = 40;
    public const int PvpMatchDurationSeconds = 600;
    public const ulong NoRoomOwner = ulong.MaxValue;

    public NetworkVariable<bool> IsStarted = new NetworkVariable<bool>(false);
    public NetworkVariable<FixedString64Bytes> RoomName = new NetworkVariable<FixedString64Bytes>();
    public NetworkVariable<byte> GameModeValue = new NetworkVariable<byte>((byte)LobbyGameMode.PVP);
    public NetworkList<LobbyPlayerData> PvpPlayers = new NetworkList<LobbyPlayerData>();
    public NetworkVariable<ulong> RoomOwnerClientId = new NetworkVariable<ulong>(NoRoomOwner);
    public NetworkVariable<int> RedKills = new NetworkVariable<int>(0);
    public NetworkVariable<int> BlueKills = new NetworkVariable<int>(0);
    public NetworkVariable<byte> WinnerTeamValue = new NetworkVariable<byte>((byte)LobbyTeam.None);
    public NetworkVariable<double> PvpReturnToLobbyAtServerTime = new NetworkVariable<double>(0d);
    public NetworkVariable<double> PvpMatchEndAtServerTime = new NetworkVariable<double>(0d);
    public NetworkVariable<bool> IsPvpSuddenDeath = new NetworkVariable<bool>(false);
    public NetworkVariable<bool> PvpIsPreparingMatch = new NetworkVariable<bool>(false);
    public NetworkVariable<FixedString64Bytes> MatchedSessionId = new NetworkVariable<FixedString64Bytes>();

    private readonly LobbyMatchChatRelay _chatRelay = new LobbyMatchChatRelay();
    public event Action OnChanged;
    public bool IsMatchmaking => !MatchedSessionId.Value.IsEmpty;
    public int PlayerCount => PvpPlayers.Count;
    public LobbyGameMode GameMode => (LobbyGameMode)GameModeValue.Value;
    public LobbyTeam WinnerTeam => (LobbyTeam)WinnerTeamValue.Value;
    public bool IsPvpMatchOver => WinnerTeam != LobbyTeam.None;
    public bool HasPvpSettlementCountdown => IsPvpMatchOver && PvpReturnToLobbyAtServerTime.Value > 0d;
    public bool HasRoomOwner => RoomOwnerClientId.Value != NoRoomOwner;

    /// <summary>在网络对象生成时订阅状态变更并注册本地聊天发送事件，由 NGO 运行时调用。</summary>
    public override void OnNetworkSpawn()
    {
        SetNetworkCallbacks(true); PvpMatchEventBus.LocalChatSendRequested += HandleLocalChatSendRequested;
        if (IsServer && IsStarted.Value && PvpMatchEndAtServerTime.Value <= 0d) StartPvpMatchTimerServer();
        LobbyManager.Instance?.RegisterLobby(this); OnChanged?.Invoke();
    }

    /// <summary>在网络对象反生成时退订全部同步回调与聊天事件，由 NGO 运行时调用。</summary>
    public override void OnNetworkDespawn() { SetNetworkCallbacks(false); PvpMatchEventBus.LocalChatSendRequested -= HandleLocalChatSendRequested; _chatRelay.ClearServerState(); }

    private void Update()
    {
        if (!IsServer || !IsSpawned) return;
        if (IsStarted.Value) TickServerMatchClock();
        else if (RoomCode.Value != 0 && UnityEngine.Time.unscaledTime >= _nextPing && PlayerCount > 0)
        {
            _nextPing = UnityEngine.Time.unscaledTime + 2f;
            var ids = new ulong[PlayerCount];
            var rtt = new ushort[PlayerCount];
            for (int i = 0; i < PlayerCount; i++)
            {
                ids[i] = PvpPlayers[i].ClientId;
                rtt[i] = (ushort)Math.Min(9999UL, NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(ids[i]));
            }
            RoomPingClientRpc(ids, rtt);
        }
    }

    private void SetNetworkCallbacks(bool on)
    {
        if (on)
        {
            Rules.OnValueChanged += RulesChanged;
            RoomCode.OnValueChanged += HandleIntChanged;
            HasResult.OnValueChanged += HandleBoolChanged;
        }
        else
        {
            Rules.OnValueChanged -= RulesChanged;
            RoomCode.OnValueChanged -= HandleIntChanged;
            HasResult.OnValueChanged -= HandleBoolChanged;
        }
        LobbyRosterQueries.BindStateEvents(this, on, HandleListChanged, HandleStartedChanged, HandleBoolChanged, HandleStrChanged);
        if (on) { GameModeValue.OnValueChanged += HandleByteChanged; WinnerTeamValue.OnValueChanged += HandleByteChanged; RoomOwnerClientId.OnValueChanged += HandleUlongChanged; RedKills.OnValueChanged += HandleIntChanged; BlueKills.OnValueChanged += HandleIntChanged; PvpReturnToLobbyAtServerTime.OnValueChanged += HandleDblChanged; PvpMatchEndAtServerTime.OnValueChanged += HandleDblChanged; return; }
        GameModeValue.OnValueChanged -= HandleByteChanged; WinnerTeamValue.OnValueChanged -= HandleByteChanged; RoomOwnerClientId.OnValueChanged -= HandleUlongChanged; RedKills.OnValueChanged -= HandleIntChanged; BlueKills.OnValueChanged -= HandleIntChanged; PvpReturnToLobbyAtServerTime.OnValueChanged -= HandleDblChanged; PvpMatchEndAtServerTime.OnValueChanged -= HandleDblChanged;
    }

    private void HandleStartedChanged(bool prev, bool next) { if (IsServer && next && PvpMatchEndAtServerTime.Value <= 0d) StartPvpMatchTimerServer(); OnChanged?.Invoke(); }
    private void HandleListChanged(NetworkListEvent<LobbyPlayerData> evt) => OnChanged?.Invoke();
    private void HandleBoolChanged(bool prev, bool next) => OnChanged?.Invoke();
    private void HandleStrChanged(FixedString64Bytes prev, FixedString64Bytes next) => OnChanged?.Invoke();
    private void HandleByteChanged(byte prev, byte next) => OnChanged?.Invoke();
    private void HandleUlongChanged(ulong prev, ulong next) => OnChanged?.Invoke();
    private void HandleIntChanged(int prev, int next) => OnChanged?.Invoke();
    private void HandleDblChanged(double prev, double next) => OnChanged?.Invoke();

    /// <summary>服务端初始化新建房间的所有比分、倒计时与加时状态，由开房流程调用。</summary>
    public void Initialize(string roomName, LobbyGameMode gameMode = LobbyGameMode.PVP)
    {
        if (!IsServer) return;
        RoomName.Value = new FixedString64Bytes(LobbyRosterQueries.SanitizeFixedString(roomName, "PVP公开房间"));
        GameModeValue.Value = (byte)gameMode; RoomOwnerClientId.Value = NoRoomOwner;
        ResetPvpMatchForLobby();
    }

    /// <summary>服务端在对局场景加载完成后启动权威 10 分钟倒计时，由场景加载完成服务调用。</summary>
    public void StartPvpMatchTimerServer() { if (IsServer && NetworkManager != null) { IsPvpSuddenDeath.Value = false; PvpMatchEndAtServerTime.Value = NetworkManager.ServerTime.Time + Rules.Value.minutes * 60; } }
    /// <summary>服务端设定赛后全员返回大厅的服务器截止时间戳，由结算服务调用。</summary>
    public void BeginPvpSettlement(double returnAtServerTime) { if (IsServer && GameMode == LobbyGameMode.PVP && IsPvpMatchOver && PvpReturnToLobbyAtServerTime.Value == 0d) PvpReturnToLobbyAtServerTime.Value = returnAtServerTime; }
    /// <summary>服务端标记返回大厅异常状态（-1），由返场检查失败时调用。</summary>
    public void MarkPvpReturnUnavailable() { if (IsServer && GameMode == LobbyGameMode.PVP) PvpReturnToLobbyAtServerTime.Value = -1d; }

    /// <summary>服务端清空单局比分、倒计时与加时状态以准备下一局，保留房间成员与房主。</summary>
    public void ResetPvpMatchForLobby()
    {
        if (!IsServer || GameMode != LobbyGameMode.PVP) return;
        if (IsPvpMatchOver && !IsMatchmaking) HasResult.Value = true;
        _swaps.Clear();
        RedKills.Value = 0; BlueKills.Value = 0; WinnerTeamValue.Value = (byte)LobbyTeam.None;
        PvpReturnToLobbyAtServerTime.Value = 0d; PvpMatchEndAtServerTime.Value = 0d;
        IsPvpSuddenDeath.Value = false; PvpIsPreparingMatch.Value = false; IsStarted.Value = false;
        _chatRelay.ClearServerState();
    }

    /// <summary>查询当前对局剩余秒数（未启动返回600，加时或结束返回0），供顶部倒计时与计分板调用，无副作用。</summary>
    public int GetPvpMatchSecondsRemaining()
    {
        if (IsPvpMatchOver || IsPvpSuddenDeath.Value) return 0;
        if (PvpMatchEndAtServerTime.Value <= 0d || NetworkManager == null) return Rules.Value.minutes * 60;
        return Math.Max(0, (int)Math.Ceiling(PvpMatchEndAtServerTime.Value - NetworkManager.ServerTime.Time));
    }

    /// <summary>查询结算返回大厅剩余秒数，供结算面板调用，无副作用。</summary>
    public int GetPvpReturnSecondsRemaining() => (!HasPvpSettlementCountdown || NetworkManager == null) ? 0 : Math.Max(0, (int)Math.Ceiling(PvpReturnToLobbyAtServerTime.Value - NetworkManager.ServerTime.Time));

    /// <summary>服务端登记一次有效击杀；达到击杀目标或处于加时一击制胜态时立即判定该队获胜。</summary>
    public void RegisterPvpKill(LobbyTeam scoringTeam)
    {
        if (!IsServer || GameMode != LobbyGameMode.PVP || IsPvpMatchOver) return;
        if (scoringTeam == LobbyTeam.Red) { RedKills.Value++; if (IsPvpSuddenDeath.Value || RedKills.Value >= Rules.Value.target) WinnerTeamValue.Value = (byte)LobbyTeam.Red; }
        else if (scoringTeam == LobbyTeam.Blue) { BlueKills.Value++; if (IsPvpSuddenDeath.Value || BlueKills.Value >= Rules.Value.target) WinnerTeamValue.Value = (byte)LobbyTeam.Blue; }
    }

    private void TickServerMatchClock()
    {
        if (GameMode != LobbyGameMode.PVP || !IsStarted.Value || IsPvpMatchOver || IsPvpSuddenDeath.Value) return;
        if (PvpMatchEndAtServerTime.Value <= 0d || NetworkManager == null || NetworkManager.ServerTime.Time < PvpMatchEndAtServerTime.Value) return;
        if (BlueKills.Value > RedKills.Value) WinnerTeamValue.Value = (byte)LobbyTeam.Blue;
        else if (RedKills.Value > BlueKills.Value) WinnerTeamValue.Value = (byte)LobbyTeam.Red;
        else IsPvpSuddenDeath.Value = true;
    }

    /// <summary>服务端添加新进房玩家条目，由入房连接审批通过后调用。</summary>
    public void AddPvpPlayer(ulong clientId, string playerName, PlayerProfileData profile = null)
    {
        if (!IsServer || LobbyRosterQueries.FindPlayerIndex(PvpPlayers, clientId) >= 0) return;
        string nickname = LobbyRosterQueries.SanitizeFixedString(playerName, "玩家");
        PvpPlayers.Add(new LobbyPlayerData(clientId, nickname, LobbyTeam.None, profile));
    }

    /// <summary>服务端移除退房玩家条目，由断线回调调用。</summary>
    public void RemovePvpPlayer(ulong clientId) { if (!IsServer) return; int i = LobbyRosterQueries.FindPlayerIndex(PvpPlayers, clientId); if (i >= 0) { _swaps.Clear(); PvpPlayers.RemoveAt(i); } }
    /// <summary>服务端切换开局状态并初始化对局倒计时，由开局服务调用。</summary>
    public void SetStarted(bool started) { if (!IsServer) return; IsStarted.Value = started; if (started) StartPvpMatchTimerServer(); }
    /// <summary>服务端转移或设置房主 ClientId，由房间管理服务调用。</summary>
    public void SetRoomOwner(ulong clientId) { if (IsServer && GameMode == LobbyGameMode.PVP) RoomOwnerClientId.Value = clientId; }
    /// <summary>判断指定客户端是否为当前房主，无副作用。</summary>
    public bool IsRoomOwner(ulong clientId) => HasRoomOwner && RoomOwnerClientId.Value == clientId;
    /// <summary>服务端写入匹配分配阵营，由匹配入房流程调用。</summary>
    public void SetMatchedTeam(ulong clientId, LobbyTeam team) { if (!IsServer || !IsMatchmaking || IsStarted.Value) return; int i = LobbyRosterQueries.FindPlayerIndex(PvpPlayers, clientId); if (i >= 0) { var p = PvpPlayers[i]; p.Team = team; PvpPlayers[i] = p; } }
    /// <summary>服务端更新成员已验证的外观与配装快照，由档案核验服务调用。</summary>
    public bool UpdatePvpPlayerProfile(ulong clientId, PlayerProfileData profile) { if (!IsServer || GameMode != LobbyGameMode.PVP || IsStarted.Value || profile == null) return false; int i = LobbyRosterQueries.FindPlayerIndex(PvpPlayers, clientId); if (i < 0) return false; var p = PvpPlayers[i]; p.AvatarId = profile.avatarId; p.Appearance = profile.appearance.Sanitized(); p.Loadout = profile.loadout.Sanitized(); PvpPlayers[i] = p; return true; }

    /// <summary>客户端请求更换队伍，由服务器验证未开局及5人上限。</summary>
    [ServerRpc(RequireOwnership = false)]
    public void RequestSetTeamServerRpc(byte requestedTeamValue, ServerRpcParams rpcParams = default)
    {
        LobbyTeam t = (LobbyTeam)requestedTeamValue;
        if (GameMode != LobbyGameMode.PVP || IsMatchmaking || IsStarted.Value || PvpIsPreparingMatch.Value || (t != LobbyTeam.Red && t != LobbyTeam.Blue)) return;
        int i = LobbyRosterQueries.FindPlayerIndex(PvpPlayers, rpcParams.Receive.SenderClientId);
        if (i >= 0 && PvpPlayers[i].Team != t && GetTeamCount(t) < PvpTeamCapacity) { _swaps.Clear(); var p = PvpPlayers[i]; p.Team = t; PvpPlayers[i] = p; }
    }

    /// <summary>客户端请求选择角色索引，由服务器验证合法范围。</summary>
    [ServerRpc(RequireOwnership = false)]
    public void RequestSetCharacterServerRpc(byte characterIndex, ServerRpcParams rpcParams = default)
    {
        if (GameMode != LobbyGameMode.PVP || IsStarted.Value || PvpIsPreparingMatch.Value || characterIndex >= PvpCharacterCount) return;
        int i = LobbyRosterQueries.FindPlayerIndex(PvpPlayers, rpcParams.Receive.SenderClientId);
        if (i >= 0 && PvpPlayers[i].CharacterIndex != characterIndex) { var p = PvpPlayers[i]; p.CharacterIndex = characterIndex; PvpPlayers[i] = p; }
    }

    /// <summary>房主请求专用服开始对局，由服务器二次核验权限。</summary>
    [ServerRpc(RequireOwnership = false)] public void RequestStartPvpGameServerRpc(ServerRpcParams rpcParams = default) { if (GameMode == LobbyGameMode.PVP && !IsStarted.Value && IsRoomOwner(rpcParams.Receive.SenderClientId)) LobbyManager.Instance?.HandleDedicatedStartGameRequest(rpcParams.Receive.SenderClientId); }
    /// <summary>客户端提交配装刷新票据，交由服务端验证服务核验。</summary>
    [ServerRpc(RequireOwnership = false)] public void RequestRefreshProfileServerRpc(string gameTicket, int requestId, int preparationId = 0, ServerRpcParams rpcParams = default) => LobbyManager.Instance?.HandlePvpProfileRefreshRequest(rpcParams.Receive.SenderClientId, gameTicket, requestId, preparationId);
    /// <summary>客户端上报开局前档案准备失败，供服务端中止开局。</summary>
    [ServerRpc(RequireOwnership = false)] public void FailMatchPreparationServerRpc(int preparationId, string error, ServerRpcParams rpcParams = default) => LobbyManager.Instance?.HandlePvpMatchPreparationFailure(rpcParams.Receive.SenderClientId, preparationId, error);
    /// <summary>通知客户端执行开局前档案准备，由服务端开局核验调用。</summary>
    [ClientRpc] public void PrepareMatchProfilesClientRpc(int preparationId) => LobbyManager.Instance?.PrepareLocalPvpMatchProfile(preparationId);
    /// <summary>通知客户端取消开局前准备等待，由服务端中止流程调用。</summary>
    [ClientRpc] public void CancelMatchPreparationClientRpc(int preparationId) => LobbyManager.Instance?.CancelLocalPvpMatchPreparation(preparationId);
    /// <summary>向指定客户端单播档案刷新结果，由服务端核验完成后调用。</summary>
    public void SendProfileRefreshResult(ulong clientId, int requestId, string error) { if (IsServer && IsSpawned) ProfileRefreshResultClientRpc(requestId, error ?? string.Empty, new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } } }); }
    /// <summary>向指定客户端单播开局请求结果文案，由服务端开局检查调用。</summary>
    public void SendStartGameResult(ulong clientId, string message) { if (IsServer && IsSpawned) StartGameResultClientRpc(message ?? string.Empty, new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } } }); }
    [ClientRpc] private void StartGameResultClientRpc(string message, ClientRpcParams rpcParams = default) => LobbyManager.Instance?.DisplayServerStartGameResult(message);
    [ClientRpc] private void ProfileRefreshResultClientRpc(int requestId, string error, ClientRpcParams rpcParams = default) => LobbyManager.Instance?.CompleteLocalPvpProfileRefresh(requestId, error);

    private void HandleLocalChatSendRequested(PvpChatChannel ch, string txt) { if (IsSpawned && !string.IsNullOrWhiteSpace(txt)) SubmitMatchChatServerRpc(ch == PvpChatChannel.Team ? (byte)PvpChatChannel.Team : (byte)PvpChatChannel.All, LobbyRosterQueries.SanitizeChatContent(txt)); }
    [ServerRpc(RequireOwnership = false)] private void SubmitMatchChatServerRpc(byte ch, string txt, ServerRpcParams p = default) { if (!_chatRelay.TryCreateDispatchPlan(this, p.Receive.SenderClientId, ch, txt, out LobbyChatDispatchPlan plan)) return; if (plan.IsTeamScoped) ReceiveMatchChatClientRpc(plan.Message, plan.TargetParams); else ReceiveMatchChatClientRpc(plan.Message); }
    [ClientRpc] private void ReceiveMatchChatClientRpc(PvpChatNetMessage msg, ClientRpcParams p = default) => PvpMatchEventBus.PublishChatMessage(in msg);

    /// <summary>读取房间名称，无副作用。</summary>
    public string GetRoomName() => RoomName.Value.ToString();
    /// <summary>复制当前房间全体成员列表快照，无副作用。</summary>
    public List<LobbyPlayerData> GetPlayers() => LobbyRosterQueries.CopyAllPlayers(PvpPlayers);
    /// <summary>复制当前房间全体成员昵称列表，无副作用。</summary>
    public List<string> GetPlayerNames() => LobbyRosterQueries.CopyPlayerNames(PvpPlayers);
    /// <summary>复制指定队伍的成员列表快照，无副作用。</summary>
    public List<LobbyPlayerData> GetTeamPlayers(LobbyTeam team) => LobbyRosterQueries.CopyTeamPlayers(PvpPlayers, team, PvpTeamCapacity);
    /// <summary>统计指定队伍人数，无副作用。</summary>
    public int GetTeamCount(LobbyTeam team) => LobbyRosterQueries.CountTeam(PvpPlayers, team);
    /// <summary>查询指定客户端所属队伍，无副作用。</summary>
    public LobbyTeam GetPlayerTeam(ulong clientId) { int i = LobbyRosterQueries.FindPlayerIndex(PvpPlayers, clientId); return i >= 0 ? PvpPlayers[i].Team : LobbyTeam.None; }
    /// <summary>查询指定客户端所选角色索引，无副作用。</summary>
    public byte GetPlayerCharacterIndex(ulong clientId) { int i = LobbyRosterQueries.FindPlayerIndex(PvpPlayers, clientId); return i >= 0 ? PvpPlayers[i].CharacterIndex : byte.MaxValue; }
    /// <summary>判断红蓝两队是否均至少有一名玩家，无副作用。</summary>
    public bool HasMinimumPvpTeams() => GetTeamCount(LobbyTeam.Red) > 0 && GetTeamCount(LobbyTeam.Blue) > 0;
}
