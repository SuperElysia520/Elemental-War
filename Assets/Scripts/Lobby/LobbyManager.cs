using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

/// <summary>联机大厅总控门面：承载房间与网络序列化配置，将公共操作单向委托给运行期领域子服务。</summary>
public class LobbyManager : MonoBehaviour
{
    public static LobbyManager Instance { get; private set; }

    [Header("网络")]
    [SerializeField, FormerlySerializedAs("transport")] private UnityTransport _transport;
    [SerializeField, FormerlySerializedAs("lobbyStatePrefab")] private GameObject _lobbyStatePrefab;
    [SerializeField, FormerlySerializedAs("pvpMaxPlayers")] private int _pvpMaxPlayers = 10;

    [Header("PVP Dedicated Server")]
    [SerializeField, FormerlySerializedAs("dedicatedServerAddress")] private string _dedicatedServerAddress = "127.0.0.1";
    [SerializeField, FormerlySerializedAs("dedicatedServerPort")] private int _dedicatedServerPort = 7777;
    [SerializeField, FormerlySerializedAs("dedicatedServerRoomCount"), Range(1, 20)] private int _dedicatedServerRoomCount = 10;

    [Header("广播与玩家")]
    [SerializeField, FormerlySerializedAs("discovery")] private LanDiscovery _discovery;
    [SerializeField, FormerlySerializedAs("playerName")] private string _playerName = "";
    [SerializeField, FormerlySerializedAs("pvpPlayerPrefabResourcePaths")] private string[] _pvpPlayerPrefabResourcePaths =
    {
        "Players/PVP/RifleGirl_PVP_Net",
    };

    [Header("PVP 出生与结算")]
    [SerializeField, FormerlySerializedAs("redBaseObjectName")] private string _redBaseObjectName = "基地-red";
    [SerializeField, FormerlySerializedAs("blueBaseObjectName")] private string _blueBaseObjectName = "基地-blue";
    [SerializeField, FormerlySerializedAs("pvpSpawnSpacing")] private float _pvpSpawnSpacing = 1.5f;
    [SerializeField, FormerlySerializedAs("pvpSettlementDuration"), Min(1f)] private float _pvpSettlementDuration = 8f;
    [SerializeField, FormerlySerializedAs("pvpBaseLocalSpawnCenter")] private Vector3 _pvpBaseLocalSpawnCenter = new Vector3(13.65f, -8.80f, 2.65f);

    private readonly LobbyRuntimeCoordinator _rt = new LobbyRuntimeCoordinator();
    private bool _hasStarted;

    public UnityTransport Transport => _transport;
    public GameObject LobbyStatePrefab => _lobbyStatePrefab;
    public int PvpMaxPlayers => _pvpMaxPlayers;
    public string DedicatedServerAddress => _dedicatedServerAddress;
    public int DedicatedServerPort => _dedicatedServerPort;
    public int DedicatedServerRoomCount => _dedicatedServerRoomCount;
    public LanDiscovery Discovery => _discovery;
    public IReadOnlyList<string> PvpPlayerPrefabResourcePaths => _pvpPlayerPrefabResourcePaths;
    public string RedBaseObjectName => _redBaseObjectName;
    public string BlueBaseObjectName => _blueBaseObjectName;
    public float PvpSpawnSpacing => _pvpSpawnSpacing;
    public float PvpSettlementDuration => _pvpSettlementDuration;
    public Vector3 PvpBaseLocalSpawnCenter => _pvpBaseLocalSpawnCenter;
    public LobbyState CurrentLobby => _rt.State.CurrentLobby;
    public PvpPlayerRegistry Players => _rt.State.Players;
    public string ConnectionStatus => _rt.State.ConnectionStatus;
    public bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
    public bool IsInLobby => _rt.State.IsInLobby;
    public bool IsConnecting => _rt.State.IsConnecting;
    public bool IsReturningToLobby => _rt.State.IsReturningToLobby || _rt.State.IsPvpMatchReturning;
    public bool IsLocalPvpProfileSyncInProgress => _rt.ProfileSync.IsSyncInProgress;
    public bool IsDedicatedPvpServer => _rt.State.IsDedicatedPvpServer;
    public bool IsDedicatedPvpSession => _rt.State.IsDedicatedPvpSession;
    public int DedicatedPvpRoomCount => GetClampedRoomCount();
    public string DedicatedPvpEndpoint => NormalizeDedicatedServerAddress() + ":" + GetDedicatedServerPort() + "-" + (GetDedicatedServerPort() + GetClampedRoomCount() - 1);
    public bool CanManageRoom => EvaluateCanManageRoom();
    public string PlayerName
    {
        get => string.IsNullOrWhiteSpace(_playerName) ? (_playerName = SystemInfo.deviceName) : _playerName;
        set => _playerName = string.IsNullOrWhiteSpace(value) ? SystemInfo.deviceName : value.Trim();
    }

