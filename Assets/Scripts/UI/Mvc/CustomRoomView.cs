using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace FPS.UI
{
    [Serializable]
    public sealed class CustomTeamSlot
    {
        public UnityEngine.UI.Button button;
        public UnityEngine.UI.Image background;
        public UnityEngine.UI.Text label;
        public LobbyTeam team;
    }

    internal sealed class CustomRoomRowSlot
    {
        public readonly GameObject Root;
        public readonly TMP_Text TmpLabel;
        public readonly UnityEngine.UI.Text LegacyLabel;
        public readonly UnityEngine.UI.Button SelectButton;
        public readonly UnityEngine.UI.Button JoinButton;
        public readonly UnityAction SelectListener;
        public readonly UnityAction JoinListener;
        public LanDiscovery.RoomEntry BoundRoom;
        private bool _registered;

        public CustomRoomRowSlot(GameObject root, Action<LanDiscovery.RoomEntry> onSelect, Action<LanDiscovery.RoomEntry> onJoin)
        {
            Root = root;
            TmpLabel = root.GetComponentInChildren<TMP_Text>(true);
            LegacyLabel = TmpLabel == null ? root.GetComponentInChildren<UnityEngine.UI.Text>(true) : null;
            root.TryGetComponent(out SelectButton);
            if (root.TryGetComponent(out RoomEntryUI card)) JoinButton = card.joinButton;
            SelectListener = () => { if (BoundRoom != null) onSelect?.Invoke(BoundRoom); };
            JoinListener = () => { if (BoundRoom != null) onJoin?.Invoke(BoundRoom); };
        }

        public void SetListenersRegistered(bool register)
        {
            if (_registered == register) return;
            _registered = register;
            if (register)
            {
                if (SelectButton != null) SelectButton.onClick.AddListener(SelectListener);
                if (JoinButton != null) JoinButton.onClick.AddListener(JoinListener);
                return;
            }
            if (SelectButton != null) SelectButton.onClick.RemoveListener(SelectListener);
            if (JoinButton != null) JoinButton.onClick.RemoveListener(JoinListener);
        }
    }

    /// <summary>自定义专用服 PVP 房间浏览与红蓝十人选队面板视图。</summary>
    public sealed class CustomRoomView : LobbyPageView
    {
        public GameObject browsePanel, roomPanel, teamPanel;
        public TMP_InputField roomName, localName;
        public Transform content;
        public GameObject rowPrefab;
        public UnityEngine.UI.Button joinButton, createButton, startButton;
        public UnityEngine.UI.Text empty, roomTitle, memberList, roomStatus, redHeader, blueHeader, hint;
        public TMP_Text browseTitle;
        public CustomTeamSlot[] teamSlots = new CustomTeamSlot[0];

        private readonly List<CustomRoomRowSlot> _rowPool = new List<CustomRoomRowSlot>(12);
        private readonly StringBuilder _builder = new StringBuilder(64);
        private bool _isEnabled;

        public event Action<LanDiscovery.RoomEntry> RoomSelected;
        public event Action<LanDiscovery.RoomEntry> JoinRequested;

        private void OnEnable()
        {
            _isEnabled = true;
            for (int i = 0; i < _rowPool.Count; i++)
                _rowPool[i].SetListenersRegistered(_rowPool[i].Root.activeSelf);
        }

        private void OnDisable()
        {
            _isEnabled = false;
            for (int i = 0; i < _rowPool.Count; i++)
            {
                _rowPool[i].SetListenersRegistered(false);
                _rowPool[i].BoundRoom = null;
            }
        }

        private void NotifyRoomSelected(LanDiscovery.RoomEntry room) => RoomSelected?.Invoke(room);
        private void NotifyJoinRequested(LanDiscovery.RoomEntry room) => JoinRequested?.Invoke(room);

        /// <summary>渲染已发现的专用服自定义房间列表并复用行节点，由自定义房间控制器调用。</summary>
        public void RenderRooms(IReadOnlyList<LanDiscovery.RoomEntry> rooms, LanDiscovery.RoomEntry selected, bool busy)
        {
            int activeCount = 0;
            if (rooms != null)
            {
                for (int i = 0; i < rooms.Count; i++)
                {
                    LanDiscovery.RoomEntry room = rooms[i];
                    if (room.gameMode != LobbyGameMode.PVP || !room.isDedicatedPvp || !room.hasRoom) continue;
                    CustomRoomRowSlot slot = AcquireRowSlot(activeCount++);
                    BindRowSlot(slot, room, selected, busy);
                }
            }
            for (int i = activeCount; i < _rowPool.Count; i++)
            {
                _rowPool[i].SetListenersRegistered(false);
                _rowPool[i].BoundRoom = null;
                if (_rowPool[i].Root.activeSelf) _rowPool[i].Root.SetActive(false);
            }
            if (empty != null) { empty.gameObject.SetActive(activeCount == 0); empty.text = "（暂无已创建的房间）"; }
            if (joinButton != null)
                joinButton.interactable = !busy && selected != null && !selected.isStarted && selected.currentPlayers < selected.maxPlayers;
        }

        private CustomRoomRowSlot AcquireRowSlot(int index)
        {
            while (_rowPool.Count <= index)
            {
                GameObject created = Instantiate(rowPrefab, content);
                _rowPool.Add(new CustomRoomRowSlot(created, NotifyRoomSelected, NotifyJoinRequested));
            }
            CustomRoomRowSlot slot = _rowPool[index];
            if (!slot.Root.activeSelf) slot.Root.SetActive(true);
            slot.SetListenersRegistered(_isEnabled);
            return slot;
        }

        private void BindRowSlot(CustomRoomRowSlot slot, LanDiscovery.RoomEntry room, LanDiscovery.RoomEntry selected, bool busy)
        {
            slot.BoundRoom = room;
            _builder.Clear().Append(room.roomName).Append("  [");
            if (room.isStarted) _builder.Append("对局中]");
            else _builder.Append(room.currentPlayers).Append('/').Append(room.maxPlayers).Append("人]");
            string labelText = _builder.ToString();

            if (slot.TmpLabel != null)
            {
                slot.TmpLabel.text = labelText;
                slot.TmpLabel.color = SameRoom(room, selected) ? Color.green : Color.white;
            }
            else if (slot.LegacyLabel != null)
            {
                slot.LegacyLabel.text = labelText;
            }

            if (slot.SelectButton != null) slot.SelectButton.interactable = !busy;
            if (slot.JoinButton != null)
                slot.JoinButton.interactable = !busy && !room.isStarted && room.currentPlayers < room.maxPlayers;
        }

        /// <summary>切换浏览/房间内视图并渲染红蓝两队十个席位状态，由自定义房间控制器调用。</summary>
        public void RenderRoom(bool inRoom, string title, string message, IList<LobbyPlayerData> red, IList<LobbyPlayerData> blue,
            ulong localId, ulong ownerId, bool canStart, bool locked)
        {
            browsePanel.SetActive(!inRoom); roomPanel.SetActive(inRoom); teamPanel.SetActive(inRoom);
            if (memberList != null) { memberList.gameObject.SetActive(false); memberList.text = string.Empty; }
            if (roomTitle != null) roomTitle.text = title;
            if (roomStatus != null) roomStatus.text = message;
            if (hint != null) hint.text = message;
            if (startButton != null) startButton.interactable = canStart;
            if (redHeader != null) redHeader.text = _builder.Clear().Append("红队 ").Append(red != null ? red.Count : 0).Append("/5").ToString();
            if (blueHeader != null) blueHeader.text = _builder.Clear().Append("蓝队 ").Append(blue != null ? blue.Count : 0).Append("/5").ToString();
            RenderTeamSlots(inRoom, red, blue, localId, ownerId, locked);
        }

        private void RenderTeamSlots(bool inRoom, IList<LobbyPlayerData> red, IList<LobbyPlayerData> blue, ulong localId, ulong ownerId, bool locked)
        {
            int redIndex = 0, blueIndex = 0;
            for (int i = 0; i < teamSlots.Length; i++)
            {
                CustomTeamSlot slot = teamSlots[i];
                IList<LobbyPlayerData> players = slot.team == LobbyTeam.Red ? red : blue;
                int index = slot.team == LobbyTeam.Red ? redIndex++ : blueIndex++;
                bool occupied = players != null && index < players.Count;
                slot.label.text = FormatSlotLabel(index, occupied, occupied ? players[index] : default, localId, ownerId);
                slot.button.interactable = !locked && !occupied && inRoom;
                float alpha = occupied ? 0.82f : 0.58f;
                slot.background.color = slot.team == LobbyTeam.Red
                    ? new Color(0.55f, 0.12f, 0.12f, alpha)
                    : new Color(0.10f, 0.25f, 0.58f, alpha);
            }
        }

        private string FormatSlotLabel(int index, bool occupied, LobbyPlayerData player, ulong localId, ulong ownerId)
        {
            _builder.Clear().Append(index + 1).Append(". ");
            if (!occupied) return _builder.Append("空位（点击加入）").ToString();
            _builder.Append(player.PlayerName);
            if (player.ClientId == localId) _builder.Append("（我）");
            if (player.ClientId == ownerId) _builder.Append("（房主）");
            return _builder.ToString();
        }

        /// <summary>按服务器地址端点与游戏端口判断两条房间记录是否指向同一房间，供选中态维持调用。</summary>
        public static bool SameRoom(LanDiscovery.RoomEntry left, LanDiscovery.RoomEntry right) =>
            left != null && right != null && Equals(left.hostEndPoint, right.hostEndPoint) && left.gamePort == right.gamePort;
    }
}
