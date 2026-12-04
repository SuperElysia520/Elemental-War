using System;
using System.Text;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内“准心设置”页签左侧战场透视取景窗与 ×2.3 像素放大镜视图（方案二扁平机能冰白风）。</summary>
    [DisallowMultipleComponent]
    public sealed class InMatchCrosshairPreviewView : MonoBehaviour
    {
        private const int MODE_LIVE_SCENE = 0;
        private const int MODE_BRIGHT_WALL = 1;
        private const int MODE_DARK_CORRIDOR = 2;
        private const float SPREAD_OSC_SPEED = 3.3f;
        private const float SPREAD_OSC_AMPLITUDE = 2.5f;

        [SerializeField] private SettingsShape _viewfinderBackdrop;
        [SerializeField] private GameObject _splitContrastGuide;
        [SerializeField] private SettingsCrosshairGraphic _mainCrosshair;
        [SerializeField] private SettingsCrosshairGraphic _zoomCrosshair;
        [SerializeField] private SettingsShape _colorSwatchShape;
        [SerializeField] private UnityEngine.UI.Text _summaryLabel;
        [SerializeField] private UnityEngine.UI.Button _liveModeButton;
        [SerializeField] private UnityEngine.UI.Button _brightModeButton;
        [SerializeField] private UnityEngine.UI.Button _darkModeButton;
        [SerializeField] private SettingsShape[] _modePillShapes = Array.Empty<SettingsShape>();
        [SerializeField] private UnityEngine.UI.Text[] _modePillLabels = Array.Empty<UnityEngine.UI.Text>();

        private int _currentMode = MODE_LIVE_SCENE;

        public event Action BackdropModeChanged;
        public bool IsLiveCutoutMode => _currentMode == MODE_LIVE_SCENE;

        private void Awake()
        {
            if (_mainCrosshair == null || _zoomCrosshair == null || _viewfinderBackdrop == null)
                Debug.LogError("[InMatchSettings] InMatchCrosshairPreviewView 缺少必要预览组件引用: " + name, this);
        }

        private void OnEnable()
        {
            if (_liveModeButton != null) _liveModeButton.onClick.AddListener(SelectLiveSceneMode);
            if (_brightModeButton != null) _brightModeButton.onClick.AddListener(SelectBrightWallMode);
            if (_darkModeButton != null) _darkModeButton.onClick.AddListener(SelectDarkCorridorMode);
            ApplyBackdropModeVisuals();
        }

        private void OnDisable()
        {
            if (_liveModeButton != null) _liveModeButton.onClick.RemoveListener(SelectLiveSceneMode);
            if (_brightModeButton != null) _brightModeButton.onClick.RemoveListener(SelectBrightWallMode);
            if (_darkModeButton != null) _darkModeButton.onClick.RemoveListener(SelectDarkCorridorMode);
        }

        /// <summary>按当前准心配置同步主取景窗准心、×2.3放大镜、色块及摘要说明，由主视图刷新时调用。</summary>
        public void RefreshCrosshair(GameSettingsData draft, StringBuilder builder)
        {
            if (draft == null) return;
            if (_mainCrosshair != null) _mainCrosshair.Configure(draft);
            if (_zoomCrosshair != null) _zoomCrosshair.Configure(draft);
            if (_colorSwatchShape != null)
            {
                int colorIdx = Mathf.Clamp(draft.x_color, 0, SettingsCrosshairGraphic.Palette.Length - 1);
                _colorSwatchShape.color = SettingsCrosshairGraphic.Palette[colorIdx];
            }
            if (_summaryLabel != null)
            {
                string styleName = SettingsSchema.Find("x_style").options[draft.x_style];
                string colorName = SettingsSchema.Find("x_color").options[draft.x_color];
                builder.Clear().Append(styleName).Append(" · ").Append(colorName).Append(" · 长 ");
                MatchTelemetryFormatter.AppendCachedInt(builder, Mathf.RoundToInt(draft.x_len));
                builder.Append(" · 隙 ");
                MatchTelemetryFormatter.AppendCachedInt(builder, Mathf.RoundToInt(draft.x_gap));
                _summaryLabel.text = builder.ToString();
            }
            ApplyBackdropModeVisuals();
        }

        /// <summary>在准心页激活期间按非缩放时间驱动动态扩散演示动画，由主视图 LateUpdate 调用，零GC。</summary>
        public void TickDynamicSpread(GameSettingsData draft, float unscaledTime)
        {
            if (draft == null) return;
            float spreadOffset = draft.x_dynamic
                ? (1f - Mathf.Cos(unscaledTime * SPREAD_OSC_SPEED)) * SPREAD_OSC_AMPLITUDE
                : 0f;
            float currentGap = draft.x_gap + spreadOffset;
            if (_mainCrosshair != null) _mainCrosshair.SetSpread(currentGap);
            if (_zoomCrosshair != null) _zoomCrosshair.SetSpread(currentGap);
        }

        private void SelectLiveSceneMode() => SetBackdropMode(MODE_LIVE_SCENE);
        private void SelectBrightWallMode() => SetBackdropMode(MODE_BRIGHT_WALL);
        private void SelectDarkCorridorMode() => SetBackdropMode(MODE_DARK_CORRIDOR);

        private void SetBackdropMode(int targetMode)
        {
            if (_currentMode == targetMode) return;
            _currentMode = targetMode;
            GameSettingsService.PlayUiClick();
            ApplyBackdropModeVisuals();
            BackdropModeChanged?.Invoke();
        }

        private void ApplyBackdropModeVisuals()
        {
            if (_viewfinderBackdrop != null)
            {
                _viewfinderBackdrop.color = _currentMode == MODE_LIVE_SCENE
                    ? InMatchSettingsTabCatalog.LiveCutoutTint
                    : (_currentMode == MODE_BRIGHT_WALL ? InMatchSettingsTabCatalog.BrightWallTest : InMatchSettingsTabCatalog.DarkCorridorTest);
            }
            if (_splitContrastGuide != null)
                _splitContrastGuide.SetActive(_currentMode == MODE_LIVE_SCENE);
            RefreshModeButtons();
        }

        private void RefreshModeButtons()
        {
            for (int i = 0; i < _modePillShapes.Length; i++)
            {
                bool isSelected = i == _currentMode;
                if (_modePillShapes[i] != null)
                    _modePillShapes[i].color = isSelected ? InMatchSettingsTabCatalog.SignalYellow : InMatchSettingsTabCatalog.SpineNavy;
                if (i < _modePillLabels.Length && _modePillLabels[i] != null)
                    _modePillLabels[i].color = isSelected ? InMatchSettingsTabCatalog.InkNavy : Color.white;
            }
        }
    }
}
