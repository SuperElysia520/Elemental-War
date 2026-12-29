using System;
using System.Collections;
using UnityEngine;

/// <summary>战前 5 人匹配队伍与公开房间列表 HTTP 客户端，负责队伍状态同步、建房/加房请求与实测 RTT 采样。</summary>
public sealed class PartyLobbyClient : MonoBehaviour
{
    private const float MATCHING_POLL_INTERVAL_SECONDS = 1f;
    private const float IDLE_POLL_INTERVAL_SECONDS = 10f;

    public static PartyLobbyClient Instance { get; private set; }
    public PartyData Party { get; private set; }
    public PartyData[] Rooms { get; private set; } = new PartyData[0];
    public string Status { get; private set; } = string.Empty;
    public bool IsBusy { get; private set; }
    public bool BrowseRooms { get; set; }
    public long LastServerUnixSeconds { get; private set; }
    public float LastStateSyncedUnscaledTime { get; private set; }
    public int LastPingMilliseconds { get; private set; }
    public event Action Changed;
    public bool IsOwner => Party != null && Account.IsAuthenticated && Party.ownerAccountId == Account.Profile.accountId;
    public bool LocalReady => Account.IsAuthenticated && PartyRequestPayloadBuilder.IsMemberReady(Party, Account.Profile.accountId);

    private AccountClient Account => AccountClient.EnsureInstance();
    private readonly PartyMatchHandoffTracker _handoffTracker = new PartyMatchHandoffTracker();
    private bool _isRequesting;
    private bool _isRefreshRequested;
    private int _identityGeneration;
    private string _accountId;

    /// <summary>获取或挂载全局唯一的队伍通信组件，由大厅初始化与会话桥接调用，按需在 AccountClient 节点创建实例。</summary>
    public static PartyLobbyClient EnsureInstance()
    {
        if (Instance == null)
        {
            AccountClient account = AccountClient.EnsureInstance();
            Instance = account.GetComponent<PartyLobbyClient>() ?? account.gameObject.AddComponent<PartyLobbyClient>();
        }
        return Instance;
    }

    private void Awake()
    {
        Application.runInBackground = true;
        Instance = this;
        Account.ProfileChanged += OnProfileChanged;
        OnProfileChanged(Account.Profile);
        StartCoroutine(PollLoop());
    }
    private void OnDestroy()
    {
        if (AccountClient.Instance != null) AccountClient.Instance.ProfileChanged -= OnProfileChanged;
        if (Instance == this) Instance = null;
    }

    private void OnProfileChanged(PlayerProfileData profile)
    {
        string nextAccountId = profile != null ? profile.accountId : null;
        if (nextAccountId == _accountId) return;
        _accountId = nextAccountId;
        _identityGeneration++;
        Party = null; Rooms = new PartyData[0];
        _handoffTracker.Reset();
        LastServerUnixSeconds = 0; LastStateSyncedUnscaledTime = 0f; LastPingMilliseconds = 0;
        _isRefreshRequested = nextAccountId != null;
        Status = profile == null ? "请先登录账号。" : string.Empty;
        Changed?.Invoke();
    }

    /// <summary>以默认配置快捷创建公开 5 人队伍，由大厅主页一键建队调用。</summary>
    public void Create() => Create(null);
    /// <summary>以默认配置创建公开队伍并在完成后回调结果，由大厅控制器调用。</summary>
    public void Create(Action<bool> completed) => Command("/api/party/create", null, completed);
    /// <summary>携带自定义房间名、地图、人数上限与可选密码创建房间，由房间列表建房弹窗确认时调用。</summary>
    public void Create(FPS.UI.PartyRoomCreateOptions options, Action<bool> completed = null) =>
        Command("/api/party/create", PartyRequestPayloadBuilder.BuildCreateJson(options), completed);
    /// <summary>请求加入公开免密队伍，由房间卡片直接加入或快速加入调用。</summary>
    public void Join(string partyId) => Join(partyId, null, null);
    /// <summary>携带可选密码请求加入指定队伍并在完成后回调结果，由密码房加入弹窗或协调器调用。</summary>
    public void Join(string partyId, string password, Action<bool> completed = null) =>
        Command("/api/party/join", PartyRequestPayloadBuilder.BuildJoinJson(partyId, password), completed);
    /// <summary>切换当前非房主队员的准备状态，由大厅主页准备按钮调用。</summary>
    public void ToggleReady() => Command("/api/party/ready", PartyRequestPayloadBuilder.BuildReadyJson(!LocalReady));
    /// <summary>显式取消当前队员准备状态以中断队伍匹配队列，由全局匹配状态栏调用。</summary>
    public void CancelReady() => Command("/api/party/ready", PartyRequestPayloadBuilder.BuildReadyJson(false));
    /// <summary>房主发起队伍进入匹配队列请求，由大厅主页开始匹配按钮调用。</summary>
    public void StartMatching() => Command("/api/party/queue");
    /// <summary>房主取消当前匹配队列请求，由大厅主页或匹配状态栏取消按钮调用。</summary>
    public void CancelMatching() => Command("/api/party/cancel");
    /// <summary>离开或解散当前所在队伍，由离开队伍按钮调用。</summary>
    public void Leave(Action<bool> completed = null) => Command("/api/party/leave", null, completed);
    /// <summary>立即发起一次房间列表刷新请求，由进入房间列表页或点击刷新按钮调用。</summary>
    public void RefreshRooms() { if (!_isRequesting) StartCoroutine(ReadRooms()); }
    /// <summary>标记下一轮立即同步自身队伍状态，由社交接受邀请等外部流程调用。</summary>
    public void RefreshParty() => _isRefreshRequested = true;

