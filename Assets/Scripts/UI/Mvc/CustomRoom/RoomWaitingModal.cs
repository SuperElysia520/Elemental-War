using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    public sealed class RoomWaitingModal : RoomModal
    {
        [Serializable]
        private sealed class PlayerRow
        {
            [SerializeField] private RectTransform _row;
            [SerializeField] private TMP_Text _nickname;
            [SerializeField] private Image _portrait;
            [SerializeField] private Button _manage;
            private ulong _clientId;
            private Action<ulong> _onSelect;
            internal float Height => _row.rect.height;

            internal void CheckReferences(RoomWaitingModal owner)
            {
                owner.CheckReference(_row, nameof(_row));
                owner.CheckReference(_nickname, nameof(_nickname));
                owner.CheckReference(_portrait, nameof(_portrait));
                owner.CheckReference(_manage, nameof(_manage));
            }

            internal void Bind(Action<ulong> select)
            {
                _onSelect = select;
                _manage.onClick.AddListener(Select);
            }

            internal void Unbind()
            {
                _manage.onClick.RemoveListener(Select);
                _onSelect = null;
            }

            internal void Hide() => _row.gameObject.SetActive(false);
            private void Select() => _onSelect(_clientId);

            internal void Show(LobbyPlayerData player, Sprite sprite, bool canManage)
            {
                _clientId = player.ClientId;
                _nickname.text = player.PlayerName.ToString();
                _portrait.sprite = sprite;
                _portrait.enabled = sprite != null;
                _manage.gameObject.SetActive(canManage);
                _row.gameObject.SetActive(true);
            }
        }

        [SerializeField] private RectTransform _card;
        [SerializeField] private PlayerRow[] _rows;
        private float _fullHeight;
        private Action<ulong> _onSelect;

        protected override void Awake()
        {
            base.Awake();
            CheckReference(_card, nameof(_card));
            CheckReference(_rows.Length == LobbyState.PvpTeamCapacity * 2, nameof(_rows));
            foreach (var row in _rows) row.CheckReferences(this);
            _fullHeight = _card.rect.height;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            foreach (var row in _rows) row.Bind(SelectMember);
        }

        protected override void OnDisable()
        {
            foreach (var row in _rows) row.Unbind();
            _onSelect = null;
            base.OnDisable();
        }

        internal void Show(List<LobbyPlayerData> players, ulong? owner, PlayerAvatarCatalog avatars, Action<ulong> select)
        {
            _onSelect = select;
            gameObject.SetActive(true);
            int count = 0;
            foreach (var player in players)
            {
                if (player.Team != LobbyTeam.None) continue;
                bool canManage = owner.HasValue && owner.Value != player.ClientId;
                _rows[count++].Show(player, avatars.Get(player.AvatarId), canManage);
            }
            float height = _fullHeight;
            for (int i = count; i < _rows.Length; i++)
            {
                _rows[i].Hide();
                height -= _rows[i].Height;
            }
            _card.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        private void SelectMember(ulong clientId)
        {
            var notify = _onSelect;
            Cancel();
            notify(clientId);
        }
    }
}
