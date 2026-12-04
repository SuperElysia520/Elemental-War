using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Settings
{
    /// <summary>局内设置与右上角遥测HUD运行期组合根安装器，优先绑定对局场景内已有实例，缺失时回退Resources加载。</summary>
    public sealed class PvpInMatchUiBootstrap : IDisposable
    {
        public const string SETTINGS_PREFAB_RESOURCE_PATH = "UI/PvpInMatchSettingsPanel";
        public const string TELEMETRY_PREFAB_RESOURCE_PATH = "UI/PvpMatchTelemetryHud";

        private PvpInMatchSettingsView _settingsView;
        private PvpMatchTelemetryHudView _telemetryHud;
        private CanvasGroup _hostHudCanvasGroup;
        private bool _isSettingsInstanceOwned;
        private bool _isTelemetryInstanceOwned;

        public PvpInMatchSettingsView SettingsView => _settingsView;
        public PvpMatchTelemetryHudView TelemetryHud => _telemetryHud;

        /// <summary>在对局HUD初始化时绑定场景中的局内设置与遥测HUD并隐藏旧版退出按钮，由 PvpGameHudUI.Awake 调用。</summary>
        public void Install(GameObject hostHudRoot, PvpPlayerRegistry playerRegistry, UnityEngine.UI.Button legacyLeaveButton)
        {
            if (hostHudRoot != null && !hostHudRoot.TryGetComponent(out _hostHudCanvasGroup))
                _hostHudCanvasGroup = hostHudRoot.AddComponent<CanvasGroup>();

            Scene hostScene = hostHudRoot != null ? hostHudRoot.scene : SceneManager.GetActiveScene();
            ResolveTelemetryHud(hostScene);
            ResolveSettingsPanel(hostScene, playerRegistry);

            if (_settingsView != null && _telemetryHud != null)
                _telemetryHud.OpenSettingsRequested += HandleOpenSettingsFromHud;
            if (_settingsView != null && legacyLeaveButton != null)
                legacyLeaveButton.gameObject.SetActive(false);
        }

        /// <summary>同步对局主HUD在设置覆层展开时的隐藏压制状态并返回当前覆层是否展开，由 PvpGameHudUI 每帧调用，零GC。</summary>
        public bool EvaluateAndSuppressHostHud()
        {
            bool isOverlayOpen = InMatchOverlayRegistry.IsOverlayOpen;
            if (_hostHudCanvasGroup != null)
                _hostHudCanvasGroup.alpha = isOverlayOpen ? 0f : 1f;
            return isOverlayOpen;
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

        /// <summary>解绑跨视图事件，并仅销毁回退动态克隆的实例（保留场景内手工布置的实例），由 PvpGameHudUI.OnDestroy 调用。</summary>
        public void Dispose()
        {
            if (_telemetryHud != null)
                _telemetryHud.OpenSettingsRequested -= HandleOpenSettingsFromHud;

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
            if (TryFindComponentInScene(hostScene, out _telemetryHud))
            {
                _isTelemetryInstanceOwned = false;
                return;
            }
            PvpMatchTelemetryHudView prefab = Resources.Load<PvpMatchTelemetryHudView>(TELEMETRY_PREFAB_RESOURCE_PATH);
            if (prefab == null) return;
            _telemetryHud = UnityEngine.Object.Instantiate(prefab);
            _telemetryHud.name = "PvpMatchTelemetryHud";
            _isTelemetryInstanceOwned = true;
        }

        private void ResolveSettingsPanel(Scene hostScene, PvpPlayerRegistry playerRegistry)
        {
            if (_settingsView != null) return;
            if (TryFindComponentInScene(hostScene, out _settingsView))
            {
                _isSettingsInstanceOwned = false;
                _settingsView.BindPlayerRegistry(playerRegistry);
                return;
            }
            PvpInMatchSettingsView prefab = Resources.Load<PvpInMatchSettingsView>(SETTINGS_PREFAB_RESOURCE_PATH);
            if (prefab == null) return;
            _settingsView = UnityEngine.Object.Instantiate(prefab);
            _settingsView.name = "PvpInMatchSettingsPanel";
            _isSettingsInstanceOwned = true;
            _settingsView.BindPlayerRegistry(playerRegistry);
        }

        private static bool TryFindComponentInScene<T>(Scene scene, out T found) where T : Component
        {
            found = null;
            if (!scene.IsValid() || !scene.isLoaded) return false;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                found = roots[i].GetComponentInChildren<T>(true);
                if (found != null) return true;
            }
            return false;
        }

        private void HandleOpenSettingsFromHud()
        {
            _settingsView?.OpenOverlay();
        }
    }
}
