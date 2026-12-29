using System;
using UnityEngine;
using TMPro;
using System.Collections.Generic;

namespace FPS.UI
{
    internal enum RoomTool { Search, Copy, Invite, Shuffle, Settings, Waiting }

    // 面板预制体保存各独立子预制体的引用，控制器负责它们之间的跳转。
    [Serializable]
    internal sealed class RoomPanelBindings
    {
        [SerializeField] private RoomSettingsModal _settings;
        [SerializeField] private RoomPasswordModal _password;
        [SerializeField] private RoomConfirmModal _confirm;
        [SerializeField] private RoomMemberModal _member;
        [SerializeField] private RoomWaitingModal _waiting;
        [SerializeField] private RoomInviteModal _invite;
        [SerializeField] private RoomChatModal _chat;
        [SerializeField] private RoomBrowserList _list;

        internal RoomSettingsModal Settings => _settings;
        internal RoomPasswordModal Password => _password;
        internal RoomConfirmModal Confirm => _confirm;
        internal RoomMemberModal Member => _member;
        internal RoomWaitingModal Waiting => _waiting;
        internal RoomInviteModal Invite => _invite;
        internal RoomBrowserList List => _list;

        internal void CheckReferences(string owner)
        {
            if (!_settings) Debug.LogError($"{owner} 缺少 {nameof(_settings)}");
            if (!_password) Debug.LogError($"{owner} 缺少 {nameof(_password)}");
            if (!_confirm) Debug.LogError($"{owner} 缺少 {nameof(_confirm)}");
            if (!_member) Debug.LogError($"{owner} 缺少 {nameof(_member)}");
            if (!_waiting) Debug.LogError($"{owner} 缺少 {nameof(_waiting)}");
            if (!_invite) Debug.LogError($"{owner} 缺少 {nameof(_invite)}");
            if (!_chat) Debug.LogError($"{owner} 缺少 {nameof(_chat)}");
            if (!_chatLabel) Debug.LogError($"{owner} 缺少 {nameof(_chatLabel)}");
            if (!_list) Debug.LogError($"{owner} 缺少 {nameof(_list)}");
        }

        private const int CHAT_LIMIT = 5;
        private const string CHAT_TITLE = "房间聊天";
        private const string CHAT_FORMAT = "聊天 ({0})";
        private const string SEPARATOR = "  ·  ";
        [SerializeField] private TMP_Text _chatLabel;
        private readonly Queue<string> _history = new Queue<string>(CHAT_LIMIT);
        private int _unread;

        internal void ShowChat()
        {
            _unread = 0;
            _chatLabel.text = CHAT_TITLE;
            _chat.Show(_history, SendChat);
        }

        private static void SendChat(string message) => PvpMatchEventBus.RequestSendChat(PvpChatChannel.All, message);

        internal void ReceiveChat(PvpChatNetMessage line)
        {
            if (_history.Count == CHAT_LIMIT) _history.Dequeue();
            _history.Enqueue(line.SenderName + SEPARATOR + line.Content);
            if (_chat.isActiveAndEnabled) _chat.ShowHistory(_history);
            else _chatLabel.SetText(CHAT_FORMAT, ++_unread);
        }

        internal void ResetRoom()
        {
            // 离开房间时直接撤掉弹窗，不向新房间发送旧的换边回复。
            var active = Active;
            if (active != null) active.gameObject.SetActive(false);
            _history.Clear();
            _unread = 0;
            _chatLabel.text = CHAT_TITLE;
        }

        internal bool ClosePopup()
        {
            var active = Active;
            if (active == null) return false;
            active.Cancel();
            return true;
        }

        internal RoomModal Active
        {
            get
            {
                if (_settings.gameObject.activeSelf) return _settings;
                if (_password.gameObject.activeSelf) return _password;
                if (_confirm.gameObject.activeSelf) return _confirm;
                if (_member.gameObject.activeSelf) return _member;
                if (_waiting.gameObject.activeSelf) return _waiting;
                if (_invite.gameObject.activeSelf) return _invite;
                if (_chat.gameObject.activeSelf) return _chat;
                return null;
            }
        }
    }
}
