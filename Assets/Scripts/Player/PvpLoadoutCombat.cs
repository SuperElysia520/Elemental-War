using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>Server owns ammunition, reload completion, slot changes and flight-time hits. Owner predicts only presentation.</summary>
[RequireComponent(typeof(PvpWeaponRig), typeof(PvpCharacterProfile))]
public sealed class PvpLoadoutCombat : NetworkBehaviour
{
    private readonly NetworkVariable<byte> slot = new NetworkVariable<byte>();
    private readonly NetworkVariable<int> primaryAmmo = new NetworkVariable<int>();
    private readonly NetworkVariable<int> secondaryAmmo = new NetworkVariable<int>();
    private readonly NetworkVariable<int> primaryReserve = new NetworkVariable<int>();
    private readonly NetworkVariable<int> secondaryReserve = new NetworkVariable<int>();
    private readonly NetworkVariable<double> reloadAt = new NetworkVariable<double>();
    private readonly NetworkVariable<double> equipAt = new NetworkVariable<double>();
    private readonly NetworkVariable<bool> automatic = new NetworkVariable<bool>(true);
    private readonly NetworkVariable<int> acknowledgedSequence = new NetworkVariable<int>();
    private readonly NetworkVariable<bool> triggerHeld = new NetworkVariable<bool>(writePerm: NetworkVariableWritePermission.Owner);
    private PvpWeaponRig rig;
    private PvpFullBodyController body;
    private PvpPlayerCombat health;
    private PvpCharacterProfile profile;
    private PlayerWeapon legacyWeapon;
    private PvpPlayerCombat _subscribedHealth;
    private double nextServerShot;
    private double presentationReloadEnd;
    private float hipMagnitude, aimMagnitude;
    private float localHipMagnitude, localAimMagnitude;
    private Vector3 previousPosition, localPreviousPosition;
    private float nextLocalShot;
    private int sequence, serverSequence, burstIndex, localBurstIndex;
    private readonly Queue<int> predictedShots = new Queue<int>();
    private readonly List<Flight> flights = new List<Flight>();
    private readonly RaycastHit[] hits = new RaycastHit[64];
    private readonly Collider[] overlaps = new Collider[32];
    private readonly List<VisualFlight> visuals = new List<VisualFlight>();
    private readonly Stack<LineRenderer> _tracerPool = new Stack<LineRenderer>(32);
    private const int MaxPooledTracers = 48;
    private static Material tracerMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticTracerMaterial() => tracerMaterial = null;
    private const double ClientStateSafetyMargin = 0.03d;
    private const double ServerStateTolerance = 0.08d;
    private struct Flight { public Vector3 origin, direction, position; public float age, distance; public int bornFrame; public byte muzzleId; public PvpWeaponDefinition definition; }
    private struct VisualFlight
    {
        public Vector3 origin, direction, tip;
        public float age;
        public int bornFrame;
        public byte muzzleId;
        public bool terminalHit, predictImpact;
        public PvpWeaponDefinition definition;
        public LineRenderer line;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool validationForceRemote;
    private bool EffectiveIsOwner => IsOwner && !validationForceRemote;
    internal void SetValidationForceRemote(bool value) => validationForceRemote = value;
    internal void SimulateValidationShotRpc(byte weaponId, Vector3 origin, Vector3 direction)
        => HandleShotPresentation(weaponId, origin, direction);
    internal void SimulateValidationImpactRpc(Vector3 point, Vector3 normal)
        => HandleImpactPresentation(point, normal);
    internal Vector3 LastSpawnedTracerOrigin { get; private set; }
    internal Vector3 LastSpawnedTracerEnd { get; private set; }
    internal int RemoteShotPresentationCount { get; private set; }
    internal int LocalPredictedImpactCount { get; private set; }
    internal int TotalSpawnedTracerCount { get; private set; }
    internal int RemoteImpactEffectCount { get; private set; }
#else
    private bool EffectiveIsOwner => IsOwner;
#endif

    public int ActiveVisualTracerCount => visuals.Count;
    public byte ActiveSlot => slot.Value;
    public int CurrentAmmo
    {
        get
        {
            while (predictedShots.Count > 0 && predictedShots.Peek() <= acknowledgedSequence.Value) predictedShots.Dequeue();
            return Mathf.Max(0, (slot.Value == 0 ? primaryAmmo.Value : secondaryAmmo.Value) - (EffectiveIsOwner ? predictedShots.Count : 0));
        }
    }
    public int ReserveAmmo => slot.Value == 0 ? primaryReserve.Value : secondaryReserve.Value;
    private double Now => NetworkManager != null ? NetworkManager.ServerTime.Time : Time.timeAsDouble;
    public bool IsReloading => reloadAt.Value > Now;
    public bool IsSwitching => equipAt.Value > Now;
    private bool IsBusyForLocalFire
    {
        get
        {
            double skewGuard = EffectiveIsOwner && !IsServer ? ClientStateSafetyMargin : 0d;
            return (reloadAt.Value > 0d && reloadAt.Value + skewGuard > Now) ||
                   (equipAt.Value > 0d && equipAt.Value + skewGuard > Now);
        }
    }
    public PvpWeaponDefinition ActiveDefinition => PvpWeaponCatalog.Get(slot.Value == 0 ? profile.Loadout.Value.primaryWeaponId : (byte)1);
    public bool IsAutomatic => ActiveDefinition != null && (ActiveDefinition.selectiveFire ? automatic.Value : ActiveDefinition.automatic);
    public byte ActiveMuzzleId => profile != null ? WeaponLoadoutRules.MuzzleForSlot(profile.Loadout.Value, slot.Value) : (byte)0;
    public byte ActiveUnderbarrelId => profile != null ? WeaponLoadoutRules.UnderbarrelForSlot(profile.Loadout.Value, slot.Value) : (byte)0;

