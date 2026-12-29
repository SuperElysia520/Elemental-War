using System;
using FPS.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>方案 C 双列房间卡片视图（View 层）：只负责接收卡片展示模型刷新地图封面、状态胶囊、锁标、延迟、5 人头像槽及点击意图转发。</summary>
public sealed class RoomEntryUI : MonoBehaviour
{
    [FormerlySerializedAs("roomName")] [SerializeField] private TMP_Text _roomName;
    [FormerlySerializedAs("mapName")] [SerializeField] private TMP_Text _mapName;
    [FormerlySerializedAs("roomState")] [SerializeField] private TMP_Text _roomState;
    [FormerlySerializedAs("joinButton")] [SerializeField] private Button _joinButton;
    [FormerlySerializedAs("avatars")] [SerializeField] private PlayerAvatarView[] _avatars = new PlayerAvatarView[RoomListConstants.AVATAR_SLOT_COUNT];

    [SerializeField] private TMP_Text _modeBadgeLabel;
    [SerializeField] private TMP_Text _subCaptionLabel;
    [SerializeField] private GameObject _lockBadgeRoot;
    [SerializeField] private TMP_Text _pingLabel;
    [SerializeField] private Graphic _pingDotGraphic;
    [SerializeField] private Graphic _statePillGraphic;
    [SerializeField] private Graphic _joinButtonGraphic;
    [SerializeField] private TMP_Text _joinButtonLabel;
    [SerializeField] private GameObject[] _occupiedSlotRoots = new GameObject[0];
    [SerializeField] private GameObject[] _emptySlotRoots = new GameObject[0];
    [SerializeField] private GameObject[] _lockedCapacitySlotRoots = new GameObject[0];

    private Action<PartyRoomJoinIntent> _intentJoinCallback;
    private PartyRoomJoinIntent _boundJoinIntent;

    public Button joinButton => _joinButton;

    private void Awake()
    {
        if (_joinButton == null)
        {
            Debug.LogError($"[{nameof(RoomEntryUI)}] 节点 '{name}' 缺少序列化引用: {nameof(_joinButton)}", this);
        }
    }

    private void OnEnable()
    {
        if (_joinButton != null) _joinButton.onClick.AddListener(HandleJoinButtonClicked);
    }

    private void OnDisable()
    {
        if (_joinButton != null) _joinButton.onClick.RemoveListener(HandleJoinButtonClicked);
        _intentJoinCallback = null;
    }

    /// <summary>绑定方案 C 卡片完整展示快照与头像列表，由 RoomListView 在刷新或过滤房间时调用。</summary>
    public void BindCard(in RoomCardDisplayModel model, PartyData party, PlayerAvatarCatalog catalog)
    {
        _boundJoinIntent = new PartyRoomJoinIntent
        {
            PartyId = model.PartyId,
            RoomDisplayName = model.DisplayTitle,
            HasPassword = model.HasPassword,
            Password = string.Empty
        };

        if (_roomName != null) _roomName.text = model.DisplayTitle;
        if (_mapName != null) _mapName.text = model.MapName;
        if (_modeBadgeLabel != null) _modeBadgeLabel.text = model.ModeBadgeText;
        if (_subCaptionLabel != null) _subCaptionLabel.text = model.SubCaptionText;
        if (_lockBadgeRoot != null) _lockBadgeRoot.SetActive(model.HasPassword);

        ApplyStatePillVisual(in model);
        ApplyPingVisual(in model);
        ApplyJoinButtonVisual(in model);
        ApplyAvatarSlots(party, catalog, model.OccupiedCount, model.MaxMembers);
    }

    /// <summary>注册卡片加入按钮点击时的意图回调，由 RoomListView 在复用或创建卡片时调用。</summary>
    public void SetJoinCallback(Action<PartyRoomJoinIntent> onJoinRequested) => _intentJoinCallback = onJoinRequested;

    private void HandleJoinButtonClicked() => _intentJoinCallback?.Invoke(_boundJoinIntent);

    private void ApplyStatePillVisual(in RoomCardDisplayModel model)
    {
        if (_roomState != null)
        {
            _roomState.text = model.StateBadgeText;
            if (_statePillGraphic != null)
                _roomState.color = RoomListThemePalette.GetStatePillTextColor(model.StateKind);
        }
        if (_statePillGraphic != null)
            _statePillGraphic.color = RoomListThemePalette.GetStatePillFill(model.StateKind);
    }

    private void ApplyPingVisual(in RoomCardDisplayModel model)
    {
        if (_pingLabel != null) _pingLabel.text = model.PingLabelText;
        if (_pingDotGraphic != null) _pingDotGraphic.color = RoomListThemePalette.GetPingDotColor(model.PingQuality);
    }

    private void ApplyJoinButtonVisual(in RoomCardDisplayModel model)
    {
        if (_joinButton != null) _joinButton.interactable = model.CanClickJoin;
        if (_joinButtonLabel != null)
        {
            _joinButtonLabel.text = model.JoinButtonText;
            _joinButtonLabel.color = model.CanClickJoin
                ? RoomListThemePalette.NavyInk
                : RoomListThemePalette.DisabledButtonText;
        }
        if (_joinButtonGraphic != null)
        {
            _joinButtonGraphic.color = model.CanClickJoin
                ? RoomListThemePalette.PrimaryYellow
                : RoomListThemePalette.DisabledButtonFill;
        }
    }

    private void ApplyAvatarSlots(PartyData party, PlayerAvatarCatalog catalog, int occupiedCount, int maxMembers)
    {
        if (_avatars == null) return;
        for (int i = 0; i < _avatars.Length; i++)
        {
            bool isWithinCapacity = i < maxMembers;
            bool isOccupied = isWithinCapacity && i < occupiedCount && party?.members != null && party.members[i]?.profile != null;
            byte avatarId = isOccupied ? party.members[i].profile.avatarId : RoomListConstants.EMPTY_AVATAR_ID;

            if (_occupiedSlotRoots != null && i < _occupiedSlotRoots.Length && _occupiedSlotRoots[i] != null)
                _occupiedSlotRoots[i].SetActive(isOccupied);
            if (_emptySlotRoots != null && i < _emptySlotRoots.Length && _emptySlotRoots[i] != null)
                _emptySlotRoots[i].SetActive(isWithinCapacity && !isOccupied);
            if (_lockedCapacitySlotRoots != null && i < _lockedCapacitySlotRoots.Length && _lockedCapacitySlotRoots[i] != null)
                _lockedCapacitySlotRoots[i].SetActive(!isWithinCapacity);

            if (_avatars[i] != null) _avatars[i].Show(avatarId, catalog);
        }
    }
}
