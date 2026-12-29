using UnityEngine;

namespace FPS.Settings
{
    /// <summary>设置系统驱动的游戏准心视图：通过 ICrosshairStateProvider 解耦读取显隐与散布，零跨模块具体类引用。</summary>
    public sealed class SettingsGameplayCrosshair : MonoBehaviour
    {
        [SerializeField] private SettingsCrosshairGraphic _graphic;
        private GameSettingsData _settings;

        private void Awake()
        {
            if (_graphic != null) return;
            Debug.LogError($"[{name}] 准星预制体缺少 _graphic 引用。", this);
            enabled = false;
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
            _graphic.Configure(data);
        }

        private void LateUpdate()
        {
            ICrosshairStateProvider provider = CrosshairStateRegistry.ActiveProvider;
            bool isVisible = provider != null && provider.IsCrosshairVisible;
            _graphic.enabled = isVisible;
            if (!isVisible) return;
            float dynamicOffset = _settings.x_dynamic ? provider.CrosshairDynamicSpread : 0f;
            _graphic.SetSpread(_settings.x_gap + dynamicOffset);
        }
    }
}