    public PvpWeaponDefinition GetSlotDefinition(byte targetSlot) =>
        PvpWeaponCatalog.Get(targetSlot == 0 ? (profile != null ? profile.Loadout.Value.primaryWeaponId : (byte)0) : (byte)1);

    public int GetSlotAmmo(byte targetSlot) =>
        targetSlot == slot.Value ? CurrentAmmo : Mathf.Max(0, targetSlot == 0 ? primaryAmmo.Value : secondaryAmmo.Value);

    public int GetSlotReserve(byte targetSlot) =>
        Mathf.Max(0, targetSlot == 0 ? primaryReserve.Value : secondaryReserve.Value);

    public byte GetSlotSightId(byte targetSlot) =>
        profile != null ? WeaponLoadoutRules.SightForSlot(profile.Loadout.Value, targetSlot) : (byte)0;

    public byte GetSlotMuzzleId(byte targetSlot) =>
        profile != null ? WeaponLoadoutRules.MuzzleForSlot(profile.Loadout.Value, targetSlot) : (byte)0;

    public byte GetSlotUnderbarrelId(byte targetSlot) =>
        profile != null ? WeaponLoadoutRules.UnderbarrelForSlot(profile.Loadout.Value, targetSlot) : (byte)0;

    private void Awake()
    {
        rig = GetComponent<PvpWeaponRig>(); body = GetComponent<PvpFullBodyController>();
        profile = GetComponent<PvpCharacterProfile>(); health = GetComponent<PvpPlayerCombat>();
        legacyWeapon = GetComponentInChildren<PlayerWeapon>(true);
    }
    /// <summary>在网络对象生成时绑定槽位与死亡网络变量回调并初始化弹药装填，由 NGO 运行时调用。</summary>
    public override void OnNetworkSpawn()
    {
        UnbindNetworkEvents();
        slot.OnValueChanged += SlotChanged;
        if (health != null)
        {
            _subscribedHealth = health;
            _subscribedHealth.IsDead.OnValueChanged += DeadChanged;
        }
        if (IsServer) Refill();
        previousPosition = localPreviousPosition = transform.position;
        if (ActiveDefinition != null) ResetLocalSpray(ActiveDefinition);
        ApplySlot();
        if (!IsServer && IsReloading)
        {
            var definition = ActiveDefinition;
            bool empty = CurrentAmmo == 0;
            BeginReloadPresentation(slot.Value, reloadAt.Value,
                empty ? definition.emptyReloadDuration : definition.reloadDuration, empty);
        }
    }

    /// <summary>在网络对象反生成时退订网络变量并清理残留弹道视觉对象，由 NGO 运行时调用。</summary>
    public override void OnNetworkDespawn()
    {
        ReleaseRuntimeLifecycleState();
    }

    /// <summary>在组件销毁时兜底退订网络变量并清理弹道视觉对象，由 Unity 生命周期在销毁阶段调用。</summary>
    public override void OnDestroy()
    {
        ReleaseRuntimeLifecycleState();
        DestroyPooledTracers();
        base.OnDestroy();
    }

    private void UnbindNetworkEvents()
    {
        slot.OnValueChanged -= SlotChanged;
        if (!ReferenceEquals(_subscribedHealth, null))
        {
            _subscribedHealth.IsDead.OnValueChanged -= DeadChanged;
            _subscribedHealth = null;
        }
    }

    private void ReleaseRuntimeLifecycleState()
    {
        UnbindNetworkEvents();
        for (int i = 0; i < visuals.Count; i++)
            ReleaseTracerLine(visuals[i].line);
        visuals.Clear();
        flights.Clear();
        presentationReloadEnd = 0;
    }

    private void DestroyPooledTracers()
    {
        while (_tracerPool.Count > 0)
        {
            LineRenderer pooled = _tracerPool.Pop();
            if (pooled != null)
                Destroy(pooled.gameObject);
        }
    }

    private LineRenderer AcquireTracerLine()
    {
        if (tracerMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            tracerMaterial = new Material(shader) { color = new Color(1f, 0.75f, 0.35f) };
        }
        while (_tracerPool.Count > 0)
        {
            LineRenderer reusable = _tracerPool.Pop();
            if (reusable != null)
            {
                reusable.gameObject.SetActive(true);
                return reusable;
            }
        }
        var created = new GameObject("PVP projectile trace").AddComponent<LineRenderer>();
        created.sharedMaterial = tracerMaterial;
        created.positionCount = 2;
        created.startWidth = 0.012f;
        created.endWidth = 0.003f;
        return created;
    }

