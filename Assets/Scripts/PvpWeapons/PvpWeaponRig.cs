using UnityEngine;

/// <summary>全身共享骨骼双槽机械武器挂架视图：协调主副武器模型切换、近裁剪防穿模、贴墙收枪、激光归零与声光表现。</summary>
public sealed class PvpWeaponRig : MonoBehaviour
{
    private static readonly RaycastHit[] _wallProbeHits = new RaycastHit[16];
    private readonly PvpWeaponSlotRack _rack = new PvpWeaponSlotRack();
    private readonly PvpWeaponSightClearanceSolver _clearance = new PvpWeaponSightClearanceSolver();
    private readonly PvpWeaponProceduralMotion _motion = new PvpWeaponProceduralMotion();
    private readonly PvpWeaponCueAndCasingPlayer _effects = new PvpWeaponCueAndCasingPlayer();
    private Transform _selectedSight, _laserOwnerRoot;
    private Camera _localLaserCamera;
    private Ray _fallbackAimRay;
    private float _reloadTime, _reloadLength;
    private bool _reloading, _isLocalLaserPending, _isLaserDesired;

    public PvpWeaponDefinition ActiveDefinition => _rack.ActiveDefinition;
    public byte ActiveWeaponId => ActiveDefinition != null ? ActiveDefinition.weaponId : (byte)0;
    public byte ActiveSightId => _rack.SightIds[_rack.Slot];
    public byte ActiveMuzzleId => _rack.MuzzleIds[_rack.Slot];
    public byte ActiveUnderbarrelId => _rack.UnderbarrelIds[_rack.Slot];
    public byte ActiveSlot => _rack.Slot;
    public PvpWeaponModel ActiveModel => _rack.ActiveModel;
    public Transform Muzzle => ActiveModel != null ? ActiveModel.EffectiveMuzzle : null;
    public bool IsInspecting => _motion.IsInspecting;
    public float SprintProgress => _motion.SprintProgress;
    public bool IsWallBlocked => _motion.IsWallFireBlocked;
    public float WallTuckProgress => _motion.WallTuckProgress;
    public Transform RightGrip => ActiveModel != null ? ActiveModel.rightGrip : null;
    public Transform LeftGrip => ActiveModel == null ? null : (_reloading && ActiveModel.reloadHandTarget != null ? ActiveModel.reloadHandTarget : ActiveModel.leftGrip);
    public Transform ReloadHandTarget => ActiveModel != null ? ActiveModel.reloadHandTarget : null;
    public Transform Sight => _selectedSight;
    public float SightEyeRelief => _rack.ResolveSightEyeRelief();
    public bool IsReloading => _reloading;
    public float ReloadProgress => _reloading ? Mathf.Clamp01(_reloadTime / Mathf.Max(0.01f, _reloadLength)) : 0f;
    public Vector3 LocalPositionOffset => _motion.LocalPositionOffset;
    public Quaternion LocalRotationOffset => _motion.LocalRotationOffset;
    public Vector3 CurrentLeanPosition => _motion.CurrentLeanPosition;
    public float CurrentLeanRoll => _motion.CurrentLeanRoll;
    public float LastAimClearanceDepth => _clearance.LastDepth;
    public float LastAimClearanceCorrection => _clearance.LastCorrection;

