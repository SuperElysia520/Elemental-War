using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    public sealed class RoomBrowserList : MonoBehaviour
    {

        [Serializable]
        private sealed class Row
        {
            private const string NAME_SEPARATOR = "    ";
            private const string RULE_SEPARATOR = "   /   ";
            private const string COUNT_FORMAT = "{0} / {1}";
            private readonly StringBuilder _text = new StringBuilder(64);
            [SerializeField] private RectTransform _rect;
            [SerializeField] private Button _button;
            [SerializeField] private TMP_Text _name, _rules, _count, _action;
            private LanDiscovery.RoomEntry _room;
            private Action<LanDiscovery.RoomEntry> _join;

            internal void CheckBindings(string owner)
            {
                if (!_rect) Debug.LogError($"{owner} 缺少 {nameof(_rect)}");
                if (!_button) Debug.LogError($"{owner} 缺少 {nameof(_button)}");
                if (!_name) Debug.LogError($"{owner} 缺少 {nameof(_name)}");
                if (!_rules) Debug.LogError($"{owner} 缺少 {nameof(_rules)}");
                if (!_count) Debug.LogError($"{owner} 缺少 {nameof(_count)}");
                if (!_action) Debug.LogError($"{owner} 缺少 {nameof(_action)}");
            }

            internal void Bind(Action<LanDiscovery.RoomEntry> join)
            {
                _join = join;
                _button.onClick.AddListener(Join);
            }

            internal void Unbind()
            {
                _button.onClick.RemoveListener(Join);
                _room = null;
                _join = null;
            }

            private void Join() => _join(_room);
            internal void Hide() => _rect.gameObject.SetActive(false);

            internal void Show(LanDiscovery.RoomEntry room, float offset)
            {
                _room = room;
                _rect.anchoredPosition = new Vector2(_rect.anchoredPosition.x, -offset);
                _name.SetText(_text.Clear().Append(room.code).Append(NAME_SEPARATOR).Append(room.roomName));
                _rules.SetText(_text.Clear().Append(room.rules.MapName).Append(RULE_SEPARATOR).Append(room.rules.AccessName));
                _count.SetText(COUNT_FORMAT, room.currentPlayers, room.maxPlayers);
                _button.interactable = !room.isStarted && room.currentPlayers < room.maxPlayers;
                _action.text = room.isStarted ? ClientContentEvents.Labels.Playing : !_button.interactable ? ClientContentEvents.Labels.Full : ClientContentEvents.Labels.JoinRoom;
                _rect.gameObject.SetActive(true);
            }
        }

        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private TMP_Text _empty;
        [SerializeField] private float _stride;
        [SerializeField] private Row[] _rows;
        private readonly List<LanDiscovery.RoomEntry> _matches = new List<LanDiscovery.RoomEntry>(20);
        private int _first;
        private Action<LanDiscovery.RoomEntry> _join;

        private void Awake()
        {
            if (!_scroll || !_empty || _rows.Length == 0)
                Debug.LogError($"{name} 缺少 Scroll、Empty 或 Rows 引用", this);
            foreach (var row in _rows) row.CheckBindings(name);
        }

        private void OnEnable()
        {
            _scroll.onValueChanged.AddListener(Scroll);
            foreach (var row in _rows) row.Bind(Join);
        }

        private void OnDisable()
        {
            _scroll.onValueChanged.RemoveListener(Scroll);
            foreach (var row in _rows) row.Unbind();
            _join = null;
            _matches.Clear();
        }

        private void Join(LanDiscovery.RoomEntry room) => _join(room);

        internal void Show(IReadOnlyList<LanDiscovery.RoomEntry> rooms, string query, Action<LanDiscovery.RoomEntry> join)
        {
            _join = join;
            _matches.Clear();
            for (int i = 0; i < rooms.Count; i++)
            {
                var room = rooms[i];
                if (!room.hasRoom || room.code == 0 || room.rules.privacy == RoomPrivacy.InviteOnly) continue;
                if (query.Length > 0 && room.roomName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    if (!room.code.ToString().Contains(query)) continue;
                }
                _matches.Add(room);
            }
            _scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _matches.Count * _stride);
            _empty.gameObject.SetActive(_matches.Count == 0);
            _empty.text = query.Length == 0 ? ClientContentEvents.Labels.EmptyRooms : ClientContentEvents.Labels.NoResults;
            _first = -1;
            Scroll(default);
        }

        // 保留一行余量。滚动时只复用视口内的行，不限制可发现的房间总数。
        private void Scroll(Vector2 position)
        {
            int top = Mathf.FloorToInt(_scroll.content.anchoredPosition.y / _stride);
            int first = Mathf.Clamp(top, 0, Mathf.Max(0, _matches.Count - _rows.Length));
            if (first == _first) return;
            _first = first;
            for (int i = 0; i < _rows.Length; i++)
            {
                int index = first + i;
                if (index < _matches.Count) _rows[i].Show(_matches[index], index * _stride);
                else _rows[i].Hide();
            }
        }
    }
}
