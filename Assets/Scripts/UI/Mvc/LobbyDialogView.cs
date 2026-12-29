using System;
using FPS.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>全局通用深色毛玻璃模态弹窗视图：承载单按钮提示与双按钮确认两种形态，成对管理按钮订阅与点击反馈。</summary>
    public sealed class LobbyDialogView : MonoBehaviour
    {
        public Button confirmButton;
        public Button cancelButton;
        public Text message;
        public TMP_Text tmpMessage;

        [SerializeField] private Button _backdropButton;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private bool _isDarkGlassStyled;

        private RectTransform _rootRect;
        private bool _isListenersBound;

        public event Action Confirmed;
        public event Action Cancelled;

        private void Awake()
        {
            TryGetComponent(out _rootRect);
            EnsureDarkGlassPresentation();
            ValidateReferences();
        }

        private void OnEnable()
        {
            LobbyDialogStyleFactory.NormalizeRootRect(_rootRect);
            BindListeners(true);
        }

        private void OnDisable()
        {
            BindListeners(false);
        }

        /// <summary>显示深色毛玻璃模态弹窗并写入提示正文，由大厅控制器或其他业务模块弹出通知/确认框时调用。</summary>
        public void Show(string text)
        {
            if (_rootRect == null) TryGetComponent(out _rootRect);
            EnsureDarkGlassPresentation();
            LobbyDialogStyleFactory.NormalizeRootRect(_rootRect);

            string safeText = ClientContentEvents.GetRules()?.Notice(text, cancelButton != null) ?? text ?? string.Empty;
            if (message != null) message.text = safeText;
            if (tmpMessage != null) tmpMessage.text = safeText;
            gameObject.SetActive(true);
        }

        /// <summary>隐藏当前模态弹窗面板，由确认、取消或界面关闭重置流程调用。</summary>
        public void Hide()
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        /// <summary>由编辑器预制体构建器一次性写入深色毛玻璃卡片绑定字段，标记预制体已完成样式升级。</summary>
        public void BindAuthoredDarkGlass(in DarkGlassDialogBindings bindings)
        {
            _backdropButton = bindings.BackdropButton;
            confirmButton = bindings.ConfirmButton;
            cancelButton = bindings.CancelButton;
            _titleText = bindings.TitleText;
            tmpMessage = bindings.BodyText;
            message = null;
            _isDarkGlassStyled = true;
        }

        private void EnsureDarkGlassPresentation()
        {
            if (_isDarkGlassStyled && _rootRect != null && _rootRect.Find(LobbyDialogStyleFactory.CARD_ROOT_NAME) != null)
            {
                LobbyDialogStyleFactory.NormalizeRootRect(_rootRect);
                return;
            }
            if (_rootRect == null) return;

            bool hadCancelButton = cancelButton != null;
            TMP_FontAsset resolvedFont = ResolveFallbackFont();
            BindListeners(false);
            DarkGlassDialogBindings bindings = LobbyDialogStyleFactory.RebuildHierarchy(_rootRect, resolvedFont, hadCancelButton);
            BindAuthoredDarkGlass(in bindings);
            if (isActiveAndEnabled) BindListeners(true);
        }

        private TMP_FontAsset ResolveFallbackFont()
        {
            if (tmpMessage != null && tmpMessage.font != null)
                return tmpMessage.font;
            TMP_Text childTmp = GetComponentInChildren<TMP_Text>(true);
            return childTmp != null ? childTmp.font : TMP_Settings.defaultFontAsset;
        }

        private void ValidateReferences()
        {
            if (confirmButton == null || tmpMessage == null)
                Debug.LogError($"[{nameof(LobbyDialogView)}] 弹窗 '{name}' 缺少核心确认按钮或正文文本引用。", this);
        }

        private void BindListeners(bool shouldSubscribe)
        {
            if (shouldSubscribe == _isListenersBound) return;
            _isListenersBound = shouldSubscribe;

            if (shouldSubscribe)
            {
                if (confirmButton != null) confirmButton.onClick.AddListener(HandleConfirmClicked);
                if (cancelButton != null) cancelButton.onClick.AddListener(HandleCancelClicked);
                if (_backdropButton != null) _backdropButton.onClick.AddListener(HandleBackdropClicked);
                return;
            }

            if (confirmButton != null) confirmButton.onClick.RemoveListener(HandleConfirmClicked);
            if (cancelButton != null) cancelButton.onClick.RemoveListener(HandleCancelClicked);
            if (_backdropButton != null) _backdropButton.onClick.RemoveListener(HandleBackdropClicked);
        }

        private void HandleConfirmClicked()
        {
            GameSettingsService.PlayUiClick();
            Confirmed?.Invoke();
        }

        private void HandleCancelClicked()
        {
            GameSettingsService.PlayUiClick();
            Cancelled?.Invoke();
        }

        private void HandleBackdropClicked()
        {
            GameSettingsService.PlayUiClick();
            if (cancelButton != null) Cancelled?.Invoke();
            else Confirmed?.Invoke();
        }
    }
}