    /// <summary>在武器挂点对齐人眼后约束瞄具后端与近裁剪面的安全距离，由第一人称 IK 求解器调用。</summary>
    public void ConstrainAimPresentation(Vector3 eyePosition, Quaternion aimRotation, float nearClipPlane)
    {
        Vector3 shift = _clearance.Constrain(ActiveModel, ActiveSightId, _selectedSight, _motion.Ads, eyePosition, aimRotation, nearClipPlane);
        if (shift.sqrMagnitude <= 0f) return;
        ActiveModel.transform.position += shift;
        _motion.AddPositionOffset(ActiveModel.transform.parent.InverseTransformVector(shift));
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal bool SetValidationSight(byte sightId)
    {
        if (ActiveDefinition == null || ActiveDefinition.GetSight(sightId)?.sightId != sightId || ActiveModel == null) return false;
        _rack.SightIds[_rack.Slot] = sightId;
        _selectedSight = ActiveModel.SelectSight(sightId);
        _clearance.Invalidate();
        return _selectedSight != null;
    }
#endif

    /// <summary>按主武器与瞄具编号快捷装配双槽武器模型，供测试探针与预设装配调用。</summary>
    public void Configure(byte primaryWeaponId, byte primarySightId, byte sidearmSightId, Transform weaponMount) =>
        Configure(new PvpLoadoutData { primaryWeaponId = primaryWeaponId, primarySightId = primarySightId, sidearmSightId = sidearmSightId }, weaponMount);

    /// <summary>按完整配装数据实例化主副武器模型、挂载配件并初始化音效与弹壳池，由角色初始化调用。</summary>
    public void Configure(PvpLoadoutData loadout, Transform weaponMount)
    {
        _rack.Load(loadout.Sanitized(), weaponMount != null ? weaponMount : transform);
        _effects.EnsureAudio(gameObject);
        _effects.RebuildCasingPool(_rack.Models[0], _rack.Models[1]);
        _clearance.Invalidate();
        SelectSlot(0);
    }

    /// <summary>切换到主武器（0）或副武器（1）槽位并重置程序化姿态与拔枪表现，由战斗组件调用。</summary>
    public void SelectSlot(byte slotIndex)
    {
        CancelReload();
        _isLocalLaserPending = false;
        _motion.ResetSlotState();
        _clearance.Invalidate();
        _selectedSight = _rack.ActivateSlot(slotIndex);
        _effects.PlayEquipEffects(ActiveModel, ActiveDefinition);
    }

    /// <summary>探测视线前方固体环境墙面距离并推进 Demo 贴墙自动收枪状态，由全身控制器每帧调用。</summary>
    public void SampleWallAvoidance(Ray aimRay, Transform ownerRoot, float deltaTime)
    {
        _fallbackAimRay = aimRay;
        float wallDist = ProbeEnvironmentWallDistance(aimRay, ownerRoot);
        _motion.StepWallAvoidance(ActiveWeaponId, ActiveMuzzleId, wallDist, deltaTime);
    }

    /// <summary>触发当前武器的检视翻转动作，由本地玩家按检视键时调用。</summary>
    public void StartInspect() { if (!_reloading && ActiveModel != null) _motion.StartInspect(); }
    /// <summary>立即中断检视翻转动作，由开火、换弹或切换武器时调用。</summary>
    public void CancelInspect() => _motion.CancelInspect();
    /// <summary>刷新远端第三人称下挂激光指示器射线可见性与导轨直射落点，由全身控制器调用。</summary>
    public void TickLaser(bool laserEnabled, Transform ownerRoot)
    {
        if (ActiveModel != null)
            ActiveModel.UpdateLaserBeam(_rack.Visible && !_reloading && laserEnabled && _motion.Ads < 0.85f, 45f, ownerRoot);
    }
    /// <summary>登记本地第一人称激光刷新请求，待双手 IK 与主相机位姿结算后在 LateUpdate 归零至准心。</summary>
    public void ScheduleLocalLaser(bool isLaserEnabled, Camera viewCamera, Transform ownerRoot)
    {
        _isLaserDesired = isLaserEnabled;
        _localLaserCamera = viewCamera;
        _laserOwnerRoot = ownerRoot;
        _isLocalLaserPending = true;
    }
    /// <summary>切换武器模型整体显隐状态（如死亡隐藏、复活恢复），由战斗与全身控制组件调用。</summary>
    public void SetVisible(bool isVisible) => _rack.SetVisible(isVisible);
    /// <summary>设置是否为本地观察者以切换 2D/3D 枪声空间混合，由出生与开火逻辑调用。</summary>
    public void SetLocalOwner(bool isLocalOwner) => _effects.SetLocalOwner(gameObject, isLocalOwner);
    /// <summary>切换主副武器模型层级至本地第一人称 Overlay 专属层或世界层，由全身控制器在出生、死亡和复活时调用。</summary>
    public void SetFirstPersonOverlay(bool isFirstPersonOverlay) => _rack.SetFirstPersonOverlay(isFirstPersonOverlay);

    private void FixedUpdate() { if (ActiveModel != null && ActiveDefinition != null) _motion.TickFixedDecay(ActiveDefinition, Time.fixedDeltaTime); }

    private void LateUpdate()
    {
        if (!_isLocalLaserPending) return;
        _isLocalLaserPending = false;
        if (ActiveModel == null) return;
        bool isLaserVisible = _rack.Visible && !_reloading && _isLaserDesired && _motion.Ads < 0.85f;
        Ray aimRay = _localLaserCamera != null
            ? new Ray(_localLaserCamera.transform.position, _localLaserCamera.transform.forward)
            : _fallbackAimRay;
        ActiveModel.UpdateLaserBeam(PvpLaserBeamRequest.AimZeroed(isLaserVisible, aimRay, _motion.LaserConvergenceWeight, _laserOwnerRoot));
    }

    /// <summary>叠加起跳瞬间的枪械惯性下沉冲击，由全身移动控制器在起跳帧调用。</summary>
    public void PlayJump() { if (ActiveDefinition != null) _motion.ApplyMotionImpulse(ActiveDefinition.motion, ActiveDefinition.motion.jumpKickPosition, ActiveDefinition.motion.jumpKickRotation, Time.fixedDeltaTime); }

    /// <summary>按落地垂直冲击强度叠加枪械下顿震动，由全身移动控制器在着地帧调用。</summary>
    public void PlayLand(float impact)
    {
        if (ActiveDefinition == null) return;
        float scale = Mathf.Clamp(impact, 0.35f, 1.35f);
        _motion.ApplyMotionImpulse(ActiveDefinition.motion, ActiveDefinition.motion.landKickPosition * scale, ActiveDefinition.motion.landKickRotation * scale, Time.fixedDeltaTime);
    }

    /// <summary>每帧推进程序化摇曳后坐力、写入武器局部姿态并驱动换弹与弹壳，由全身控制器调用。</summary>
    public void TickPresentation(float deltaTime, float aimProgress, Vector2 lookDelta, float moveSpeed, bool sprint, bool grounded, float lean = 0f, float crouch = 0f)
    {
        if (ActiveModel == null || ActiveDefinition == null || deltaTime <= 0f) return;
        float clampedDt = Mathf.Min(deltaTime, 0.1f);
        _motion.TickFrame(ActiveDefinition, clampedDt, aimProgress, lookDelta, moveSpeed, sprint, grounded, _reloading, lean, crouch);
        Vector3 pivot = ActiveModel.proceduralPivot;
        Quaternion totalRot = Quaternion.Euler(ActiveModel.neutralEuler + ActiveModel.aimEuler * _motion.Ads) * _motion.LocalRotationOffset;
        ActiveModel.transform.localPosition = ActiveModel.neutralPosition + _motion.LocalPositionOffset + pivot - totalRot * pivot;
        ActiveModel.transform.localRotation = totalRot;
        if (_reloading && (_reloadTime += clampedDt) >= _reloadLength) CancelReload();
        _effects.Tick(clampedDt, Time.time);
    }

    /// <summary>触发单次开火后坐力、枪口焰、消音/常规枪声与抛壳表现，由战斗组件开火时调用。</summary>
    public void PlayShot(bool localOwner)
    {
        if (ActiveModel == null || ActiveDefinition == null) return;
        CancelInspect(); SetLocalOwner(localOwner);
        _motion.ApplyShotKick(ActiveDefinition, WeaponLoadoutRules.EffectiveRecoilMultiplier(ActiveMuzzleId), Time.fixedDeltaTime);
        _effects.PlayShotEffects(gameObject, ActiveModel, ActiveDefinition, ActiveMuzzleId, ActiveSlot);
    }

    /// <summary>播放快慢机或激光战术开关提示音，由武器战斗组件切换模式时调用。</summary>
    public void PlayToggleCue() => _effects.PlayToggleCue(gameObject, ActiveDefinition);
    /// <summary>启动常规战术换弹表现，供外部默认非空仓换弹调用。</summary>
    public void BeginReload(float duration) => BeginReload(duration, false, 0f);
    /// <summary>按是否空仓启动换弹动画与音效，由武器战斗组件调用。</summary>
    public void BeginReload(float duration, bool empty) => BeginReload(duration, empty, 0f);
    /// <summary>按总时长、空仓标志与已流逝进度启动换弹机械动画及卡点音效，支持中途同步对齐。</summary>
    public void BeginReload(float duration, bool empty, float elapsedTime)
    {
        if (ActiveModel == null || ActiveDefinition == null) return;
        _reloading = true; _reloadLength = Mathf.Max(0.1f, duration); _reloadTime = Mathf.Clamp(elapsedTime, 0f, _reloadLength);
        _effects.PlayReloadEffects(gameObject, ActiveModel, ActiveDefinition, _reloadLength, _reloadTime, empty);
    }
    /// <summary>中止当前换弹状态并复位枪械机械骨骼动画，由切枪、死亡或换弹完成时调用。</summary>
    public void CancelReload() { _reloading = false; _effects.StopReloadEffects(ActiveModel); }

    private float ProbeEnvironmentWallDistance(Ray aimRay, Transform ownerRoot)
    {
        int count = Physics.RaycastNonAlloc(aimRay.origin, aimRay.direction, _wallProbeHits, PvpWallAvoidanceLogic.MAX_WALL_PROBE_DISTANCE, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider col = _wallProbeHits[i].collider;
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (ownerRoot != null && (col.transform == ownerRoot || col.transform.IsChildOf(ownerRoot))) continue;
            if (col.TryGetComponent(out PvpPlayerCombat _) || col.GetComponentInParent<PvpPlayerCombat>() != null) continue;
            if (_wallProbeHits[i].distance < nearest) nearest = _wallProbeHits[i].distance;
        }
        return nearest;
    }

    private void OnDestroy() { _isLocalLaserPending = false; _rack.Clear(); _effects.Dispose(); }
}
