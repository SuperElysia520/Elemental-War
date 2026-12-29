using System;
using System.Collections.Generic;

namespace FPS.UI
{
    // 好友页和私聊共用账号服发来的消息，邀请的唯一标识由发送人和消息 ID 组成。
    internal sealed class SocialLine
    {
        public string Id, Sender, Name, Text;
        public byte Avatar;
        public long Time;
        public InviteDetails Invite;
    }

    internal sealed class InviteDetails
    {
        public string MapName, State;
        public int Members, RoomCode;
        public long Expires;
    }

    internal sealed class FriendInviteInbox
    {
        private const double MS_PER_SECOND = 1000d;
        private readonly HashSet<(string Sender, string Id)> _dismissed = new();
        private SocialLine[] _items = Array.Empty<SocialLine>();
        private double _localEpoch;

        internal event Action Changed;
        internal SocialLine Current { get; private set; }
        internal bool IsResponding { get; private set; }
        internal string Error { get; private set; }

        internal void Apply(SocialLine[] invitations, long serverTimeMs, double now)
        {
            _items = invitations;
            // 用服务器快照校准到本地单调时钟，不依赖玩家设备的日期或时区。
            _localEpoch = now - serverTimeMs / MS_PER_SECOND;
            if (_items.Length == 0) _dismissed.Clear();
            if (!IsResponding) SelectNext(now);
        }

        internal double GetSecondsLeft(double now) => Current.Invite.Expires / MS_PER_SECOND + _localEpoch - now;

        internal bool TryDismiss(double now)
        {
            if (Current == null) return false;
            if (IsResponding) return true;
            _dismissed.Add((Current.Sender, Current.Id));
            SelectNext(now);
            return true;
        }

        internal void BeginReply()
        {
            IsResponding = true;
            Error = null;
            Changed?.Invoke();
        }

        internal void Fail(string error)
        {
            IsResponding = false;
            Error = error;
            Changed?.Invoke();
        }

        internal void Complete(double now)
        {
            IsResponding = false;
            TryDismiss(now);
        }

        internal void Hide(bool resetSession = false)
        {
            if (resetSession) _dismissed.Clear();
            _items = Array.Empty<SocialLine>();
            Current = null;
            IsResponding = false;
            Error = null;
            Changed?.Invoke();
        }

        internal void SelectNext(double now)
        {
            SocialLine next = null;
            foreach (var item in _items)
            {
                if (item.Invite.Expires / MS_PER_SECOND + _localEpoch <= now) continue;
                if (_dismissed.Contains((item.Sender, item.Id))) continue;
                next = item;
                break;
            }
            bool isSame = Current?.Sender == next?.Sender && Current?.Id == next?.Id;
            if (!isSame) Error = null;
            bool hasChanged = !isSame || Current?.Invite.Members != next?.Invite.Members;
            Current = next;
            if (hasChanged) Changed?.Invoke();
        }
    }
}
