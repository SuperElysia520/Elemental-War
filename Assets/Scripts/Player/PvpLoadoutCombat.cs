using System;
using Unity.Netcode;
using UnityEngine;

/// <summary>双武器配装权威战斗网络组件：服务端掌管弹药、换弹、切枪与弹道伤害，客户端驱动预测曳光与反馈。</summary>
[RequireComponent(typeof(PvpWeaponRig), typeof(PvpCharacterProfile))]
public sealed class PvpLoadoutCombat : NetworkBehaviour
{
    private const double CLIENT_STATE_SAFETY_MARGIN = 0.03d, SERVER_STATE_TOLERANCE = 0.08d;
    private readonly NetworkVariable<byte> slot = new NetworkVariable<byte>();
    private readonly NetworkVariable<int> primaryAmmo = new NetworkVariable<int>(), secondaryAmmo = new NetworkVariable<int>();
    private readonly NetworkVariable<int> primaryReserve = new NetworkVariable<int>(), secondaryReserve = new NetworkVariable<int>();
    private readonly NetworkVariable<double> reloadAt = new NetworkVariable<double>(), equipAt = new NetworkVariable<double>();
    private readonly NetworkVariable<bool> automatic = new NetworkVariable<bool>(true);
    private readonly NetworkVariable<int> acknowledgedSequence = new NetworkVariable<int>();
    private readonly NetworkVariable<bool> triggerHeld = new NetworkVariable<bool>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly PvpLoadoutPresentationCoordinator _rt = new PvpLoadoutPresentationCoordinator();
    private Action<Vector3, Vector3> _envImpactCallback;
    private PvpPlayerCombat _subscribedHealth;
    private bool _validationForceRemote, _infiniteReserve;

    private bool EffectiveIsOwner => IsOwner && !_validationForceRemote;
    private double Now => NetworkManager != null ? NetworkManager.ServerTime.Time : Time.timeAsDouble;
    public int ActiveVisualTracerCount => _rt.TracerView.ActiveTracerCount;
    public byte ActiveSlot => slot.Value;
    public int CurrentAmmo => _rt.ComputeCurrentAmmo(slot.Value, primaryAmmo.Value, secondaryAmmo.Value, acknowledgedSequence.Value, EffectiveIsOwner);
    public int ReserveAmmo => slot.Value == 0 ? primaryReserve.Value : secondaryReserve.Value;
    public bool IsReloading => reloadAt.Value > Now;
    public bool IsSwitching => equipAt.Value > Now;
    public PvpWeaponDefinition ActiveDefinition => PvpWeaponCatalog.Get(_rt.ResolveSlotWeaponId(slot.Value));
    public bool IsAutomatic => ActiveDefinition != null && (ActiveDefinition.selectiveFire ? automatic.Value : ActiveDefinition.automatic);
    public byte ActiveMuzzleId => GetSlotMuzzleId(slot.Value);
    public byte ActiveUnderbarrelId => GetSlotUnderbarrelId(slot.Value);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal int RemoteShotPresentationCount => _rt.RemoteShotPresentationCount;
    internal Vector3 LastSpawnedTracerOrigin => _rt.TracerView.LastSpawnedTracerOrigin;
    internal Vector3 LastSpawnedTracerEnd => _rt.TracerView.LastSpawnedTracerEnd;
    internal int LocalPredictedImpactCount => _rt.TracerView.LocalPredictedImpactCount;
    internal int TotalSpawnedTracerCount => _rt.TracerView.TotalSpawnedTracerCount;
    internal int RemoteImpactEffectCount => _rt.TracerView.RemoteImpactEffectCount;
    internal void SetValidationForceRemote(bool value) => _validationForceRemote = value;
    internal void SimulateValidationShotRpc(byte weaponId, Vector3 origin, Vector3 direction) => _rt.HandleRemoteShot(transform, EffectiveIsOwner, weaponId, ActiveMuzzleId, origin, direction, Now);
    internal void SimulateValidationImpactRpc(Vector3 point, Vector3 normal) => HandleImpactPresentation(point, normal);
#endif

