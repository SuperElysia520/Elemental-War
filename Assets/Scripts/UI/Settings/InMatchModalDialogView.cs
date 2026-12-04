using System;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内二次确认弹窗展示内容快照（Data层传输结构），控制参数个数并区分危险/常规主按钮色。</summary>
    public readonly struct InMatchModalContent
    {
        public string Title { get; }
        public string Body { get; }
        public string ConfirmText { get; }
        public bool IsDangerAction { get; }

        public InMatchModalContent(string title, string body, string confirmText, bool isDangerAction)
        {
            Title = title;
            Body = body;
            ConfirmText = confirmText;
            IsDangerAction = isDangerAction;
        }
    }

    /// <summary>局内战术设置二次确认模态框与底部浮动提示条视图（方案二扁平机能冰白风，纯平实色无渐变）。</summary>
    [DisallowMultipleComponent]
    public sealed class InMatchModalDialogView : MonoBehaviour
    {
        private const float TOAST_VISIBLE_SECONDS = 2.6f;

        [SerializeField] private GameObject _modalRoot;
        [SerializeField] private UnityEngine.UI.Text _modalTitleText;
        [SerializeField] private UnityEngine.UI.Text _modalBodyText;
        [SerializeField] private UnityEngine.UI.Button _confirmButton;
        [SerializeField] private SettingsShape _confirmBackground;
        [SerializeField] private UnityEngine.UI.Text _confirmLabelText;
        [SerializeField] private UnityEngine.UI.Button _cancelButton;
        [SerializeField] private GameObject _toastRoot;
        [SerializeField] private UnityEngine.UI.Text _toastMessageText;

        private float _toastHideAtTime;
        private int _openedAtFrame = -1;

        public event Action ConfirmClicked;
        public event Action CancelClicked;

        public bool IsModalVisible => _modalRoot != null && _modalRoot.activeSelf;

        private void Awake()
        {
            if (_modalRoot == null || _confirmButton == null || _cancelButton == null || _toastRoot == null)
                Debug.LogError("[InMatchSettings] InMatchModalDialogView 缺少必要弹窗引用: " + name, this);
        }

        private void OnEnable()
        {
            if (_confirmButton != null) _confirmButton.onClick.AddListener(HandleConfirmClicked);
            if (_cancelButton != null) _cancelButton.onClick.AddListener(HandleCancelClicked);
        }

        private void OnDisable()
        {
            if (_confirmButton != null) _confirmButton.onClick.RemoveListener(HandleConfirmClicked);
            if (_cancelButton != null) _cancelButton.onClick.RemoveListener(HandleCancelClicked);
        }

        /// <summary>展示二次确认对话框并按操作风险切换扁平信号黄或珊瑚红确认按钮，由主视图触发弹窗时调用。</summary>
        public void ShowModal(in InMatchModalContent content)
        {
            if (_modalRoot == null) return;
            _openedAtFrame = Time.frameCount;
            if (_modalTitleText != null) _modalTitleText.text = content.Title;
            if (_modalBodyText != null) _modalBodyText.text = content.Body;
            if (_confirmLabelText != null)
            {
                _confirmLabelText.text = content.ConfirmText;
                _confirmLabelText.color = content.IsDangerAction ? Color.white : InMatchSettingsTabCatalog.InkNavy;
            }
            if (_confirmBackground != null)
            {
                _confirmBackground.gradient = false;
                _confirmBackground.color = content.IsDangerAction
                    ? InMatchSettingsTabCatalog.DangerCoral
                    : InMatchSettingsTabCatalog.SignalYellow;
            }
            _modalRoot.SetActive(true);
            _confirmButton.Select();
        }

        /// <summary>更新弹窗正文（用于15秒分辨率回滚倒计时逐秒刷新），由主视图在倒计时期间调用。</summary>
        public void UpdateBodyText(string bodyText)
        {
            if (_modalBodyText != null)
                _modalBodyText.text = bodyText;
        }

        /// <summary>关闭当前模态确认框，由确认、取消或面板关闭重置时调用。</summary>
        public void HideModal()
        {
            if (_modalRoot != null && _modalRoot.activeSelf)
                _modalRoot.SetActive(false);
        }

        /// <summary>弹出短时浮动状态反馈提示条，由即时改键、全队静音或重置成功时调用。</summary>
        public void ShowToast(string message, float currentUnscaledTime)
        {
            if (_toastRoot == null || string.IsNullOrEmpty(message)) return;
            if (_toastMessageText != null) _toastMessageText.text = message;
            _toastHideAtTime = currentUnscaledTime + TOAST_VISIBLE_SECONDS;
            _toastRoot.SetActive(true);
        }

        /// <summary>关闭浮动反馈提示条，由面板打开初始化时调用。</summary>
        public void HideToast()
        {
            if (_toastRoot != null && _toastRoot.activeSelf)
                _toastRoot.SetActive(false);
        }

        /// <summary>检查并自动收起已到期的浮动提示条，由主视图 Update 每帧调用，零GC。</summary>
        public void TickToast(float currentUnscaledTime)
        {
            if (_toastRoot != null && _toastRoot.activeSelf && currentUnscaledTime >= _toastHideAtTime)
                _toastRoot.SetActive(false);
        }

        private void HandleConfirmClicked()
        {
            if (Time.frameCount <= _openedAtFrame) return;
            ConfirmClicked?.Invoke();
        }

        private void HandleCancelClicked() => CancelClicked?.Invoke();
    }
}
