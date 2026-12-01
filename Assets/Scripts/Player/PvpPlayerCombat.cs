using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 仅挂在 PVP 网络角色上的服务器权威生命/死亡/复活组件。
/// </summary>
[DisallowMultipleComponent]
public class PvpPlayerCombat : NetworkBehaviour
{
    private const float ShotOriginProbeRadius = 0.02f;
    private static readonly Collider[] ShotOriginOverlapBuffer = new Collider[32];
    private static readonly RaycastHit[] ServerShotHitBuffer = new RaycastHit[64];
    private const float PredictedImpactLifetime = 3.5f;
    private const float PendingDamageLifetime = 2.5f;

    private struct PredictedImpact
    {
        public ulong TargetNetworkObjectId;
        public float ExpiresAt;
    }

    private struct PendingPredictedDamage
    {
        public float Amount;
        public float ExpiresAt;
    }

    // 仅存在于各客户端进程：射手先显示血花与受击，服务器高延迟回包到达后按目标 FIFO 消除重复表现。
    private static readonly List<PredictedImpact> PredictedImpacts =
        new List<PredictedImpact>(16);
    private static GameObject s_FallbackBloodImpactPrefab;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        PredictedImpacts.Clear();
        s_FallbackBloodImpactPrefab = null;
    }

    [Tooltip("PVP 最大生命值")]
    [SerializeField, FormerlySerializedAs("maxHealth")] private float _maxHealth = 100f;

    [Tooltip("死亡后复活等待秒数")]
    [SerializeField, FormerlySerializedAs("respawnDelay")] private float _respawnDelay = 3f;

    [Header("PVP 头部命中区")]
    [Tooltip("跟随 Humanoid 头部骨骼的球形命中区半径")]
    [SerializeField, FormerlySerializedAs("headHitboxRadius")] private float _headHitboxRadius = 0.14f;

    [Tooltip("头部命中区相对头部骨骼的世界垂直偏移")]
    [SerializeField, FormerlySerializedAs("headHitboxVerticalOffset")] private float _headHitboxVerticalOffset = 0.06f;

    [Header("PVP 命中反馈")]
    [Tooltip("身体命中时在真实命中点生成的红色血花")]
    [SerializeField, FormerlySerializedAs("bodyBloodImpactPrefab")] private GameObject _bodyBloodImpactPrefab;

    [Tooltip("爆头时在真实命中点生成的较大红色血花")]
    [SerializeField, FormerlySerializedAs("headBloodImpactPrefab")] private GameObject _headBloodImpactPrefab;

    [Min(0.1f)]
    [Tooltip("普通身体命中时的血液特效缩放倍率")]
    [SerializeField, FormerlySerializedAs("bodyBloodScale")] private float _bodyBloodScale = 1f;

    [Min(0.1f)]
    [Tooltip("爆头命中时的血液特效缩放倍率")]
    [SerializeField, FormerlySerializedAs("headshotBloodScale")] private float _headshotBloodScale = 1.65f;

    [Tooltip("血花自动销毁时间")]
    [SerializeField, FormerlySerializedAs("bloodImpactLifetime")] private float _bloodImpactLifetime = 3f;

    [Tooltip("本地玩家被敌方爆头时播放的 2D 音效")]
    [SerializeField, FormerlySerializedAs("headshotReceivedSound")] private AudioClip _headshotReceivedSound;

    [Range(0f, 1f)]
    [Tooltip("被爆头音效音量")]
    [SerializeField, FormerlySerializedAs("headshotReceivedVolume")] private float _headshotReceivedVolume = 1f;

    public float MaxHealth => _maxHealth;
    public float RespawnDelay => _respawnDelay;
    public float BodyBloodScale => _bodyBloodScale;
    public GameObject BodyBloodImpactPrefab => _bodyBloodImpactPrefab;
    public GameObject HeadBloodImpactPrefab => _headBloodImpactPrefab;
    public AudioClip HeadshotReceivedSound => _headshotReceivedSound;

#if UNITY_EDITOR
    /// <summary>供编辑器预制体构建器一次性写入血花预制体与爆头音效配置。</summary>
    public void ConfigureHitFeedbackForEditor(GameObject bodyBlood, GameObject headBlood, float bodyScale, float headScale, AudioClip headshotClip, float lifetime, float volume)
    {
        _bodyBloodImpactPrefab = bodyBlood;
        _headBloodImpactPrefab = headBlood;
        _bodyBloodScale = bodyScale;
        _headshotBloodScale = headScale;
        _headshotReceivedSound = headshotClip;
        _bloodImpactLifetime = lifetime;
        _headshotReceivedVolume = volume;
    }

    /// <summary>供 RifleGirl 预制体构建器从旧版预制体复制生命与受击反馈参数。</summary>
    public void CopySettingsForEditor(PvpPlayerCombat source, GameObject demoBlood)
    {
        _maxHealth = source._maxHealth;
        _respawnDelay = source._respawnDelay;
        _headHitboxRadius = source._headHitboxRadius;
        _headHitboxVerticalOffset = source._headHitboxVerticalOffset;
        _bloodImpactLifetime = source._bloodImpactLifetime;
        _headshotReceivedSound = source._headshotReceivedSound;
        _headshotReceivedVolume = source._headshotReceivedVolume;
        _bodyBloodImpactPrefab = demoBlood;
        _headBloodImpactPrefab = demoBlood;
        _bodyBloodScale = 1f;
        _headshotBloodScale = 1.65f;
    }
