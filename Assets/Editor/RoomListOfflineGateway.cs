using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FPS.UI;
using UnityEngine;

/// <summary>房间列表 Play Mode 离线端到端测试网关：模拟账号会话、多状态房间列表、带参数建房及密码房校验。</summary>
internal sealed class RoomListOfflineGateway
{
    [Serializable]
    private sealed class OfflineAuthResponse
    {
        public string accessToken;
        public long expiresAtUnixSeconds;
        public PlayerProfileData profile;
    }

    [Serializable]
    private struct OfflineCreatePayload
    {
        public string roomName;
        public string mapName;
        public int maxMembers;
        public string password;
    }

    [Serializable]
    private struct OfflineJoinPayload
    {
        public string partyId;
        public string password;
    }

    private readonly Dictionary<string, string> _roomPasswords = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        { "room-2", "8866" },
        { "room-3", "9999" }
    };

    public readonly PlayerProfileData LocalProfile = new PlayerProfileData
    {
        accountId = "playmode-local-player",
        uid = AccountUid.First,
        username = "roomlist_tester",
        avatarId = 0,
        appearance = CharacterAppearanceData.Default,
        loadout = PvpLoadoutData.Default,
        personal = new PersonalProfileData { displayName = "初始旅行者", gender = 2, signature = "准备出发" }
    };

    public PartyData ActiveParty;
    public PartyRoomCreateOptions LastCreatedOptions;
    public int CreateCount;

    public Task<(long status, string response, string error)> HandleAsync(string method, string route, string body, string token)
    {
        if (route == "/api/auth/check-registration")
            return Task.FromResult((200L, "{\"registered\":true}", string.Empty));
        if (route == "/api/auth/login" || route == "/api/auth/register")
        {
            string json = JsonUtility.ToJson(new OfflineAuthResponse
            {
                accessToken = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
                expiresAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 3600,
                profile = LocalProfile
            });
            return Task.FromResult((200L, json, string.Empty));
        }
        if (method == "GET" && route == "/api/profile")
            return Task.FromResult((200L, JsonUtility.ToJson(LocalProfile), string.Empty));
        if (route == "/api/social")
            return Task.FromResult((200L, "{\"contacts\":[],\"messages\":[],\"partyId\":\"\"}", string.Empty));
        if (route == "/api/party/rooms")
        {
            string roomsJson = JsonUtility.ToJson(new PartyRoomListData { rooms = RoomListSampleDataFactory.CreateSampleRooms() });
            return Task.FromResult((200L, roomsJson, string.Empty));
        }
        if (route == "/api/party/create") return Task.FromResult(HandleCreate(body));
        if (route == "/api/party/join") return Task.FromResult(HandleJoin(body));
        if (route == "/api/party/leave") { ActiveParty = null; }

        string stateJson = JsonUtility.ToJson(new PartyStateData
        {
            party = ActiveParty,
            serverUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        });
        return Task.FromResult((200L, stateJson, string.Empty));
    }

    private (long, string, string) HandleCreate(string body)
    {
        CreateCount++;
        OfflineCreatePayload req = string.IsNullOrWhiteSpace(body) ? default : JsonUtility.FromJson<OfflineCreatePayload>(body);
        int cap = req.maxMembers >= 2 && req.maxMembers <= 5 ? req.maxMembers : 5;
        bool hasPwd = !string.IsNullOrEmpty(req.password);
        LastCreatedOptions = new FPS.UI.PartyRoomCreateOptions
        {
            RoomName = string.IsNullOrWhiteSpace(req.roomName) ? "团队对抗" : req.roomName,
            MapName = string.IsNullOrWhiteSpace(req.mapName) ? "测试地图1" : req.mapName,
            MaxMembers = cap,
            Password = req.password ?? string.Empty
        };
        ActiveParty = new PartyData
        {
            id = "created-party-" + CreateCount,
            name = LastCreatedOptions.RoomName,
            mapName = LastCreatedOptions.MapName,
            ownerAccountId = LocalProfile.accountId,
            state = "Waiting",
            maxMembers = cap,
            hasPassword = hasPwd,
            members = new[] { new PartyMemberData { profile = LocalProfile, ready = true } }
        };
        return (200L, JsonUtility.ToJson(new PartyStateData { party = ActiveParty }), string.Empty);
    }

    private (long, string, string) HandleJoin(string body)
    {
        OfflineJoinPayload req = JsonUtility.FromJson<OfflineJoinPayload>(body);
        PartyData[] rooms = RoomListSampleDataFactory.CreateSampleRooms();
        PartyData target = null;
        for (int i = 0; i < rooms.Length; i++)
        {
            if (rooms[i].id == req.partyId) { target = rooms[i]; break; }
        }
        if (target == null) return (409L, "{\"code\":\"party_gone\",\"message\":\"队伍已解散。\"}", "队伍已解散。");
        if (_roomPasswords.TryGetValue(target.id, out string expectedPwd) && req.password != expectedPwd)
            return (403L, "{\"code\":\"wrong_password\",\"message\":\"房间密码错误，请重新输入。\"}", "房间密码错误，请重新输入。");

        var joinedMembers = new List<PartyMemberData>(target.members)
        {
            new PartyMemberData { profile = LocalProfile, ready = false }
        };
        target.members = joinedMembers.ToArray();
        ActiveParty = target;
        return (200L, JsonUtility.ToJson(new PartyStateData { party = ActiveParty }), string.Empty);
    }
}