    private void ReportMatchConnectFailure() => Command("/api/party/fail");
    private void HandleConnectionRejected(string reason) { Status = reason; Changed?.Invoke(); }
    private bool ShouldWakePoll(float nextPollTime) =>
        Time.realtimeSinceStartup >= nextPollTime || (_isRefreshRequested && Account.IsAuthenticated && !_isRequesting && !IsBusy);

    private void Command(string route, string body = null, Action<bool> completed = null)
    {
        if (IsBusy || !Account.IsAuthenticated)
        {
            Status = !Account.IsAuthenticated ? "请先登录账号。" : "队伍请求正在处理中。";
            Changed?.Invoke();
            completed?.Invoke(false);
            return;
        }
        IsBusy = true;
        Status = route == "/api/party/create" ? "正在创建队伍…" : "正在处理队伍请求…";
        Changed?.Invoke();
        StartCoroutine(SendCommand(route, body, completed));
    }

    private IEnumerator SendCommand(string route, string body, Action<bool> completed)
    {
        while (_isRequesting) yield return null;
        _isRequesting = true;
        int generation = _identityGeneration;
        bool isSuccess = false;
        float requestStart = Time.realtimeSinceStartup;
        yield return Account.PartyRequest("POST", route, body, (response, status, error) =>
        {
            if (generation != _identityGeneration) return;
            RecordPingSampleIfValid(requestStart, error);
            isSuccess = ApplyState(response, error);
            if (isSuccess && route == "/api/party/create" && Party == null)
            { isSuccess = false; Status = "创建队伍未成功，请重试。"; }
        });
        _isRequesting = false; IsBusy = false;
        if (isSuccess && route == "/api/party/queue") _isRefreshRequested = true;
        if (isSuccess && Party == null) Status = string.Empty;
        Changed?.Invoke();
        completed?.Invoke(isSuccess);
    }

    private IEnumerator PollLoop()
    {
        while (true)
        {
            if (Account.IsAuthenticated && !_isRequesting && !IsBusy) yield return PollOnce();
            float interval = Party?.state == "Matching" ? MATCHING_POLL_INTERVAL_SECONDS : IDLE_POLL_INTERVAL_SECONDS;
            float nextPollTime = Time.realtimeSinceStartup + interval;
            while (!ShouldWakePoll(nextPollTime)) yield return null;
        }
    }

    private IEnumerator PollOnce()
    {
        _isRefreshRequested = false;
        _isRequesting = true;
        int generation = _identityGeneration;
        float requestStart = Time.realtimeSinceStartup;
        yield return Account.PartyRequest("GET", "/api/party", null, (body, status, error) =>
        {
            if (generation != _identityGeneration) return;
            RecordPingSampleIfValid(requestStart, error);
            ApplyState(body, error);
        });
        _isRequesting = false;
        if (BrowseRooms && !IsBusy) yield return ReadRooms();
        _handoffTracker.FollowMatch(Party, IsBusy, ReportMatchConnectFailure, HandleConnectionRejected);
    }

    private IEnumerator ReadRooms()
    {
        _isRequesting = true;
        int generation = _identityGeneration;
        float requestStart = Time.realtimeSinceStartup;
        yield return Account.PartyRequest("GET", "/api/party/rooms", null, (body, status, error) =>
        {
            if (generation != _identityGeneration) return;
            RecordPingSampleIfValid(requestStart, error);
            if (!string.IsNullOrEmpty(error)) Status = error;
            else if (PartyRequestPayloadBuilder.TryParseRooms(body, out PartyData[] parsed)) Rooms = parsed;
            else Status = "房间列表数据不完整，请刷新重试。";
            Changed?.Invoke();
        });
        _isRequesting = false;
    }

    private void RecordPingSampleIfValid(float startedAtRealtime, string error)
    {
        if (!string.IsNullOrEmpty(error)) return;
        LastPingMilliseconds = PartyRequestPayloadBuilder.SmoothPingMilliseconds(
            LastPingMilliseconds, Mathf.Max(0f, Time.realtimeSinceStartup - startedAtRealtime));
    }

    private bool ApplyState(string body, string error)
    {
        if (!string.IsNullOrEmpty(error)) { Status = error; Changed?.Invoke(); return false; }
        PartyStateData state;
        try { state = PartyStateData.FromJson(body); }
        catch (ArgumentException) { Status = "队伍数据不完整，请重试。"; Changed?.Invoke(); return false; }
        if (state == null) { Status = "队伍数据不完整，请重试。"; Changed?.Invoke(); return false; }
        Party = state.party;
        if (state.serverUnixSeconds > 0) LastServerUnixSeconds = state.serverUnixSeconds;
        LastStateSyncedUnscaledTime = Time.unscaledTime;
        Status = PartyRequestPayloadBuilder.ResolveDefaultStatusMessage(Party, state.message);
        Changed?.Invoke();
        return true;
    }
}
