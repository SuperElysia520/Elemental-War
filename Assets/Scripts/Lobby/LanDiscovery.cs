using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

internal static class LanDiscoveryNetHelper
{
    public static bool TryDecodeUtf8(byte[] data, out string result)
    {
        try { result = Encoding.UTF8.GetString(data); return true; }
        catch { result = null; return false; }
    }

    public static bool TryResolveIpv4(string address, out IPAddress resolvedAddress)
    {
        resolvedAddress = null;
        if (string.IsNullOrWhiteSpace(address)) return false;
        string normalized = address.Trim();
        if (IPAddress.TryParse(normalized, out IPAddress parsed))
        {
            if (parsed.AddressFamily != AddressFamily.InterNetwork) return false;
            resolvedAddress = parsed;
            return true;
        }
        try
        {
            IPAddress[] addresses = Dns.GetHostAddresses(normalized);
            for (int i = 0; i < addresses.Length; i++)
            {
                if (addresses[i].AddressFamily != AddressFamily.InterNetwork) continue;
                resolvedAddress = addresses[i];
                return true;
            }
        }
        catch (Exception e) { Debug.LogWarning("[PVP Discovery] DNS 解析失败：" + e.Message); }
        return false;
    }

    public static IPEndPoint[] BuildQueryEndpoints(IPAddress address, int startPort, int count, int portOffset)
    {
        var endpoints = new IPEndPoint[count];
        for (int i = 0; i < count; i++) endpoints[i] = new IPEndPoint(address, startPort + i + portOffset);
        return endpoints;
    }

    public static bool HasEntryChanged(LanDiscovery.RoomEntry entry, in LanDiscovery.RoomPayload payload) =>
        entry.code != payload.code || !entry.rules.Equals(payload.rules) || entry.roomName != payload.roomName || entry.currentPlayers != payload.currentPlayers ||
        entry.maxPlayers != payload.maxPlayers || entry.isStarted != payload.isStarted ||
        entry.gamePort != payload.gamePort || entry.gameMode != (LobbyGameMode)payload.gameMode ||
        !entry.isDedicatedPvp || entry.hasRoom != payload.hasRoom || entry.canCreate != payload.canCreate ||
        entry.serverVersion != payload.serverVersion || entry.accountProtocolVersion != payload.accountProtocolVersion;

    public static void ApplyPayload(LanDiscovery.RoomEntry entry, in LanDiscovery.RoomPayload payload, IPEndPoint remote, float seenAt)
    {
        entry.code = payload.code; entry.rules = payload.rules;
        entry.roomName = payload.roomName; entry.currentPlayers = payload.currentPlayers;
        entry.maxPlayers = payload.maxPlayers; entry.isStarted = payload.isStarted;
        entry.gamePort = payload.gamePort; entry.gameMode = (LobbyGameMode)payload.gameMode;
        if (entry.hostEndPoint == null || !Equals(entry.hostEndPoint.Address, remote.Address) || entry.hostEndPoint.Port != payload.gamePort)
            entry.hostEndPoint = new IPEndPoint(remote.Address, payload.gamePort);
        entry.lastSeenTime = seenAt; entry.isDedicatedPvp = true;
        entry.hasRoom = payload.hasRoom; entry.canCreate = payload.canCreate;
        entry.serverVersion = payload.serverVersion; entry.accountProtocolVersion = payload.accountProtocolVersion;
    }
}

/// <summary>专用服务器房间发现组件：服务端响应 UDP 定向状态查询，客户端轮询并维护房间槽位表。</summary>
public class LanDiscovery : MonoBehaviour
{
    public const int DedicatedDiscoveryPortOffset = 41000;
    public const int AccountProtocolVersion = 8;
    private const string DedicatedQueryHeader = "FPS-PVP-DISC-QUERY";
    private const string DedicatedResponsePrefix = "FPS-PVP-DISC-RESPONSE|";

    private static readonly byte[] DedicatedQueryBytes = Encoding.UTF8.GetBytes(DedicatedQueryHeader);
    private static readonly Comparison<RoomEntry> RoomNameComparison = CompareRoomEntries;