    private void ReleaseTracerLine(LineRenderer line)
    {
        if (line == null) return;
        if (_tracerPool.Count >= MaxPooledTracers)
        {
            Destroy(line.gameObject);
            return;
        }
        line.gameObject.SetActive(false);
        _tracerPool.Push(line);
    }
    private void DeadChanged(bool before, bool dead)
    {
        rig.SetVisible(!dead);
        predictedShots.Clear();
        presentationReloadEnd = 0;
        rig.CancelReload();
        body.CancelActionAnimation();
        if (IsServer) { reloadAt.Value = 0; equipAt.Value = 0; if (!dead) Refill(); }
        if (!dead)
        {
            if (ActiveDefinition != null) ResetLocalSpray(ActiveDefinition);
            if (profile != null) profile.ApplyAppearance();
        }
    }
    private void Refill()
    {
        var primary = PvpWeaponCatalog.Get(profile.Loadout.Value.primaryWeaponId);
        var pistol = PvpWeaponCatalog.Get(1);
        if (primary == null || pistol == null) { Debug.LogError("[PVP] 武器资源未生成。"); return; }
        primaryAmmo.Value = primary.magazineCapacity; secondaryAmmo.Value = pistol.magazineCapacity;
        primaryReserve.Value = primary.reserveAmmo; secondaryReserve.Value = pistol.reserveAmmo;
        slot.Value = 0; reloadAt.Value = 0; equipAt.Value = Now + primary.equipDuration;
        automatic.Value = primary.automatic; nextServerShot = Now; ResetSpray(primary);
    }
    public void CancelLocalInput() { if (EffectiveIsOwner && IsSpawned) triggerHeld.Value = false; }
    public void SetTrigger(bool held, bool pressed, bool aiming, Vector3 direction)
    {
        if (EffectiveIsOwner && IsSpawned) triggerHeld.Value = held && CanFight() && !IsBusyForLocalFire;
        var definition = ActiveDefinition;
        if (!EffectiveIsOwner || !held || definition == null || IsBusyForLocalFire || !CanFight()) return;
        bool auto = definition.selectiveFire ? automatic.Value : definition.automatic;
        if (!auto && !pressed) return;
        if (CurrentAmmo <= 0) { if (ReserveAmmo > 0) RequestReload(); return; }
        if (Time.time < nextLocalShot) return;
        FinishElapsedReloadPresentation();
        nextLocalShot = Time.time + definition.ShotInterval;
        predictedShots.Enqueue(++sequence);

        Vector3 normalizedDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
        Vector3 eyePos = body.EyePosition;
        Vector3 muzzlePos = rig.Muzzle != null && Vector3.Distance(rig.Muzzle.position, eyePos) <= 1.5f
            ? rig.Muzzle.position
            : eyePos + normalizedDir * 0.4f;

        rig.PlayShot(true);
        body.PlayFireAnimation(aiming, definition.ShotInterval);
        body.AddShotRecoil(definition);

        if (!Application.isBatchMode)
        {
            Physics.SyncTransforms();
            Vector3 baseDirection = ResolveFireDirection(eyePos, muzzlePos, normalizedDir, definition.range);
            float spreadScale = aiming ? 1f : WeaponLoadoutRules.EffectiveHipSpreadMultiplier(ActiveUnderbarrelId, body == null || body.IsLaserEnabled);
            Vector3 predictedDirection = ApplySpray(
                baseDirection,
                aiming ? definition.aimSpray : definition.hipSpray,
                (aiming ? localAimMagnitude : localHipMagnitude) * spreadScale,
                localBurstIndex++);
            SpawnLocalShotVisualAndPrediction(definition, ActiveMuzzleId, eyePos, muzzlePos, predictedDirection);
        }
        FireServerRpc(sequence, normalizedDir, aiming);
    }
    public void RequestReload() { if (EffectiveIsOwner && CanFight() && !IsReloading && !IsSwitching) { rig?.CancelInspect(); ReloadServerRpc(); } }
    public void RequestSlot(byte value) { if (EffectiveIsOwner && value <= 1 && value != slot.Value && CanFight()) { rig?.CancelInspect(); SwitchServerRpc(value); } }
    public void RequestFireMode()
    {
        if (EffectiveIsOwner && ActiveDefinition != null && ActiveDefinition.selectiveFire && !IsReloading && !IsSwitching)
        {
            rig?.PlayToggleCue();
            FireModeServerRpc();
        }
    }