    /// <summary>配置单机靶场远端假人禁射标记与本地玩家无限备弹开关，由靶场组合根在生成角色时调用。</summary>
    public void ConfigureTrainingRules(bool isAutonomousBot, bool infiniteReserve) { _validationForceRemote = isAutonomousBot; _infiniteReserve = infiniteReserve; }
    /// <summary>在单机靶场服务端切换配装后重新装填新武器弹匣与备弹并刷新当前槽位表现，由靶场整备台调用。</summary>
    public void ReapplyServerLoadout(byte preferredSlot) { if (!IsServer) return; Refill(); if (preferredSlot <= 1 && preferredSlot != slot.Value) slot.Value = preferredSlot; else _rt.OnSlotChanged(slot.Value, ActiveDefinition, transform.position); }
    /// <summary>查询指定槽位（0 主武器 / 1 副武器）对应的武器配置资产，供战术 HUD 调用。</summary>
    public PvpWeaponDefinition GetSlotDefinition(byte targetSlot) => PvpWeaponCatalog.Get(_rt.ResolveSlotWeaponId(targetSlot));
    /// <summary>查询指定槽位当前弹匣余弹数，供战术 HUD 双卡显示调用。</summary>
    public int GetSlotAmmo(byte targetSlot) => _rt.ResolveSlotAmmo(targetSlot, slot.Value, CurrentAmmo, primaryAmmo.Value, secondaryAmmo.Value);
    /// <summary>查询指定槽位当前备弹数，供战术 HUD 双卡显示调用。</summary>
    public int GetSlotReserve(byte targetSlot) => Mathf.Max(0, targetSlot == 0 ? primaryReserve.Value : secondaryReserve.Value);
    /// <summary>查询指定槽位装配的瞄具编号，供战术 HUD 调用。</summary>
    public byte GetSlotSightId(byte targetSlot) => _rt.Profile != null ? WeaponLoadoutRules.SightForSlot(_rt.Profile.Loadout.Value, targetSlot) : (byte)0;
    /// <summary>查询指定槽位装配的枪口配件编号，供战术 HUD 调用。</summary>
    public byte GetSlotMuzzleId(byte targetSlot) => _rt.Profile != null ? WeaponLoadoutRules.MuzzleForSlot(_rt.Profile.Loadout.Value, targetSlot) : (byte)0;
    /// <summary>查询指定槽位装配的下挂配件编号，供战术 HUD 调用。</summary>
    public byte GetSlotUnderbarrelId(byte targetSlot) => _rt.Profile != null ? WeaponLoadoutRules.UnderbarrelForSlot(_rt.Profile.Loadout.Value, targetSlot) : (byte)0;

    private void Awake() { _rt.InitializeComponents(gameObject); _envImpactCallback = BroadcastEnvironmentImpact; }
    /// <summary>在网络对象生成时绑定槽位与死亡网络变量回调并初始化弹药装填，由 NGO 运行时调用。</summary>
    public override void OnNetworkSpawn()
    {
        UnbindNetworkEvents();
        slot.OnValueChanged += SlotChanged;
        if (_rt.Health != null) { _subscribedHealth = _rt.Health; _subscribedHealth.IsDead.OnValueChanged += DeadChanged; }
        if (IsServer) Refill();
        _rt.ServerSpray.SetPositionBaseline(transform.position); _rt.LocalSpray.SetPositionBaseline(transform.position);
        if (ActiveDefinition != null) _rt.LocalSpray.Reset(ActiveDefinition, transform.position);
        _rt.ApplySlot(slot.Value, ActiveDefinition);
        if (!IsServer && IsReloading && ActiveDefinition != null)
            _rt.BeginReload(slot.Value, slot.Value, reloadAt.Value, Now, CurrentAmmo == 0 ? ActiveDefinition.emptyReloadDuration : ActiveDefinition.reloadDuration, CurrentAmmo == 0);
    }
    /// <summary>在网络对象反生成时退订网络变量并回收运行中曳光对象，由 NGO 运行时调用。</summary>
    public override void OnNetworkDespawn() { UnbindNetworkEvents(); _rt.ClearRuntimeState(); }
    /// <summary>在组件销毁时兜底退订网络变量并销毁全部池化曳光对象，由 Unity 生命周期调用。</summary>
    public override void OnDestroy() { UnbindNetworkEvents(); _rt.ClearRuntimeState(); _rt.TracerView.Dispose(); base.OnDestroy(); }
    /// <summary>释放本地扳机按住网络标志，由全身控制器在失焦或冻结控制时调用。</summary>
    public void CancelLocalInput() { if (EffectiveIsOwner && IsSpawned) triggerHeld.Value = false; }

    /// <summary>本地玩家每帧提交扳机输入、执行预测后坐力/曳光命中并发射权威 ServerRpc（贴墙超偏角时自动禁射）。</summary>
    public void SetTrigger(bool held, bool pressed, bool aiming, Vector3 direction)
    {
        bool busy = IsBusyForLocalFire();
        if (EffectiveIsOwner && IsSpawned) triggerHeld.Value = held && CanFightNow() && !busy;
        PvpWeaponDefinition def = ActiveDefinition;
        if (!EffectiveIsOwner || !held || def == null || busy || !CanFightNow()) return;
        if (!(def.selectiveFire ? automatic.Value : def.automatic) && !pressed) return;
        if (CurrentAmmo <= 0) { if (ReserveAmmo > 0) RequestReload(); return; }
        if (_rt.TryExecuteLocalFire(this, def, aiming, direction, Now, out int seqId, out Vector3 normDir))
            FireServerRpc(seqId, normDir, aiming);
    }

