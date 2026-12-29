using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>方案 C 房间列表「密码房验证」弹窗视图，负责收集玩家输入的密码并校验提交。</summary>
    public sealed class RoomPasswordModalView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _roomTitleText;
        [SerializeField] private TMP_InputField _passwordInput;
        [SerializeField] private TMP_Text _errorText;
        [SerializeField] private Button _confirmButton;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private Button _backdropCloseButton;

        private PartyRoomJoinIntent _targetRoomIntent;

        public event Action<PartyRoomJoinIntent> PasswordJoinSubmitted;

        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            if (_passwordInput == null) Debug.LogError($"[{nameof(RoomPasswordModalView)}] '{name}' 缺少 {nameof(_passwordInput)}", this);
            if (_confirmButton == null) Debug.LogError($"[{nameof(RoomPasswordModalView)}] '{name}' 缺少 {nameof(_confirmButton)}", this);
            if (_cancelButton == null) Debug.LogError($"[{nameof(RoomPasswordModalView)}] '{name}' 缺少 {nameof(_cancelButton)}", this);
        }

        private void OnEnable()
        {
            if (_confirmButton != null) _confirmButton.onClick.AddListener(HandleConfirmClicked);
            if (_cancelButton != null) _cancelButton.onClick.AddListener(Close);
            if (_backdropCloseButton != null) _backdropCloseButton.onClick.AddListener(Close);
        }

        private void OnDisable()
        {
            if (_confirmButton != null) _confirmButton.onClick.RemoveListener(HandleConfirmClicked);
            if (_cancelButton != null) _cancelButton.onClick.RemoveListener(Close);
            if (_backdropCloseButton != null) _backdropCloseButton.onClick.RemoveListener(Close);
        }

        /// <summary>打开密码输入弹窗并绑定待加入的加密房间标识，由点击加密房间卡片「加入」时调用。</summary>
        public void Open(in PartyRoomJoinIntent targetRoom)
        {
            _targetRoomIntent = targetRoom;
            if (_roomTitleText != null)
            {
                _roomTitleText.text = string.IsNullOrEmpty(targetRoom.RoomDisplayName)
                    ? ClientContentEvents.Labels.Password
                    : targetRoom.RoomDisplayName;
            }
            if (_passwordInput != null)
            {
                _passwordInput.characterLimit = RoomListConstants.MAX_PASSWORD_LENGTH;
                _passwordInput.text = string.Empty;
            }
            ShowError(string.Empty);
            gameObject.SetActive(true);
            if (_passwordInput != null) _passwordInput.ActivateInputField();
        }

        /// <summary>关闭密码弹窗并清除密码输入与报错文案，由取消按钮、Esc 返回或加入成功后调用。</summary>
        public void Close()
        {
            if (_passwordInput != null) _passwordInput.text = string.Empty;
            ShowError(string.Empty);
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>在弹窗内显示密码格式错误或服务端密码不匹配提示，由校验器或房间协调器调用。</summary>
        public void ShowError(string message)
        {
            if (_errorText == null) return;
            bool hasError = !string.IsNullOrEmpty(message);
            _errorText.text = hasError ? message : string.Empty;
            _errorText.gameObject.SetActive(hasError);
        }

        /// <summary>控制请求提交期间弹窗控件交互开关，由父视图在忙碌状态变更时调用。</summary>
        public void SetInteractable(bool isInteractable)
        {
            if (_confirmButton != null) _confirmButton.interactable = isInteractable;
            if (_cancelButton != null) _cancelButton.interactable = isInteractable;
            if (_passwordInput != null) _passwordInput.interactable = isInteractable;
        }

        private void HandleConfirmClicked()
        {
            string rawInput = _passwordInput != null ? _passwordInput.text : string.Empty;
            if (!RoomListCardAndInputFormatter.TryValidateJoinPassword(rawInput, out string password, out string error))
            {
                ShowError(error);
                return;
            }
            ShowError(string.Empty);
            PartyRoomJoinIntent submitted = _targetRoomIntent;
            submitted.Password = password;
            PasswordJoinSubmitted?.Invoke(submitted);
        }
    }
}
