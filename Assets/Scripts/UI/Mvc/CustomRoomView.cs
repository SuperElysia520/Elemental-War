using System;
using UnityEngine.Serialization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static FPS.UI.RoomPanelStyle;
using Symbol = FPS.UI.UnifiedLobbyIcon.Symbol;

namespace FPS.UI
{
    public sealed class CustomRoomView : LobbyPageView
    {
        [SerializeField] private RoomPanelBindings _panels;
        [SerializeField] private Image[] _teamImages;
        [SerializeField] private Image _startImage;
        [SerializeField] private UnifiedLobbyIcon[] _teamIcons;
        private readonly System.Text.StringBuilder _text = new System.Text.StringBuilder(64);
        internal RoomPanelBindings Panels => _panels;
        internal event Action<RoomTool> ToolSelected;
        internal event Action<ulong> SeatSelected;
        internal TMP_InputField Filter => _filter;

        /// <summary>大厅校验和预览工具读取预制体的席位数量，不修改界面。</summary>
        public int SeatCount => _teamSlots.Length;
        /// <summary>预览工具读取开赛按钮是否可用。</summary>
        public bool CanStart => _startButton.interactable;
        /// <summary>大厅控制器和编辑器校验用此属性判断是否有打开的弹窗。</summary>
        public bool HasPopup => _panels.Active != null;
        [SerializeField, FormerlySerializedAs("browsePanel")] private GameObject _browsePanel;
        [SerializeField, FormerlySerializedAs("roomPanel")] private GameObject _roomPanel;
        [SerializeField, FormerlySerializedAs("title")] private TMP_Text _title;
        [SerializeField, FormerlySerializedAs("code")] private TMP_Text _code;
        [SerializeField, FormerlySerializedAs("info")] private TMP_Text _info;
        [SerializeField, FormerlySerializedAs("notice")] private TMP_Text _notice;
        [SerializeField, FormerlySerializedAs("hint")] private TMP_Text _hint;
        [SerializeField, FormerlySerializedAs("waiting")] private TMP_Text _waiting;
        [SerializeField, FormerlySerializedAs("browseStatus")] private TMP_Text _browseStatus;
        [SerializeField, FormerlySerializedAs("teamCounts")] private TMP_Text[] _teamCounts;
        [SerializeField, FormerlySerializedAs("joinLabels")] private TMP_Text[] _joinLabels;
        [SerializeField, FormerlySerializedAs("invite")] private Button _invite;
        [SerializeField, FormerlySerializedAs("settings")] private Button _settings;
        [SerializeField, FormerlySerializedAs("leave")] private Button _leave;
        [SerializeField, FormerlySerializedAs("copy")] private Button _copy;
        [SerializeField, FormerlySerializedAs("shuffle")] private Button _shuffle;
        [SerializeField, FormerlySerializedAs("startButton")] private Button _startButton;
        [SerializeField, FormerlySerializedAs("unassigned")] private Button _unassigned;
        [SerializeField, FormerlySerializedAs("chat")] private Button _chat;
        [SerializeField, FormerlySerializedAs("search")] private Button _search;
        [SerializeField, FormerlySerializedAs("joinButtons")] private Button[] _joinButtons;
        [SerializeField, FormerlySerializedAs("startLabel")] private TMP_Text _startLabel;
        [SerializeField, FormerlySerializedAs("startSub")] private TMP_Text _startSub;
        [SerializeField, FormerlySerializedAs("startIcon")] private UnifiedLobbyIcon _startIcon;
        [SerializeField, FormerlySerializedAs("hintIcon")] private UnifiedLobbyIcon _hintIcon;
        [SerializeField, FormerlySerializedAs("filter")] private TMP_InputField _filter;
        [SerializeField, FormerlySerializedAs("teamSlots")] private CustomTeamSlot[] _teamSlots;
        protected override void Awake()
        {
            base.Awake();
            _panels.CheckReferences(name);
            if (!_startImage || !_startIcon) Debug.LogError($"{name} 缺少 StartImage 或 StartIcon", this);
            for (int i = 0; i < _joinButtons.Length; i++)
                if (!_teamImages[i] || !_teamIcons[i]) Debug.LogError($"{name} 缺少 TeamImages 或 TeamIcons [{i}]", this);
        }

