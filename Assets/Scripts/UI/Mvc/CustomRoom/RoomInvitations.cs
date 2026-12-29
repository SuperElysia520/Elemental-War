using System;
using System.Collections.Generic;
using Unity.Collections;

namespace FPS.UI
{
    // 好友快照和私聊共用的账号服数据。公开 UID 用来匹配房间名单，同名玩家也能区分。
    internal sealed class SocialPlayer
    {
        public string Id, Uid, Name, Signature;
        public byte Avatar;
    }

    internal sealed class SocialContact
    {
        public SocialPlayer Player;
        public string Relation, Presence, Preview;
        public int Unread, InvitedRoom;
        public long Activity, InviteRemainingMs;
        internal FixedString64Bytes PublicUid;
        internal double InviteUntil;
        internal bool CanReceiveInvite => Presence == RoomInvitations.ONLINE;
    }

    internal enum FriendStatus { Lobby, Red, Blue, Waiting, Party, Playing, Offline }

    internal struct RoomFriend
    {
        internal SocialPlayer Player;
        internal FriendStatus Status;
        internal int Seconds;
        internal bool CanInvite;
        internal bool IsMember => Status == FriendStatus.Red || Status == FriendStatus.Blue || Status == FriendStatus.Waiting;
    }

    internal sealed class RoomInvitations
    {
        internal const int FRIEND_LIMIT = 100;
        internal const string ONLINE = "online";
        private const string FRIEND = "friend", PARTY = "party", PLAYING = "playing";
        private const double MS_PER_SECOND = 1000;
        internal const int VALID_SECONDS = 30;
        private SocialContact[] _contacts = Array.Empty<SocialContact>();
        private List<LobbyPlayerData> _players;
        private bool _canInvite;
        internal int Code { get; private set; }
        internal int MemberCount => _players?.Count ?? 0;
        internal bool HasLoaded { get; private set; }
        internal bool HasCountdown { get; private set; }
        internal bool IsSending { get; private set; }
        internal string Error { get; private set; }
        internal event Action Changed;

        internal void SetRoom(int code, List<LobbyPlayerData> players, bool canInvite)
        {
            bool hasChanged = Code != code || _canInvite != canInvite || !HasSameMembers(players);
            Code = code;
            _players = players;
            _canInvite = canInvite;
            if (hasChanged) Changed?.Invoke();
        }

        private bool HasSameMembers(List<LobbyPlayerData> players)
        {
            if (_players == null || players == null || _players.Count != players.Count) return false;
            for (int i = 0; i < players.Count; i++)
                if (!_players[i].PublicUid.Equals(players[i].PublicUid) || _players[i].Team != players[i].Team)
                    return false;
            return true;
        }

        internal void SetContacts(SocialContact[] contacts, double now)
        {
            HasLoaded = contacts != null;
            if (!HasLoaded) IsSending = false;
            Error = null;
            _contacts = contacts ?? Array.Empty<SocialContact>();
            foreach (var contact in _contacts)
            {
                contact.PublicUid = new FixedString64Bytes(contact.Player.Uid);
                contact.InviteUntil = now + contact.InviteRemainingMs / MS_PER_SECOND;
            }
            Changed?.Invoke();
        }

        internal void ReportError(string error)
        {
            Error = error;
            Changed?.Invoke();
        }

        internal void BeginSend()
        {
            IsSending = true;
            Error = null;
            Changed?.Invoke();
        }

        internal void CompleteSend(SocialContact contact, int code, string error, double now)
        {
            IsSending = false;
            Error = string.IsNullOrEmpty(error) ? null : error;
            if (Error == null)
            {
                contact.InvitedRoom = code;
                contact.InviteUntil = now + VALID_SECONDS;
            }
            Changed?.Invoke();
        }

        internal SocialContact FindAvailable(string id, double now)
        {
            foreach (var contact in _contacts)
                if (contact.Player.Id == id && contact.Relation == FRIEND && Describe(contact, now).CanInvite)
                    return contact;
            return null;
        }

        internal int Filter(List<RoomFriend> rows, string query, bool onlyAvailable, double now)
        {
            rows.Clear();
            HasCountdown = false;
            int available = 0, online = 0;
            foreach (var contact in _contacts)
            {
                if (contact.Relation != FRIEND) continue;
                var player = contact.Player;
                if (player.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    player.Uid.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var friend = Describe(contact, now);
                HasCountdown |= friend.Seconds > 0;
                if (friend.CanInvite) available++;
                if (onlyAvailable && !friend.CanInvite) continue;
                if (friend.Status == FriendStatus.Offline) rows.Add(friend);
                else rows.Insert(online++, friend);
            }
            return available;
        }

        private RoomFriend Describe(SocialContact contact, double now)
        {
            var friend = new RoomFriend { Player = contact.Player, Status = GetStatus(contact) };
            if (friend.IsMember) return friend;
            if (Code != 0 && contact.InvitedRoom == Code && contact.InviteUntil > now)
                friend.Seconds = (int)Math.Ceiling(contact.InviteUntil - now);
            friend.CanInvite = _canInvite && contact.CanReceiveInvite && friend.Seconds == 0;
            return friend;
        }

        private FriendStatus GetStatus(SocialContact contact)
        {
            if (_players != null)
            {
                foreach (var player in _players)
                {
                    if (!player.PublicUid.Equals(contact.PublicUid)) continue;
                    return player.Team == LobbyTeam.Red ? FriendStatus.Red :
                        player.Team == LobbyTeam.Blue ? FriendStatus.Blue : FriendStatus.Waiting;
                }
            }
            return contact.Presence switch
            {
                ONLINE => FriendStatus.Lobby,
                PARTY => FriendStatus.Party,
                PLAYING => FriendStatus.Playing,
                _ => FriendStatus.Offline
            };
        }
    }
}
