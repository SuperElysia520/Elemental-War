using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Settings
{
    /// <summary>全局本地设置持久化与运行时应用服务；仅在玩家点击“应用设置”时写入磁盘。</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameSettingsService : MonoBehaviour
    {
        public const string PreferenceKey = "FPS.Settings.v1";
        private const string CROSSHAIR_PATH = "UI/ConfiguredCrosshairCanvas";
        private const string REMEMBERED_USER_KEY = "FPS.Settings.RememberedUsername";
        public static event Action<GameSettingsData> Changed;

        private static GameSettingsData _current;
        private static GameSettingsService _instance;
        private AudioSource _uiAudio;
        private GameObject _crosshair;
        private FPS.Resource.GameResources _assets;
        private AudioClip _clickClip;

        private void OnEnable() => ClientContentEvents.Ready += ReplaceCrosshair;
        private void OnDisable() => ClientContentEvents.Ready -= ReplaceCrosshair;

        private void ReplaceCrosshair()
        {
            _assets = ClientContentEvents.CreateScope();
            var prefab = _assets.LoadVerifiedPrefab(FPS.Resource.PanelCatalog.Crosshair);
            if (prefab.GetComponentInChildren<SettingsGameplayCrosshair>(true) == null)
            {
                Debug.LogError("准星预制体缺少 SettingsGameplayCrosshair，保留内置准星", this);
                return;
            }
            if (_crosshair != null)
            {
                _crosshair.SetActive(false);
                Destroy(_crosshair);
            }
            _crosshair = Instantiate(prefab, transform, false);
            _crosshair.name = prefab.name;
        }

        public static GameSettingsData Current => _current ?? (_current = ReadSaved());
        public static string LastSaved => PlayerPrefs.GetString(PreferenceKey + ".time", "");
        public static float CombatSfxScale => Current.mute ? 0f : Mathf.Clamp01(Current.combatSfx / 100f);
        public static float TeamVoiceScale => Current.mute ? 0f : Mathf.Clamp01(Current.teamVoice / 100f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearStatics() { _instance = null; _current = null; Changed = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (DedicatedServerBootstrap.IsDedicatedServerProcess || _instance != null) return;
            var go = new GameObject("GameSettings");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameSettingsService>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            ApplyRuntime(Current, true);
            SceneManager.sceneLoaded += HandleSceneLoaded;
            var crosshair = Resources.Load<GameObject>(CROSSHAIR_PATH);
            if (crosshair != null)
            {
                _crosshair = Instantiate(crosshair, transform, false);
                _crosshair.name = crosshair.name;
            }
            else
                Debug.LogError($"[{name}] 找不到准星预制体 Resources/{CROSSHAIR_PATH}。", this);
            _uiAudio = gameObject.AddComponent<AudioSource>();
            _uiAudio.playOnAwake = false;
            _uiAudio.spatialBlend = 0f;
        }

        /// <summary>从本地 PlayerPrefs 读取并清洗玩家保存的设置，供首次访问与校验测试调用，异常时回退默认值并打印警告。</summary>
        public static GameSettingsData ReadSaved()
        {
            var result = GameSettingsData.Defaults();
            try
            {
                string json = PlayerPrefs.GetString(PreferenceKey, "");
                if (!string.IsNullOrEmpty(json)) JsonUtility.FromJsonOverwrite(json, result);
                result.Sanitize();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Settings] 本地设置无法读取，使用默认值。" + ex.Message);
                result = GameSettingsData.Defaults();
            }
            return result;
        }

        /// <summary>校验并持久化保存设置草稿，同时立即应用运行时参数并广播 Changed 事件，由设置面板保存时调用。</summary>
        public static bool Save(GameSettingsData draft, out string error)
        {
            var next = draft.Copy(); next.Sanitize();
            string previousJson = PlayerPrefs.GetString(PreferenceKey, ""), previousTime = LastSaved;
            var before = Current.Copy();
            try
            {
                bool hasDisplayChanged = !next.DisplayEquals(before);
                ApplyRuntime(next, hasDisplayChanged);
                PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(next));
                PlayerPrefs.SetString(PreferenceKey + ".time", DateTime.Now.ToString("HH:mm:ss"));
                PlayerPrefs.Save();
                _current = next;
                Changed?.Invoke(_current);
                error = "";
                return true;
            }
            catch (Exception ex)
            {
                RestorePreviousSave(before, previousJson, previousTime);
                error = "设置保存失败：" + ex.Message;
                return false;
            }
        }

        private static void RestorePreviousSave(GameSettingsData before, string previousJson, string previousTime)
        {
            _current = before; ApplyRuntime(before, true);
            if (previousJson.Length > 0) PlayerPrefs.SetString(PreferenceKey, previousJson); else PlayerPrefs.DeleteKey(PreferenceKey);
            if (previousTime.Length > 0) PlayerPrefs.SetString(PreferenceKey + ".time", previousTime); else PlayerPrefs.DeleteKey(PreferenceKey + ".time");
        }

        private static void ApplyRuntime(GameSettingsData data, bool shouldApplyDisplay)
        {
            if (DedicatedServerBootstrap.IsDedicatedServerProcess) return;
            QualitySettings.SetQualityLevel(data.quality, true);
            QualitySettings.vSyncCount = data.vsync ? 1 : 0;
            Application.targetFrameRate = data.fpsCap;
            AudioListener.volume = data.mute ? 0f : data.master / 100f;
            if (!data.priv_rememberUsername) PlayerPrefs.DeleteKey(REMEMBERED_USER_KEY);
            if (shouldApplyDisplay) ApplyDisplay(data);
        }

        /// <summary>将显示模式与分辨率应用至窗口系统（编辑器内跳过桌面改分辨率），由设置服务与显示预览调用。</summary>
        public static void ApplyDisplay(GameSettingsData data)
        {
            if (DedicatedServerBootstrap.IsDedicatedServerProcess) return;
            if (!GameSettingsData.TryResolution(data.resolution, out int width, out int height)) return;
            var mode = data.displayMode == 0 ? FullScreenMode.ExclusiveFullScreen
                : data.displayMode == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (!Application.isEditor) Screen.SetResolution(width, height, mode);
        }

        /// <summary>根据隐私开关读取上次记住的登录账号名，供登录场景初始化调用，无副作用。</summary>
        public static string GetRememberedUsername()
            => Current.priv_rememberUsername ? PlayerPrefs.GetString(REMEMBERED_USER_KEY, string.Empty) : string.Empty;

        /// <summary>根据隐私开关保存或清除最近一次登录成功的账号名，供登录控制器登录成功时调用，会写入 PlayerPrefs。</summary>
        public static void SaveRememberedUsername(string username)
        {
            if (!Current.priv_rememberUsername || string.IsNullOrWhiteSpace(username)) { PlayerPrefs.DeleteKey(REMEMBERED_USER_KEY); return; }
            PlayerPrefs.SetString(REMEMBERED_USER_KEY, username.Trim());
            PlayerPrefs.Save();
        }

        /// <summary>安全清理应用临时缓存目录下的散落临时文件（不影响云端档案与 PlayerPrefs 设置），由隐私页清理按钮调用。</summary>
        public static int ClearLocalTempCache()
        {
            string cacheDir = Application.temporaryCachePath;
            if (string.IsNullOrEmpty(cacheDir) || !Directory.Exists(cacheDir)) return 0;
            int removedCount = 0;
            string[] files = Directory.GetFiles(cacheDir, "*", SearchOption.AllDirectories);
            for (int i = 0; i < files.Length; i++)
            {
                try { File.Delete(files[i]); removedCount++; }
                catch (Exception ex) { Debug.LogWarning("[Settings] 跳过正在占用的缓存文件：" + ex.Message); }
            }
            return removedCount;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GameFlowScenes.Login && scene.name != GameFlowScenes.MultiplayerLobby) return;
            foreach (var root in scene.GetRootGameObjects()) SettingsSceneChannelBinder.AttachMenuAudioChannels(root);
        }

        /// <summary>优先使用已验证的界面点击音效，启动前使用合成声，由设置面板控件变更时调用，按界面音效音量播放一次短音频。</summary>
        public static void PlayUiClick()
        {
            if (_instance == null || _instance._uiAudio == null || Current.uiSfx <= 0f) return;
            AudioClip click = ClientContentEvents.Click;
            if (click != null)
            {
                _instance._uiAudio.PlayOneShot(click, Current.uiSfx / 100f);
                return;
            }
            if (_instance._clickClip == null)
            {
                const int SAMPLE_COUNT = 1000;
                var wave = new float[SAMPLE_COUNT];
                for (int i = 0; i < SAMPLE_COUNT; i++) wave[i] = Mathf.Sin(i * 0.31f) * Mathf.Exp(-i / 140f) * 0.1f;
                _instance._clickClip = AudioClip.Create("Settings UI Click", SAMPLE_COUNT, 1, 44100, false);
                _instance._clickClip.SetData(wave, 0);
            }
            _instance._uiAudio.PlayOneShot(_instance._clickClip, Current.uiSfx / 100f);
        }

        private void OnDestroy()
        {
            _assets?.Dispose();
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (_clickClip != null) Destroy(_clickClip);
            if (_instance == this) _instance = null;
        }
    }
}