        private void OnEnable()
        {
            _search.onClick.AddListener(RequestSearch);
            _filter.onValueChanged.AddListener(HandleFilter);
            _copy.onClick.AddListener(RequestCopy);
            _invite.onClick.AddListener(RequestInvite);
            _shuffle.onClick.AddListener(RequestShuffle);
            _settings.onClick.AddListener(RequestSettings);
            _unassigned.onClick.AddListener(RequestWaiting);
            _chat.onClick.AddListener(_panels.ShowChat);
            foreach (var slot in _teamSlots) slot.Bind(SelectSeat);
        }

        private void OnDisable()
        {
            _search.onClick.RemoveListener(RequestSearch);
            _filter.onValueChanged.RemoveListener(HandleFilter);
            _copy.onClick.RemoveListener(RequestCopy);
            _invite.onClick.RemoveListener(RequestInvite);
            _shuffle.onClick.RemoveListener(RequestShuffle);
            _settings.onClick.RemoveListener(RequestSettings);
            _unassigned.onClick.RemoveListener(RequestWaiting);
            _chat.onClick.RemoveListener(_panels.ShowChat);
            foreach (var slot in _teamSlots) slot.Unbind();
            var active = _panels.Active;
            if (active != null) active.gameObject.SetActive(false);
        }

        private void HandleFilter(string value) => RequestSearch();
        private void RequestSearch() => ToolSelected?.Invoke(RoomTool.Search);
        private void RequestCopy() => ToolSelected?.Invoke(RoomTool.Copy);
        private void RequestInvite() => ToolSelected?.Invoke(RoomTool.Invite);
        private void RequestShuffle() => ToolSelected?.Invoke(RoomTool.Shuffle);
        private void RequestSettings() => ToolSelected?.Invoke(RoomTool.Settings);
        private void RequestWaiting() => ToolSelected?.Invoke(RoomTool.Waiting);
        private void SelectSeat(ulong? id)
        {
            if (id.HasValue) SeatSelected?.Invoke(id.Value);
            else RequestInvite();
        }

        internal void ShowBrowser(string message)
        {
            _roomPanel.SetActive(false);
            _browsePanel.SetActive(true);
            _title.text = ClientContentEvents.GetRules()?.RoomHeading() ?? ROOM_TITLE;
            _browseStatus.text = message;
        }

        /// <summary>大厅收到房间状态或编辑器刷新预览时更新阵营、玩家和开赛提示。</summary>
        public void RenderRoom(RoomDisplay room)
        {
            _browsePanel.SetActive(false);
            _roomPanel.SetActive(true);
            _title.text = room.Title;
            _code.SetText(CODE_FORMAT, room.Code);
            _info.SetText(_text.Clear().Append(room.Rules.MapName).Append(SEPARATOR).Append(room.Rules.minutes)
                .Append(DURATION).Append(room.Rules.target).Append(GOAL));
            _invite.gameObject.SetActive(true);
            _settings.gameObject.SetActive(room.IsOwner);
            _leave.gameObject.SetActive(!room.IsOwner);
            _shuffle.gameObject.SetActive(room.IsOwner);
            _shuffle.interactable = !room.IsLocked && room.Players.Count >= 2;
            _invite.interactable = room.CanInvite;
            _settings.interactable = !room.IsLocked;
            _notice.text = room.Message;
            _notice.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(room.Message));
            ShowTeams(room);
        }

        private void ShowTeams(RoomDisplay room)
        {
            int red = 0, blue = 0;
            LobbyTeam current = LobbyTeam.None;
            foreach (var slot in _teamSlots) slot.Clear();
            foreach (var player in room.Players)
            {
                if (player.Team == LobbyTeam.None) continue;
                if (player.ClientId == room.Local) current = player.Team;
                int index = player.Team == LobbyTeam.Red ? red++ : LobbyState.PvpTeamCapacity + blue++;
                _teamSlots[index].Show(player, room);
            }
            foreach (var slot in _teamSlots) slot.Refresh(room, _invite.interactable);
            int pending = room.Players.Count - red - blue;
            if (pending > 0) _waiting.SetText(PENDING_COUNT, pending);
            _unassigned.gameObject.SetActive(pending > 0);
            _unassigned.interactable = !room.IsLocked;
            ShowTeamButton(0, red, current, room.IsLocked);
            ShowTeamButton(1, blue, current, room.IsLocked);
            ShowStart(room, current, red, blue);
        }

