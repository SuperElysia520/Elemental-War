using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>方案 C 房间列表顶栏统计与筛选工具栏子视图（View 层）：管理页签、仅看可加入、搜索框及快捷操作按钮。</summary>
    public sealed class RoomListToolbarView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _onlineCountText;
        [SerializeField] private TMP_Text _headerPingText;
        [SerializeField] private Graphic _headerPingDot;
        [SerializeField] private Button _tabAllButton;
        [SerializeField] private Button _tabWaitingButton;
        [SerializeField] private Graphic _tabAllBackground;
        [SerializeField] private Graphic _tabWaitingBackground;
        [SerializeField] private Button _onlyJoinableButton;
        [SerializeField] private GameObject _onlyJoinableCheckmark;
        [SerializeField] private TMP_InputField _searchInput;
        [SerializeField] private Button _clearSearchButton;
        [SerializeField] private Button _quickJoinButton;
        [SerializeField] private Button _createRoomButton;

        private PartyRoomFilterQuery _query;

        public event Action<PartyRoomFilterQuery> QueryChanged;
        public event Action QuickJoinClicked;
        public event Action CreateRoomClicked;

        public PartyRoomFilterQuery CurrentQuery => _query;

        private void Awake()
        {
            if (_tabAllButton == null) Debug.LogError($"[{nameof(RoomListToolbarView)}] '{name}' 缺少 {nameof(_tabAllButton)}", this);
            if (_searchInput == null) Debug.LogError($"[{nameof(RoomListToolbarView)}] '{name}' 缺少 {nameof(_searchInput)}", this);
            if (_createRoomButton == null) Debug.LogError($"[{nameof(RoomListToolbarView)}] '{name}' 缺少 {nameof(_createRoomButton)}", this);
        }

        private void OnEnable()
        {
            SetListenersRegistered(true);
            RefreshVisualState();
        }

        private void OnDisable()
        {
            SetListenersRegistered(false);
        }

        /// <summary>更新顶栏当前在线房间总数与实测网络延迟指示，由主房间列表刷新快照时调用。</summary>
        public void UpdateTelemetry(int totalRoomCount, int pingMilliseconds)
        {
            if (_onlineCountText != null) _onlineCountText.text = "当前在线房间: " + Mathf.Max(0, totalRoomCount);
            if (_headerPingText != null) _headerPingText.text = pingMilliseconds > 0 ? pingMilliseconds + "ms" : "-- ms";
            if (_headerPingDot != null)
            {
                PingQualityLevel level = RoomListFilterLogic.EvaluatePingQuality(pingMilliseconds);
                _headerPingDot.color = RoomListThemePalette.GetPingDotColor(level);
            }
        }

        /// <summary>同步快速加入与创建房间按钮的可点击状态，由主房间列表根据队伍忙碌状态调用。</summary>
        public void SetActionsInteractable(bool canJoinOrCreate)
        {
            if (_quickJoinButton != null) _quickJoinButton.interactable = canJoinOrCreate;
            if (_createRoomButton != null) _createRoomButton.interactable = canJoinOrCreate;
        }

        /// <summary>由代码显式设置「仅看可加入」过滤开关并刷新勾选态与查询事件。</summary>
        public void SetOnlyJoinableFilter(bool isOnlyJoinable)
        {
            _query.IsOnlyJoinable = isOnlyJoinable;
            NotifyQueryUpdated();
        }

        private void SetListenersRegistered(bool register)
        {
            BindButton(_tabAllButton, HandleTabAllClicked, register);
            BindButton(_tabWaitingButton, HandleTabWaitingClicked, register);
            BindButton(_onlyJoinableButton, HandleOnlyJoinableClicked, register);
            BindButton(_clearSearchButton, HandleClearSearchClicked, register);
            BindButton(_quickJoinButton, HandleQuickJoinClicked, register);
            BindButton(_createRoomButton, HandleCreateRoomClicked, register);
            if (_searchInput == null) return;
            if (register) _searchInput.onValueChanged.AddListener(HandleSearchValueChanged);
            else _searchInput.onValueChanged.RemoveListener(HandleSearchValueChanged);
        }

        private static void BindButton(Button button, UnityEngine.Events.UnityAction handler, bool register)
        {
            if (button == null) return;
            if (register) button.onClick.AddListener(handler);
            else button.onClick.RemoveListener(handler);
        }

        private void HandleTabAllClicked() { _query.Tab = RoomFilterTab.All; NotifyQueryUpdated(); }
        private void HandleTabWaitingClicked() { _query.Tab = RoomFilterTab.WaitingOnly; NotifyQueryUpdated(); }
        private void HandleOnlyJoinableClicked() { _query.IsOnlyJoinable = !_query.IsOnlyJoinable; NotifyQueryUpdated(); }
        private void HandleClearSearchClicked() { if (_searchInput != null) _searchInput.text = string.Empty; }
        private void HandleSearchValueChanged(string text) { _query.SearchKeyword = text; NotifyQueryUpdated(); }
        private void HandleQuickJoinClicked() => QuickJoinClicked?.Invoke();
        private void HandleCreateRoomClicked() => CreateRoomClicked?.Invoke();

        private void NotifyQueryUpdated()
        {
            RefreshVisualState();
            QueryChanged?.Invoke(_query);
        }

        private void RefreshVisualState()
        {
            bool isAll = _query.Tab == RoomFilterTab.All;
            if (_tabAllBackground != null)
                _tabAllBackground.color = isAll ? RoomListThemePalette.PrimaryYellow : RoomListThemePalette.PureWhite;
            if (_tabWaitingBackground != null)
                _tabWaitingBackground.color = !isAll ? RoomListThemePalette.PrimaryYellow : RoomListThemePalette.PureWhite;
            if (_onlyJoinableCheckmark != null)
                _onlyJoinableCheckmark.SetActive(_query.IsOnlyJoinable);
            if (_clearSearchButton != null)
                _clearSearchButton.gameObject.SetActive(!string.IsNullOrEmpty(_query.SearchKeyword));
        }
    }
}
