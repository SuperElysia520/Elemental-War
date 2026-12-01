using UnityEngine;

namespace FPS.Settings
{
    /// <summary>设置系统驱动的游戏准心视图：通过 ICrosshairStateProvider 解耦读取显隐与散布，零跨模块具体类引用。</summary>
    public sealed class SettingsGameplayCrosshair : MonoBehaviour
    {
        private SettingsCrosshairGraphic _graphic;
        private GameSettingsData _settings;

        private void Awake()
        {
            GameObject crosshairObj = new GameObject("Crosshair", typeof(RectTransform), typeof(SettingsCrosshairGraphic));
            crosshairObj.transform.SetParent(transform, false);
            crosshairObj.TryGetComponent(out RectTransform rect);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(100f, 100f);
            crosshairObj.TryGetComponent(out _graphic);
            _graphic.raycastTarget = false;
        }

        private void OnEnable()
        {
            GameSettingsService.Changed += Apply;
            Apply(GameSettingsService.Current);
        }

        private void OnDisable()
        {
            GameSettingsService.Changed -= Apply;
        }

        private void Apply(GameSettingsData data)
        {
            _settings = data;
            if (_graphic != null) _graphic.Configure(data);
        }

        private void LateUpdate()
        {
            if (_graphic == null || _settings == null) return;
            ICrosshairStateProvider provider = CrosshairStateRegistry.ActiveProvider;
            bool visible = provider != null && provider.IsCrosshairVisible;
            _graphic.enabled = visible;
            if (!visible) return;
            float dynamicOffset = _settings.x_dynamic ? provider.CrosshairDynamicSpread : 0f;
            _graphic.SetSpread(_settings.x_gap + dynamicOffset);
        }
    }
}