    /// <summary>本地请求战术或空仓换弹，由全身输入或空仓扣扳机调用。</summary>
    public void RequestReload() { if (EffectiveIsOwner && CanFightNow() && !IsReloading && !IsSwitching) { _rt.Rig?.CancelInspect(); ReloadServerRpc(); } }
    /// <summary>本地请求切换主副武器槽位，由数字键或滚轮输入调用。</summary>
    public void RequestSlot(byte value) { if (EffectiveIsOwner && value <= 1 && value != slot.Value && CanFightNow()) { _rt.Rig?.CancelInspect(); SwitchServerRpc(value); } }
    /// <summary>本地请求切换单发/全自动快慢机，由 B/V 键输入调用。</summary>
    public void RequestFireMode() { if (EffectiveIsOwner && ActiveDefinition != null && ActiveDefinition.selectiveFire && !IsReloading && !IsSwitching) { _rt.Rig?.PlayToggleCue(); FireModeServerRpc(); } }

    [ServerRpc] private void FireModeServerRpc() { if (CanFightNow() && !IsReloading && ActiveDefinition != null && ActiveDefinition.selectiveFire) automatic.Value = !automatic.Value; }

    [ServerRpc]
    private void SwitchServerRpc(byte value)
    {
        if (value > 1 || value == slot.Value || !CanFightNow() || IsSwitching) return;
        reloadAt.Value = 0d; slot.Value = value;
        PvpWeaponDefinition def = ActiveDefinition;
        equipAt.Value = Now + def.equipDuration; _rt.Ballistics.ResetSchedule(equipAt.Value);
        automatic.Value = def.automatic; _rt.ServerSpray.Reset(def, transform.position);
    }

    [ServerRpc]
    private void ReloadServerRpc()
    {
        PvpWeaponDefinition def = ActiveDefinition;
        if (def == null || !CanFightNow() || IsReloading || IsSwitching) return;
        int ammo = slot.Value == 0 ? primaryAmmo.Value : secondaryAmmo.Value;
        int capacity = def.magazineCapacity + (def.keepChamberedRound && ammo > 0 ? 1 : 0);
        if (ammo >= capacity || ReserveAmmo <= 0) return;
        float duration = ammo == 0 ? def.emptyReloadDuration : def.reloadDuration;
        reloadAt.Value = Now + duration;
        ReloadClientRpc(slot.Value, reloadAt.Value, duration, ammo == 0);
    }

    [ClientRpc] private void ReloadClientRpc(byte reloadSlot, double completedAt, float duration, bool empty) => _rt.BeginReload(slot.Value, reloadSlot, completedAt, Now, duration, empty);

    [ServerRpc]
    private void FireServerRpc(int seqId, Vector3 requestedDirection, bool aimed)
    {
        PvpWeaponDefinition def = ActiveDefinition;
        double now = Now;
        if (reloadAt.Value > 0d && now + SERVER_STATE_TOLERANCE >= reloadAt.Value) CompleteReloadServer();
        int ammo = slot.Value == 0 ? primaryAmmo.Value : secondaryAmmo.Value;
        bool busy = reloadAt.Value > now + SERVER_STATE_TOLERANCE || equipAt.Value > now + SERVER_STATE_TOLERANCE;
        bool valid = _rt.Ballistics.ValidateShotRequest(seqId, now, def != null ? def.ShotInterval : 1d, def != null && CanFightNow(), busy, ammo, requestedDirection, out int ackSeq);
        acknowledgedSequence.Value = ackSeq;
        if (!valid) return;
        if (slot.Value == 0) primaryAmmo.Value--; else secondaryAmmo.Value--;
        BallisticShotTelemetryBus.PublishShotFired(_rt.Health, def.weaponId);

        Physics.SyncTransforms();
        byte muzzleId = ActiveMuzzleId;
        float spreadScale = aimed ? 1f : WeaponLoadoutRules.EffectiveHipSpreadMultiplier(ActiveUnderbarrelId, _rt.Body == null || _rt.Body.IsLaserEnabled);
        Vector3 muzzleOrigin = _rt.Rig.Muzzle != null ? _rt.Rig.Muzzle.position : _rt.Body.EyePosition;
        PvpResolvedShotRay shotRay = _rt.Ballistics.ResolveShotRay(transform, def, new Ray(_rt.Body.EyePosition, requestedDirection.normalized), muzzleOrigin);
        Vector3 shotDir = _rt.ServerSpray.SampleDirection(shotRay.Direction, def, aimed, spreadScale);
        ShotClientRpc(def.weaponId, muzzleId, muzzleOrigin, shotDir);
        _rt.Ballistics.LaunchServerFlight(transform, _rt.Health, _rt.Body.EyePosition, shotRay.Origin, shotDir, def, muzzleId, PvpLoadoutPresentationCoordinator.ComputeCatchUpSeconds(IsOwner, NetworkManager, OwnerClientId), _envImpactCallback);
    }