        private void ShowTeamButton(int i, int count, LobbyTeam current, bool isLocked)
        {
            bool isMine = current == (i == 0 ? LobbyTeam.Red : LobbyTeam.Blue);
            Color accent = i == 0 ? Red : Blue;
            bool isFull = count == LobbyState.PvpTeamCapacity;
            _teamCounts[i].SetText(TEAM_COUNT, count);
            var button = _joinButtons[i];
            button.interactable = !isLocked && !isMine && !isFull;
            button.targetGraphic.color = isMine ? Color.Lerp(accent, Color.white, ACTIVE_TINT) : isFull ? Pale : accent;
            _joinLabels[i].text = ClientContentEvents.GetRules()?.TeamAction(isMine, isFull, current == LobbyTeam.None, i == 0)
                ?? (isMine ? isFull ? MY_TEAM_FULL : MY_TEAM :
                isFull ? FULL : current == LobbyTeam.None ? (i == 0 ? JOIN_RED : JOIN_BLUE) : (i == 0 ? SWITCH_RED : SWITCH_BLUE));
            float left = Mathf.Max(MIN_MARGIN, (JOIN_WIDTH - _joinLabels[i].preferredWidth - ICON_GAP) * .5f);
            _joinLabels[i].rectTransform.anchoredPosition = new Vector2(left + ICON_GAP, 0);
            _joinLabels[i].rectTransform.sizeDelta = new Vector2(JOIN_WIDTH - left - ICON_GAP - JOIN_MARGIN, JOIN_HEIGHT);
            _joinLabels[i].color = isMine ? accent : isFull ? Muted : Color.white;
            var icon = _teamIcons[i];
            var image = _teamImages[i];
            image.rectTransform.anchoredPosition = new Vector2(left, JOIN_ICON_Y);
            image.enabled = !isFull && current == LobbyTeam.None;
            icon.enabled = !image.enabled;
            icon.symbol = isMine ? Symbol.Check : isFull ? Symbol.Lock : Symbol.Swap;
            icon.color = _joinLabels[i].color;
            icon.SetVerticesDirty();
        }

        private void ShowStart(RoomDisplay room, LobbyTeam current, int red, int blue)
        {
            bool isHost = room.IsOwner;
            int pending = room.Players.Count - red - blue;
            bool canStart = red > 0 && blue > 0 && pending == 0 && !room.IsLocked;
            _startButton.interactable = isHost && canStart;
            _startButton.targetGraphic.color = isHost ? canStart ? Gold : Disabled : Paper;
            _startLabel.text = isHost ? room.HasResult ? REMATCH : START : current == LobbyTeam.None ? PICK_TEAM : WAIT_HOST;
            _startLabel.color = isHost && !canStart ? Muted : Ink;
            _startLabel.rectTransform.anchoredPosition = new Vector2(START_X, isHost ? HOST_Y : GUEST_Y);
            _startLabel.fontSize = isHost ? HOST_TEXT : GUEST_TEXT;
            _startSub.text = isHost ? "" : FREE_SWITCH;
            _startImage.enabled = isHost && canStart;
            _startIcon.enabled = !_startImage.enabled;
            _startIcon.symbol = isHost ? Symbol.Lock : Symbol.Wings;
            _startIcon.color = _startLabel.color;
            _startIcon.SetVerticesDirty();
            if (!room.IsLocked && red > 0 && blue > 0 && pending > 0) _hint.SetText(PENDING_HINT, pending);
            else _hint.text = room.IsLocked ? SYNCING : red == 0 ? MISSING_RED : blue == 0 ? MISSING_BLUE : READY;
            _hint.transform.parent.gameObject.SetActive(isHost);
            _hintIcon.symbol = canStart ? Symbol.Check : Symbol.Warning;
            _hintIcon.color = canStart ? Green : Warning;
            _hintIcon.SetVerticesDirty();
        }

    }
}
