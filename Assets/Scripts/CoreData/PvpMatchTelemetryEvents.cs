using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>局内文字聊天频道枚举（Data层）。</summary>
public enum PvpChatChannel : byte
{
    All = 0,
    Team = 1,
    System = 2
}

/// <summary>服务端弹道命中结算参数包（Data层值类型），消除长参数列表。</summary>
public readonly struct PvpServerHitPayload
{
    public float Damage { get; }
    public byte WeaponId { get; }
    public bool IsHeadshot { get; }
    public Vector3 HitPoint { get; }
    public Vector3 ShotDirection { get; }

    public PvpServerHitPayload(float damage, byte weaponId, bool isHeadshot, Vector3 hitPoint, Vector3 shotDirection)
    {
        Damage = damage;
        WeaponId = weaponId;
        IsHeadshot = isHeadshot;
        HitPoint = hitPoint;
        ShotDirection = shotDirection;
    }
}

/// <summary>网络同步的权威击杀播报与击败者信息数据包（独立同步结构）。</summary>
public struct PvpKillFeedEvent : INetworkSerializable
{
    public ulong KillerClientId;
    public ulong VictimClientId;
    public byte KillerTeam;
    public byte VictimTeam;
    public byte WeaponId;
    public bool IsHeadshot;
    public FixedString64Bytes KillerName;
    public FixedString64Bytes VictimName;

    /// <summary>执行 NGO 网络字节流序列化，由 RPC 传输框架自动调用。</summary>
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref KillerClientId);
        serializer.SerializeValue(ref VictimClientId);
        serializer.SerializeValue(ref KillerTeam);
        serializer.SerializeValue(ref VictimTeam);
        serializer.SerializeValue(ref WeaponId);
        serializer.SerializeValue(ref IsHeadshot);
        serializer.SerializeValue(ref KillerName);
        serializer.SerializeValue(ref VictimName);
    }
}

/// <summary>网络同步的局内文字聊天消息数据包（独立同步结构）。</summary>
public struct PvpChatNetMessage : INetworkSerializable
{
    public ulong SenderClientId;
    public byte SenderTeam;
    public byte SenderSlot;
    public byte Channel;
    public bool IsSenderDead;
    public FixedString64Bytes SenderName;
    public FixedString128Bytes Content;

    /// <summary>执行 NGO 网络字节流序列化，由 RPC 传输框架自动调用。</summary>
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref SenderClientId);
        serializer.SerializeValue(ref SenderTeam);
        serializer.SerializeValue(ref SenderSlot);
        serializer.SerializeValue(ref Channel);
        serializer.SerializeValue(ref IsSenderDead);
        serializer.SerializeValue(ref SenderName);
        serializer.SerializeValue(ref Content);
    }
}

/// <summary>局内对局事件总线：解耦网络同步层与击杀播报、重生面板、局内聊天视图，消除跨 View 直接引用。</summary>
public static class PvpMatchEventBus
{
    public static event Action<PvpKillFeedEvent> KillFeedReceived;
    public static event Action<PvpChatNetMessage> ChatMessageReceived;
    public static event Action<PvpChatChannel, string> LocalChatSendRequested;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        KillFeedReceived = null;
        ChatMessageReceived = null;
        LocalChatSendRequested = null;
    }

    /// <summary>广播一条经服务器权威确认的击杀事件，由角色战斗客户端 RPC 接收端调用。</summary>
    public static void PublishKillFeed(in PvpKillFeedEvent killEvent) => KillFeedReceived?.Invoke(killEvent);

    /// <summary>广播一条局内聊天或系统提示消息，由聊天网络同步客户端或本地系统状态监听调用。</summary>
    public static void PublishChatMessage(in PvpChatNetMessage message) => ChatMessageReceived?.Invoke(message);

    /// <summary>提交本地玩家输入的聊天文本发送请求，由聊天输入框视图在按下发送键时调用。</summary>
    public static void RequestSendChat(PvpChatChannel channel, string rawText) => LocalChatSendRequested?.Invoke(channel, rawText);
}
