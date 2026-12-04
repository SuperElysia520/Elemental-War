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
    public FixedString64Bytes PlayerName;
    public LobbyTeam Team;
    public byte CharacterIndex;
    public CharacterAppearanceData Appearance;
    public PvpLoadoutData Loadout;

    public LobbyPlayerData(ulong clientId, string playerName, LobbyTeam team)
    {
        ClientId = clientId;
        PlayerName = new FixedString64Bytes(playerName);
        Team = team;
        CharacterIndex = 0;
        Appearance = CharacterAppearanceData.Default;
        Loadout = PvpLoadoutData.Default;
    }

    /// <summary>执行大厅成员快照的网络读写序列化，由 NGO 框架自动调用。</summary>
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref ClientId);
        serializer.SerializeValue(ref PlayerName);

        byte teamValue = (byte)Team;
        serializer.SerializeValue(ref teamValue);
        serializer.SerializeValue(ref CharacterIndex);
        serializer.SerializeValue(ref Appearance);
        serializer.SerializeValue(ref Loadout);
        if (serializer.IsReader)
            Team = (LobbyTeam)teamValue;
    }

    /// <summary>判断两份大厅成员同步结构是否完全一致，供 NetworkList 脏比对调用，无副作用。</summary>
    public bool Equals(LobbyPlayerData other)
    {
        return ClientId == other.ClientId && PlayerName.Equals(other.PlayerName) &&
               Team == other.Team && CharacterIndex == other.CharacterIndex &&
               Appearance.Equals(other.Appearance) && Loadout.Equals(other.Loadout);
    }
}
