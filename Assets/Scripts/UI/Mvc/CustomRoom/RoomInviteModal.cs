using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static FPS.UI.RoomPanelStyle;

namespace FPS.UI
{
    public sealed class RoomInviteModal : RoomModal
    {
        private const string MEMBERS = "房间人数  {0}/{1}", AVAILABLE = "可邀请 ({0})";
        private static readonly string _help = $"房间成员均可邀请好友，邀请在 {RoomInvitations.VALID_SECONDS} 秒内有效";
        private const string LOADING = "正在加载好友…", EMPTY = "暂无好友", NO_MATCH = "没有符合条件的好友";
        private const string NO_AVAILABLE = "暂无可邀请的好友", FULL_ROOM = "房间已满，暂时无法邀请好友";
        private const string SENDING = "正在发送邀请…";
        private const float TICK_SECONDS = 1f;
        private const int CAPACITY = LobbyState.PvpTeamCapacity * 2;

        [SerializeField] private TMP_Text _members, _allLabel, _availableLabel, _empty, _hint;
        [SerializeField] private Button _all, _available;
        [SerializeField] private GameObject _allLine, _availableLine;
        [SerializeField] private TMP_InputField _search;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RoomInviteRow[] _rows;
        private readonly List<RoomFriend> _matches = new List<RoomFriend>(RoomInvitations.FRIEND_LIMIT);
        private RoomInvitations _model;
        private PlayerAvatarCatalog _avatars;
        private Action<string> _send;
        private bool _isFiltered;
        private int _first;
        private double _nextTick;
        private string _query;

        protected override void Awake()
        {
            base.Awake();
            CheckReference(_members, nameof(_members));
            CheckReference(_all, nameof(_all));
            CheckReference(_available, nameof(_available));
            CheckReference(_allLabel, nameof(_allLabel));
            CheckReference(_availableLabel, nameof(_availableLabel));
            CheckReference(_allLine, nameof(_allLine));
            CheckReference(_availableLine, nameof(_availableLine));
            CheckReference(_search, nameof(_search));
            CheckReference(_scroll, nameof(_scroll));
            CheckReference(_empty, nameof(_empty));
            CheckReference(_hint, nameof(_hint));
            CheckReference(_rows.Length > 0, nameof(_rows));
            foreach (var row in _rows) row.CheckReferences(name);
        }

        internal void Show(RoomInvitations model, PlayerAvatarCatalog avatars, Action<string> send)
        {
            _model = model;
            _avatars = avatars;
            _send = send;
            _query = string.Empty;
            _search.SetTextWithoutNotify(_query);
            gameObject.SetActive(true);
            ShowAll();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _model.Changed += Refresh;
            _all.onClick.AddListener(ShowAll);
            _available.onClick.AddListener(ShowAvailable);
            _search.onValueChanged.AddListener(Search);
            _scroll.onValueChanged.AddListener(Scroll);
            foreach (var row in _rows) row.Bind(_send);
        }

        protected override void OnDisable()
        {
            _model.Changed -= Refresh;
            _all.onClick.RemoveListener(ShowAll);
            _available.onClick.RemoveListener(ShowAvailable);
            _search.onValueChanged.RemoveListener(Search);
            _scroll.onValueChanged.RemoveListener(Scroll);
            foreach (var row in _rows) row.Unbind();
            _matches.Clear();
            _model = null;
            _avatars = null;
            _send = null;
            base.OnDisable();
        }

        private void ShowAll() => SelectTab(false);
        private void ShowAvailable() => SelectTab(true);

        private void SelectTab(bool isFiltered)
        {
            _isFiltered = isFiltered;
            _allLine.SetActive(!isFiltered);
            _availableLine.SetActive(isFiltered);
            _allLabel.color = isFiltered ? Ink : Blue;
            _availableLabel.color = isFiltered ? Blue : Ink;
            Search(_query);
        }

        private void Search(string value)
        {
            _query = value.Trim();
            _scroll.StopMovement();
            _scroll.content.anchoredPosition = Vector2.zero;
            Refresh();
        }

        private void Update()
        {
            if (Time.unscaledTimeAsDouble >= _nextTick) Refresh();
        }

        private void Refresh()
        {
            double now = Time.unscaledTimeAsDouble;
            int available = _model.Filter(_matches, _query, _isFiltered, now);
            _nextTick = _model.HasCountdown ? now + TICK_SECONDS : double.PositiveInfinity;
            _members.SetText(MEMBERS, _model.MemberCount, CAPACITY);
            _availableLabel.SetText(AVAILABLE, available);
            _hint.text = _model.Error ?? (_model.IsSending ? SENDING : _model.MemberCount >= CAPACITY ? FULL_ROOM : _help);
            _hint.color = _model.Error == null ? Ink : Red;
            _empty.gameObject.SetActive(_matches.Count == 0);
            _empty.text = !_model.HasLoaded ? LOADING : _query.Length > 0 ? NO_MATCH : _isFiltered ? NO_AVAILABLE : EMPTY;
            float height = _matches.Count * _rows[0].Height;
            _scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            _first = -1;
            Scroll(default);
        }

        private void Scroll(Vector2 position)
        {
            float stride = _rows[0].Height;
            int top = Mathf.FloorToInt(_scroll.content.anchoredPosition.y / stride);
            int first = Mathf.Clamp(top, 0, Mathf.Max(0, _matches.Count - _rows.Length));
            if (first == _first) return;
            _first = first;
            for (int i = 0; i < _rows.Length; i++)
            {
                int index = first + i;
                if (index >= _matches.Count) { _rows[i].Hide(); continue; }
                var friend = _matches[index];
                _rows[i].Show(friend, _avatars.Get(friend.Player.Avatar), index * stride, _model.IsSending);
            }
        }
    }
}