    [Tooltip("房间在多少秒内没有收到心跳就视为失效")] public float roomTimeout = 4f;
    [Tooltip("公网 PVP 服务器状态查询间隔（秒）")] public float dedicatedQueryInterval = 1f;

    [Serializable]
    public struct RoomPayload
    {
        public int code;
        public CustomRoomRules rules;
        public string roomName, serverVersion;
        public int currentPlayers, maxPlayers, gamePort, accountProtocolVersion;
        public byte gameMode;
        public bool isStarted, hasRoom, canCreate;
    }

    public class RoomEntry
    {
        public int code;
        public CustomRoomRules rules;
        public string roomName, serverVersion;
        public int currentPlayers, maxPlayers, gamePort, accountProtocolVersion;
        public LobbyGameMode gameMode;
        public IPEndPoint hostEndPoint;
        public float lastSeenTime;
        public bool isStarted, isDedicatedPvp, hasRoom, canCreate;
    }

    private readonly Dictionary<string, RoomEntry> _rooms = new Dictionary<string, RoomEntry>();
    private readonly List<RoomEntry> _roomList = new List<RoomEntry>();
    private readonly List<string> _staleKeys = new List<string>(16);
    private readonly StringBuilder _keyBuilder = new StringBuilder(48);

    private UdpClient _responderClient, _queryClient;
    private IPEndPoint[] _queryEndpoints = Array.Empty<IPEndPoint>();
    private bool _isResponderRunning, _isQuerying;
    private float _nextQueryTime;
    private int _roomCode;
    private CustomRoomRules _rules;
    private string _dedicatedRoomName = string.Empty;
    private int _dedicatedCurrentPlayers, _dedicatedMaxPlayers = 10, _dedicatedGamePort;
    private bool _dedicatedIsStarted, _dedicatedHasRoom, _dedicatedCanCreate;

    public IReadOnlyList<RoomEntry> Rooms => _roomList;
    public int DedicatedPvpServerCount => CountDedicatedServers(false);
    public int DedicatedPvpIdleServerCount => CountDedicatedServers(true);
    public event Action OnRoomsChanged;

    private static int CompareRoomEntries(RoomEntry left, RoomEntry right) => string.Compare(left.roomName, right.roomName, StringComparison.Ordinal);

    /// <summary>启动专用服 UDP 状态查询监听端口，由专用服引导流程在开服时调用。</summary>
    public bool StartDedicatedPvpResponder(int gamePort, int maxPlayers)
    {
        StopDedicatedPvpResponder();
        int queryPort = gamePort + DedicatedDiscoveryPortOffset;
        if (gamePort <= 0 || gamePort > ushort.MaxValue || queryPort > ushort.MaxValue)
        {
            Debug.LogError("[PVP Discovery] 无效的游戏端口：" + gamePort);
            return false;
        }
        try
        {
            _responderClient = new UdpClient(new IPEndPoint(IPAddress.Any, queryPort));
            _dedicatedGamePort = gamePort; _dedicatedMaxPlayers = Mathf.Max(1, maxPlayers);
            _dedicatedRoomName = string.Empty; _dedicatedCurrentPlayers = 0;
            _dedicatedIsStarted = false; _dedicatedHasRoom = false; _dedicatedCanCreate = true;
            _isResponderRunning = true;
            Debug.Log("[PVP Discovery] 状态查询监听 0.0.0.0:" + queryPort + "，对应游戏端口 " + gamePort);
            return true;
        }
        catch (Exception e) { Debug.LogError("[PVP Discovery] 无法监听状态查询端口 " + queryPort + "：" + e.Message); StopDedicatedPvpResponder(); return false; }
    }

    /// <summary>更新专用服当前对外广播的房间快照字段，由大厅总控在人数或状态变更时调用。</summary>
    public void UpdateDedicatedPvpStatus(string roomName, int currentPlayers, int maxPlayers, bool isStarted, bool hasRoom, bool canCreate, int code, CustomRoomRules rules)
    {
        _roomCode = code; _rules = rules;
        _dedicatedRoomName = roomName ?? string.Empty;
        _dedicatedCurrentPlayers = Mathf.Max(0, currentPlayers);
        _dedicatedMaxPlayers = Mathf.Max(1, maxPlayers);
        _dedicatedIsStarted = isStarted; _dedicatedHasRoom = hasRoom; _dedicatedCanCreate = canCreate;
    }

