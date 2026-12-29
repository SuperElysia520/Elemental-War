using System;
using UnityEngine;

[Serializable]
public sealed class PartyMemberData
{
    public PlayerProfileData profile;
    public bool ready;
}

[Serializable]
public sealed class PartyMatchData
{
    public string matchId;
    public string serverAddress;
    public int serverPort;
    public byte team;
}

[Serializable]
public sealed class PartyData
{
    public string id;
    public string name;
    public string mapName;
    public string ownerAccountId;
    public string state;
    public PartyMemberData[] members;
    public PartyMatchData match;
    public long queuedAtUnixSeconds;
    public int estimatedWaitSeconds;
    public int maxMembers;
    public bool hasPassword;
}

[Serializable]
public sealed class PartyStateData
{
    public PartyData party;
    public string message;
    public long serverUnixSeconds;

    /// <summary>反序列化服务端队伍状态响应并清理 JsonUtility 空壳对象，由队伍网络客户端调用，无外部副作用。</summary>
    public static PartyStateData FromJson(string body)
    {
        PartyStateData state = JsonUtility.FromJson<PartyStateData>(body);
        if (state != null && state.party != null)
        {
            if (string.IsNullOrEmpty(state.party.id)) state.party = null;
            else if (state.party.match != null && string.IsNullOrEmpty(state.party.match.matchId)) state.party.match = null;
        }
        return state;
    }
}

[Serializable]
public sealed class PartyRoomListData
{
    public PartyData[] rooms;
}

/// <summary>组队接口请求 JSON 构造与 RTT 指数平滑延迟计算辅助工具。</summary>
internal static class PartyRequestPayloadBuilder
{
    private const float EMA_PREVIOUS_WEIGHT = 0.7f;
    private const float EMA_SAMPLE_WEIGHT = 0.3f;
    private const float SECONDS_TO_MILLISECONDS = 1000f;

    [Serializable]
    private struct CreatePartyPayload
    {
        public string roomName;
        public string mapName;
        public int maxMembers;
        public string password;
    }

    [Serializable]
    private struct JoinPublicPayload
    {
        public string partyId;
    }

    [Serializable]
    private struct JoinLockedPayload
    {
        public string partyId;
        public string password;
    }

    [Serializable]
    private struct ReadyPayload
    {
        public bool ready;
    }

    public static string BuildCreateJson(FPS.UI.PartyRoomCreateOptions options) =>
        JsonUtility.ToJson(new CreatePartyPayload
        {
            roomName = options.RoomName ?? string.Empty,
            mapName = options.MapName ?? string.Empty,
            maxMembers = options.MaxMembers,
            password = options.Password ?? string.Empty
        });

    public static string BuildJoinJson(string partyId, string password)
    {
        // 免密加入时不序列化 password 字段，确保向后兼容启用了 UnmappedMemberHandling.Disallow 的旧版服务端。
        if (string.IsNullOrEmpty(password))
            return JsonUtility.ToJson(new JoinPublicPayload { partyId = partyId });
        return JsonUtility.ToJson(new JoinLockedPayload { partyId = partyId, password = password });
    }

    public static string BuildReadyJson(bool isReady) =>
        JsonUtility.ToJson(new ReadyPayload { ready = isReady });

    public static int SmoothPingMilliseconds(int previousPingMs, float elapsedSeconds)
    {
        int sampleMs = Mathf.Max(1, Mathf.RoundToInt(elapsedSeconds * SECONDS_TO_MILLISECONDS));
        if (previousPingMs <= 0) return sampleMs;
        return Mathf.Max(1, Mathf.RoundToInt(previousPingMs * EMA_PREVIOUS_WEIGHT + sampleMs * EMA_SAMPLE_WEIGHT));
    }

    public static bool TryParseRooms(string body, out PartyData[] rooms)
    {
        try
        {
            rooms = JsonUtility.FromJson<PartyRoomListData>(body)?.rooms ?? new PartyData[0];
            return true;
        }
        catch (ArgumentException)
        {
            rooms = null;
            return false;
        }
    }

    public static string ResolveDefaultStatusMessage(PartyData party, string serverMessage)
    {
        if (!string.IsNullOrEmpty(serverMessage)) return serverMessage;
        if (party == null) return string.Empty;
        if (party.state == "Matching") return "正在寻找对手…";
        if (party.state == "Matched") return "匹配成功，正在连接对局…";
        return "等待成员准备。";
    }

    public static bool IsMemberReady(PartyData party, string accountId)
    {
        if (party?.members == null || string.IsNullOrEmpty(accountId)) return false;
        for (int i = 0; i < party.members.Length; i++)
        {
            PartyMemberData member = party.members[i];
            if (member?.profile != null && member.profile.accountId == accountId) return member.ready;
        }
        return false;
    }
}
