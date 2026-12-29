using System.Text;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内常态右上角性能与网络遥测胶囊 HUD 视图（View层）。</summary>
    [DisallowMultipleComponent]
    public sealed class PvpMatchTelemetryHudView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _hudCanvasGroup;
        [SerializeField] private GameObject _telemetryPillRoot;
        [SerializeField] private UnityEngine.UI.Text _telemetryValueText;

        private readonly MatchTelemetryFormatter _formatter = new MatchTelemetryFormatter();
        private readonly StringBuilder _textBuilder = new StringBuilder(64);
        private bool _isTelemetryEnabled = true;

        private FPS.Contracts.DisplayLabels _labels;

        private void Awake()
        {
            _labels = ClientContentEvents.Labels;
            if (_telemetryPillRoot == null || _telemetryValueText == null)
                Debug.LogError("[InMatchSettings] PvpMatchTelemetryHudView 缺少必要序列化字段: " + name, this);
        }

        private void OnEnable()
        {
            GameSettingsService.Changed += HandleSettingsChanged;
            HandleSettingsChanged(GameSettingsService.Current);
            _formatter.ForceImmediateRefresh();
            RefreshTelemetryText();
        }

        private void OnDisable()
        {
            GameSettingsService.Changed -= HandleSettingsChanged;
        }

        private void Update()
        {
            bool isOverlayOpen = InMatchOverlayRegistry.IsOverlayOpen;
            UpdateOverlaySuppression(isOverlayOpen);
            if (isOverlayOpen) return;

            _formatter.StepFrame(Time.unscaledDeltaTime);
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
            _telemetryValueText.text = MatchTelemetryFormatter.FormatTelemetryText(_textBuilder, in snapshot, _labels);
        }
    }
}
