using System.Collections;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>PVP 网络角色服务器权威生命值、阵营战绩、5秒重生校准、击杀播报同步与预测受击对账组件。</summary>
[DisallowMultipleComponent]
public class PvpPlayerCombat : NetworkBehaviour
{
    private const float DEFAULT_RESPAWN_DELAY_SECONDS = 5f;

    [SerializeField, FormerlySerializedAs("maxHealth")] private float _maxHealth = 100f;
    [SerializeField, FormerlySerializedAs("respawnDelay")] private float _respawnDelay = DEFAULT_RESPAWN_DELAY_SECONDS;
    [SerializeField, FormerlySerializedAs("headHitboxRadius")] private float _headHitboxRadius = 0.14f;
    [SerializeField, FormerlySerializedAs("headHitboxVerticalOffset")] private float _headHitboxVerticalOffset = 0.06f;
    [SerializeField, FormerlySerializedAs("bodyBloodImpactPrefab")] private GameObject _bodyBloodImpactPrefab;
    [SerializeField, FormerlySerializedAs("headBloodImpactPrefab")] private GameObject _headBloodImpactPrefab;
    [SerializeField, FormerlySerializedAs("bodyBloodScale"), Min(0.1f)] private float _bodyBloodScale = 1f;
    [SerializeField, FormerlySerializedAs("headshotBloodScale"), Min(0.1f)] private float _headshotBloodScale = 1.65f;
    [SerializeField, FormerlySerializedAs("bloodImpactLifetime")] private float _bloodImpactLifetime = 3f;
    [SerializeField, FormerlySerializedAs("headshotReceivedSound")] private AudioClip _headshotReceivedSound;
    [SerializeField, FormerlySerializedAs("headshotReceivedVolume"), Range(0f, 1f)] private float _headshotReceivedVolume = 1f;

