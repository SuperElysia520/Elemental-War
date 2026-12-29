using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;

/// <summary>服务端权威聊天校验输出快照（Data值结构），封装待广播消息与小队单播参数。</summary>
internal struct LobbyChatDispatchPlan
{
    public PvpChatNetMessage Message;
    public ClientRpcParams TargetParams;
    public bool IsTeamScoped;
}

/// <summary>服务端权威局内聊天校验、防刷屏节流与小队单播目标解析器（纯服务端逻辑层）。</summary>
internal sealed class LobbyMatchChatRelay
{
    private const double MIN_SEND_INTERVAL_SECONDS = 0.35d;

    private readonly Dictionary<ulong, double> _lastSendServerTime = new Dictionary<ulong, double>(16);
    private readonly List<ulong> _teamTargetBuffer = new List<ulong>(LobbyState.PvpTeamCapacity);

    public void ClearServerState()
    {
        _lastSendServerTime.Clear();
        _teamTargetBuffer.Clear();
    }

    public bool TryCreateDispatchPlan(
        LobbyState lobby, ulong senderClientId, byte channelValue, string rawText,
        out LobbyChatDispatchPlan plan)
    {
        plan = default;
        NetworkManager net = lobby != null ? lobby.NetworkManager : null;
        if (net == null || !net.IsServer || (!lobby.IsStarted.Value && lobby.IsMatchmaking))
            return false;

        string cleanText = LobbyRosterQueries.SanitizeChatContent(rawText);
        if (string.IsNullOrEmpty(cleanText) || IsRateLimited(senderClientId, net.ServerTime.Time))
            return false;

        if (!TryResolveSender(net, lobby, senderClientId, out SenderSnapshot sender))
            return false;

        PvpChatChannel channel = lobby.IsStarted.Value && channelValue == (byte)PvpChatChannel.Team ? PvpChatChannel.Team : PvpChatChannel.All;
        plan.Message = new PvpChatNetMessage
        {
            SenderClientId = senderClientId,
            SenderTeam = (byte)sender.Team,
            SenderSlot = sender.Slot,
            Channel = (byte)channel,
            IsSenderDead = sender.IsDead,
            SenderName = new FixedString64Bytes(LobbyRosterQueries.SanitizeFixedString(sender.Name, "玩家")),
            Content = new FixedString128Bytes(cleanText)
        };

        if (channel != PvpChatChannel.Team)
            return true;

        plan.TargetParams = BuildTeamTargetParams(net, lobby, sender.Team, senderClientId);
        plan.IsTeamScoped = true;
        return true;
    }

    private struct SenderSnapshot
    {
        public LobbyTeam Team;
        public byte Slot;
        public string Name;
        public bool IsDead;
    }

    private bool IsRateLimited(ulong senderClientId, double nowServerTime)
    {
        if (_lastSendServerTime.TryGetValue(senderClientId, out double prevTime) &&
            nowServerTime - prevTime < MIN_SEND_INTERVAL_SECONDS)
        {
            return true;
        }
        _lastSendServerTime[senderClientId] = nowServerTime;
        return false;
    }

    private static bool TryResolveSender(NetworkManager net, LobbyState lobby, ulong senderId, out SenderSnapshot snap)
    {
        snap = new SenderSnapshot { Team = LobbyTeam.None, Slot = 1, Name = "玩家", IsDead = false };
        if (net.ConnectedClients.TryGetValue(senderId, out NetworkClient client) &&
            client.PlayerObject != null && client.PlayerObject.TryGetComponent(out PvpPlayerCombat combat))
        {
            snap.Team = combat.Team;
            snap.Slot = (byte)System.Math.Clamp(combat.TeamNumber, 1, LobbyState.PvpTeamCapacity);
            snap.Name = combat.DisplayName;
            snap.IsDead = combat.IsDead.Value;
        }
        else
        {
            int idx = LobbyRosterQueries.FindPlayerIndex(lobby.PvpPlayers, senderId);
            if (idx >= 0)
            {
                snap.Team = lobby.PvpPlayers[idx].Team;
                snap.Name = lobby.PvpPlayers[idx].PlayerName.ToString();
            }
        }
        return !string.IsNullOrEmpty(snap.Name) && (!lobby.IsStarted.Value || snap.Team == LobbyTeam.Red || snap.Team == LobbyTeam.Blue);
    }

    private ClientRpcParams BuildTeamTargetParams(NetworkManager net, LobbyState lobby, LobbyTeam senderTeam, ulong senderId)
    {
        _teamTargetBuffer.Clear();
        IReadOnlyList<ulong> connectedIds = net.ConnectedClientsIds;
        for (int i = 0; i < connectedIds.Count; i++)
        {
            ulong candidateId = connectedIds[i];
            if (ResolveConnectedClientTeam(net, lobby, candidateId) == senderTeam)
                _teamTargetBuffer.Add(candidateId);
        }
        if (!_teamTargetBuffer.Contains(senderId))
            _teamTargetBuffer.Add(senderId);

        return new ClientRpcParams
        {
            Send = new ClientRpcSendParams { TargetClientIds = _teamTargetBuffer.ToArray() }
        };
    }

    private static LobbyTeam ResolveConnectedClientTeam(NetworkManager net, LobbyState lobby, ulong clientId)
    {
        if (net.ConnectedClients.TryGetValue(clientId, out NetworkClient client) &&
            client.PlayerObject != null && client.PlayerObject.TryGetComponent(out PvpPlayerCombat combat))
        {
            return combat.Team;
        }
        return lobby.GetPlayerTeam(clientId);
    }
}
