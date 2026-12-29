using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Settings
{
    /// <summary>局内设置与右上角遥测HUD运行期组合根安装器，优先绑定对局场景内已有实例，编辑器单场景预览时使用原始资产。</summary>
    public sealed class PvpInMatchUiBootstrap : IDisposable
    {
        public const string SETTINGS_PREFAB_RESOURCE_PATH = "UI/PvpInMatchSettingsPanel";
        public const string TELEMETRY_PREFAB_RESOURCE_PATH = "UI/PvpMatchTelemetryHud";

        private PvpInMatchSettingsView _settingsView;
        private PvpMatchTelemetryHudView _telemetryHud;
        private bool _isSettingsInstanceOwned;
        private bool _isTelemetryInstanceOwned;

        public PvpInMatchSettingsView SettingsView => _settingsView;

        /// <summary>为对局或训练场绑定局内设置与遥测 HUD。</summary>
        public void Install(Scene hostScene)
        {
            ResolveTelemetryHud(hostScene);
            ResolveSettingsPanel(hostScene);
        }

        /// <summary>更新对局玩家注册表绑定，供 PvpGameHudUI.Bind 在运行期重绑注册表时转发调用。</summary>
        public void UpdatePlayerRegistry(PvpPlayerRegistry playerRegistry)
        {
            _settingsView?.BindPlayerRegistry(playerRegistry);
        }

        /// <summary>切换遥测HUD显隐跟随主HUD激活状态，由 PvpGameHudUI 在 OnEnable/OnDisable 时调用。</summary>
        public void SetHudVisible(bool isVisible)
        {
            if (_telemetryHud != null && _telemetryHud.gameObject.activeSelf != isVisible)
                _telemetryHud.gameObject.SetActive(isVisible);
        }

        /// <summary>仅销毁运行时创建的实例，保留场景中的实例。</summary>
        public void Dispose()
        {
            if (_isSettingsInstanceOwned && _settingsView != null)
                UnityEngine.Object.Destroy(_settingsView.gameObject);
            if (_isTelemetryInstanceOwned && _telemetryHud != null)
                UnityEngine.Object.Destroy(_telemetryHud.gameObject);

            _settingsView = null;
            _telemetryHud = null;
            _isSettingsInstanceOwned = false;
            _isTelemetryInstanceOwned = false;
        }

        private void ResolveTelemetryHud(Scene hostScene)
        {
            if (_telemetryHud != null) return;
            if (TacticalHudFormatting.TryFindInScene(hostScene, out _telemetryHud))
            {
                _isTelemetryInstanceOwned = false;
                return;
            }
            PvpMatchTelemetryHudView prefab = CombatHudMount.EditorFallback<PvpMatchTelemetryHudView>(FPS.Resource.PanelCatalog.Telemetry);
            if (prefab == null) return;
            _telemetryHud = UnityEngine.Object.Instantiate(prefab);
            _telemetryHud.name = "PvpMatchTelemetryHud";
            _isTelemetryInstanceOwned = true;
        }

        private void ResolveSettingsPanel(Scene hostScene)
        {
            if (_settingsView != null) return;
            if (TacticalHudFormatting.TryFindInScene(hostScene, out _settingsView))
            {
                _isSettingsInstanceOwned = false;
                return;
            }
            PvpInMatchSettingsView prefab = CombatHudMount.EditorFallback<PvpInMatchSettingsView>(FPS.Resource.PanelCatalog.Settings);
            if (prefab == null) return;
            _settingsView = UnityEngine.Object.Instantiate(prefab);
            _settingsView.name = "PvpInMatchSettingsPanel";
            _isSettingsInstanceOwned = true;
        }
    }
}