    public readonly NetworkVariable<byte> TeamValue = new NetworkVariable<byte>((byte)LobbyTeam.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public readonly NetworkVariable<byte> TeamNumberValue = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public readonly NetworkVariable<FixedString64Bytes> DisplayNameValue = new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public readonly NetworkVariable<float> CurrentHealth = new NetworkVariable<float>(100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public readonly NetworkVariable<bool> IsDead = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public readonly NetworkVariable<double> RespawnAtServerTime = new NetworkVariable<double>(0d, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public readonly NetworkVariable<int> Kills = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public readonly NetworkVariable<int> Deaths = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    public readonly NetworkVariable<int> HeadshotKills = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private readonly PvpPredictedDamageLedger _ledger = new PvpPredictedDamageLedger();
    private readonly PvpHitFeedbackPresenter _presenter = new PvpHitFeedbackPresenter();
    private Coroutine _respawnCoroutine;
    private LobbyState _subscribedLobby;
    private bool _isPvpSession, _isTrainingDummy, _lastFallForward, _nameplateResolved, _validationForceClientPrediction;

    public float MaxHealth => _maxHealth;
    public float RespawnDelay => _respawnDelay;
    public float BodyBloodScale => _bodyBloodScale;
    public GameObject BodyBloodImpactPrefab => _bodyBloodImpactPrefab;
    public GameObject HeadBloodImpactPrefab => _headBloodImpactPrefab;
    public AudioClip HeadshotReceivedSound => _headshotReceivedSound;
    public LobbyTeam Team => (LobbyTeam)TeamValue.Value;
    public int TeamNumber => TeamNumberValue.Value;
    public string DisplayName => DisplayNameValue.Value.ToString();
    public float HeadshotRate => Kills.Value > 0 ? HeadshotKills.Value * 100f / Kills.Value : 0f;
    public float RespawnSecondsRemaining => !IsDead.Value || NetworkManager.Singleton == null ? 0f : Mathf.Max(0f, (float)(RespawnAtServerTime.Value - NetworkManager.Singleton.ServerTime.Time));
    private bool EffectiveIsVictimOwner => IsOwner && !_isTrainingDummy && !_validationForceClientPrediction;
    private bool UseClientDeathPrediction => (!IsServer || _validationForceClientPrediction) && !EffectiveIsVictimOwner;

#if UNITY_EDITOR
    /// <summary>供编辑器预制体构建器一次性写入血花预制体与爆头音效配置。</summary>
    public void ConfigureHitFeedbackForEditor(GameObject bodyBlood, GameObject headBlood, float bodyScale, float headScale, AudioClip headshotClip, float lifetime, float volume)
    {
        _bodyBloodImpactPrefab = bodyBlood; _headBloodImpactPrefab = headBlood; _bodyBloodScale = bodyScale;
        _headshotBloodScale = headScale; _headshotReceivedSound = headshotClip; _bloodImpactLifetime = lifetime; _headshotReceivedVolume = volume;
    }
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal int TotalSpawnedBloodCount => _presenter.TotalSpawnedBloodCount;
    internal float LastSpawnedBloodScale => _presenter.LastSpawnedBloodScale;
    internal void SetValidationForceClientPrediction(bool value) => _validationForceClientPrediction = value;
    internal void SimulateValidationHitFeedbackRpc(Vector3 hitPoint, Vector3 shotDir, bool isHeadshot) => ProcessHitFeedbackPresentation(hitPoint, shotDir, isHeadshot);
#endif

    private void Awake() => _presenter.CacheComponents(gameObject);
    /// <summary>将本角色标记为单机训练靶场假人并设定倒地延迟，屏蔽正式比赛计分、生涯上报与基地复活，由靶场生成器调用。</summary>
    public void ConfigureTrainingDummy(float respawnDelaySeconds) { _isTrainingDummy = true; _respawnDelay = respawnDelaySeconds; }
    /// <summary>在单机训练靶场服务端让已击倒的假人在指定点位满血立起复活，由靶场假人驱动器在复活计时结束时调用。</summary>
    public void ReviveTrainingDummyServer(Vector3 position, Quaternion rotation) { if (!IsServer) return; PlaceAtSpawnServer(position, rotation); CurrentHealth.Value = _maxHealth; RespawnAtServerTime.Value = 0d; IsDead.Value = false; }
    /// <summary>在 NetworkObject.Spawn 前写入初始队伍、队内编号与安全昵称快照，由大厅生成逻辑调用。</summary>
    public void ConfigureBeforeSpawn(LobbyTeam team, int teamNumber, string displayName)
    {
        if (NetworkObject != null && NetworkObject.IsSpawned) return;
        TeamValue.Reset((byte)team); TeamNumberValue.Reset((byte)Mathf.Clamp(teamNumber, 1, LobbyState.PvpTeamCapacity));
        DisplayNameValue.Reset(new FixedString64Bytes(PvpCombatNameSanitizer.Sanitize(displayName)));
        Kills.Reset(0); Deaths.Reset(0); HeadshotKills.Reset(0);
    }
    /// <summary>在网络玩家对象生成时初始化受击盒、绑定同步状态与大厅事件并重置权威战绩，由 NGO 运行时调用。</summary>
    public override void OnNetworkSpawn()
    {
        _isPvpSession = Team == LobbyTeam.Red || Team == LobbyTeam.Blue;
        if (!_isPvpSession) { enabled = false; return; }
        _presenter.CacheComponents(gameObject);
        _presenter.EnsureHeadHitbox(this, _headHitboxRadius, _headHitboxVerticalOffset);
        _presenter.CaptureVisualAndColliderStates(gameObject);
        BindNetworkEvents(LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null);
        LobbyManager.Instance?.RegisterPlayer(this);
        _nameplateResolved = _presenter.TryResolveTeammateNameplate(this);
        if (IsServer) InitializeServerSpawnState();
        ApplyDeadState(IsDead.Value);
    }
    /// <summary>在网络对象反生成时退订事件、移出玩家注册表并停止复活协程，由 NGO 运行时调用。</summary>
    public override void OnNetworkDespawn() => ReleaseRuntimeLifecycleState();
    /// <summary>在组件销毁时兜底退订全部事件并交由基类释放网络变量，由 Unity 生命周期调用。</summary>
    public override void OnDestroy() { ReleaseRuntimeLifecycleState(); base.OnDestroy(); }
    private void Update()
    {
        if (!_nameplateResolved) _nameplateResolved = _presenter.TryResolveTeammateNameplate(this);
        if (_ledger.ShouldRollbackPredictedDeath(IsDead.Value, Time.unscaledTime)) _presenter.SetPredictedDeadVisual(false, false);
    }

    /// <summary>服务端结算带武器标识的弹丸权威伤害、击杀播报与5秒复活，由弹道系统调用。</summary>
    public void ApplyServerBallisticHit(PvpPlayerCombat attacker, in PvpServerHitPayload hit)
    {
        if (!IsServer || !_isPvpSession || IsDead.Value || hit.Damage <= 0f || attacker == null || attacker == this || !attacker.IsSpawned) return;
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (lobby == null || lobby.IsPvpMatchOver || attacker.Team == LobbyTeam.None || Team == LobbyTeam.None || attacker.Team == Team) return;

        CurrentHealth.Value = Mathf.Max(0f, CurrentHealth.Value - hit.Damage);
        BallisticShotTelemetryBus.PublishTargetHit(attacker, hit.Damage, hit.IsHeadshot);
        ShowHitFeedbackClientRpc(hit.HitPoint, hit.ShotDirection, hit.IsHeadshot);
        if (CurrentHealth.Value > 0f) return;

        ExecuteServerLethalKill(attacker, lobby, in hit);
    }

    /// <summary>兼容旧探针的弹丸伤害入口，自动解析攻击者当前武器并转发至权威弹道结算。</summary>
    public void ApplyProjectileDamage(PvpPlayerCombat attacker, float damage, bool isHeadshot, Vector3 hitPoint) =>
        ApplyProjectileDamage(attacker, damage, isHeadshot, hitPoint, Vector3.forward);

    /// <summary>兼容旧探针的弹丸伤害重载（保留给测试探针 DemoAlignmentRuntimeProbe 调用）。</summary>
    public void ApplyProjectileDamage(PvpPlayerCombat attacker, float damage, bool isHeadshot, Vector3 hitPoint, Vector3 shotDirection)
    {
        byte weaponId = attacker != null && attacker.TryGetComponent(out PvpLoadoutCombat loadout) && loadout.ActiveDefinition != null
            ? loadout.ActiveDefinition.weaponId
            : (byte)0;
        ApplyServerBallisticHit(attacker, new PvpServerHitPayload(damage, weaponId, isHeadshot, hitPoint, shotDirection));
    }

    private void ExecuteServerLethalKill(PvpPlayerCombat attacker, LobbyState lobby, in PvpServerHitPayload hit)
    {
        _lastFallForward = hit.ShotDirection.sqrMagnitude > 0.0001f && Vector3.Dot(transform.forward, hit.ShotDirection) >= 0f;
        IsDead.Value = true; RespawnAtServerTime.Value = NetworkManager.Singleton.ServerTime.Time + _respawnDelay;
        if (_isTrainingDummy) return;
        Deaths.Value++; attacker.RecordServerKill(hit.IsHeadshot);
        LobbyManager.Instance?.CaptureCareerPlayer(this); LobbyManager.Instance?.CaptureCareerPlayer(attacker);
        BroadcastKillFeedClientRpc(PvpHitFeedbackPresenter.BuildKillEvent(attacker, this, in hit));
        lobby.RegisterPvpKill(attacker.Team);
        if (!lobby.IsPvpMatchOver) _respawnCoroutine = StartCoroutine(RespawnAfterDelay());
    }

    /// <summary>射手客户端即时显示预测血花、受击硬直与致死击倒预演（零 NetworkVariable 修改），由本地预测弹道调用。</summary>
    public void ShowPredictedHitFeedback(Vector3 hitPoint, Vector3 shotDirection, bool isHeadshot, float predictedDamage = 0f)
    {
        if (!IsSpawned || !_isPvpSession || IsDead.Value || _ledger.IsPredictedDeadVisual || predictedDamage < 0f) return;
        if (LobbyManager.Instance != null && LobbyManager.Instance.CurrentLobby != null && LobbyManager.Instance.CurrentLobby.IsPvpMatchOver) return;

        _presenter.SpawnBloodImpact(this, BuildBloodConfig(), hitPoint, shotDirection, isHeadshot, EffectiveIsVictimOwner, _validationForceClientPrediction);
        _ledger.RecordPredictedImpact(NetworkObjectId, Time.unscaledTime);
        _lastFallForward = shotDirection.sqrMagnitude > 0.0001f && Vector3.Dot(transform.forward, shotDirection) >= 0f;
        if (UseClientDeathPrediction && _ledger.RecordDamageAndCheckLethal(CurrentHealth.Value, predictedDamage, Time.unscaledTime))
        {
            _presenter.SetPredictedDeadVisual(true, _lastFallForward);
            return;
        }
        if (!EffectiveIsVictimOwner && _presenter.FullBody != null)
            _presenter.FullBody.PlayHitReaction(isHeadshot || (hitPoint.y - transform.position.y) >= 0.9f, shotDirection);
    }

    /// <summary>服务器在出生或复活时强制把本玩家在全部客户端校准到指定基地坐标与朝向。</summary>
    public void PlaceAtSpawnServer(Vector3 position, Quaternion rotation)
    {
        if (!IsServer) return;
        _presenter.ApplySpawnTransform(transform, position, rotation);
        if (_presenter.OwnerNetTransform != null) _presenter.OwnerNetTransform.SetState(position, rotation, transform.localScale, false);
        ForceSpawnTransformClientRpc(position, rotation);
    }

    internal void RecordServerKill(bool isHeadshot) { Kills.Value++; if (isHeadshot) HeadshotKills.Value++; }
    [ClientRpc] private void ShowHitFeedbackClientRpc(Vector3 hitPoint, Vector3 shotDirection, bool isHeadshot) => ProcessHitFeedbackPresentation(hitPoint, shotDirection, isHeadshot);
    [ClientRpc] private void ForceSpawnTransformClientRpc(Vector3 position, Quaternion rotation) => _presenter.ApplySpawnTransform(transform, position, rotation);
    [ClientRpc] private void BroadcastKillFeedClientRpc(PvpKillFeedEvent killEvent) => PvpMatchEventBus.PublishKillFeed(in killEvent);

    private void ProcessHitFeedbackPresentation(Vector3 hitPoint, Vector3 shotDirection, bool isHeadshot)
    {
        bool wasPredicted = _ledger.ConsumePredictedImpact(NetworkObjectId, Time.unscaledTime);
        if (!wasPredicted) _presenter.SpawnBloodImpact(this, BuildBloodConfig(), hitPoint, shotDirection, isHeadshot, EffectiveIsVictimOwner, _validationForceClientPrediction);
        _lastFallForward = shotDirection.sqrMagnitude > 0.0001f && Vector3.Dot(transform.forward, shotDirection) >= 0f;
        if (!IsDead.Value && !_ledger.IsPredictedDeadVisual && (!wasPredicted || EffectiveIsVictimOwner) && _presenter.FullBody != null)
            _presenter.FullBody.PlayHitReaction(isHeadshot || (hitPoint.y - transform.position.y) >= 0.9f, shotDirection);
        if (isHeadshot && EffectiveIsVictimOwner) _presenter.PlayHeadshotReceivedCue(gameObject, _headshotReceivedSound, _headshotReceivedVolume);
    }

    private IEnumerator RespawnAfterDelay()
    {
        yield return _presenter.GetRespawnWait(_respawnDelay);
        LobbyManager lobbyMgr = LobbyManager.Instance;
        if (!IsServer || lobbyMgr == null || lobbyMgr.CurrentLobby == null || lobbyMgr.CurrentLobby.IsPvpMatchOver) yield break;
        if (!lobbyMgr.TryGetPvpSpawnForClient(OwnerClientId, Team, out Vector3 pos, out Quaternion rot)) yield break;
        PlaceAtSpawnServer(pos, rot);
        CurrentHealth.Value = _maxHealth; RespawnAtServerTime.Value = 0d; IsDead.Value = false; _respawnCoroutine = null;
    }

    private void InitializeServerSpawnState() { CurrentHealth.Value = _maxHealth; IsDead.Value = false; _lastFallForward = false; RespawnAtServerTime.Value = 0d; Kills.Value = 0; Deaths.Value = 0; HeadshotKills.Value = 0; LobbyManager.Instance?.CaptureCareerPlayer(this); }
    private void BindNetworkEvents(LobbyState lobby) { UnbindNetworkEvents(); IsDead.OnValueChanged += HandleDeadChanged; CurrentHealth.OnValueChanged += HandleHealthChanged; if (lobby != null) { _subscribedLobby = lobby; _subscribedLobby.OnChanged += HandleMatchStateChanged; } }
    private void UnbindNetworkEvents() { IsDead.OnValueChanged -= HandleDeadChanged; CurrentHealth.OnValueChanged -= HandleHealthChanged; if (!ReferenceEquals(_subscribedLobby, null)) { _subscribedLobby.OnChanged -= HandleMatchStateChanged; _subscribedLobby = null; } }
    private void ReleaseRuntimeLifecycleState() { UnbindNetworkEvents(); LobbyManager.Instance?.UnregisterPlayer(this); _ledger.ClearInstance(); if (_respawnCoroutine != null) { StopCoroutine(_respawnCoroutine); _respawnCoroutine = null; } }
    private void HandleHealthChanged(float prev, float next) { if (_ledger.ReconcileHealthChange(prev, next, IsDead.Value)) _presenter.SetPredictedDeadVisual(false, false); }
    private void HandleDeadChanged(bool prev, bool next) { _ledger.ClearInstance(); ApplyDeadState(next); }
    private void ApplyDeadState(bool dead) { _presenter.ApplyDeadVisualsAndColliders(dead, _lastFallForward); HandleMatchStateChanged(); }
    private void HandleMatchStateChanged() { LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null; _presenter.SetOwnerControlEnabled(IsOwner, !IsDead.Value && (lobby == null || !lobby.IsPvpMatchOver)); }
    private PvpBloodFeedbackConfig BuildBloodConfig() => new PvpBloodFeedbackConfig(_bodyBloodImpactPrefab, _headBloodImpactPrefab, _headshotReceivedSound, _bodyBloodScale, _headshotBloodScale, _bloodImpactLifetime, _headshotReceivedVolume);
}