    /// <summary>停止专用服状态查询响应套接字，由专用服销毁或重启监听时调用。</summary>
    public void StopDedicatedPvpResponder()
    {
        _isResponderRunning = false;
        if (_responderClient != null) { _responderClient.Close(); _responderClient = null; }
    }

    /// <summary>启动客户端定向轮询指定专用服端口池，由进入自定义房间浏览页时调用。</summary>
    public bool StartDedicatedPvpDiscovery(string serverAddress, int startPort, int portCount)
    {
        StopDedicatedPvpDiscovery();
        if (!LanDiscoveryNetHelper.TryResolveIpv4(serverAddress, out IPAddress resolvedAddress))
        {
            Debug.LogError("[PVP Discovery] 无法解析服务器地址：" + serverAddress);
            return false;
        }
        if (startPort <= 0 || startPort > ushort.MaxValue || portCount <= 0 || startPort + portCount - 1 + DedicatedDiscoveryPortOffset > ushort.MaxValue)
        {
            Debug.LogError("[PVP Discovery] 无效的服务器端口范围：" + startPort + "，数量=" + portCount);
            return false;
        }
        try
        {
            _queryClient = new UdpClient(AddressFamily.InterNetwork);
            _queryClient.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
            _queryEndpoints = LanDiscoveryNetHelper.BuildQueryEndpoints(resolvedAddress, startPort, portCount, DedicatedDiscoveryPortOffset);
            _isQuerying = true; _nextQueryTime = 0f;
            RemoveDedicatedPvpRooms();
            return true;
        }
        catch (Exception e) { Debug.LogError("[PVP Discovery] 启动服务器查询失败：" + e.Message); StopDedicatedPvpDiscovery(); return false; }
    }

    /// <summary>立即重置下次轮询计时器以触发即时刷新，由玩家点击刷新房间列表时调用。</summary>
    public void RefreshDedicatedPvpDiscovery() { if (_isQuerying) _nextQueryTime = 0f; }

    /// <summary>停止客户端定向轮询并清空已发现的专用服槽位，由进入房间或离开浏览页时调用。</summary>
    public void StopDedicatedPvpDiscovery()
    {
        _isQuerying = false;
        if (_queryClient != null) { _queryClient.Close(); _queryClient = null; }
        _queryEndpoints = Array.Empty<IPEndPoint>();
        RemoveDedicatedPvpRooms();
    }

    /// <summary>挑选端口号最小的空闲可建房专用服槽位，供创建自定义房间流程调用。</summary>
    public bool TryGetIdleDedicatedPvpServer(out RoomEntry server)
    {
        server = null;
        foreach (RoomEntry entry in _rooms.Values)
            if (entry.isDedicatedPvp && entry.canCreate && (server == null || entry.gamePort < server.gamePort)) server = entry;
        return server != null;
    }

    private void Update()
    {
        if (_isResponderRunning) ReceiveDedicatedPvpQueries();
        if (!_isQuerying) return;
        if (Time.unscaledTime >= _nextQueryTime)
        {
            _nextQueryTime = Time.unscaledTime + Mathf.Max(0.25f, dedicatedQueryInterval);
            SendDedicatedPvpQueries();
        }
        ReceiveDedicatedPvpResponses();
        PruneStaleRooms();
    }

    private void ReceiveDedicatedPvpQueries()
    {
        if (_responderClient == null) return;
        while (_responderClient.Available > 0)
        {
            IPEndPoint remote = null;
            byte[] data = _responderClient.Receive(ref remote);
            if (!LanDiscoveryNetHelper.TryDecodeUtf8(data, out string text) || !string.Equals(text, DedicatedQueryHeader, StringComparison.Ordinal)) continue;
            var payload = new RoomPayload { code = _roomCode, rules = _rules, roomName = _rules.privacy == RoomPrivacy.InviteOnly ? "" : _dedicatedRoomName, currentPlayers = _dedicatedCurrentPlayers, maxPlayers = _dedicatedMaxPlayers, isStarted = _dedicatedIsStarted, gamePort = _dedicatedGamePort, gameMode = (byte)LobbyGameMode.PVP, hasRoom = _dedicatedHasRoom, canCreate = _dedicatedCanCreate, serverVersion = Application.version, accountProtocolVersion = AccountProtocolVersion };
            byte[] response = Encoding.UTF8.GetBytes(DedicatedResponsePrefix + JsonUtility.ToJson(payload));
            try { _responderClient.Send(response, response.Length, remote); }
            catch (Exception e) { Debug.LogWarning("[PVP Discovery] 返回服务器状态失败：" + e.Message); }
        }
    }

