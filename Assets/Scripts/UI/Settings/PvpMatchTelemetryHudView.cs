using System;
using System.Text;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内常态右上角性能与网络遥测胶囊及战术菜单快捷入口HUD视图（View层）。</summary>
    [DisallowMultipleComponent]
    public sealed class PvpMatchTelemetryHudView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _hudCanvasGroup;
        [SerializeField] private GameObject _telemetryPillRoot;
        [SerializeField] private UnityEngine.UI.Text _telemetryValueText;
        [SerializeField] private UnityEngine.UI.Button _openMenuButton;

        private readonly MatchTelemetryFormatter _formatter = new MatchTelemetryFormatter();
        private readonly StringBuilder _textBuilder = new StringBuilder(64);
        private bool _isTelemetryEnabled = true;

        public event Action OpenSettingsRequested;

        public bool IsTelemetryPillVisible => _telemetryPillRoot != null && _telemetryPillRoot.activeSelf;
        public string DisplayedTelemetryText => _telemetryValueText != null ? _telemetryValueText.text : string.Empty;

        private void Awake()
        {
            if (_telemetryPillRoot == null || _telemetryValueText == null || _openMenuButton == null)
                Debug.LogError("[InMatchSettings] PvpMatchTelemetryHudView 缺少必要序列化字段: " + name, this);
        }

        private void OnEnable()
        {
            GameSettingsService.Changed += HandleSettingsChanged;
            if (_openMenuButton != null)
                _openMenuButton.onClick.AddListener(HandleOpenMenuClicked);
            HandleSettingsChanged(GameSettingsService.Current);
            _formatter.ForceImmediateRefresh();
            RefreshTelemetryText();
        }

        private void OnDisable()
        {
            GameSettingsService.Changed -= HandleSettingsChanged;
            if (_openMenuButton != null)
                _openMenuButton.onClick.RemoveListener(HandleOpenMenuClicked);
        }

        private void Update()
        {
            bool isOverlayOpen = InMatchOverlayRegistry.IsOverlayOpen;
            UpdateOverlaySuppression(isOverlayOpen);
            if (isOverlayOpen) return;

            _formatter.StepFrame(Time.unscaledDeltaTime);
            if (_openMenuButton != null)
                _openMenuButton.interactable = Cursor.lockState != CursorLockMode.Locked;
            if (_isTelemetryEnabled && _formatter.ShouldRefreshNow(Time.unscaledTime))
                RefreshTelemetryText();
        }

        private void HandleSettingsChanged(GameSettingsData settings)
        {
            _isTelemetryEnabled = settings == null || settings.showTelemetry;
            if (_telemetryPillRoot != null && _telemetryPillRoot.activeSelf != _isTelemetryEnabled)
                _telemetryPillRoot.SetActive(_isTelemetryEnabled);
        }

        private void UpdateOverlaySuppression(bool isOverlayOpen)
        {
            if (_hudCanvasGroup == null) return;
            float targetAlpha = isOverlayOpen ? 0f : 1f;
            if (!Mathf.Approximately(_hudCanvasGroup.alpha, targetAlpha))
            {
                _hudCanvasGroup.alpha = targetAlpha;
                _hudCanvasGroup.blocksRaycasts = !isOverlayOpen;
            }
        }

        private void RefreshTelemetryText()
        {
            if (_telemetryValueText == null) return;
            MatchTelemetrySnapshot snapshot = InMatchSquadAndTelemetryBinder.SampleTelemetry(_formatter.CurrentSmoothedFps);
            _telemetryValueText.text = MatchTelemetryFormatter.FormatTelemetryText(_textBuilder, in snapshot);
        }

        private void HandleOpenMenuClicked()
        {
            OpenSettingsRequested?.Invoke();
        }
    }
}
