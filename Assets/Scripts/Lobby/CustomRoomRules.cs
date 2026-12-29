using System;
using Unity.Netcode;

[Serializable]
public class RoomTicketRequest
{
    public int code;
    public string password, inviter;
}

[Serializable]
public class RoomAccessData
{
    public int code;
    public string passwordKey, inviter;
}

public enum RoomPrivacy : byte { Public, Password, InviteOnly }
public enum RoomMemberAction : byte { Transfer, Kick, Swap, Accept, Decline }

[Serializable]
public struct CustomRoomRules : INetworkSerializeByMemcpy, IEquatable<CustomRoomRules>
{
    public RoomPrivacy privacy;
    public byte map, minutes, target;
    public static CustomRoomRules Default => new CustomRoomRules { minutes = 10, target = LobbyState.PvpKillTarget };
    public string MapName => map == 0 ? "测试地图1" : "集装箱 · 中路";
    public string AccessName => privacy == RoomPrivacy.Public ? "公开" : privacy == RoomPrivacy.Password ? "密码" : "仅限邀请";
    public bool Valid => privacy <= RoomPrivacy.InviteOnly && map <= 1 && minutes >= 1 && minutes <= 60 && target >= 1 && target <= 100;
    public bool Equals(CustomRoomRules other) => privacy == other.privacy && map == other.map && minutes == other.minutes && target == other.target;
}