    private void SendDedicatedPvpQueries()
    {
        if (_queryClient == null) return;
        for (int i = 0; i < _queryEndpoints.Length; i++)
        {
            try { _queryClient.Send(DedicatedQueryBytes, DedicatedQueryBytes.Length, _queryEndpoints[i]); }
            catch (Exception e) { Debug.LogWarning("[PVP Discovery] 查询端口 " + _queryEndpoints[i].Port + " 失败：" + e.Message); }
        }
    }

    private void ReceiveDedicatedPvpResponses()
    {
        if (_queryClient == null) return;
        while (_queryClient.Available > 0)
        {
            IPEndPoint remote = null;
            try { HandleIncoming(_queryClient.Receive(ref remote), remote); }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionReset || ex.SocketErrorCode == SocketError.ConnectionRefused) { }
        }
    }

    private void HandleIncoming(byte[] data, IPEndPoint remote)
    {
        if (!LanDiscoveryNetHelper.TryDecodeUtf8(data, out string text) || !text.StartsWith(DedicatedResponsePrefix, StringComparison.Ordinal)) return;
        RoomPayload payload;
        try { payload = JsonUtility.FromJson<RoomPayload>(text.Substring(DedicatedResponsePrefix.Length)); }
        catch { return; }
        string key = _keyBuilder.Clear().Append("PVP|").Append(remote.Address).Append(':').Append(payload.gamePort).ToString();
        if (!_rooms.TryGetValue(key, out RoomEntry entry)) { entry = new RoomEntry(); _rooms[key] = entry; }
        bool changed = LanDiscoveryNetHelper.HasEntryChanged(entry, in payload);
        LanDiscoveryNetHelper.ApplyPayload(entry, in payload, remote, Time.unscaledTime);
        RefreshRoomList();
        if (changed) OnRoomsChanged?.Invoke();
    }

    private void PruneStaleRooms()
    {
        if (_rooms.Count == 0) return;
        _staleKeys.Clear();
        float now = Time.unscaledTime;
        foreach (KeyValuePair<string, RoomEntry> pair in _rooms)
            if (now - pair.Value.lastSeenTime > roomTimeout) _staleKeys.Add(pair.Key);
        if (_staleKeys.Count == 0) return;
        for (int i = 0; i < _staleKeys.Count; i++) _rooms.Remove(_staleKeys[i]);
        RefreshRoomList(); OnRoomsChanged?.Invoke();
    }

    /// <summary>按最新房间字典重建排序后的只读列表，供自定义房间视图读取。</summary>
    public void RefreshRoomList()
    {
        _roomList.Clear();
        foreach (RoomEntry entry in _rooms.Values) _roomList.Add(entry);
        _roomList.Sort(RoomNameComparison);
    }

    private int CountDedicatedServers(bool idleOnly)
    {
        int count = 0;
        foreach (RoomEntry entry in _rooms.Values)
            if (entry.isDedicatedPvp && (!idleOnly || entry.canCreate)) count++;
        return count;
    }

    private void RemoveDedicatedPvpRooms()
    {
        if (_rooms.Count == 0) return;
        _staleKeys.Clear();
        foreach (KeyValuePair<string, RoomEntry> pair in _rooms)
            if (pair.Value.isDedicatedPvp) _staleKeys.Add(pair.Key);
        if (_staleKeys.Count == 0) return;
        for (int i = 0; i < _staleKeys.Count; i++) _rooms.Remove(_staleKeys[i]);
        RefreshRoomList(); OnRoomsChanged?.Invoke();
    }

    private void OnDestroy() { StopDedicatedPvpResponder(); StopDedicatedPvpDiscovery(); }
}
