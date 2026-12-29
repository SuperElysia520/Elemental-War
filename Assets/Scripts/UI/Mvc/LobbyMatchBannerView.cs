using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>大厅全局顶部匹配状态栏视图组件（View 层）：只负责输入事件上抛与零 GC 秒表渲染。</summary>
    public sealed class LobbyMatchBannerView : MonoBehaviour
    {
        private static readonly Color HOME_ACTIVE_COLOR = new Color32(236, 243, 255, 255);
        private static readonly Color HOME_STATIC_COLOR = new Color32(154, 165, 180, 255);
        private static readonly Color CANCEL_ACTIVE_COLOR = new Color32(220, 91, 87, 255);
        private static readonly Color CANCEL_DISABLED_COLOR = new Color32(140, 78, 82, 165);

        [SerializeField] private GameObject _bannerRoot;
        [SerializeField] private Button _homeButton;
        [SerializeField] private Graphic _homeIconGraphic;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private Graphic _cancelIconGraphic;
        [SerializeField] private GameObject _rightDivider;
        [SerializeField] private TMP_Text _elapsedText;
        [SerializeField] private TMP_Text _estimatedText;

        private readonly char[] _charBuffer = new char[LobbyMatchBannerConstants.TIME_BUFFER_CAPACITY];
        private Func<float, int> _elapsedSecondsSampler;
        private bool _hasValidated;
        private bool _isConfiguredValid;
        private bool _isTickingElapsed;
        private string _estimatePrefix;
        private int _lastRenderedElapsedSeconds = -1;
        private int _lastRenderedEstimatedSeconds = -1;
        private bool _wasMatchedState;

        public event Action HomeRequested;
        public event Action CancelRequested;

        /// <summary>提供当前顶栏主体是否处于激活可见态，供自动化验证与布局检查读取。</summary>
        public bool IsBannerVisible => _bannerRoot != null && _bannerRoot.activeSelf;

        private void Awake()
        {
            EnsureValidated();
            if (_bannerRoot != null) _bannerRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (!EnsureValidated()) return;
            _homeButton.onClick.AddListener(HandleHomeButtonClicked);
            _cancelButton.onClick.AddListener(HandleCancelButtonClicked);
        }

        private void OnDisable()
        {
            if (_homeButton != null) _homeButton.onClick.RemoveListener(HandleHomeButtonClicked);
            if (_cancelButton != null) _cancelButton.onClick.RemoveListener(HandleCancelButtonClicked);
            _isTickingElapsed = false;
            _lastRenderedElapsedSeconds = -1;
            _lastRenderedEstimatedSeconds = -1;
        }

        private void OnDestroy()
        {
            HomeRequested = null;
            CancelRequested = null;
            _elapsedSecondsSampler = null;
        }

        private void Update()
        {
            if (!_isTickingElapsed || _elapsedSecondsSampler == null || !_isConfiguredValid) return;
            int currentSeconds = _elapsedSecondsSampler(Time.unscaledTime);
            if (currentSeconds == _lastRenderedElapsedSeconds) return;
            RenderElapsedClock(currentSeconds);
        }

        /// <summary>绑定已匹配秒数采样委托，由协调器在初始化与启用时注入。</summary>
        public void BindElapsedSampler(Func<float, int> elapsedSecondsSampler)
        {
            _elapsedSecondsSampler = elapsedSecondsSampler;
        }

        /// <summary>将计算好的匹配状态栏呈现模型应用至 UI 控件，由协调器在状态变化时调用。</summary>
        public void Render(in LobbyMatchBannerPresentation presentation)
        {
            if (!EnsureValidated()) return;
            if (!presentation.IsVisible)
            {
                _isTickingElapsed = false;
                _lastRenderedElapsedSeconds = -1;
                _lastRenderedEstimatedSeconds = -1;
                _wasMatchedState = false;
                if (_bannerRoot.activeSelf) _bannerRoot.SetActive(false);
                return;
            }

            if (!_bannerRoot.activeSelf) _bannerRoot.SetActive(true);
            ApplyButtonStates(in presentation);
            ApplyCenterTexts(in presentation);
        }

        private void ApplyButtonStates(in LobbyMatchBannerPresentation presentation)
        {
            _homeButton.interactable = presentation.CanNavigateHome;
            _homeIconGraphic.color = presentation.CanNavigateHome ? HOME_ACTIVE_COLOR : HOME_STATIC_COLOR;

            if (_cancelButton.gameObject.activeSelf != presentation.IsCancelVisible)
            {
                _cancelButton.gameObject.SetActive(presentation.IsCancelVisible);
            }

            if (_rightDivider.activeSelf != presentation.IsCancelVisible)
            {
                _rightDivider.SetActive(presentation.IsCancelVisible);
            }

            _cancelButton.interactable = presentation.CanCancel;
            _cancelIconGraphic.color = presentation.CanCancel ? CANCEL_ACTIVE_COLOR : CANCEL_DISABLED_COLOR;
        }

        private void ApplyCenterTexts(in LobbyMatchBannerPresentation presentation)
        {
            if (presentation.IsMatched)
            {
                _isTickingElapsed = false;
                if (_wasMatchedState) return;
                _wasMatchedState = true;
                _lastRenderedElapsedSeconds = -1;
                _lastRenderedEstimatedSeconds = -1;
                var captions = ClientContentEvents.GetRules();
                _elapsedText.text = captions?.MatchLabel(false) ?? LobbyMatchBannerConstants.MATCHED_TITLE;
                _estimatedText.text = captions?.MatchLabel(true) ?? LobbyMatchBannerConstants.MATCHED_SUBTITLE;
                return;
            }

            _wasMatchedState = false;
            _isTickingElapsed = true;
            if (presentation.ElapsedSeconds != _lastRenderedElapsedSeconds)
            {
                RenderElapsedClock(presentation.ElapsedSeconds);
            }

            if (presentation.EstimatedWaitSeconds != _lastRenderedEstimatedSeconds)
            {
                RenderEstimatedClock(presentation.EstimatedWaitSeconds);
            }
        }

        private void RenderElapsedClock(int elapsedSeconds)
        {
            _lastRenderedElapsedSeconds = elapsedSeconds;
            int length = LobbyMatchBannerLogic.WriteElapsedLabel(elapsedSeconds, _charBuffer);
            _elapsedText.SetCharArray(_charBuffer, 0, length);
        }

        private void RenderEstimatedClock(int estimatedSeconds)
        {
            _lastRenderedEstimatedSeconds = estimatedSeconds;
            _estimatePrefix ??= ClientContentEvents.GetRules()?.EstimatePrefix() ?? LobbyMatchBannerConstants.ESTIMATED_PREFIX;
            int length = LobbyMatchBannerLogic.WriteEstimatedLabel(estimatedSeconds, _charBuffer, _estimatePrefix);
            _estimatedText.SetCharArray(_charBuffer, 0, length);
        }

        private void HandleHomeButtonClicked() => HomeRequested?.Invoke();

        private void HandleCancelButtonClicked() => CancelRequested?.Invoke();

        private bool EnsureValidated()
        {
            if (_hasValidated) return _isConfiguredValid;
            _hasValidated = true;
            _isConfiguredValid = ValidateSerializedReferences();
            return _isConfiguredValid;
        }

        private bool ValidateSerializedReferences()
        {
            bool hasAll = true;
            hasAll &= RequireField(_bannerRoot, nameof(_bannerRoot));
            hasAll &= RequireField(_homeButton, nameof(_homeButton));
            hasAll &= RequireField(_homeIconGraphic, nameof(_homeIconGraphic));
            hasAll &= RequireField(_cancelButton, nameof(_cancelButton));
            hasAll &= RequireField(_cancelIconGraphic, nameof(_cancelIconGraphic));
            hasAll &= RequireField(_rightDivider, nameof(_rightDivider));
            hasAll &= RequireField(_elapsedText, nameof(_elapsedText));
            hasAll &= RequireField(_estimatedText, nameof(_estimatedText));
            return hasAll;
        }

        private bool RequireField(UnityEngine.Object reference, string fieldName)
        {
            if (reference != null) return true;
            Debug.LogError($"[{nameof(LobbyMatchBannerView)}] 节点 '{name}' 缺少序列化引用: {fieldName}", this);
            return false;
        }
    }
}
