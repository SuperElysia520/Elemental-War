using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>方案 C 房间列表主页面视图（View 层）：协调工具栏子视图、双列房间卡片对象池与建房/密码子弹窗。</summary>
    public sealed class RoomListView : LobbyPageView
    {
        [FormerlySerializedAs("content")] [SerializeField] private Transform _content;
        [FormerlySerializedAs("entryPrefab")] [SerializeField] private RoomEntryUI _entryPrefab;
        [FormerlySerializedAs("empty")] [SerializeField] private TMP_Text _empty;

        [SerializeField] private RoomListToolbarView _toolbar;
        [SerializeField] private GameObject _emptyStateRoot;
        [SerializeField] private Button _emptyCreateButton;
        [SerializeField] private RoomCreateModalView _createModal;
        [SerializeField] private RoomPasswordModalView _passwordModal;

        private readonly RoomListFilterLogic _filterLogic = new RoomListFilterLogic();
        private readonly RoomListCardAndInputFormatter _cardFormatter = new RoomListCardAndInputFormatter();
        private readonly List<PartyData> _filteredRooms = new List<PartyData>(16);
        private readonly List<RoomEntryUI> _cardPool = new List<RoomEntryUI>(12);

        private Action<PartyRoomJoinIntent> _cachedCardJoinCallback;
        private RoomListRenderSnapshot _lastSnapshot;
        private bool _hasSnapshot;

        public event Action<string> JoinRequested;
        public event Action<PartyRoomJoinIntent> PasswordJoinRequested;
        public event Action<PartyRoomCreateOptions> CreateRoomRequested;
        public event Action<string> FeedbackMessageRequested;

        public Transform content => _content;
        public RoomEntryUI entryPrefab => _entryPrefab;

        protected override void Awake()
        {
            base.Awake();
            _cachedCardJoinCallback = HandleCardJoinIntent;
            if (_content == null) Debug.LogError($"[{nameof(RoomListView)}] '{name}' 缺少 {nameof(_content)}", this);
            if (_entryPrefab == null) Debug.LogError($"[{nameof(RoomListView)}] '{name}' 缺少 {nameof(_entryPrefab)}", this);
        }

        private void OnEnable()
        {
            ClientContentEvents.RequestPresentation(BindPresentation);
            SetSubViewListenersRegistered(true);
        }

        private void BindPresentation(FPS.Contracts.IRoomCaption caption, Texture2D preview)
        {
            _cardFormatter.BindCaption(caption);
            _filterLogic.Rules = caption as FPS.Contracts.ILobbyPresentation;
        }

        private void OnDisable()
        {
            SetSubViewListenersRegistered(false);
            CloseModals();
        }

        /// <summary>渲染包含实测延迟与默认队长昵称的房间列表完整快照，由房间列表协调器在刷新时调用。</summary>
        public void RenderRoomSnapshot(in RoomListRenderSnapshot snapshot)
        {
            _lastSnapshot = snapshot;
            _hasSnapshot = true;
            SyncInteractable(snapshot.CanJoinRooms);
            int totalCount = snapshot.Rooms != null ? snapshot.Rooms.Length : 0;
            if (_toolbar != null) _toolbar.UpdateTelemetry(totalCount, snapshot.PingMilliseconds);
            RebuildFilteredCards();
        }

        /// <summary>兼容旧版 3 参数房间列表渲染调用，供外部控制器或离线验证脚本调用。</summary>
        public void RenderRooms(PartyData[] rooms, PlayerAvatarCatalog catalog, bool canJoin)
        {
            var snapshot = new RoomListRenderSnapshot
            {
                Rooms = rooms,
                AvatarCatalog = catalog,
                CanJoinRooms = canJoin,
                PingMilliseconds = 0,
                DefaultOwnerName = playerName != null ? playerName.text : string.Empty
            };
            RenderRoomSnapshot(in snapshot);
        }

        /// <summary>尝试优先关闭当前打开的建房或密码弹窗，供大厅 Esc 返回键调用，若有弹窗被关闭返回 true。</summary>
        public bool TryCloseActiveModal()
        {
            if (_passwordModal != null && _passwordModal.IsOpen) { _passwordModal.Close(); return true; }
            if (_createModal != null && _createModal.IsOpen) { _createModal.Close(); return true; }
            return false;
        }

        /// <summary>关闭全部子弹窗，由建房或密码加入成功后调用。</summary>
        public void CloseModals()
        {
            if (_createModal != null) _createModal.Close();
            if (_passwordModal != null) _passwordModal.Close();
        }

        /// <summary>在当前打开的建房或密码弹窗内展示服务端拒绝原因，由协调器在请求失败时调用。</summary>
        public void ShowModalServerError(string errorMessage)
        {
            if (_passwordModal != null && _passwordModal.IsOpen) _passwordModal.ShowError(errorMessage);
            else if (_createModal != null && _createModal.IsOpen) _createModal.ShowError(errorMessage);
        }

        private void SetSubViewListenersRegistered(bool register)
        {
            if (_toolbar != null)
            {
                if (register)
                {
                    _toolbar.QueryChanged += HandleToolbarQueryChanged;
                    _toolbar.QuickJoinClicked += HandleQuickJoinClicked;
                    _toolbar.CreateRoomClicked += HandleOpenCreateModal;
                }
                else
                {
                    _toolbar.QueryChanged -= HandleToolbarQueryChanged;
                    _toolbar.QuickJoinClicked -= HandleQuickJoinClicked;
                    _toolbar.CreateRoomClicked -= HandleOpenCreateModal;
                }
            }
            if (_emptyCreateButton != null)
            {
                if (register) _emptyCreateButton.onClick.AddListener(HandleOpenCreateModal);
                else _emptyCreateButton.onClick.RemoveListener(HandleOpenCreateModal);
            }
            if (_createModal != null)
            {
                if (register) _createModal.CreateSubmitted += HandleCreateSubmitted;
                else _createModal.CreateSubmitted -= HandleCreateSubmitted;
            }
            if (_passwordModal != null)
            {
                if (register) _passwordModal.PasswordJoinSubmitted += HandlePasswordJoinSubmitted;
                else _passwordModal.PasswordJoinSubmitted -= HandlePasswordJoinSubmitted;
            }
        }

        private void HandleToolbarQueryChanged(PartyRoomFilterQuery query)
        {
            if (_hasSnapshot) RebuildFilteredCards();
        }

        private void HandleOpenCreateModal() { if (_createModal != null) _createModal.Open(_lastSnapshot.DefaultOwnerName); }
        private void HandleCreateSubmitted(PartyRoomCreateOptions options) => CreateRoomRequested?.Invoke(options);
        private void HandlePasswordJoinSubmitted(PartyRoomJoinIntent intent) => PasswordJoinRequested?.Invoke(intent);

        private void HandleQuickJoinClicked()
        {
            if (!_filterLogic.TryPickQuickJoinRoom(_lastSnapshot.Rooms, out PartyData bestRoom, out string failReason))
            {
                FeedbackMessageRequested?.Invoke(failReason);
                return;
            }
            JoinRequested?.Invoke(bestRoom.id);
        }

        private void HandleCardJoinIntent(PartyRoomJoinIntent intent)
        {
            if (intent.HasPassword && _passwordModal != null) { _passwordModal.Open(in intent); return; }
            JoinRequested?.Invoke(intent.PartyId);
        }

        private void SyncInteractable(bool canJoin)
        {
            if (_toolbar != null) _toolbar.SetActionsInteractable(canJoin);
            if (_emptyCreateButton != null) _emptyCreateButton.interactable = canJoin;
            if (_createModal != null) _createModal.SetInteractable(canJoin);
            if (_passwordModal != null) _passwordModal.SetInteractable(canJoin);
        }

        private void RebuildFilteredCards()
        {
            PartyRoomFilterQuery query = _toolbar != null ? _toolbar.CurrentQuery : default;
            _filterLogic.FilterRooms(_lastSnapshot.Rooms, query, _filteredRooms);
            for (int i = 0; i < _filteredRooms.Count; i++)
            {
                RoomEntryUI card = AcquireCardSlot(i);
                RoomCardDisplayModel cardModel = _cardFormatter.BuildCardModel(
                    _filteredRooms[i], _lastSnapshot.CanJoinRooms, _lastSnapshot.PingMilliseconds);
                card.SetJoinCallback(_cachedCardJoinCallback);
                card.BindCard(in cardModel, _filteredRooms[i], _lastSnapshot.AvatarCatalog);
            }
            for (int i = _filteredRooms.Count; i < _cardPool.Count; i++)
            {
                if (_cardPool[i] != null && _cardPool[i].gameObject.activeSelf) _cardPool[i].gameObject.SetActive(false);
            }
            UpdateEmptyState(_filteredRooms.Count == 0, _lastSnapshot.Rooms != null && _lastSnapshot.Rooms.Length > 0);
        }

        private RoomEntryUI AcquireCardSlot(int index)
        {
            while (_cardPool.Count <= index) _cardPool.Add(Instantiate(_entryPrefab, _content));
            RoomEntryUI slot = _cardPool[index];
            if (!slot.gameObject.activeSelf) slot.gameObject.SetActive(true);
            slot.transform.SetSiblingIndex(index);
            return slot;
        }

        private void UpdateEmptyState(bool isEmpty, bool hasUnfilteredRooms)
        {
            if (_emptyStateRoot != null) _emptyStateRoot.SetActive(isEmpty);
            if (_empty == null) return;
            if (_emptyStateRoot == null) _empty.gameObject.SetActive(isEmpty);
            _empty.text = hasUnfilteredRooms ? "没有找到符合筛选条件的房间" : "暂无已创建的队伍";
        }
    }
}
