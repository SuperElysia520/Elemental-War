using System;
using Unity.Collections;
using Unity.Netcode;

/// <summary>大厅对应的玩法模式。</summary>
public enum LobbyGameMode : byte
{
    PVP = 1,
}

/// <summary>PVP 队伍枚举，尚未选队的玩家使用 None。</summary>
public enum LobbyTeam : byte
{
    None = 0,
    Red = 1,
    Blue = 2,
}

/// <summary>网络同步的大厅成员数据（独立同步数据结构），ClientId 为稳定身份标识。</summary>
public struct LobbyPlayerData : INetworkSerializable, IEquatable<LobbyPlayerData>
{
    public ulong ClientId;
    public FixedString64Bytes PublicUid;
    public FixedString64Bytes PlayerName;
    public LobbyTeam Team;
    public byte CharacterIndex;
    public byte AvatarId;
    public CharacterAppearanceData Appearance;
    public PvpLoadoutData Loadout;

    /// <summary>专用服接纳成员或预览工具创建名单时，根据已验证的档案生成同步快照，不更改账号资料。</summary>
    public LobbyPlayerData(ulong clientId, string playerName, LobbyTeam team, PlayerProfileData profile = null)
    {
        ClientId = clientId;
        PublicUid = profile == null ? default : new FixedString64Bytes(AccountUid.Format(profile.uid, profile.accountId));
        PlayerName = new FixedString64Bytes(playerName);
        Team = team;
        CharacterIndex = 0;
        AvatarId = profile?.avatarId ?? byte.MaxValue;
        Appearance = profile == null ? CharacterAppearanceData.Default : profile.appearance.Sanitized();
        Loadout = profile == null ? PvpLoadoutData.Default : profile.loadout.Sanitized();
    }

    /// <summary>执行大厅成员快照的网络读写序列化，由 NGO 框架自动调用。</summary>
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref ClientId);
        serializer.SerializeValue(ref PublicUid);
        serializer.SerializeValue(ref PlayerName);

        byte teamValue = (byte)Team;
        serializer.SerializeValue(ref teamValue);
        serializer.SerializeValue(ref CharacterIndex);
        serializer.SerializeValue(ref AvatarId);
        serializer.SerializeValue(ref Appearance);
        serializer.SerializeValue(ref Loadout);
        if (serializer.IsReader)
            Team = (LobbyTeam)teamValue;
    }

    /// <summary>判断两份大厅成员同步结构是否完全一致，供 NetworkList 脏比对调用，无副作用。</summary>
    public bool Equals(LobbyPlayerData other)
    {
        return AvatarId == other.AvatarId && ClientId == other.ClientId && PublicUid.Equals(other.PublicUid) && PlayerName.Equals(other.PlayerName) &&
               Team == other.Team && CharacterIndex == other.CharacterIndex &&
               Appearance.Equals(other.Appearance) && Loadout.Equals(other.Loadout);
    }
}
