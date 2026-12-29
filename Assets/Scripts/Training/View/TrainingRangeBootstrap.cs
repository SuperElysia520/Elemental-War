using System.Collections;
using System.Collections.Generic;
using FPS.Settings;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Training
{
#if UNITY_EDITOR
    /// <summary>靶场场景编辑器总装注入参数包（Data 引用结构，控制绑定方法参数 ≤ 4 个）。</summary>
    public struct TrainingSceneAuthoringRefs
    {
        public NetworkPrefabsList FallbackNetworkPrefabs;
        public GameObject FallbackLobbyStatePrefab;
        public Transform PlayerSpawnPoint;
        public Transform ArmoryStationAnchor;
        public TrainingBotSpawnPoint[] BotSpawnPoints;
        public TrainingFlipTargetView[] FlipTargets;
        public TrainingRecoilWallView[] RecoilWalls;
        public TrainingStatsCardView StatsCardView;
        public TrainingArmoryOverlayView ArmoryOverlayView;
        public PvpTacticalWeaponHudView WeaponHudView;
        public PvpMatchTelemetryHudView TelemetryHudView;
        public PvpInMatchSettingsView SettingsView;
    }
#endif

    /// <summary>训练靶场场景唯一组合根（Bootstrap）：编排单机回环 Host、玩家与靶标生成、原样复用局内武器/设置 HUD 及靶场专属数据面板。</summary>
    [DisallowMultipleComponent]
    public sealed class TrainingRangeBootstrap : MonoBehaviour
    {
        [Header("网络与出生配置")]
        [SerializeField] private NetworkPrefabsList _fallbackNetworkPrefabs;
        [SerializeField] private GameObject _fallbackLobbyStatePrefab;
        [SerializeField] private Transform _playerSpawnPoint;
        [SerializeField] private Transform _armoryStationAnchor;

        [Header("靶标集合")]
        [SerializeField] private TrainingBotSpawnPoint[] _botSpawnPoints;
        [SerializeField] private TrainingFlipTargetView[] _flipTargets;
        [SerializeField] private TrainingRecoilWallView[] _recoilWalls;

        [Header("靶场 UI")]
        [SerializeField] private TrainingStatsCardView _statsCardView;
        [SerializeField] private TrainingArmoryOverlayView _armoryOverlayView;
        [SerializeField] private PvpTacticalWeaponHudView _weaponHudView;
        [SerializeField] private PvpMatchTelemetryHudView _telemetryHudView;
        [SerializeField] private PvpInMatchSettingsView _settingsView;

        [SerializeField] private CombatHudMount _weaponMount;
        [SerializeField] private CombatHudMount _telemetryMount;
        [SerializeField] private CombatHudMount _settingsMount;

#if UNITY_EDITOR
        /// <summary>仅供打包场景副本使用。编辑器仍从原有实例读取引用。</summary>
        public void BindMounts(CombatHudMount weapon, CombatHudMount telemetry, CombatHudMount settings)
        {
            _weaponMount = weapon;
            _telemetryMount = telemetry;
            _settingsMount = settings;
        }
#endif

        private readonly TrainingHostSessionHelper _session = new TrainingHostSessionHelper();
        private readonly TrainingShotStatsLogic _statsLogic = new TrainingShotStatsLogic();
        private readonly TrainingLoadoutOverrideLogic _loadoutLogic = new TrainingLoadoutOverrideLogic();
        private TrainingRuntimeHudCoordinator _hud;
        private readonly List<TrainingBotActorView> _spawnedBots = new List<TrainingBotActorView>(16);

        private TrainingShortcutCallbacks _shortcutCallbacks;
        private PvpWeaponRig _localWeaponRig;
        private int _speedPresetIndex = TrainingRangeConfig.DEFAULT_SPEED_PRESET_INDEX;
        private bool _isExitingRange;

        [SerializeField] private ScreenMount _trainingMount;
        private FPS.Resource.GameResources _trainingAssets;
#if UNITY_EDITOR
        public void SetTrainingMount(ScreenMount mount) => _trainingMount = mount;
#endif

        private void Awake()
        {
            if (!string.IsNullOrEmpty(_trainingMount?.Path))
            {
                _trainingAssets = ClientContentEvents.CreateScope();
                var hud = _trainingMount.Create(_trainingAssets);
                _statsCardView = hud.GetComponentInChildren<TrainingStatsCardView>(true);
                _armoryOverlayView = hud.GetComponentInChildren<TrainingArmoryOverlayView>(true);
            }
            if (_playerSpawnPoint == null || _botSpawnPoints == null || _botSpawnPoints.Length == 0)
                Debug.LogError($"[{nameof(TrainingRangeBootstrap)}] 靶场组合根缺少 _playerSpawnPoint 或 _botSpawnPoints 配置。", this);

            if (_weaponMount != null) _weaponHudView = _weaponMount.Resolve<PvpTacticalWeaponHudView>();
            if (_telemetryMount != null) _telemetryHudView = _telemetryMount.Resolve<PvpMatchTelemetryHudView>();
            if (_settingsMount != null) _settingsView = _settingsMount.Resolve<PvpInMatchSettingsView>();
            bool hasTrainingHud = _statsCardView != null && _armoryOverlayView != null;
            bool hasSharedHud = _weaponHudView != null && _telemetryHudView != null && _settingsView != null;
            if (!hasTrainingHud || !hasSharedHud)
            {
                Debug.LogError($"{name} 缺少靶场 UI 引用，请检查 _statsCardView、_armoryOverlayView、_weaponHudView、_telemetryHudView 和 _settingsView。", this);
                enabled = false;
                return;
            }
            _shortcutCallbacks = new TrainingShortcutCallbacks(CyclePatrolSpeed, ResetAllTargetsAndWalls, ClearStatsRecord);
            _hud = new TrainingRuntimeHudCoordinator(_statsCardView, _armoryOverlayView, _weaponHudView, _telemetryHudView);
        }

        private void OnEnable()
        {
            BallisticShotTelemetryBus.ServerShotFired += HandleServerShotFired;
            BallisticShotTelemetryBus.ServerTargetHit += HandleServerTargetHit;
            _armoryOverlayView.ChoiceRequested += HandleArmoryChoiceRequested;
            _settingsView.LeaveMatchConfirmed += HandleLeaveRangeConfirmed;
        }

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            PlayerProfileData profile = ResolveActivePlayerProfile();
            _loadoutLogic.InitializeFromProfile(profile.loadout);

            if (!_session.StartLoopbackHost(_fallbackNetworkPrefabs, _fallbackLobbyStatePrefab)) return;
            if (_session.SpawnLocalPlayer(_playerSpawnPoint, profile))
                _session.LocalCombat.TryGetComponent(out _localWeaponRig);

            float initialSpeed = TrainingRangeConfig.PatrolSpeedPresets[_speedPresetIndex];
            _session.SpawnTrainingBots(_botSpawnPoints, initialSpeed, _spawnedBots);
            _settingsView.BindPlayerRegistry(LobbyManager.Instance != null ? LobbyManager.Instance.Players : null);
            RefreshStatsHud();
        }

        private void OnDisable()
        {
            BallisticShotTelemetryBus.ServerShotFired -= HandleServerShotFired;
            BallisticShotTelemetryBus.ServerTargetHit -= HandleServerTargetHit;
            _armoryOverlayView.ChoiceRequested -= HandleArmoryChoiceRequested;
            _settingsView.LeaveMatchConfirmed -= HandleLeaveRangeConfirmed;
        }

        private void OnDestroy()
        {
            InMatchOverlayRegistry.SetChatInputOpen(false);
            _trainingAssets?.Dispose();
        }

        private void Update()
        {
            if (_isExitingRange) return;
            bool isAnyOverlayOpen = _hud.EvaluateOverlaySuppression();
            byte activeSlot = _session.LocalLoadout != null ? _session.LocalLoadout.ActiveSlot : (byte)0;
            _hud.PollShortcuts(_loadoutLogic.CurrentLoadout, activeSlot, in _shortcutCallbacks);
            RefreshStatsHud();
            _hud.RefreshWeaponHud(isAnyOverlayOpen, _session, _localWeaponRig);
        }

#if UNITY_EDITOR
        /// <summary>由靶场场景构建器一次性写入全部序列化场景引用，仅在编辑器搭场景阶段调用。</summary>
        public void BindSceneAuthoring(in TrainingSceneAuthoringRefs authoring)
        {
            _fallbackNetworkPrefabs = authoring.FallbackNetworkPrefabs;
            _fallbackLobbyStatePrefab = authoring.FallbackLobbyStatePrefab;
            _playerSpawnPoint = authoring.PlayerSpawnPoint;
            _armoryStationAnchor = authoring.ArmoryStationAnchor;
            _botSpawnPoints = authoring.BotSpawnPoints;
            _flipTargets = authoring.FlipTargets;
            _recoilWalls = authoring.RecoilWalls;
            _statsCardView = authoring.StatsCardView;
            _armoryOverlayView = authoring.ArmoryOverlayView;
            _weaponHudView = authoring.WeaponHudView;
            _telemetryHudView = authoring.TelemetryHudView;
            _settingsView = authoring.SettingsView;
        }
#endif

        private static PlayerProfileData ResolveActivePlayerProfile()
        {
            AccountClient account = AccountClient.Instance;
            if (account != null && account.Profile != null) return account.Profile;
            return new PlayerProfileData
            {
                personal = new PersonalProfileData { displayName = "训练特勤" },
                appearance = CharacterAppearanceData.Default,
                loadout = PvpLoadoutData.Default
            };
        }

        private void CyclePatrolSpeed()
        {
            GameSettingsService.PlayUiClick();
            _speedPresetIndex = (_speedPresetIndex + 1) % TrainingRangeConfig.PatrolSpeedPresets.Length;
            float nextSpeed = TrainingRangeConfig.PatrolSpeedPresets[_speedPresetIndex];
            for (int i = 0; i < _spawnedBots.Count; i++) _spawnedBots[i]?.SetPatrolSpeed(nextSpeed);
        }

        private void ResetAllTargetsAndWalls()
        {
            GameSettingsService.PlayUiClick();
            for (int i = 0; i < _spawnedBots.Count; i++) _spawnedBots[i]?.ResetBotImmediate();
            if (_flipTargets != null)
                for (int i = 0; i < _flipTargets.Length; i++) _flipTargets[i]?.ResetTargetImmediate();
            if (_recoilWalls != null)
                for (int i = 0; i < _recoilWalls.Length; i++) _recoilWalls[i]?.ClearMarkers();
        }

        private void ClearStatsRecord() { GameSettingsService.PlayUiClick(); _statsLogic.Clear(); }

        private void HandleArmoryChoiceRequested(TrainingArmoryChoice choice)
        {
            byte targetSlot = _session.LocalLoadout != null ? _session.LocalLoadout.ActiveSlot : (byte)0;
            PvpLoadoutData updated = TrainingRuntimeHudCoordinator.ApplyArmoryChoice(_loadoutLogic, choice, ref targetSlot);
            _session.ApplyRuntimeLoadoutToPlayer(updated, targetSlot);
            _armoryOverlayView.RefreshSelectionState(updated, targetSlot);
        }

        private void HandleServerShotFired(PvpPlayerCombat attacker, byte weaponId)
        {
            if (attacker != null && attacker == _session.LocalCombat) _statsLogic.RecordShot();
        }

        private void HandleServerTargetHit(PvpPlayerCombat attacker, float damage, bool isHeadshot)
        {
            if (attacker != null && attacker == _session.LocalCombat) _statsLogic.RecordHit(damage, isHeadshot, Time.unscaledTime);
        }

        private void RefreshStatsHud()
        {
            bool isNear = _armoryStationAnchor != null && _session.LocalCombat != null &&
                          (_session.LocalCombat.transform.position - _armoryStationAnchor.position).sqrMagnitude <=
                          TrainingRangeConfig.ARMORY_INTERACT_RADIUS * TrainingRangeConfig.ARMORY_INTERACT_RADIUS;
            TrainingStatsSnapshot snap = _statsLogic.BuildSnapshot(Time.unscaledTime, _speedPresetIndex, isNear);
            _statsCardView.Refresh(in snap);
        }

        private void HandleLeaveRangeConfirmed()
        {
            if (_isExitingRange) return;
            _isExitingRange = true;
            _armoryOverlayView.CloseArmory(false);
            StartCoroutine(ExitToLobbyRoutine());
        }

        private IEnumerator ExitToLobbyRoutine()
        {
            yield return StopLocalSession();
            if (GameFlowScenes.TryValidateSceneAvailable(GameFlowScenes.MultiplayerLobby, out string err))
                yield return SceneManager.LoadSceneAsync(GameFlowScenes.MultiplayerLobby, LoadSceneMode.Single);
            else
                Debug.LogError("[TrainingRange] " + err);
        }

        internal IEnumerator StopLocalSession()
        {
            yield return null;
            _session.BeginShutdown();
            yield return null;
            while (NetworkManager.Singleton != null &&
                   (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.ShutdownInProgress))
                yield return null;
            _session.CompleteCleanupAndRestoreTransport();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
