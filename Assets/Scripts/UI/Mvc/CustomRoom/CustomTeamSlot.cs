using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

namespace FPS.UI
{
    [Serializable]
    internal sealed class CustomTeamSlot
    {
        [SerializeField, FormerlySerializedAs("button")] private Button _button;
        [SerializeField, FormerlySerializedAs("portrait")] private Image _portrait;
        [SerializeField, FormerlySerializedAs("nickname")] private TMP_Text _nickname;
        [SerializeField, FormerlySerializedAs("latency")] private TMP_Text _latency;
        [SerializeField, FormerlySerializedAs("plus")] private GameObject _plus;
        [SerializeField, FormerlySerializedAs("me")] private GameObject _me;
        [SerializeField, FormerlySerializedAs("crown")] private GameObject _crown;
        [SerializeField, FormerlySerializedAs("signal")] private UnifiedLobbyIcon _signal;
        private const int HOST_WIDTH = 175, PLAYER_WIDTH = 305, TAG_WIDTH = 62, ROW_HEIGHT = 80;
        private const int MIN_TEXT = 20, MAX_TEXT = 34, MARK_X = 109, MARK_Y = -22;
        private const int GOOD_PING = 100, SLOW_PING = 180;
        private const string PING = "{0}ms", UNKNOWN_PING = "—";
        private static readonly Color Slow = new Color32(232, 161, 25, 255);
        private static readonly Color Selected = new Color32(255, 246, 205, 255);
        private ulong? _occupant;
        private Action<ulong?> _onSelect;

        internal void Bind(Action<ulong?> select)
        {
            _onSelect = select;
            _button.onClick.AddListener(Select);
        }

        internal void Unbind()
        {
            _button.onClick.RemoveListener(Select);
            _onSelect = null;
        }

        private void Select() => _onSelect(_occupant);
        internal void Clear() => _occupant = null;

        internal void Show(LobbyPlayerData player, RoomDisplay room)
        {
            _occupant = player.ClientId;
            bool isMine = player.ClientId == room.Local;
            bool isOwner = player.ClientId == room.Owner;
            _portrait.sprite = room.Avatars.Get(player.AvatarId);
            _nickname.text = player.PlayerName.ToString();
            float available = (isOwner ? HOST_WIDTH : PLAYER_WIDTH) - (isMine ? TAG_WIDTH : 0);
            _nickname.rectTransform.sizeDelta = new Vector2(available, ROW_HEIGHT);
            _nickname.enableAutoSizing = true;
            _nickname.fontSizeMin = MIN_TEXT;
            _nickname.fontSizeMax = MAX_TEXT;
            _crown.SetActive(isOwner);
            _me.SetActive(isMine);
            var marker = (RectTransform)_me.transform;
            marker.anchoredPosition = new Vector2(MARK_X + Mathf.Min(_nickname.preferredWidth, _nickname.rectTransform.rect.width), MARK_Y);
            bool hasPing = room.Pings.TryGetValue(player.ClientId, out ushort ms);
            if (hasPing) _latency.SetText(PING, ms);
            else _latency.text = UNKNOWN_PING;
            _signal.color = !hasPing ? RoomPanelStyle.Muted : ms < GOOD_PING ? RoomPanelStyle.Green :
                ms < SLOW_PING ? Slow : RoomPanelStyle.Red;
        }

        internal void Refresh(RoomDisplay room, bool canInvite)
        {
            bool isTaken = _occupant.HasValue;
            _plus.SetActive(!isTaken);
            _portrait.transform.parent.gameObject.SetActive(isTaken);
            _button.targetGraphic.color = !isTaken ? RoomPanelStyle.Pale :
                _occupant == room.Local ? Selected : RoomPanelStyle.Paper;
            _button.interactable = isTaken ? !room.IsLocked && _occupant != room.Local : canInvite;
        }
    }
}
