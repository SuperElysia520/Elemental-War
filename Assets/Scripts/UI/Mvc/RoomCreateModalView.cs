using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>方案 C 房间列表「+ 创建房间」参数设置弹窗视图（房间名称、地图下拉、2~5人上限、可选密码）。</summary>
    public sealed class RoomCreateModalView : MonoBehaviour
    {
        private const int CAPACITY_OPTION_COUNT = 4;

        [SerializeField] private TMP_InputField _roomNameInput;
        [SerializeField] private TMP_Dropdown _mapDropdown;
        [SerializeField] private Button[] _capacityButtons = new Button[CAPACITY_OPTION_COUNT];
        [SerializeField] private Graphic[] _capacityBackgrounds = new Graphic[CAPACITY_OPTION_COUNT];
        [SerializeField] private TMP_Text[] _capacityLabels = new TMP_Text[CAPACITY_OPTION_COUNT];
        [SerializeField] private TMP_InputField _passwordInput;
        [SerializeField] private TMP_Text _errorText;
        [SerializeField] private Button _confirmButton;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private Button _backdropCloseButton;

        private string _defaultOwnerName = string.Empty;
        private int _selectedMaxMembers = RoomListConstants.MAX_PARTY_CAPACITY;
        private bool _isDropdownPopulated;

        public event Action<PartyRoomCreateOptions> CreateSubmitted;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            ValidateReferences();
            EnsureMapOptionsPopulated();
        }

        private void OnEnable()
        {
            if (_confirmButton != null) _confirmButton.onClick.AddListener(HandleConfirmClicked);
            if (_cancelButton != null) _cancelButton.onClick.AddListener(Close);
            if (_backdropCloseButton != null) _backdropCloseButton.onClick.AddListener(Close);
            RegisterCapacityListeners(true);
        }

        private void OnDisable()
        {
            if (_confirmButton != null) _confirmButton.onClick.RemoveListener(HandleConfirmClicked);
            if (_cancelButton != null) _cancelButton.onClick.RemoveListener(Close);
            if (_backdropCloseButton != null) _backdropCloseButton.onClick.RemoveListener(Close);
            RegisterCapacityListeners(false);
        }

        /// <summary>打开建房参数弹窗并填充默认房间名称、地图与 5 人容量，由房间列表点击「+ 创建房间」时调用。</summary>
        public void Open(string ownerDisplayName)
        {
            _defaultOwnerName = string.IsNullOrWhiteSpace(ownerDisplayName) ? "旅行者" : ownerDisplayName.Trim();
            EnsureMapOptionsPopulated();
            if (_roomNameInput != null)
            {
                _roomNameInput.characterLimit = RoomListConstants.MAX_ROOM_NAME_LENGTH;
                _roomNameInput.text = _defaultOwnerName + "的战术小队";
            }
            if (_mapDropdown != null) _mapDropdown.SetValueWithoutNotify(0);
            if (_passwordInput != null)
            {
                _passwordInput.characterLimit = RoomListConstants.MAX_PASSWORD_LENGTH;
                _passwordInput.text = string.Empty;
            }
            SelectCapacity(RoomListConstants.MAX_PARTY_CAPACITY);
            ShowError(string.Empty);
            gameObject.SetActive(true);
        }

        /// <summary>关闭建房参数弹窗并清空临时错误文案，由取消按钮、Esc 返回或建房成功后调用。</summary>
        public void Close()
        {
            ShowError(string.Empty);
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>在弹窗内显示校验失败或服务端拒绝的错误提示，由校验逻辑或房间协调器调用。</summary>
        public void ShowError(string message)
        {
            if (_errorText == null) return;
            bool hasError = !string.IsNullOrEmpty(message);
            _errorText.text = hasError ? message : string.Empty;
            _errorText.gameObject.SetActive(hasError);
        }

        /// <summary>控制请求提交期间弹窗交互开关以防重复建房，由父视图同步忙碌状态时调用。</summary>
        public void SetInteractable(bool isInteractable)
        {
            if (_confirmButton != null) _confirmButton.interactable = isInteractable;
            if (_cancelButton != null) _cancelButton.interactable = isInteractable;
            if (_roomNameInput != null) _roomNameInput.interactable = isInteractable;
            if (_mapDropdown != null) _mapDropdown.interactable = isInteractable;
            if (_passwordInput != null) _passwordInput.interactable = isInteractable;
        }

        private void ValidateReferences()
        {
            if (_roomNameInput == null) Debug.LogError($"[{nameof(RoomCreateModalView)}] '{name}' 缺少 {nameof(_roomNameInput)}", this);
            if (_mapDropdown == null) Debug.LogError($"[{nameof(RoomCreateModalView)}] '{name}' 缺少 {nameof(_mapDropdown)}", this);
            if (_passwordInput == null) Debug.LogError($"[{nameof(RoomCreateModalView)}] '{name}' 缺少 {nameof(_passwordInput)}", this);
            if (_confirmButton == null) Debug.LogError($"[{nameof(RoomCreateModalView)}] '{name}' 缺少 {nameof(_confirmButton)}", this);
            if (_cancelButton == null) Debug.LogError($"[{nameof(RoomCreateModalView)}] '{name}' 缺少 {nameof(_cancelButton)}", this);
        }

        private void EnsureMapOptionsPopulated()
        {
            if (_isDropdownPopulated || _mapDropdown == null) return;
            _isDropdownPopulated = true;
            IReadOnlyList<string> maps = RoomListConstants.GetAvailableMaps();
            var options = new List<TMP_Dropdown.OptionData>(maps.Count);
            for (int i = 0; i < maps.Count; i++) options.Add(new TMP_Dropdown.OptionData(maps[i]));
            _mapDropdown.ClearOptions();
            _mapDropdown.AddOptions(options);
        }

        private void RegisterCapacityListeners(bool shouldRegister)
        {
            if (_capacityButtons == null || _capacityButtons.Length < CAPACITY_OPTION_COUNT) return;
            BindSingleButton(_capacityButtons[0], HandleCapacity2Clicked, shouldRegister);
            BindSingleButton(_capacityButtons[1], HandleCapacity3Clicked, shouldRegister);
            BindSingleButton(_capacityButtons[2], HandleCapacity4Clicked, shouldRegister);
            BindSingleButton(_capacityButtons[3], HandleCapacity5Clicked, shouldRegister);
        }

        private static void BindSingleButton(Button button, UnityEngine.Events.UnityAction action, bool shouldRegister)
        {
            if (button == null) return;
            if (shouldRegister) button.onClick.AddListener(action);
            else button.onClick.RemoveListener(action);
        }

        private void HandleCapacity2Clicked() => SelectCapacity(2);
        private void HandleCapacity3Clicked() => SelectCapacity(3);
        private void HandleCapacity4Clicked() => SelectCapacity(4);
        private void HandleCapacity5Clicked() => SelectCapacity(5);

        private void SelectCapacity(int capacity)
        {
            _selectedMaxMembers = Mathf.Clamp(capacity, RoomListConstants.MIN_PARTY_CAPACITY, RoomListConstants.MAX_PARTY_CAPACITY);
            for (int i = 0; i < CAPACITY_OPTION_COUNT; i++)
            {
                bool isSelected = (RoomListConstants.MIN_PARTY_CAPACITY + i) == _selectedMaxMembers;
                if (_capacityBackgrounds != null && i < _capacityBackgrounds.Length && _capacityBackgrounds[i] != null)
                {
                    _capacityBackgrounds[i].color = isSelected
                        ? RoomListThemePalette.PrimaryYellow
                        : RoomListThemePalette.InputSurface;
                }
                if (_capacityLabels != null && i < _capacityLabels.Length && _capacityLabels[i] != null)
                {
                    _capacityLabels[i].color = RoomListThemePalette.NavyInk;
                }
            }
        }

        private void HandleConfirmClicked()
        {
            IReadOnlyList<string> maps = RoomListConstants.GetAvailableMaps();
            int mapIndex = _mapDropdown != null ? Mathf.Clamp(_mapDropdown.value, 0, maps.Count - 1) : 0;
            var rawOptions = new PartyRoomCreateOptions
            {
                RoomName = _roomNameInput != null ? _roomNameInput.text : string.Empty,
                MapName = maps[mapIndex],
                MaxMembers = _selectedMaxMembers,
                Password = _passwordInput != null ? _passwordInput.text : string.Empty
            };
            if (!RoomListCardAndInputFormatter.TryValidateCreateOptions(rawOptions, _defaultOwnerName, out PartyRoomCreateOptions sanitized, out string error))
            {
                ShowError(error);
                return;
            }
            ShowError(string.Empty);
            CreateSubmitted?.Invoke(sanitized);
        }
    }
}
