using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public partial class LobbyState
{
    public NetworkVariable<CustomRoomRules> Rules = new NetworkVariable<CustomRoomRules>(CustomRoomRules.Default);
    public NetworkVariable<int> RoomCode = new NetworkVariable<int>();
    public NetworkVariable<bool> HasResult = new NetworkVariable<bool>();
    internal string PasswordKey;
    private readonly Dictionary<ulong, ulong> _swaps = new Dictionary<ulong, ulong>();
    private float _nextPing;
    public readonly Dictionary<ulong, ushort> RoomPings = new Dictionary<ulong, ushort>();
    public event Action<ulong, string> SwapOffered;

    public bool RoomOpen => RoomCode.Value != 0 && !IsStarted.Value && !PvpIsPreparingMatch.Value;
    private void RulesChanged(CustomRoomRules before, CustomRoomRules after) => OnChanged?.Invoke();

    [ClientRpc]
    private void RoomPingClientRpc(ulong[] ids, ushort[] ms)
    {
        RoomPings.Clear();
        for (int i = 0; i < ids.Length; i++) RoomPings[ids[i]] = ms[i];
        OnChanged?.Invoke();
    }

    [ServerRpc(RequireOwnership = false)]
    public void SaveRoomServerRpc(string title, CustomRoomRules rules, string ticket, ServerRpcParams rpc = default)
    {
        ulong sender = rpc.Receive.SenderClientId;
        if (!RoomOpen || !IsRoomOwner(sender) || !rules.Valid || string.IsNullOrWhiteSpace(title)) return;
        if (rules.privacy != RoomPrivacy.Password)
        {
            PasswordKey = null;
            Apply();
        }
        else if (string.IsNullOrEmpty(ticket) && Rules.Value.privacy == RoomPrivacy.Password) Apply();
        else StartCoroutine(AccountClient.RedeemServerTicket(ticket, (profile, error) =>
        {
            if (!RoomOpen || !IsRoomOwner(sender)) return;
            if (profile?.roomAccess == null || profile.roomAccess.code != RoomCode.Value ||
                string.IsNullOrEmpty(profile.roomAccess.passwordKey) || profile.accountId != LobbyManager.Instance.AccountFor(sender))
            {
                SendStartGameResult(sender, "密码更新失败，请重新设置。");
                return;
            }
            PasswordKey = profile.roomAccess.passwordKey;
            Apply();
        }));

        void Apply()
        {
            RoomName.Value = new Unity.Collections.FixedString64Bytes(LobbyRosterQueries.SanitizeFixedString(title.Trim(), "练习房"));
            Rules.Value = rules;
            SendStartGameResult(sender, "房间设置已保存。");
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void DissolveRoomServerRpc(ServerRpcParams rpc = default)
    {
        if (RoomOpen && IsRoomOwner(rpc.Receive.SenderClientId)) LobbyManager.Instance.DissolveRoom();
    }

    [ServerRpc(RequireOwnership = false)]
    public void ShuffleTeamsServerRpc(ServerRpcParams rpc = default)
    {
        if (!RoomOpen || !IsRoomOwner(rpc.Receive.SenderClientId) || PlayerCount < 2) return;
        _swaps.Clear();
        var order = new int[PlayerCount];
        for (int i = 0; i < order.Length; i++)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            order[i] = order[j];
            order[j] = i;
        }
        // Each NetworkList change is observable. Vacate moving seats before filling either side.
        int first = UnityEngine.Random.Range(0, 2);
        for (int i = 0; i < order.Length; i++)
        {
            var player = PvpPlayers[order[i]];
            if (player.Team == LobbyTeam.None || player.Team == ((i + first) % 2 == 0 ? LobbyTeam.Red : LobbyTeam.Blue)) continue;
            player.Team = LobbyTeam.None;
            PvpPlayers[order[i]] = player;
        }
        for (int i = 0; i < order.Length; i++)
        {
            var player = PvpPlayers[order[i]];
            if (player.Team != LobbyTeam.None) continue;
            player.Team = (i + first) % 2 == 0 ? LobbyTeam.Red : LobbyTeam.Blue;
            PvpPlayers[order[i]] = player;
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void MemberActionServerRpc(RoomMemberAction action, ulong otherId, ServerRpcParams rpc = default)
    {
        ulong sender = rpc.Receive.SenderClientId;
        if (!RoomOpen || sender == otherId) return;
        int a = LobbyRosterQueries.FindPlayerIndex(PvpPlayers, sender);
        int b = LobbyRosterQueries.FindPlayerIndex(PvpPlayers, otherId);
        if (a < 0 || b < 0) return;
        if (action == RoomMemberAction.Kick || action == RoomMemberAction.Transfer)
        {
            if (!IsRoomOwner(sender)) return;
            if (action == RoomMemberAction.Transfer) SetRoomOwner(otherId);
            else NetworkManager.DisconnectClient(otherId, "房主已将你移出房间。");
            return;
        }

        var me = PvpPlayers[a];
        var other = PvpPlayers[b];
        if (me.Team == LobbyTeam.None || other.Team == LobbyTeam.None || me.Team == other.Team) return;
        if (action == RoomMemberAction.Swap)
        {
            if (_swaps.ContainsKey(otherId)) { SendStartGameResult(sender, "对方正在处理换边申请。"); return; }
            _swaps[otherId] = sender;
            SwapOfferClientRpc(sender, me.PlayerName.ToString(), new ClientRpcParams
                { Send = new ClientRpcSendParams { TargetClientIds = new[] { otherId } } });
            SendStartGameResult(sender, "已向 " + other.PlayerName + " 申请交换阵营。");
            return;
        }
        if (!_swaps.TryGetValue(sender, out ulong applicant) || applicant != otherId)
        {
            SendStartGameResult(sender, "阵营已变动，请重新申请。");
            return;
        }
        _swaps.Remove(sender);
        if (action == RoomMemberAction.Decline) { SendStartGameResult(otherId, "对方拒绝了换边申请。"); return; }
        if (action != RoomMemberAction.Accept) return;
        _swaps.Clear();
        var original = me.Team;
        me.Team = LobbyTeam.None;
        PvpPlayers[a] = me;
        me.Team = other.Team;
        other.Team = original;
        PvpPlayers[b] = other;
        PvpPlayers[a] = me;
        SendStartGameResult(otherId, "已交换阵营。");
        SendStartGameResult(sender, "已交换阵营。");
    }

    [ClientRpc]
    private void SwapOfferClientRpc(ulong sender, string nickname, ClientRpcParams rpc = default) =>
        SwapOffered?.Invoke(sender, nickname);
}
