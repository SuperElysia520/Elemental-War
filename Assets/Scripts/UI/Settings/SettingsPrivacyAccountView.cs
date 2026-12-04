using System;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>编辑器构建器向隐私与账号子视图注入序列化引用的数据包（满足规则 §2 参数数量限制）。</summary>
    public struct PrivacyAccountViewBindings
    {
        public UnityEngine.UI.Image avatarImage;
        public UnityEngine.UI.Text avatarInitialText;
        public UnityEngine.UI.Text playerNameText;
        public UnityEngine.UI.Text onlineStateText;
        public SettingsShape onlineDot;
        public UnityEngine.UI.Text uidText;
        public UnityEngine.UI.Button toggleUidMaskButton;
        public UnityEngine.UI.Text toggleUidMaskLabel;
        public UnityEngine.UI.Button copyUidButton;
        public UnityEngine.UI.Button switchAccountButton;
        public UnityEngine.UI.Button quitGameButton;
        public UnityEngine.UI.Button openBlockedButton;
        public UnityEngine.UI.Button clearCacheButton;
    }

    /// <summary>设置面板“隐私与账号”页的账号概览卡与附加操作行视图组件（纯 View 层，仅通过事件向外通信）。</summary>
    public sealed class SettingsPrivacyAccountView : MonoBehaviour
    {
        private const string OFFLINE_FALLBACK_NAME = "Elysia";
        private const string OFFLINE_FALLBACK_UID = "10048291";

        [SerializeField] private UnityEngine.UI.Image _avatarImage;
        [SerializeField] private UnityEngine.UI.Text _avatarInitialText;
        [SerializeField] private UnityEngine.UI.Text _playerNameText;
        [SerializeField] private UnityEngine.UI.Text _onlineStateText;
        [SerializeField] private SettingsShape _onlineDot;
        [SerializeField] private UnityEngine.UI.Text _uidText;
        [SerializeField] private UnityEngine.UI.Button _toggleUidMaskButton;
        [SerializeField] private UnityEngine.UI.Text _toggleUidMaskLabel;
        [SerializeField] private UnityEngine.UI.Button _copyUidButton;
        [SerializeField] private UnityEngine.UI.Button _switchAccountButton;
        [SerializeField] private UnityEngine.UI.Button _quitGameButton;
        [SerializeField] private UnityEngine.UI.Button _openBlockedButton;
        [SerializeField] private UnityEngine.UI.Button _clearCacheButton;

        private string _rawUid = OFFLINE_FALLBACK_UID;
        private bool _isUidMasked = true;
        private bool _isSubscribed;

        public event Action SwitchAccountClicked;
        public event Action QuitGameClicked;
        public event Action OpenBlockedClicked;
        public event Action ClearCacheClicked;
        public event Action<string> ToastRequested;

        public UnityEngine.UI.Button SwitchAccountButton => _switchAccountButton;
        public UnityEngine.UI.Button QuitGameButton => _quitGameButton;
        public UnityEngine.UI.Button ToggleUidMaskButton => _toggleUidMaskButton;
        public UnityEngine.UI.Button CopyUidButton => _copyUidButton;
        public UnityEngine.UI.Button OpenBlockedButton => _openBlockedButton;
        public UnityEngine.UI.Button ClearCacheButton => _clearCacheButton;
        public bool IsUidMasked => _isUidMasked;
        public string DisplayedUidText => _uidText != null ? _uidText.text : string.Empty;

        private void Awake() => ValidateReferences();

        private void OnEnable()
        {
            RegisterButtonListeners();
            RefreshUidText();
        }

        private void OnDisable() => UnregisterButtonListeners();

        private void ValidateReferences()
        {
            if (_playerNameText == null || _uidText == null || _switchAccountButton == null || _quitGameButton == null)
                Debug.LogError("[SettingsPrivacyAccountView] 关键 Inspector 引用缺失，请执行 Tools/FPS/Settings 同步设置预制体。", this);
        }

        private void RegisterButtonListeners()
        {
            if (_isSubscribed) return;
            _isSubscribed = true;
            if (_toggleUidMaskButton != null) _toggleUidMaskButton.onClick.AddListener(HandleToggleUidMask);
            if (_copyUidButton != null) _copyUidButton.onClick.AddListener(HandleCopyUid);
            if (_switchAccountButton != null) _switchAccountButton.onClick.AddListener(HandleSwitchAccount);
            if (_quitGameButton != null) _quitGameButton.onClick.AddListener(HandleQuitGame);
            if (_openBlockedButton != null) _openBlockedButton.onClick.AddListener(HandleOpenBlocked);
            if (_clearCacheButton != null) _clearCacheButton.onClick.AddListener(HandleClearCache);
        }

        private void UnregisterButtonListeners()
        {
            if (!_isSubscribed) return;
            _isSubscribed = false;
            if (_toggleUidMaskButton != null) _toggleUidMaskButton.onClick.RemoveListener(HandleToggleUidMask);
            if (_copyUidButton != null) _copyUidButton.onClick.RemoveListener(HandleCopyUid);
            if (_switchAccountButton != null) _switchAccountButton.onClick.RemoveListener(HandleSwitchAccount);
            if (_quitGameButton != null) _quitGameButton.onClick.RemoveListener(HandleQuitGame);
            if (_openBlockedButton != null) _openBlockedButton.onClick.RemoveListener(HandleOpenBlocked);
            if (_clearCacheButton != null) _clearCacheButton.onClick.RemoveListener(HandleClearCache);
        }

        /// <summary>使用当前玩家档案与预设头像目录刷新账号卡片显示，由 SettingsPanelView.Render 调用，仅更新界面控件。</summary>
        public void RenderAccount(PlayerProfileData profile, PlayerAvatarCatalog catalog)
        {
            bool hasProfile = profile != null && !string.IsNullOrEmpty(profile.accountId);
            string displayName = hasProfile ? profile.DisplayName : OFFLINE_FALLBACK_NAME;
            _rawUid = hasProfile ? AccountUid.Format(profile.uid, profile.accountId) : OFFLINE_FALLBACK_UID;
            if (_playerNameText != null) _playerNameText.text = displayName;
            if (_onlineStateText != null)
            {
                _onlineStateText.text = hasProfile ? "在线" : "本地预览";
                _onlineStateText.color = hasProfile ? SettingsPalette.Online : SettingsPalette.Secondary;
            }
            if (_onlineDot != null) _onlineDot.color = hasProfile ? SettingsPalette.Online : SettingsPalette.Secondary;
            ApplyAvatarSprite(hasProfile ? profile.avatarId : (byte)255, catalog, displayName);
            RefreshUidText();
        }

        private void ApplyAvatarSprite(byte avatarId, PlayerAvatarCatalog catalog, string displayName)
        {
            Sprite sprite = catalog != null ? catalog.Get(avatarId) : null;
            if (_avatarImage != null)
            {
                _avatarImage.sprite = sprite;
                _avatarImage.enabled = sprite != null;
            }
            if (_avatarInitialText != null)
            {
                _avatarInitialText.gameObject.SetActive(sprite == null);
                _avatarInitialText.text = !string.IsNullOrEmpty(displayName)
                    ? displayName.Substring(0, 1).ToUpperInvariant()
                    : "P";
            }
        }

        private void HandleToggleUidMask()
        {
            _isUidMasked = !_isUidMasked;
            GameSettingsService.PlayUiClick();
            RefreshUidText();
        }

        private void RefreshUidText()
        {
            if (_uidText != null)
                _uidText.text = "UID: " + SettingsBindingRules.FormatUidDisplay(_rawUid, _isUidMasked);
            if (_toggleUidMaskLabel != null)
                _toggleUidMaskLabel.text = _isUidMasked ? "显示" : "隐藏";
        }

        private void HandleCopyUid()
        {
            GUIUtility.systemCopyBuffer = _rawUid ?? string.Empty;
            GameSettingsService.PlayUiClick();
            ToastRequested?.Invoke("已复制完整 UID：" + _rawUid);
        }

        private void HandleSwitchAccount() => SwitchAccountClicked?.Invoke();
        private void HandleQuitGame() => QuitGameClicked?.Invoke();
        private void HandleOpenBlocked() => OpenBlockedClicked?.Invoke();
        private void HandleClearCache() => ClearCacheClicked?.Invoke();

#if UNITY_EDITOR
        /// <summary>在编辑器预制体构建阶段一次性绑定内部序列化控件引用，仅由编辑器构建工具调用。</summary>
        public void ApplyEditorBindings(PrivacyAccountViewBindings bindings)
        {
            _avatarImage = bindings.avatarImage;
            _avatarInitialText = bindings.avatarInitialText;
            _playerNameText = bindings.playerNameText;
            _onlineStateText = bindings.onlineStateText;
            _onlineDot = bindings.onlineDot;
            _uidText = bindings.uidText;
            _toggleUidMaskButton = bindings.toggleUidMaskButton;
            _toggleUidMaskLabel = bindings.toggleUidMaskLabel;
            _copyUidButton = bindings.copyUidButton;
            _switchAccountButton = bindings.switchAccountButton;
            _quitGameButton = bindings.quitGameButton;
            _openBlockedButton = bindings.openBlockedButton;
            _clearCacheButton = bindings.clearCacheButton;
        }
#endif
    }
}