    [ClientRpc] private void ShotClientRpc(byte weaponId, byte muzzleId, Vector3 origin, Vector3 direction) => _rt.HandleRemoteShot(transform, EffectiveIsOwner, weaponId, muzzleId, origin, direction, Now);
    [ClientRpc] private void ImpactClientRpc(Vector3 point, Vector3 normal) => HandleImpactPresentation(point, normal);
    private void BroadcastEnvironmentImpact(Vector3 point, Vector3 normal) => ImpactClientRpc(point, normal);
    private void HandleImpactPresentation(Vector3 point, Vector3 normal) { if (!Application.isBatchMode && !EffectiveIsOwner) _rt.TracerView.HandleRemoteEnvironmentImpact(point, normal); }

    private void Update()
    {
        if (!IsSpawned) return;
        _rt.FinishElapsedReload(Now);
        float deltaTime = Mathf.Max(0.001f, Time.deltaTime);
        if (EffectiveIsOwner) _rt.TickLocalSpray(ActiveDefinition, transform.position, triggerHeld.Value, deltaTime);
        if (IsServer)
        {
            _rt.TickServerSpray(ActiveDefinition, transform.position, triggerHeld.Value, deltaTime);
            if (reloadAt.Value > 0d && Now >= reloadAt.Value) CompleteReloadServer();
            _rt.Ballistics.TickFlights(transform, _rt.Health, Time.deltaTime, _envImpactCallback);
        }
        _rt.TracerView.TickVisuals(transform, _rt.Health, CanFightNow(), _rt.Ballistics, Time.deltaTime);
    }

    internal bool CanFightNow() => _rt.Health != null && !_rt.Health.IsDead.Value && LobbyManager.Instance != null && LobbyManager.Instance.CurrentLobby != null && !LobbyManager.Instance.CurrentLobby.IsPvpMatchOver;

    private void CompleteReloadServer()
    {
        PvpWeaponDefinition def = ActiveDefinition;
        if (def != null)
        {
            int ammo = slot.Value == 0 ? primaryAmmo.Value : secondaryAmmo.Value;
            int count = Mathf.Min(def.magazineCapacity + (def.keepChamberedRound && ammo > 0 ? 1 : 0) - ammo, ReserveAmmo);
            if (slot.Value == 0) { primaryAmmo.Value += count; primaryReserve.Value = _infiniteReserve ? def.reserveAmmo : primaryReserve.Value - count; }
            else { secondaryAmmo.Value += count; secondaryReserve.Value = _infiniteReserve ? def.reserveAmmo : secondaryReserve.Value - count; }
        }
        reloadAt.Value = 0d;
    }

    private void Refill()
    {
        PvpWeaponDefinition primary = PvpWeaponCatalog.Get(_rt.ResolveSlotWeaponId(0)), pistol = PvpWeaponCatalog.Get(1);
        if (primary == null || pistol == null) { Debug.LogError("[PVP] 武器资源未生成。"); return; }
        primaryAmmo.Value = primary.magazineCapacity; secondaryAmmo.Value = pistol.magazineCapacity;
        primaryReserve.Value = primary.reserveAmmo; secondaryReserve.Value = pistol.reserveAmmo;
        slot.Value = 0; reloadAt.Value = 0d; equipAt.Value = Now + primary.equipDuration;
        automatic.Value = primary.automatic; _rt.Ballistics.ResetSchedule(Now); _rt.ServerSpray.Reset(primary, transform.position);
    }

    private void SlotChanged(byte before, byte after) => _rt.OnSlotChanged(slot.Value, ActiveDefinition, transform.position);
    private void DeadChanged(bool before, bool dead) { _rt.OnDeadChanged(dead, ActiveDefinition, transform.position); if (IsServer) { reloadAt.Value = 0d; equipAt.Value = 0d; if (!dead) Refill(); } }
    private void UnbindNetworkEvents() { slot.OnValueChanged -= SlotChanged; if (!ReferenceEquals(_subscribedHealth, null)) { _subscribedHealth.IsDead.OnValueChanged -= DeadChanged; _subscribedHealth = null; } }
    private bool IsBusyForLocalFire() { if (_rt.Rig != null && _rt.Rig.IsWallBlocked) return true; double skew = EffectiveIsOwner && !IsServer ? CLIENT_STATE_SAFETY_MARGIN : 0d; return (reloadAt.Value > 0d && reloadAt.Value + skew > Now) || (equipAt.Value > 0d && equipAt.Value + skew > Now); }
}