#endif

    /// <summary>开局生成前由服务器从房间快照写入，之后随玩家对象同步，不再依赖客户端大厅列表时序。</summary>
    public readonly NetworkVariable<byte> TeamValue = new NetworkVariable<byte>(
        (byte)LobbyTeam.None,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public readonly NetworkVariable<byte> TeamNumberValue = new NetworkVariable<byte>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public readonly NetworkVariable<FixedString64Bytes> DisplayNameValue =
        new NetworkVariable<FixedString64Bytes>(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

    public readonly NetworkVariable<float> CurrentHealth = new NetworkVariable<float>(
        100f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public readonly NetworkVariable<bool> IsDead = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public readonly NetworkVariable<double> RespawnAtServerTime = new NetworkVariable<double>(
        0d,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public readonly NetworkVariable<int> Kills = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public readonly NetworkVariable<int> Deaths = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public readonly NetworkVariable<int> HeadshotKills = new NetworkVariable<int>(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private PlayerNetworkSync m_NetworkSync;
    private PvpFullBodyController _fullBody;
    private PvpWeaponRig _weaponRig;
    private RifleGirlAppearance _appearance;
    private CharacterController _characterController;
    private OwnerNetworkTransform _ownerNetworkTransform;
    private Renderer[] m_Renderers;
    private bool[] m_RendererEnabledStates;
    private Collider[] m_Colliders;
    private bool[] m_ColliderEnabledStates;
    private Coroutine m_RespawnCoroutine;
    private WaitForSeconds _cachedRespawnWait;
    private float _cachedRespawnDelay = -1f;
    private bool m_IsPvpSession;
    private bool m_LastFallForward;
    private bool m_PredictedDeadVisual;
    private readonly List<PendingPredictedDamage> m_PendingDamages = new List<PendingPredictedDamage>(8);
    private AudioSource m_LocalHeadshotAudioSource;
    private LobbyState _subscribedLobby;

    private void Awake()
    {
        CacheSiblingComponents();
    }

    private void CacheSiblingComponents()
    {
        TryGetComponent(out m_NetworkSync);
        TryGetComponent(out _fullBody);
        TryGetComponent(out _weaponRig);
        TryGetComponent(out _characterController);
        TryGetComponent(out _ownerNetworkTransform);
        _appearance = GetComponentInChildren<RifleGirlAppearance>(true);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool m_ValidationForceClientPrediction;
    internal void SetValidationForceClientPrediction(bool value) => m_ValidationForceClientPrediction = value;
    internal void SimulateValidationHitFeedbackRpc(Vector3 hitPoint, Vector3 shotDirection, bool isHeadshot)
        => ProcessHitFeedbackPresentation(hitPoint, shotDirection, isHeadshot);
    internal int TotalSpawnedBloodCount { get; private set; }
    internal float LastSpawnedBloodScale { get; private set; }
    private bool EffectiveIsVictimOwner => IsOwner && !m_ValidationForceClientPrediction;
    private bool UseClientDeathPrediction => (!IsServer || m_ValidationForceClientPrediction) && !EffectiveIsVictimOwner;
#else
    private bool EffectiveIsVictimOwner => IsOwner;
    private bool UseClientDeathPrediction => !IsServer && !IsOwner;
#endif

    public LobbyTeam Team => (LobbyTeam)TeamValue.Value;
    public int TeamNumber => TeamNumberValue.Value;
    public string DisplayName => DisplayNameValue.Value.ToString();
    public float HeadshotRate => Kills.Value > 0 ? HeadshotKills.Value * 100f / Kills.Value : 0f;

    public float RespawnSecondsRemaining
    {
        get
        {
            if (!IsDead.Value || NetworkManager.Singleton == null)
                return 0f;
            return Mathf.Max(0f, (float)(RespawnAtServerTime.Value - NetworkManager.Singleton.ServerTime.Time));
        }
    }

    /// <summary>必须在 NetworkObject.Spawn 前调用，让队伍、编号和名字进入玩家对象的首次网络快照。</summary>
    public void ConfigureBeforeSpawn(LobbyTeam team, int teamNumber, string displayName)
    {
        if (NetworkObject != null && NetworkObject.IsSpawned)
            return;

        string safeName = string.IsNullOrWhiteSpace(displayName) ? "玩家" : displayName.Trim();
        if (safeName.Length > 24)
            safeName = safeName.Substring(0, 24);
        while (safeName.Length > 0 && Encoding.UTF8.GetByteCount(safeName) > 60)
            safeName = safeName.Substring(0, safeName.Length - 1);
        if (safeName.Length == 0)
            safeName = "玩家";
        TeamValue.Reset((byte)team);
        TeamNumberValue.Reset((byte)Mathf.Clamp(teamNumber, 1, LobbyState.PvpTeamCapacity));
        DisplayNameValue.Reset(new FixedString64Bytes(safeName));
        Kills.Reset(0);
        Deaths.Reset(0);
        HeadshotKills.Reset(0);
    }

    /// <summary>在网络玩家对象生成时初始化受击盒、绑定同步状态与大厅事件并重置权威生命战绩，由 NGO 运行时调用。</summary>
    public override void OnNetworkSpawn()
    {
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        m_IsPvpSession = Team == LobbyTeam.Red || Team == LobbyTeam.Blue;
        if (!m_IsPvpSession)
        {
            enabled = false;
            return;
        }

        CacheSiblingComponents();
        EnsureHeadHitbox();
        CaptureVisualAndColliderStates();
        BindNetworkEvents(lobby);
        LobbyManager.Instance?.RegisterPlayer(this);

        if (IsServer)
            InitializeServerSpawnState();

        ApplyDeadState(IsDead.Value);
        HandleMatchStateChanged();
    }

    private void BindNetworkEvents(LobbyState lobby)
    {
        UnbindNetworkEvents();
        IsDead.OnValueChanged += HandleDeadChanged;
        CurrentHealth.OnValueChanged += HandleHealthChanged;
        if (lobby != null)
        {
            _subscribedLobby = lobby;
            _subscribedLobby.OnChanged += HandleMatchStateChanged;
        }
    }

    private void InitializeServerSpawnState()
    {
        CurrentHealth.Value = _maxHealth;
        IsDead.Value = false;
        m_LastFallForward = false;
        RespawnAtServerTime.Value = 0d;
        Kills.Value = 0;
        Deaths.Value = 0;
        HeadshotKills.Value = 0;
        LobbyManager.Instance?.CaptureCareerPlayer(this);
    }

    /// <summary>在网络对象反生成时退订同步状态与大厅事件并清理临时战斗协程，由 NGO 运行时调用。</summary>
    public override void OnNetworkDespawn()
    {
        ReleaseRuntimeLifecycleState();
    }

    /// <summary>在组件销毁时兜底退订全部网络事件并交由基类释放网络变量，由 Unity 生命周期在销毁阶段调用。</summary>
    public override void OnDestroy()
    {
        ReleaseRuntimeLifecycleState();
        base.OnDestroy();
    }

    private void UnbindNetworkEvents()
    {
        IsDead.OnValueChanged -= HandleDeadChanged;
        CurrentHealth.OnValueChanged -= HandleHealthChanged;
        if (!ReferenceEquals(_subscribedLobby, null))
        {
            _subscribedLobby.OnChanged -= HandleMatchStateChanged;
            _subscribedLobby = null;
        }
    }

    private void ReleaseRuntimeLifecycleState()
    {
        UnbindNetworkEvents();
        LobbyManager.Instance?.UnregisterPlayer(this);
        m_PendingDamages.Clear();
        m_PredictedDeadVisual = false;
        if (m_RespawnCoroutine != null)
        {
            StopCoroutine(m_RespawnCoroutine);
            m_RespawnCoroutine = null;
        }
    }

    private void Update()
    {
        if (!m_PredictedDeadVisual || IsDead.Value)
            return;
        if (GetTotalPendingDamage() <= 0f)
        {
            m_PredictedDeadVisual = false;
            if (_fullBody != null) _fullBody.SetDeadState(false, false);
            if (_weaponRig != null) _weaponRig.SetVisible(true);
        }
    }

    /// <summary>由 PlayerNetworkSync 的 ServerRpc 调用，在服务器上重新判定一发射线。</summary>
    public static void ProcessServerShot(
        PlayerNetworkSync shooter,
        Vector3 requestedOrigin,
        Vector3 requestedDirection,
        PlayerWeapon weapon)
    {
        if (shooter == null || weapon == null || !shooter.IsServer || shooter.TryGetComponent(out PvpLoadoutCombat _))
            return;

        LobbyManager lobbyManager = LobbyManager.Instance;
        LobbyState lobby = lobbyManager != null ? lobbyManager.CurrentLobby : null;
        if (lobby == null || lobby.GameMode != LobbyGameMode.PVP || lobby.IsPvpMatchOver)
            return;

        if (!shooter.TryGetComponent(out PvpPlayerCombat shooterCombat) || shooterCombat.IsDead.Value)
            return;

        LobbyTeam shooterTeam = shooterCombat.Team;
        if (shooterTeam != LobbyTeam.Red && shooterTeam != LobbyTeam.Blue)
            return;

        Vector3 safeOrigin = requestedOrigin;
        Vector3 expectedCenter = shooter.transform.position + Vector3.up * 1.2f;
        if ((safeOrigin - expectedCenter).sqrMagnitude > 36f)
            safeOrigin = expectedCenter;

        Vector3 direction = requestedDirection.sqrMagnitude > 0.000001f
            ? requestedDirection.normalized
            : shooter.transform.forward;

        Physics.SyncTransforms();
        Collider originSolidCollider = null;
        Vector3 originSolidPoint = safeOrigin;
        PvpHeadHitbox originHeadHitbox = null;
        FindShotOriginOverlaps(
            shooter.transform,
            safeOrigin,
            weapon.hitMask,
            out originSolidCollider,
            out originSolidPoint,
            out originHeadHitbox);

        int hitCount = Physics.RaycastNonAlloc(
            safeOrigin,
            direction,
            ServerShotHitBuffer,
            weapon.range,
            weapon.hitMask,
            QueryTriggerInteraction.Collide);

        Collider nearestSolidCollider = originSolidCollider;
        float nearestSolidDistance = originSolidCollider != null ? 0f : weapon.range;
        Vector3 nearestSolidPoint = originSolidPoint;
        PvpHeadHitbox nearestHeadHitbox = originHeadHitbox;
        float nearestHeadDistance = originHeadHitbox != null ? 0f : weapon.range;
        Vector3 nearestHeadPoint = safeOrigin;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = ServerShotHitBuffer[i];
            if (hit.collider == null)
                continue;
            Transform hitTransform = hit.collider.transform;
            if (hitTransform == shooter.transform || hitTransform.IsChildOf(shooter.transform))
                continue;

            if (hit.collider.isTrigger)
            {
                if (hit.collider.TryGetComponent(out PvpHeadHitbox headHitbox) && hit.distance < nearestHeadDistance)
                {
                    nearestHeadHitbox = headHitbox;
                    nearestHeadDistance = hit.distance;
                    nearestHeadPoint = hit.point;
                }
                continue;
            }

            if (hit.distance < nearestSolidDistance)
            {
                nearestSolidCollider = hit.collider;
                nearestSolidDistance = hit.distance;
                nearestSolidPoint = hit.point;
            }
        }

        PvpPlayerCombat victim = null;
        if (nearestSolidCollider != null && !nearestSolidCollider.TryGetComponent(out victim))
            victim = nearestSolidCollider.GetComponentInParent<PvpPlayerCombat>();
        bool isHeadshot = false;
        Vector3 hitPoint = nearestSolidCollider != null ? nearestSolidPoint : nearestHeadPoint;

        if (victim != null)
        {
            // 根 CharacterController 会包住头部球；只要同一受害者的专用头部球也被射线穿过，按爆头处理。
            Vector3 headHitPoint;
            isHeadshot = originHeadHitbox != null && originHeadHitbox.Owner == victim;
            if (!isHeadshot)
                isHeadshot = TryGetHeadHitForVictim(ServerShotHitBuffer, hitCount, shooter.transform, victim, out headHitPoint);
            else
                headHitPoint = safeOrigin;
            if (isHeadshot)
                hitPoint = headHitPoint;
        }
        else if (nearestHeadHitbox != null && nearestHeadDistance < nearestSolidDistance)
        {
            victim = nearestHeadHitbox.Owner;
            isHeadshot = true;
            hitPoint = nearestHeadPoint;
        }

        if (victim == null || victim == shooterCombat)
            return;

        float damageMultiplier = isHeadshot
            ? weapon.headDamageMultiplier
            : CalculateBodyHitMultiplier(nearestSolidCollider, nearestSolidPoint, weapon);
        victim.ApplyServerDamage(
            shooterCombat,
            weapon.damage * damageMultiplier,
            isHeadshot,
            hitPoint,
            direction);
    }

    /// <summary>
    /// Unity 射线不会返回起点已经位于内部的碰撞体。第一人称枪口贴近玩家时可能伸进
    /// CharacterController，因此先用一个极小范围探针把该碰撞体作为距离 0 的命中。
    /// </summary>
    private static void FindShotOriginOverlaps(
        Transform shooterTransform,
        Vector3 origin,
        LayerMask hitMask,
        out Collider nearestSolidCollider,
        out Vector3 nearestSolidPoint,
        out PvpHeadHitbox headHitbox)
    {
        nearestSolidCollider = null;
        nearestSolidPoint = origin;
        headHitbox = null;
        float nearestSolidSqrDistance = float.MaxValue;
        float nearestHeadSqrDistance = float.MaxValue;

        int overlapCount = Physics.OverlapSphereNonAlloc(
            origin,
            ShotOriginProbeRadius,
            ShotOriginOverlapBuffer,
            hitMask,
            QueryTriggerInteraction.Collide);

        for (int i = 0; i < overlapCount; i++)
        {
            Collider candidate = ShotOriginOverlapBuffer[i];
            if (candidate == null)
                continue;

            Transform candidateTransform = candidate.transform;
            if (candidateTransform == shooterTransform || candidateTransform.IsChildOf(shooterTransform))
                continue;

            Vector3 closestPoint = candidate.ClosestPoint(origin);
            float sqrDistance = (closestPoint - origin).sqrMagnitude;
            if (candidate.isTrigger)
            {
                if (candidate.TryGetComponent(out PvpHeadHitbox candidateHeadHitbox) && sqrDistance < nearestHeadSqrDistance)
                {
                    headHitbox = candidateHeadHitbox;
                    nearestHeadSqrDistance = sqrDistance;
                }
                continue;
            }

            if (sqrDistance < nearestSolidSqrDistance)
            {
                nearestSolidCollider = candidate;
                nearestSolidPoint = closestPoint;
                nearestSolidSqrDistance = sqrDistance;
            }
        }
    }

    private static bool TryGetHeadHitForVictim(
        RaycastHit[] hits,
        int hitCount,
        Transform shooterTransform,
        PvpPlayerCombat victim,
        out Vector3 headHitPoint)
    {
        headHitPoint = default;
        float nearestDistance = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.collider == null)
                continue;
            Transform hitTransform = hit.collider.transform;
            if (hitTransform == shooterTransform || hitTransform.IsChildOf(shooterTransform))
                continue;

            if (hit.collider.TryGetComponent(out PvpHeadHitbox headHitbox) &&
                headHitbox.Owner == victim && hit.distance < nearestDistance)
            {
                nearestDistance = hit.distance;
                headHitPoint = hit.point;
                found = true;
            }
        }
        return found;
    }

    private static float CalculateBodyHitMultiplier(Collider collider, Vector3 hitPoint, PlayerWeapon weapon)
    {
        if (collider == null || collider.bounds.size.y <= 0.0001f)
            return 1f;

        Bounds bounds = collider.bounds;
        float normalizedHeight = Mathf.InverseLerp(bounds.min.y, bounds.max.y, hitPoint.y);
        if (normalizedHeight <= weapon.fallbackLimbHeight)
            return weapon.limbDamageMultiplier;
        return 1f;
    }

    private void ApplyServerDamage(
        PvpPlayerCombat attacker,
        float damage,
        bool isHeadshot,
        Vector3 hitPoint,
        Vector3 shotDirection)
    {
        if (!IsServer || !m_IsPvpSession || IsDead.Value || damage <= 0f)
            return;

        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (lobby == null || lobby.IsPvpMatchOver)
            return;

        LobbyTeam attackerTeam = attacker != null ? attacker.Team : LobbyTeam.None;
        LobbyTeam victimTeam = Team;
        if (attackerTeam == LobbyTeam.None || victimTeam == LobbyTeam.None || attackerTeam == victimTeam)
            return; // 同队伤害和无效队伍直接拒绝

        CurrentHealth.Value = Mathf.Max(0f, CurrentHealth.Value - damage);
        ShowHitFeedbackClientRpc(hitPoint, shotDirection, isHeadshot);
        if (CurrentHealth.Value > 0f)
            return;

        m_LastFallForward = shotDirection.sqrMagnitude > 0.0001f && Vector3.Dot(transform.forward, shotDirection) >= 0f;
        IsDead.Value = true;
        RespawnAtServerTime.Value = NetworkManager.Singleton.ServerTime.Time + _respawnDelay;
        Deaths.Value++;
        attacker.Kills.Value++;
        if (isHeadshot)
            attacker.HeadshotKills.Value++;
        LobbyManager.Instance?.CaptureCareerPlayer(this);
        LobbyManager.Instance?.CaptureCareerPlayer(attacker);
        lobby.RegisterPvpKill(attackerTeam);

        if (!lobby.IsPvpMatchOver)
            m_RespawnCoroutine = StartCoroutine(RespawnAfterDelay());
    }

    public void ApplyProjectileDamage(PvpPlayerCombat attacker, float damage, bool headshot, Vector3 hitPoint, Vector3 direction)
    {
        if (!IsServer || attacker == null || attacker == this || !attacker.IsSpawned) return;
        ApplyServerDamage(attacker, damage, headshot, hitPoint, direction);
    }

    [ClientRpc]
    private void ShowHitFeedbackClientRpc(Vector3 hitPoint, Vector3 shotDirection, bool isHeadshot)
    {
        ProcessHitFeedbackPresentation(hitPoint, shotDirection, isHeadshot);
    }

    private void ProcessHitFeedbackPresentation(Vector3 hitPoint, Vector3 shotDirection, bool isHeadshot)
    {
        bool wasPredicted = ConsumePredictedImpact();
        if (!wasPredicted)
            SpawnBloodImpact(hitPoint, shotDirection, isHeadshot);

        m_LastFallForward = shotDirection.sqrMagnitude > 0.0001f && Vector3.Dot(transform.forward, shotDirection) >= 0f;
        if (!IsDead.Value && !m_PredictedDeadVisual && (!wasPredicted || EffectiveIsVictimOwner) && _fullBody != null)
        {
            bool upperHit = isHeadshot || (hitPoint.y - transform.position.y) >= 0.9f;
            _fullBody.PlayHitReaction(upperHit, shotDirection);
        }

        // 被爆头反馈只给受害玩家本人播放；血花仍由此 RPC 在所有客户端生成。
        if (isHeadshot && EffectiveIsVictimOwner && _headshotReceivedSound != null)
        {
            if (m_LocalHeadshotAudioSource == null)
            {
                m_LocalHeadshotAudioSource = gameObject.AddComponent<AudioSource>();
                m_LocalHeadshotAudioSource.playOnAwake = false;
                m_LocalHeadshotAudioSource.loop = false;
                m_LocalHeadshotAudioSource.spatialBlend = 0f;
            }
            m_LocalHeadshotAudioSource.PlayOneShot(_headshotReceivedSound, _headshotReceivedVolume);
        }
    }

    /// <summary>
    /// 射手客户端即时显示预测血花、受击硬直与致死击倒表现；不修改任何 NetworkVariable。
    /// </summary>
    public void ShowPredictedHitFeedback(Vector3 hitPoint, Vector3 shotDirection, bool isHeadshot, float predictedDamage = 0f)
    {
        if (!IsSpawned || !m_IsPvpSession || IsDead.Value || m_PredictedDeadVisual || predictedDamage < 0f)
            return;

        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (lobby != null && lobby.IsPvpMatchOver)
            return;

        CleanupExpiredPredictedImpacts();
        SpawnBloodImpact(hitPoint, shotDirection, isHeadshot);
        PredictedImpacts.Add(new PredictedImpact
        {
            TargetNetworkObjectId = NetworkObjectId,
            ExpiresAt = Time.unscaledTime + PredictedImpactLifetime,
        });

        m_LastFallForward = shotDirection.sqrMagnitude > 0.0001f && Vector3.Dot(transform.forward, shotDirection) >= 0f;
        if (UseClientDeathPrediction && predictedDamage > 0f)
        {
            m_PendingDamages.Add(new PendingPredictedDamage
            {
                Amount = predictedDamage,
                ExpiresAt = Time.unscaledTime + PendingDamageLifetime,
            });
            if (CurrentHealth.Value - GetTotalPendingDamage() <= 0.01f)
            {
                m_PredictedDeadVisual = true;
                if (_weaponRig != null) _weaponRig.SetVisible(false);
                if (_fullBody != null) _fullBody.SetDeadState(true, m_LastFallForward);
                return;
            }
        }

        if (!EffectiveIsVictimOwner && _fullBody != null)
        {
            bool upperHit = isHeadshot || (hitPoint.y - transform.position.y) >= 0.9f;
            _fullBody.PlayHitReaction(upperHit, shotDirection);
        }
    }

    private void SpawnBloodImpact(Vector3 hitPoint, Vector3 shotDirection, bool isHeadshot)
    {
        if (ShouldSuppressLocalFirstPersonBlood())
            return;

        float scale = isHeadshot ? Mathf.Max(0.1f, _headshotBloodScale) : Mathf.Max(0.1f, _bodyBloodScale);
        GameObject bloodPrefab = ResolveBloodImpactPrefab(isHeadshot);
        if (bloodPrefab != null)
        {
            Quaternion rotation = shotDirection.sqrMagnitude > 0.000001f
                ? Quaternion.LookRotation(-shotDirection.normalized)
                : Quaternion.identity;
            PvpImpactEffects.PlayPrefab(bloodPrefab, hitPoint, rotation, scale, Mathf.Max(0.1f, _bloodImpactLifetime));
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        LastSpawnedBloodScale = scale;
        TotalSpawnedBloodCount++;
#endif
    }

    private GameObject ResolveBloodImpactPrefab(bool isHeadshot)
    {
        GameObject prefab = isHeadshot
            ? (_headBloodImpactPrefab != null ? _headBloodImpactPrefab : _bodyBloodImpactPrefab)
            : (_bodyBloodImpactPrefab != null ? _bodyBloodImpactPrefab : _headBloodImpactPrefab);
        if (prefab != null)
            return prefab;

        if (s_FallbackBloodImpactPrefab == null)
            s_FallbackBloodImpactPrefab = Resources.Load<GameObject>("PvpWeapons/Effects/BloodImpact");
        return s_FallbackBloodImpactPrefab;
    }

    private bool ShouldSuppressLocalFirstPersonBlood()
    {
        if (Application.isBatchMode)
            return true;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (m_ValidationForceClientPrediction)
            return false;
#endif

        if (_fullBody != null)
        {
            if (PvpFullBodyController.LocalPlayer != _fullBody)
                return false;
            return _appearance == null || _appearance.IsLocalFirstPerson || !IsDead.Value;
        }

        if (PlayerController.instance != null && PlayerController.instance.enabled && m_NetworkSync != null)
            return PlayerController.instance.currentPlayerModel == m_NetworkSync.playerModel && !IsDead.Value;

        return EffectiveIsVictimOwner && NetworkObject != null && NetworkObject.IsPlayerObject && !IsDead.Value;
    }

    private bool ConsumePredictedImpact()
    {
        float now = Time.unscaledTime;
        int oldestIndex = -1;
        for (int i = PredictedImpacts.Count - 1; i >= 0; i--)
        {
            PredictedImpact predicted = PredictedImpacts[i];
            if (predicted.ExpiresAt < now)
            {
                PredictedImpacts.RemoveAt(i);
                if (oldestIndex > i) oldestIndex--;
                continue;
            }
            if (predicted.TargetNetworkObjectId == NetworkObjectId)
                oldestIndex = i;
        }
        if (oldestIndex >= 0 && oldestIndex < PredictedImpacts.Count)
        {
            PredictedImpacts.RemoveAt(oldestIndex);
            return true;
        }
        return false;
    }

    private float GetTotalPendingDamage()
    {
        float now = Time.unscaledTime;
        float sum = 0f;
        for (int i = m_PendingDamages.Count - 1; i >= 0; i--)
        {
            if (m_PendingDamages[i].ExpiresAt < now)
            {
                m_PendingDamages.RemoveAt(i);
                continue;
            }
            sum += m_PendingDamages[i].Amount;
        }
        return sum;
    }

    private void HandleHealthChanged(float previousValue, float newValue)
    {
        if (newValue > previousValue)
        {
            m_PendingDamages.Clear();
            if (m_PredictedDeadVisual && !IsDead.Value)
            {
                m_PredictedDeadVisual = false;
                if (_fullBody != null) _fullBody.SetDeadState(false, false);
                if (_weaponRig != null) _weaponRig.SetVisible(true);
            }
            return;
        }
        float acknowledgedDrop = previousValue - newValue;
        for (int i = 0; i < m_PendingDamages.Count && acknowledgedDrop > 0.001f;)
        {
            var entry = m_PendingDamages[i];
            if (entry.Amount <= acknowledgedDrop + 0.01f)
            {
                acknowledgedDrop -= entry.Amount;
                m_PendingDamages.RemoveAt(i);
            }
            else
            {
                entry.Amount -= acknowledgedDrop;
                m_PendingDamages[i] = entry;
                break;
            }
        }
    }

    private static void CleanupExpiredPredictedImpacts()
    {
        float now = Time.unscaledTime;
        for (int i = PredictedImpacts.Count - 1; i >= 0; i--)
        {
            if (PredictedImpacts[i].ExpiresAt < now)
                PredictedImpacts.RemoveAt(i);
        }
    }

    private void EnsureHeadHitbox()
    {
        Animator animator = m_NetworkSync != null && m_NetworkSync.playerModel != null
            ? m_NetworkSync.playerModel.animator
            : GetComponentInChildren<Animator>(true);
        if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.isHuman)
        {
            Debug.LogError("[PVP] 无法创建头部命中区：角色 Animator 不是有效的 Humanoid，角色=" + name);
            return;
        }

        Transform headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        if (headBone == null)
        {
            Debug.LogError("[PVP] 无法创建头部命中区：未找到 Humanoid Head 骨骼，角色=" + name);
            return;
        }

        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        PvpHeadHitbox hitbox = GetComponentInChildren<PvpHeadHitbox>(true);
        if (hitbox == null)
        {
            GameObject hitboxObject = new GameObject("__PvpHeadHitbox");
            hitboxObject.layer = gameObject.layer;
            hitbox = hitboxObject.AddComponent<PvpHeadHitbox>();
        }
        hitbox.Initialize(this, headBone, _headHitboxRadius, _headHitboxVerticalOffset);
    }

    private IEnumerator RespawnAfterDelay()
    {
        if (_cachedRespawnWait == null || !Mathf.Approximately(_cachedRespawnDelay, _respawnDelay))
        {
            _cachedRespawnDelay = _respawnDelay;
            _cachedRespawnWait = new WaitForSeconds(Mathf.Max(0f, _respawnDelay));
        }
        yield return _cachedRespawnWait;

        LobbyManager lobbyManager = LobbyManager.Instance;
        LobbyState lobby = lobbyManager != null ? lobbyManager.CurrentLobby : null;
        if (!IsServer || lobby == null || lobby.IsPvpMatchOver)
            yield break;

        if (!lobbyManager.TryGetPvpSpawnForClient(OwnerClientId, Team, out Vector3 position, out Quaternion rotation))
            yield break;

        PlaceAtSpawnServer(position, rotation);
        CurrentHealth.Value = _maxHealth;
        RespawnAtServerTime.Value = 0d;
        IsDead.Value = false;
        m_RespawnCoroutine = null;
    }

    /// <summary>服务器在首次生成和复活时强制把所有端校准到同一基地位置。</summary>
    public void PlaceAtSpawnServer(Vector3 position, Quaternion rotation)
    {
        if (!IsServer)
            return;

        ApplySpawnTransform(position, rotation);
        if (_ownerNetworkTransform != null)
            _ownerNetworkTransform.SetState(position, rotation, transform.localScale, false);
        ForceSpawnTransformClientRpc(position, rotation);
    }

    [ClientRpc]
    private void ForceSpawnTransformClientRpc(Vector3 position, Quaternion rotation)
    {
        ApplySpawnTransform(position, rotation);
    }

    private void ApplySpawnTransform(Vector3 position, Quaternion rotation)
    {
        bool wasEnabled = _characterController != null && _characterController.enabled;
        if (wasEnabled)
            _characterController.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        if (_fullBody != null) _fullBody.ResetView(rotation);
        if (wasEnabled)
            _characterController.enabled = true;
    }

    private void HandleDeadChanged(bool previousValue, bool newValue)
    {
        m_PendingDamages.Clear();
        m_PredictedDeadVisual = false;
        ApplyDeadState(newValue);
    }

    private void HandleMatchStateChanged()
    {
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        bool matchOver = lobby != null && lobby.IsPvpMatchOver;
        SetOwnerControlEnabled(!IsDead.Value && !matchOver);
    }

    private void ApplyDeadState(bool dead)
    {
        bool keepRenderersForDeathAnimation = _fullBody != null;

        if (m_Renderers != null)
        {
            for (int i = 0; i < m_Renderers.Length; i++)
            {
                if (m_Renderers[i] != null)
                    m_Renderers[i].enabled = (keepRenderersForDeathAnimation || !dead) && m_RendererEnabledStates[i];
            }
        }

        if (m_Colliders != null)
        {
            for (int i = 0; i < m_Colliders.Length; i++)
            {
                if (m_Colliders[i] != null)
                    m_Colliders[i].enabled = !dead && m_ColliderEnabledStates[i];
            }
        }

        if (dead && m_NetworkSync != null && m_NetworkSync.playerModel != null)
            m_NetworkSync.playerModel.externalMoveVelocity = Vector3.zero;
        if (_fullBody != null)
            _fullBody.SetDeadState(dead, m_LastFallForward);
        HandleMatchStateChanged();
    }

    private void SetOwnerControlEnabled(bool controlEnabled)
    {
        if (!IsOwner)
            return;

        if (_fullBody != null)
        {
            _fullBody.SetControlEnabled(controlEnabled);
            return;
        }

        PlayerController controller = PlayerController.instance;
        if (controller != null && m_NetworkSync != null &&
            controller.currentPlayerModel == m_NetworkSync.playerModel)
            controller.enabled = controlEnabled;
    }

    private void CaptureVisualAndColliderStates()
    {
        m_Renderers = GetComponentsInChildren<Renderer>(true);
        m_RendererEnabledStates = new bool[m_Renderers.Length];
        for (int i = 0; i < m_Renderers.Length; i++)
            m_RendererEnabledStates[i] = m_Renderers[i] != null && m_Renderers[i].enabled;

        m_Colliders = GetComponentsInChildren<Collider>(true);
        m_ColliderEnabledStates = new bool[m_Colliders.Length];
        for (int i = 0; i < m_Colliders.Length; i++)
            m_ColliderEnabledStates[i] = m_Colliders[i] != null && m_Colliders[i].enabled;
    }
}