    public event Action OnLobbyChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this) { enabled = false; Destroy(gameObject); return; }
        Instance = this;
        _rt.BindOwner(this);
    }

    private void OnEnable()
    {
        if (Instance != this) return;
        _rt.BindOwner(this);
        SceneManager.sceneLoaded -= OnLocalSceneLoaded;
        SceneManager.sceneLoaded += OnLocalSceneLoaded;
        if (_hasStarted) _rt.EnsureCallbacks();
    }

    private void Start()
    {
        ResolveCoreComponents();
        _rt.Career.InitializeDedicatedProcessReporter(gameObject, GetGamePort());
        _rt.EnsureCallbacks();
        _hasStarted = true;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnLocalSceneLoaded;
        _rt.RemoveCallbacks();
    }

    private void OnDestroy()
    {
        _rt.ProfileSync.Unbind(this);
        if (_rt.State.IsReturningToLobby && !_rt.State.IsApplicationQuitting)
            _rt.Client.ReturnFlow.LogReturnState(this, _rt.State, "owner-destroyed-during-return");
        _rt.RemoveCallbacks();
        SceneManager.sceneLoaded -= OnLocalSceneLoaded;
        _rt.UnbindCurrentLobbyReference();
        if (Instance == this) Instance = null;
    }

    private void OnApplicationQuit() => _rt.State.IsApplicationQuitting = true;
    private void Update() => _rt.TickSettlement(_pvpSettlementDuration);

    /// <summary>绑定传输组件、房间状态预制体与房间发现器，供场景构建器与验证探针调用。</summary>
    public void BindCoreComponents(UnityTransport targetTransport, GameObject statePrefab, LanDiscovery targetDiscovery = null) { _transport = targetTransport; _lobbyStatePrefab = statePrefab; if (targetDiscovery != null) _discovery = targetDiscovery; }
    /// <summary>覆盖专用服地址、起始端口或槽位数量，供自动化验收与本地回环探针调用。</summary>
    public void OverrideDedicatedEndpoint(string address, int port = -1, int roomCount = -1) { if (address != null) _dedicatedServerAddress = address; if (port > 0) _dedicatedServerPort = port; if (roomCount > 0) _dedicatedServerRoomCount = roomCount; }
    /// <summary>采集单名玩家在专用服上的实时战绩快照，由 PvpPlayerCombat 在出生和击杀结算时调用。</summary>
    public void CaptureCareerPlayer(PvpPlayerCombat player) => _rt.Career.CaptureCareerPlayer(_rt.State, player);
    /// <summary>在已加载的 GameLobby 场景中启动空闲 PVP 专用服监听，由 DedicatedServerBootstrap 调用。</summary>
    public bool StartDedicatedPvpServer(int portOverride = 0) { ResolveCoreComponents(); return _rt.Server.StartServer(this, _rt.State, _transport, _rt.EnsureCallbacks, _rt.OnDedicatedServerStarted, portOverride); }
    /// <summary>自动挑选空闲专用服槽位并请求创建公开 PVP 房间，由自定义房间控制器调用。</summary>
    public bool TryCreateDedicatedPvpRoom(string roomName, out string message) => _rt.Client.TryCreateRoom(this, _rt.State, _rt.ProfileSync, _transport, _rt.EnsureCallbacks, roomName, out message);
    /// <summary>在指定专用服槽位上请求创建公开 PVP 房间，由自定义房间界面或烟雾探针调用。</summary>
    public bool TryCreateDedicatedPvpRoom(string roomName, LanDiscovery.RoomEntry server, out string message, CustomRoomRules? rules = null, string password = null) => _rt.Client.TryCreateRoomOnServer(this, _rt.State, _rt.ProfileSync, _transport, _rt.EnsureCallbacks, roomName, server, out message, rules, password);
    /// <summary>从已发现列表中挑选首个可加入公开房间并发起连接，由快捷入房逻辑调用。</summary>
    public bool TryJoinDedicatedPvpRoom(out string message) => _rt.Client.TryJoinAnyRoom(this, _rt.State, _rt.ProfileSync, _transport, _rt.EnsureCallbacks, out message);
    /// <summary>请求加入指定的公开专用服 PVP 房间，由房间列表界面或烟雾探针调用。</summary>
    public bool TryJoinDedicatedPvpRoom(LanDiscovery.RoomEntry room, out string message, string password = null, string inviter = null) => _rt.Client.TryJoinRoom(this, _rt.State, _rt.ProfileSync, _transport, _rt.EnsureCallbacks, room, out message, password, inviter);
    /// <summary>凭匹配服下发的专用服地址与端口连接组队匹配房间，由 PartyLobbyClient 调用。</summary>
    public bool TryJoinMatchedPvp(string address, int port, out string message) => _rt.Client.TryConnect(this, _rt.State, _rt.ProfileSync, _transport, _rt.EnsureCallbacks, LobbyConnectionOperation.JoinMatchedPvp, "团队对抗", address, port, out message);
    /// <summary>启动对配置端口池的专用服房间轮询探测，由自定义房间页面打开时调用。</summary>
    public bool StartDedicatedPvpRoomDiscovery(out string message) => _rt.Client.StartDiscovery(this, out message);
    /// <summary>立即触发一轮专用服房间状态刷新查询，由刷新按钮或探针调用。</summary>
    public void RefreshDedicatedPvpRoomDiscovery() => _discovery?.RefreshDedicatedPvpDiscovery();
    /// <summary>停止专用服房间轮询探测，由关闭房间列表或成功连接时调用。</summary>
    public void StopDedicatedPvpRoomDiscovery() => _discovery?.StopDedicatedPvpDiscovery();
    /// <summary>客户端主动断开当前房间并在必要时安全回载 GameLobby 场景，由大厅或对局退出菜单调用。</summary>
    public void LeaveRoom() => _rt.Client.ReturnFlow.LeaveRoom(this, _rt.State, _rt.ProfileSync);
    /// <summary>向服务器请求切换本地玩家的红蓝阵营，由房间分队按钮调用。</summary>
    public void SelectTeam(LobbyTeam team) { if (CurrentLobby != null && CurrentLobby.GameMode == LobbyGameMode.PVP && (team == LobbyTeam.Red || team == LobbyTeam.Blue)) CurrentLobby.RequestSetTeamServerRpc((byte)team); }
    /// <summary>向服务器请求切换本地玩家出战角色索引，由房间选人界面调用。</summary>
    public void SelectCharacter(byte characterIndex) { if (CurrentLobby != null && CurrentLobby.GameMode == LobbyGameMode.PVP && _pvpPlayerPrefabResourcePaths != null && characterIndex < _pvpPlayerPrefabResourcePaths.Length) CurrentLobby.RequestSetCharacterServerRpc(characterIndex); }
    /// <summary>房主尝试启动对局并在失败时输出告警日志，由快捷开始入口调用。</summary>
    public void StartGame() { if (!TryStartGame(out string reason)) Debug.LogWarning("[Lobby] " + reason); }
    /// <summary>房主校验开局条件并发起专用服或本地主机开局请求，由房间开始游戏按钮调用。</summary>
    public bool TryStartGame(out string message) => _rt.ExecuteTryStartGame(_pvpPlayerPrefabResourcePaths != null ? _pvpPlayerPrefabResourcePaths.Length : 0, out message);
    /// <summary>专用服处理房主开局 RPC 并启动全员配装核验流程，由 LobbyState 服务端调用。</summary>
    public void HandleDedicatedStartGameRequest(ulong requesterClientId) => _rt.MatchPrep.HandleStartGameRequest(this, _rt.State, _rt.SceneSpawn, requesterClientId);
    /// <summary>在客户端状态栏显示服务器返回的开局结果提示，由 LobbyState 客户端 RPC 调用。</summary>
    public void DisplayServerStartGameResult(string message) { _rt.State.ConnectionStatus = message; RaiseLobbyChanged(); }
    /// <summary>记录客户端开局前档案准备失败原因以中止本次开局，由 LobbyState 服务端调用。</summary>
    public void HandlePvpMatchPreparationFailure(ulong clientId, int preparationId, string error) => _rt.MatchPrep.HandlePreparationFailure(_rt.State, clientId, preparationId, error);
    /// <summary>客户端响应服务器开局前核验指令并上报最新账号票据，由 LobbyState 客户端 RPC 调用。</summary>
    public void PrepareLocalPvpMatchProfile(int preparationId) => _rt.ProfileSync.PrepareMatchProfile(this, _rt.State, preparationId);
    /// <summary>取消指定批次的客户端开局前档案核验等待，由 LobbyState 客户端 RPC 调用。</summary>
    public void CancelLocalPvpMatchPreparation(int preparationId) => _rt.ProfileSync.CancelMatchPreparation(preparationId);
    /// <summary>完成客户端配装刷新请求并更新状态提示，由 LobbyState 客户端 RPC 调用。</summary>
    public void CompleteLocalPvpProfileRefresh(int requestId, string error) => _rt.ProfileSync.CompleteRefresh(_rt.State, RaiseLobbyChanged, requestId, error);
    /// <summary>专用服核验客户端提交的配装刷新票据并回写房间列表，由 LobbyState 服务端 RPC 调用。</summary>
    public void HandlePvpProfileRefreshRequest(ulong clientId, string gameTicket, int requestId, int preparationId = 0) => DedicatedProfileRefreshVerifier.HandleRefreshRequest(this, _rt.State, _rt.MatchPrep, RaiseLobbyChanged, clientId, gameTicket, requestId, preparationId);
    /// <summary>按当前房间分队解析指定客户端的基地出生点，由生成与测试流程调用。</summary>
    public bool TryGetPvpSpawnForClient(ulong clientId, out Vector3 position, out Quaternion rotation) => TryGetPvpSpawnForClient(clientId, CurrentLobby != null ? CurrentLobby.GetPlayerTeam(clientId) : LobbyTeam.None, out position, out rotation);
    /// <summary>按指定阵营快照解析客户端在基地内的出生位置与朝向，由首次生成与复活协程调用。</summary>
    public bool TryGetPvpSpawnForClient(ulong clientId, LobbyTeam assignedTeam, out Vector3 position, out Quaternion rotation) => _rt.SceneSpawn.TryGetPvpSpawnForClient(this, _rt.State, clientId, assignedTeam, out position, out rotation);
    /// <summary>注册网络生成的 LobbyState 实例并订阅房间变更，由 LobbyState.OnNetworkSpawn 调用。</summary>
    public void RegisterLobby(LobbyState lobby) => _rt.RegisterLobby(lobby);
    /// <summary>向对局玩家注册表登记已生成的 PVP 玩家实例，由 PvpPlayerCombat.OnNetworkSpawn 调用。</summary>
    public void RegisterPlayer(PvpPlayerCombat player) => _rt.State.Players.Register(player);
    /// <summary>从对局玩家注册表移除反生成的 PVP 玩家实例，由 PvpPlayerCombat 反生成时调用。</summary>
    public void UnregisterPlayer(PvpPlayerCombat player) => _rt.State.Players.Unregister(player);
    /// <summary>读取当前房间内全体成员昵称列表，由房间 UI 查询调用。</summary>
    public List<string> GetPlayerNames() => CurrentLobby != null ? CurrentLobby.GetPlayerNames() : new List<string>();
    /// <summary>读取当前房间名称，若尚未入房则返回空字符串，由大厅 UI 查询调用。</summary>
    public string GetRoomName() => CurrentLobby != null ? CurrentLobby.GetRoomName() : string.Empty;

    internal int GetGamePort() => _transport != null ? _transport.ConnectionData.Port : 7777;
    internal string NormalizeDedicatedServerAddress() => string.IsNullOrWhiteSpace(_dedicatedServerAddress) ? string.Empty : _dedicatedServerAddress.Trim();
    internal int GetDedicatedServerPort() => Mathf.Clamp(_dedicatedServerPort, 1, ushort.MaxValue - LanDiscovery.DedicatedDiscoveryPortOffset);
    internal void RaiseLobbyChanged() => OnLobbyChanged?.Invoke();
    internal void UnbindCurrentLobbyReference() => _rt.UnbindCurrentLobbyReference();

    internal string AccountFor(ulong id) => _rt.State.ClientProfiles.TryGetValue(id, out var profile) ? profile.accountId : null;

    internal void DissolveRoom() => _rt.Server.ReturnCoordinator.DissolveDedicatedRoom(
        this, _rt.State, _rt.MatchPrep, UnbindCurrentLobbyReference, RaiseLobbyChanged);

    private void OnLocalSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == GameFlowScenes.PvpMatch && CurrentLobby != null && CurrentLobby.Rules.Value.map == 1)
        {
            // 双端同步移除中场两组斜置集装箱，打开中线，保留两侧掩体及双方基地。
            SceneHierarchyLookup.FindInScene(scene, "集装箱4")?.SetActive(false);
            SceneHierarchyLookup.FindInScene(scene, "集装箱4 (1)")?.SetActive(false);
        }
        _rt.Client.ReturnFlow.OnLocalSceneLoaded(this, _rt.State, scene);
    }
    private int GetClampedRoomCount() => Mathf.Clamp(_dedicatedServerRoomCount, 1, Mathf.Max(1, ushort.MaxValue - (GetDedicatedServerPort() + LanDiscovery.DedicatedDiscoveryPortOffset) + 1));
    private void ResolveCoreComponents() { if (_transport == null && NetworkManager.Singleton != null) NetworkManager.Singleton.TryGetComponent(out _transport); if (_transport == null) TryGetComponent(out _transport); if (_discovery == null) TryGetComponent(out _discovery); }
    private bool EvaluateCanManageRoom()
    {
        NetworkManager net = NetworkManager.Singleton;
        if (net == null || CurrentLobby == null) return false;
        if (CurrentLobby.GameMode == LobbyGameMode.PVP && _rt.State.IsDedicatedPvpSession)
            return net.IsClient && CurrentLobby.IsRoomOwner(net.LocalClientId);
        return net.IsHost;
    }
}