    [ServerRpc] private void FireModeServerRpc() { if (CanFight() && !IsReloading && ActiveDefinition.selectiveFire) automatic.Value = !automatic.Value; }
    [ServerRpc] private void SwitchServerRpc(byte value)
    {
        if (value > 1 || value == slot.Value || !CanFight() || IsSwitching) return;
        reloadAt.Value = 0; slot.Value = value;
        var definition = ActiveDefinition;
        equipAt.Value = Now + definition.equipDuration; nextServerShot = equipAt.Value;
        automatic.Value = definition.automatic; ResetSpray(definition);
    }
    private void SlotChanged(byte before, byte after)
    {
        predictedShots.Clear();
        presentationReloadEnd = 0;
        rig.CancelReload(); body.CancelActionAnimation();
        if (ActiveDefinition != null) ResetLocalSpray(ActiveDefinition);
        ApplySlot();
    }
    private void PlayRemoteFirePresentation(PvpWeaponDefinition definition)
    {
        rig.PlayShot(false);
        body.PlayFireAnimation(body.IsAiming, definition != null ? definition.ShotInterval : 0.12f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        RemoteShotPresentationCount++;
#endif
    }
    private void ApplySlot()
    {
        rig.SelectSlot(slot.Value);
        var definition = ActiveDefinition;
        SyncLegacyWeapon(definition);
        if (definition != null) body.PlayEquipAnimation(definition.equipDuration);
    }

    private void SyncLegacyWeapon(PvpWeaponDefinition definition)
    {
        if (legacyWeapon == null) return;
        legacyWeapon.bulletSpawnPoint = rig.Muzzle;
        if (definition == null) return;
        legacyWeapon.damage = definition.damage;
        legacyWeapon.range = definition.range;
        legacyWeapon.bulletInterval = definition.ShotInterval;
        legacyWeapon.magazineSize = definition.magazineCapacity;
        legacyWeapon.fallbackReloadDuration = definition.reloadDuration;
        legacyWeapon.singleShotSound = definition.fireClip;
        legacyWeapon.emptyReloadSound = definition.emptyReloadClip;
        legacyWeapon.partialReloadSound = definition.reloadClip;
    }
    [ServerRpc] private void ReloadServerRpc()
    {
        var definition = ActiveDefinition;
        if (definition == null || !CanFight() || IsReloading || IsSwitching) return;
        int ammo = slot.Value == 0 ? primaryAmmo.Value : secondaryAmmo.Value;
        int capacity = definition.magazineCapacity + (definition.keepChamberedRound && ammo > 0 ? 1 : 0);
        if (ammo >= capacity || ReserveAmmo <= 0) return;
        float duration = ammo == 0 ? definition.emptyReloadDuration : definition.reloadDuration;
        reloadAt.Value = Now + duration;
        ReloadClientRpc(slot.Value, reloadAt.Value, duration, ammo == 0);
    }
    [ClientRpc] private void ReloadClientRpc(byte reloadSlot, double completedAt, float duration, bool empty)
    {
        BeginReloadPresentation(reloadSlot, completedAt, duration, empty);
    }
    private void BeginReloadPresentation(byte reloadSlot, double completedAt, float duration, bool empty)
    {
        if (reloadSlot != slot.Value || health == null || health.IsDead.Value || completedAt <= Now) return;
        presentationReloadEnd = completedAt;
        float remaining = Mathf.Clamp((float)(completedAt - Now), 0.001f, duration);
        rig.BeginReload(duration, empty, duration - remaining);
        body.PlayReloadAnimation(duration, duration - remaining);
    }
    private void FinishElapsedReloadPresentation()
    {
        if (presentationReloadEnd <= 0 || Now < presentationReloadEnd) return;
        presentationReloadEnd = 0;
        rig.CancelReload();
        body.CancelActionAnimation();
    }
    [ServerRpc] private void FireServerRpc(int id, Vector3 requestedDirection, bool aimed)
    {
        var definition = ActiveDefinition;
        double now = Now;
        if (reloadAt.Value > 0 && now + ServerStateTolerance >= reloadAt.Value)
            CompleteReloadServer();
        int ammo = slot.Value == 0 ? primaryAmmo.Value : secondaryAmmo.Value;
        double interval = definition != null ? definition.ShotInterval : 1d;
        // Retain up to two intervals of credit and tolerate 30Hz NGO tick / internet jitter
        // without ever permitting sustained rounds-per-minute above the weapon definition.
        double scheduledAt = System.Math.Max(nextServerShot, now - interval * 2d);
        double jitterAllowance = System.Math.Max(0.065d, interval * 0.5d);
        bool serverBusy = reloadAt.Value > now + ServerStateTolerance || equipAt.Value > now + ServerStateTolerance;
        bool valid = id > serverSequence && definition != null && CanFight() && !serverBusy &&
                     now + jitterAllowance >= scheduledAt && ammo > 0 && Finite(requestedDirection) && requestedDirection.sqrMagnitude > 0.5f && requestedDirection.sqrMagnitude < 1.5f;
        serverSequence = Mathf.Max(serverSequence, id);
        acknowledgedSequence.Value = serverSequence;
        if (!valid) return;
        nextServerShot = scheduledAt + interval;
        if (slot.Value == 0) primaryAmmo.Value--; else secondaryAmmo.Value--;

        Physics.SyncTransforms();
        byte muzzleId = ActiveMuzzleId;
        float spreadScale = aimed ? 1f : WeaponLoadoutRules.EffectiveHipSpreadMultiplier(ActiveUnderbarrelId, body == null || body.IsLaserEnabled);
        Vector3 origin = rig.Muzzle != null ? rig.Muzzle.position : body.EyePosition;
        Vector3 baseDirection = ResolveFireDirection(body.EyePosition, origin, requestedDirection.normalized, definition.range);
        Vector3 direction = ApplySpray(baseDirection, aimed ? definition.aimSpray : definition.hipSpray, (aimed ? aimMagnitude : hipMagnitude) * spreadScale, burstIndex++);
        var shot = new Flight { origin = origin, direction = direction, position = origin, bornFrame = Time.frameCount, muzzleId = muzzleId, definition = definition };
        ShotClientRpc(definition.weaponId, muzzleId, origin, direction);
        if (HitBarrelObstruction(shot) || HitAtOrigin(shot)) return;

        // Immediately advance the server flight to account for initial frame + one-way network transit
        // so close/mid-range hits register on arrival without waiting 20-100ms across FixedUpdate ticks.
        ulong rttMs = !IsOwner && NetworkManager != null && NetworkManager.NetworkConfig?.NetworkTransport != null
            ? NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(OwnerClientId)
            : 0UL;
        float oneWaySeconds = !IsOwner ? (rttMs > 0 ? rttMs * 0.0005f : 0.035f) : 0f;
        float catchUp = IsOwner
            ? Mathf.Clamp(Mathf.Max(Time.deltaTime, 0.03f), 0.02f, 0.05f)
            : Mathf.Clamp(oneWaySeconds + Mathf.Max(Time.deltaTime, 0.02f), 0.04f, 0.095f);

        if (!AdvanceServerFlightSubsteps(ref shot, catchUp))
            flights.Add(shot);
    }
    [ClientRpc] private void ShotClientRpc(byte weaponId, byte muzzleId, Vector3 origin, Vector3 direction)
    {
        HandleShotPresentation(weaponId, muzzleId, origin, direction);
    }
    private void HandleShotPresentation(byte weaponId, Vector3 origin, Vector3 direction)
        => HandleShotPresentation(weaponId, ActiveMuzzleId, origin, direction);
    private void HandleShotPresentation(byte weaponId, byte muzzleId, Vector3 origin, Vector3 direction)
    {
        FinishElapsedReloadPresentation();
        // Local owner already spawned its visual tracer and muzzle/audio presentation at t=0ms in SetTrigger;
        // never spawn a second delayed ghost bullet when the server's ShotClientRpc echoes back over high RTT.
        if (EffectiveIsOwner) return;

        var definition = PvpWeaponCatalog.Get(weaponId);
        if (rig.ActiveWeaponId == weaponId)
            PlayRemoteFirePresentation(definition);
        if (Application.isBatchMode || definition == null) return;
        ResolveRemoteTracerRay(origin, direction, definition, out Vector3 visualOrigin, out Vector3 visualDirection);
        SpawnVisualTracer(definition, muzzleId, visualOrigin, visualDirection, false);
    }
    private void SpawnLocalShotVisualAndPrediction(PvpWeaponDefinition definition, byte muzzleId, Vector3 eyePos, Vector3 muzzlePos, Vector3 direction)
    {
        Vector3 normDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
        // Check barrel obstruction (eye -> muzzle) and point-blank overlap just like the server so close combat hits on frame 0.
        Vector3 toMuzzle = muzzlePos - eyePos;
        if (toMuzzle.sqrMagnitude > 0.0001f &&
            CastCombatSegment(eyePos, muzzlePos, definition.hitRadius, out RaycastHit barrelHit, out PvpPlayerCombat barrelVictim, out bool barrelHead))
        {
            TriggerLocalPredictedImpact(definition, barrelVictim, barrelHead, barrelHit.point, barrelHit.normal, normDir, 0f);
            SpawnVisualTracerClamped(definition, muzzleId, eyePos, normDir, barrelHit.point, true, false);
            return;
        }
        int overlapCount = Physics.OverlapSphereNonAlloc(muzzlePos, Mathf.Max(0.005f, definition.hitRadius), overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        if (TryResolvePointBlankOverlap(overlapCount, out PvpPlayerCombat overlapVictim, out bool overlapHead))
        {
            TriggerLocalPredictedImpact(definition, overlapVictim, overlapHead, muzzlePos, -normDir, normDir, 0f);
            return;
        }

        // Immediately evaluate ballistic trajectory across combat range (up to 0.14s = ~77m AR / ~112m Sniper)
        // so ground/wall decals and enemy hit/lethal-knockdown feedback trigger at t=0ms with zero lag.
        float velocity = WeaponLoadoutRules.EffectiveMuzzleVelocity(definition, muzzleId);
        if (TraceImmediateBallisticHit(muzzlePos, normDir, definition, muzzleId, 0.14f, out RaycastHit instantHit, out PvpPlayerCombat instantVictim, out bool instantHead, out float hitDistance, out float hitTime))
        {
            TriggerLocalPredictedImpact(definition, instantVictim, instantHead, instantHit.point, instantHit.normal, normDir, hitDistance);
            float initialAge = Mathf.Clamp(8f / Mathf.Max(1f, velocity), 0.010f, 0.032f);
            bool reachedInFirstFrame = hitTime <= initialAge;
            Vector3 initialEnd = reachedInFirstFrame ? instantHit.point : Position(muzzlePos, normDir, definition, muzzleId, initialAge);
            SpawnVisualTracerClamped(definition, muzzleId, muzzlePos, normDir, initialEnd, reachedInFirstFrame, false, initialAge);
            return;
        }

        SpawnVisualTracer(definition, muzzleId, muzzlePos, normDir, true);
    }
    private bool TraceImmediateBallisticHit(
        Vector3 origin,
        Vector3 direction,
        PvpWeaponDefinition definition,
        byte muzzleId,
        float maxTime,
        out RaycastHit hit,
        out PvpPlayerCombat victim,
        out bool head,
        out float hitDistance,
        out float hitTime)
    {
        hit = default;
        victim = null;
        head = false;
        hitDistance = 0f;
        hitTime = 0f;
        Vector3 prev = origin;
        float traveled = 0f;
        const int steps = 5;
        float dt = maxTime / steps;
        for (int s = 1; s <= steps; s++)
        {
            float t = dt * s;
            Vector3 next = Position(origin, direction, definition, muzzleId, t);
            float segLen = Vector3.Distance(prev, next);
            if (CastCombatSegment(prev, next, definition.hitRadius, out hit, out victim, out head))
            {
                hitDistance = traveled + hit.distance;
                hitTime = segLen > 0.0001f ? (t - dt) + dt * Mathf.Clamp01(hit.distance / segLen) : t;
                return true;
            }
            traveled += segLen;
            if (traveled >= definition.range) break;
            prev = next;
        }
        return false;
    }
    private void ResolveRemoteTracerRay(Vector3 serverOrigin, Vector3 serverDirection, PvpWeaponDefinition definition, out Vector3 visualOrigin, out Vector3 visualDirection)
    {
        visualOrigin = serverOrigin;
        visualDirection = serverDirection.sqrMagnitude > 0.0001f ? serverDirection.normalized : transform.forward;
        if (rig == null || rig.Muzzle == null) return;
        Vector3 muzzlePos = rig.Muzzle.position;
        // Anchor remote tracer to the observer's current interpolated muzzle so bullets never float behind running characters.
        if (Vector3.Distance(muzzlePos, serverOrigin) > 4f) return;
        visualOrigin = muzzlePos;
        float probeRange = Mathf.Min(definition != null ? definition.range : 60f, 35f);
        Vector3 targetPoint = serverOrigin + visualDirection * probeRange;
        int count = Physics.RaycastNonAlloc(serverOrigin, visualDirection, hits, probeRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var col = hits[i].collider;
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform) || hits[i].distance >= nearest) continue;
            nearest = hits[i].distance;
            targetPoint = hits[i].point;
        }
        Vector3 toTarget = targetPoint - visualOrigin;
        if (toTarget.sqrMagnitude > 0.25f)
            visualDirection = toTarget.normalized;
    }
    private void SpawnVisualTracer(PvpWeaponDefinition definition, byte muzzleId, Vector3 origin, Vector3 direction, bool predictImpact)
    {
        Vector3 normDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
        // Render an immediate visible streak leaving the barrel on frame 0 so shots never vanish before rendering.
        float velocity = WeaponLoadoutRules.EffectiveMuzzleVelocity(definition, muzzleId);
        float initialAge = Mathf.Clamp(8f / Mathf.Max(1f, velocity), 0.010f, 0.032f);
        Vector3 initialEnd = Position(origin, normDir, definition, muzzleId, initialAge);
        bool hitOnSpawn = CastCombatSegment(origin, initialEnd, definition.hitRadius, out RaycastHit hit, out PvpPlayerCombat victim, out bool head);
        if (hitOnSpawn)
        {
            initialEnd = hit.point;
            if (predictImpact)
                TriggerLocalPredictedImpact(definition, victim, head, hit.point, hit.normal, normDir, hit.distance);
        }
        SpawnVisualTracerClamped(definition, muzzleId, origin, normDir, initialEnd, hitOnSpawn, predictImpact && !hitOnSpawn, initialAge);
    }
    private void SpawnVisualTracerClamped(
        PvpWeaponDefinition definition,
        byte muzzleId,
        Vector3 origin,
        Vector3 direction,
        Vector3 initialTip,
        bool terminalHit,
        bool predictFutureImpact,
        float initialAge = 0.012f)
    {
        LineRenderer line = AcquireTracerLine();
        line.SetPosition(0, origin); line.SetPosition(1, initialTip);
        visuals.Add(new VisualFlight
        {
            origin = origin,
            direction = direction,
            tip = initialTip,
            age = initialAge,
            bornFrame = Time.frameCount,
            muzzleId = muzzleId,
            terminalHit = terminalHit,
            predictImpact = predictFutureImpact,
            definition = definition,
            line = line,
        });
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        LastSpawnedTracerOrigin = origin;
        LastSpawnedTracerEnd = initialTip;
        TotalSpawnedTracerCount++;
#endif
    }
    private bool CastCombatSegment(Vector3 from, Vector3 to, float radius, out RaycastHit bestHit, out PvpPlayerCombat victim, out bool head)
    {
        bestHit = default;
        victim = null;
        head = false;
        Vector3 step = to - from;
        float dist = step.magnitude;
        if (dist <= 0.0001f) return false;
        int count = Physics.SphereCastNonAlloc(from, Mathf.Max(0.001f, radius), step / dist, hits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        int nearest = -1;
        float nearestDistance = float.PositiveInfinity;
        for (int h = 0; h < count; h++)
        {
            var collider = hits[h].collider;
            if (collider == null || collider.transform == transform || collider.transform.IsChildOf(transform)) continue;
            if (collider.isTrigger && !collider.TryGetComponent(out PvpHeadHitbox _)) continue;
            if (hits[h].distance < nearestDistance) { nearest = h; nearestDistance = hits[h].distance; }
        }
        if (nearest < 0) return false;
        bestHit = hits[nearest];
        if (bestHit.collider.TryGetComponent(out PvpHeadHitbox directHead))
        {
            head = true;
            victim = directHead.Owner;
            return true;
        }
        if (!bestHit.collider.TryGetComponent(out victim))
            victim = bestHit.collider.GetComponentInParent<PvpPlayerCombat>();
        if (victim != null)
        {
            for (int h = 0; h < count; h++)
            {
                if (hits[h].collider != null && hits[h].collider.TryGetComponent(out PvpHeadHitbox headBox) && headBox.Owner == victim)
                {
                    head = true;
                    bestHit = hits[h];
                    break;
                }
            }
        }
        return true;
    }
    private void TriggerLocalPredictedImpact(
        PvpWeaponDefinition definition,
        PvpPlayerCombat victim,
        bool head,
        Vector3 hitPoint,
        Vector3 hitNormal,
        Vector3 direction,
        float distance)
    {
        if (Application.isBatchMode) return;
        if (victim != null)
        {
            if (CanFight() && victim != health && health != null &&
                health.Team != LobbyTeam.None && victim.Team != LobbyTeam.None &&
                victim.Team != health.Team && !victim.IsDead.Value)
            {
                float falloff = definition != null && definition.damageOverRange != null
                    ? definition.damageOverRange.Evaluate(Mathf.Clamp01(distance / Mathf.Max(1f, definition.range)))
                    : 1f;
                float predictedDamage = definition != null
                    ? definition.damage * Mathf.Max(0f, falloff) * (head ? definition.headDamageMultiplier : 1f)
                    : 0f;
                if (predictedDamage > 0f)
                {
                    victim.ShowPredictedHitFeedback(hitPoint, direction, head, predictedDamage);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    LocalPredictedImpactCount++;
#endif
                }
            }
            return;
        }
        PvpImpactEffects.Play(hitPoint, hitNormal, false);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        LocalPredictedImpactCount++;
#endif
    }
    private bool CanFight()
    {
        var lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        return health != null && !health.IsDead.Value && lobby != null && !lobby.IsPvpMatchOver;
    }
    private void CompleteReloadServer()
    {
        var definition = ActiveDefinition;
        if (definition != null)
        {
            int ammo = slot.Value == 0 ? primaryAmmo.Value : secondaryAmmo.Value;
            int capacity = definition.magazineCapacity + (definition.keepChamberedRound && ammo > 0 ? 1 : 0);
            int count = Mathf.Min(capacity - ammo, ReserveAmmo);
            if (slot.Value == 0) { primaryAmmo.Value += count; primaryReserve.Value -= count; }
            else { secondaryAmmo.Value += count; secondaryReserve.Value -= count; }
        }
        reloadAt.Value = 0;
    }
    private bool AdvanceServerFlightSubsteps(ref Flight shot, float totalDt)
    {
        float remaining = Mathf.Max(0f, totalDt);
        const float maxSubstep = 0.025f;
        while (remaining > 0.0001f)
        {
            float stepDt = Mathf.Min(remaining, maxSubstep);
            remaining -= stepDt;
            if (StepServerFlight(ref shot, stepDt))
                return true;
        }
        return false;
    }
    private bool StepServerFlight(ref Flight shot, float dt)
    {
        shot.age += dt;
        Vector3 end = Position(shot.origin, shot.direction, shot.definition, shot.muzzleId, shot.age);
        Vector3 step = end - shot.position;
        bool impacted = CastCombatSegment(shot.position, end, shot.definition.hitRadius, out RaycastHit hit, out PvpPlayerCombat victim, out bool head);
        if (impacted)
        {
            if (victim != null) Damage(victim, head, hit.point, shot, shot.distance + hit.distance);
            else ImpactClientRpc(hit.point, hit.normal);
        }
        shot.distance += step.magnitude;
        if (impacted || shot.age >= shot.definition.projectileLifetime || shot.distance >= shot.definition.range)
            return true;
        shot.position = end;
        return false;
    }
    private void Update()
    {
        if (!IsSpawned) return;
        FinishElapsedReloadPresentation();
        float dt = Mathf.Max(0.001f, Time.deltaTime);
        if (EffectiveIsOwner)
        {
            float localSpeed = Vector3.Distance(transform.position, localPreviousPosition) / dt;
            localPreviousPosition = transform.position;
            var localDef = ActiveDefinition;
            if (localDef != null)
            {
                UpdateSpray(localDef.hipSpray, ref localHipMagnitude, localSpeed);
                UpdateSpray(localDef.aimSpray, ref localAimMagnitude, localSpeed);
                if (!triggerHeld.Value && localSpeed <= 0.7f && localDef.hipSpray != null && localDef.hipSpray.passiveMultiplier < 1f)
                    localBurstIndex = Mathf.RoundToInt(Mathf.InverseLerp(localDef.hipSpray.passiveMultiplier, 1f, localHipMagnitude) * (localDef.hipSpray.points.Length - 1));
            }
        }
        if (IsServer)
        {
            float speed = Vector3.Distance(transform.position, previousPosition) / dt;
            previousPosition = transform.position;
            var d = ActiveDefinition;
            if (d != null)
            {
                UpdateSpray(d.hipSpray, ref hipMagnitude, speed);
                UpdateSpray(d.aimSpray, ref aimMagnitude, speed);
                if (!triggerHeld.Value && speed <= 0.7f && d.hipSpray != null && d.hipSpray.passiveMultiplier < 1f)
                    burstIndex = Mathf.RoundToInt(Mathf.InverseLerp(d.hipSpray.passiveMultiplier, 1f, hipMagnitude) * (d.hipSpray.points.Length - 1));
            }
            if (reloadAt.Value > 0 && Now >= reloadAt.Value)
                CompleteReloadServer();
            if (flights.Count > 0)
            {
                Physics.SyncTransforms();
                for (int i = flights.Count - 1; i >= 0; i--)
                {
                    var shot = flights[i];
                    if (shot.bornFrame == Time.frameCount) continue;
                    if (AdvanceServerFlightSubsteps(ref shot, Time.deltaTime))
                        flights.RemoveAt(i);
                    else
                        flights[i] = shot;
                }
            }
        }
        for (int i = visuals.Count - 1; i >= 0; i--)
        {
            var visual = visuals[i];
            // Keep the initial barrel-exit streak visible for all of frame 0 before advancing/cleaning up.
            if (visual.bornFrame == Time.frameCount) continue;
            if (visual.terminalHit)
            {
                ReleaseTracerLine(visual.line);
                visuals.RemoveAt(i);
                continue;
            }
            visual.age += Time.deltaTime;
            Vector3 point = Position(visual.origin, visual.direction, visual.definition, visual.muzzleId, visual.age);
            Vector3 prior = Position(visual.origin, visual.direction, visual.definition, visual.muzzleId, Mathf.Max(0f, visual.age - 0.014f));
            if (CastCombatSegment(visual.tip, point, visual.definition.hitRadius, out RaycastHit hit, out PvpPlayerCombat victim, out bool head))
            {
                point = hit.point;
                if (Vector3.Dot(point - visual.origin, point - prior) < 0f) prior = visual.tip;
                visual.line.SetPosition(0, prior);
                visual.line.SetPosition(1, point);
                visual.tip = point;
                visual.terminalHit = true;
                if (visual.predictImpact)
                {
                    TriggerLocalPredictedImpact(visual.definition, victim, head, hit.point, hit.normal, visual.direction, Vector3.Distance(visual.origin, hit.point));
                    visual.predictImpact = false;
                }
                visuals[i] = visual;
                continue;
            }
            if (visual.age >= visual.definition.projectileLifetime || Vector3.Distance(visual.origin, point) >= visual.definition.range)
            {
                ReleaseTracerLine(visual.line);
                visuals.RemoveAt(i);
                continue;
            }
            visual.tip = point;
            visual.line.SetPosition(0, prior);
            visual.line.SetPosition(1, point);
            visuals[i] = visual;
        }
    }
    private bool TryResolvePointBlankOverlap(int count, out PvpPlayerCombat victim, out bool head)
    {
        victim = null;
        head = false;
        bool hitAnySolid = false;
        for (int i = 0; i < count; i++)
        {
            var collider = overlaps[i];
            if (collider == null || collider.transform == transform || collider.transform.IsChildOf(transform)) continue;
            if (collider.isTrigger)
            {
                if (collider.TryGetComponent(out PvpHeadHitbox headBox) && headBox.Owner != null)
                {
                    victim = headBox.Owner;
                    head = true;
                    return true;
                }
                continue;
            }
            hitAnySolid = true;
            if (victim == null && !collider.TryGetComponent(out victim))
                victim = collider.GetComponentInParent<PvpPlayerCombat>();
        }
        return hitAnySolid || victim != null;
    }
    private bool HitAtOrigin(Flight shot)
    {
        int count = Physics.OverlapSphereNonAlloc(shot.origin, Mathf.Max(0.005f, shot.definition.hitRadius), overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        if (!TryResolvePointBlankOverlap(count, out PvpPlayerCombat victim, out bool head))
            return false;
        if (victim != null) Damage(victim, head, shot.origin, shot, 0);
        return true;
    }
    private Vector3 ResolveFireDirection(Vector3 eye, Vector3 muzzle, Vector3 requested, float range)
    {
        int count = Physics.RaycastNonAlloc(eye, requested, hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        Vector3 target = eye + requested * range;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider == null || hits[i].transform.IsChildOf(transform) || hits[i].distance >= nearest) continue;
            nearest = hits[i].distance; target = hits[i].point;
        }
        // All three Demo presets use FromMuzzleToCameraForward with convergence only beyond five metres.
        return nearest > 5f && !float.IsPositiveInfinity(nearest) ? (target - muzzle).normalized : requested;
    }
    private bool HitBarrelObstruction(Flight shot)
    {
        Vector3 eye = body.EyePosition;
        Vector3 offset = shot.origin - eye;
        if (offset.sqrMagnitude < 0.0001f) return false;
        if (!CastCombatSegment(eye, shot.origin, shot.definition.hitRadius, out var hit, out var victim, out bool head)) return false;
        if (victim != null) Damage(victim, head, hit.point, shot, 0);
        else ImpactClientRpc(hit.point, hit.normal);
        return true;
    }
    private void Damage(PvpPlayerCombat victim, bool head, Vector3 point, Flight shot, float distance)
    {
        float falloff = shot.definition.damageOverRange != null ? shot.definition.damageOverRange.Evaluate(Mathf.Clamp01(distance / shot.definition.range)) : 1;
        victim.ApplyProjectileDamage(health, shot.definition.damage * Mathf.Max(0, falloff) * (head ? shot.definition.headDamageMultiplier : 1f), head, point, shot.direction);
    }
    [ClientRpc] private void ImpactClientRpc(Vector3 point, Vector3 normal)
    {
        HandleImpactPresentation(point, normal);
    }
    private void HandleImpactPresentation(Vector3 point, Vector3 normal)
    {
        // Local owner already spawned the exact ground/wall bullet hole at t=0ms;
        // never spawn a second delayed decal when ImpactClientRpc returns over high RTT.
        if (Application.isBatchMode || EffectiveIsOwner) return;
        PvpImpactEffects.Play(point, normal, false);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        RemoteImpactEffectCount++;
#endif
    }
    private static Vector3 Position(Vector3 origin, Vector3 direction, PvpWeaponDefinition definition, byte muzzleId, float time)
    {
        float velocity = WeaponLoadoutRules.EffectiveMuzzleVelocity(definition, muzzleId);
        return PvpBallistics.GetPositionAtTime(origin, direction * velocity, time, definition.gravity, definition.drag);
    }
    private void ResetSpray(PvpWeaponDefinition definition)
    {
        burstIndex = 0;
        hipMagnitude = definition.hipSpray != null ? definition.hipSpray.passiveMultiplier : 0;
        aimMagnitude = definition.aimSpray != null ? definition.aimSpray.passiveMultiplier : 0;
    }
    private void ResetLocalSpray(PvpWeaponDefinition definition)
    {
        localBurstIndex = 0;
        localHipMagnitude = definition.hipSpray != null ? definition.hipSpray.passiveMultiplier : 0;
        localAimMagnitude = definition.aimSpray != null ? definition.aimSpray.passiveMultiplier : 0;
    }
    private void UpdateSpray(PvpSprayDefinition spray, ref float magnitude, float speed)
    {
        if (spray == null) return;
        if (triggerHeld.Value) magnitude = Mathf.MoveTowards(magnitude, 1f, Time.deltaTime / Mathf.Max(0.001f, spray.rampUpTime));
        else if (speed <= 0.7f) magnitude = Mathf.MoveTowards(magnitude, spray.passiveMultiplier, Time.deltaTime / Mathf.Max(0.001f, spray.recoveryTime));
    }
    private static Vector3 ApplySpray(Vector3 direction, PvpSprayDefinition spray, float magnitude, int index)
    {
        if (spray == null || spray.points == null || spray.points.Length == 0) return direction;
        Quaternion rotation = Quaternion.LookRotation(direction);
        return PvpBallistics.ApplySpray(direction, rotation * Vector3.right, rotation * Vector3.up, spray, index, magnitude);
    }
    private static bool Finite(Vector3 v) => !float.IsNaN(v.x) && !float.IsInfinity(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
}
