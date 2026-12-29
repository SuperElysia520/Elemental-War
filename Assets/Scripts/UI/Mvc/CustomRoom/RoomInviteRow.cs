using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static FPS.UI.RoomPanelStyle;

namespace FPS.UI
{
    [Serializable]
    internal sealed class RoomInviteRow
    {
        private const int SECONDS_PER_MINUTE = 60;
        private const string COUNTDOWN = "已邀请 {0:00}:{1:00}", MEMBER = "已在房间", UNAVAILABLE = "不可邀请";
        private static readonly string[] StatusNames = { "大厅", "红队", "蓝队", "待选阵营", "组队中", "游戏中", "离线" };
        [SerializeField] private RectTransform _row;
        [SerializeField] private Image _portrait;
        [SerializeField] private Graphic _dot;
        [SerializeField] private TMP_Text _nickname, _presence, _timer, _reason;
        [SerializeField] private Button _invite;
        [SerializeField] private GameObject _sent;
        private string _id;
        private Action<string> _send;

        internal float Height => _row.rect.height;

        internal void CheckReferences(string owner)
        {
            if (!_row) Debug.LogError($"{owner} 缺少 {nameof(_row)}");
            if (!_portrait) Debug.LogError($"{owner} 缺少 {nameof(_portrait)}");
            if (!_dot) Debug.LogError($"{owner} 缺少 {nameof(_dot)}");
            if (!_nickname) Debug.LogError($"{owner} 缺少 {nameof(_nickname)}");
            if (!_presence) Debug.LogError($"{owner} 缺少 {nameof(_presence)}");
            if (!_timer) Debug.LogError($"{owner} 缺少 {nameof(_timer)}");
            if (!_reason) Debug.LogError($"{owner} 缺少 {nameof(_reason)}");
            if (!_invite) Debug.LogError($"{owner} 缺少 {nameof(_invite)}");
            if (!_sent) Debug.LogError($"{owner} 缺少 {nameof(_sent)}");
        }

        internal void Bind(Action<string> send)
        {
            _send = send;
            _invite.onClick.AddListener(Send);
        }

        internal void Unbind()
        {
            _invite.onClick.RemoveListener(Send);
            _send = null;
            _id = null;
        }

        private void Send() => _send(_id);
        internal void Hide() => _row.gameObject.SetActive(false);

        internal void Show(RoomFriend friend, Sprite portrait, float offset, bool isSending)
        {
            _id = friend.Player.Id;
            _row.anchoredPosition = new Vector2(0, -offset);
            _portrait.sprite = portrait;
            _portrait.enabled = portrait != null;
            _portrait.color = friend.Status == FriendStatus.Offline ? Disabled : Color.white;
            _nickname.text = friend.Player.Name;
            _presence.text = StatusNames[(int)friend.Status];
            _dot.color = friend.Status switch
            {
                FriendStatus.Red => Red,
                FriendStatus.Blue => Blue,
                FriendStatus.Offline => Disabled,
                FriendStatus.Lobby => Green,
                _ => Warning
            };
            bool hasPending = friend.Seconds > 0;
            _invite.interactable = !isSending;
            _invite.gameObject.SetActive(friend.CanInvite);
            _sent.SetActive(hasPending);
            _reason.gameObject.SetActive(!hasPending && !friend.CanInvite);
            _reason.text = friend.IsMember ? MEMBER : UNAVAILABLE;
            if (hasPending) _timer.SetText(COUNTDOWN, friend.Seconds / SECONDS_PER_MINUTE, friend.Seconds % SECONDS_PER_MINUTE);
            _row.gameObject.SetActive(true);
        }
    }
}
