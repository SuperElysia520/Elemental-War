using System.Collections.Generic;
using UnityEngine;

/// <summary>双武器槽位模型与配件挂载架，封装主副武器实例化、槽位显隐切换与出瞳距离查询。</summary>
internal sealed class PvpWeaponSlotRack
{
    internal readonly PvpWeaponModel[] Models = new PvpWeaponModel[2];
    internal readonly PvpWeaponDefinition[] Definitions = new PvpWeaponDefinition[2];
    internal readonly byte[] SightIds = new byte[2], MuzzleIds = new byte[2], UnderbarrelIds = new byte[2];
    internal byte Slot;
    internal bool Visible = true;

    public PvpWeaponModel ActiveModel => Models[Slot];
    public PvpWeaponDefinition ActiveDefinition => Definitions[Slot];

    public void Load(PvpLoadoutData loadout, Transform mount)
    {
        Clear();
        Definitions[0] = PvpWeaponCatalog.Get(loadout.primaryWeaponId == 2 ? (byte)2 : (byte)0);
        Definitions[1] = PvpWeaponCatalog.Get(1);
        SightIds[0] = loadout.primarySightId;
        SightIds[1] = loadout.sidearmSightId == 3 ? (byte)3 : (byte)0;
        MuzzleIds[0] = WeaponLoadoutRules.PrimaryMuzzle(loadout);
        MuzzleIds[1] = WeaponLoadoutRules.SidearmMuzzle(loadout);
        UnderbarrelIds[0] = WeaponLoadoutRules.PrimaryUnderbarrel(loadout);
        UnderbarrelIds[1] = WeaponLoadoutRules.SidearmUnderbarrel(loadout);
        for (int i = 0; i < Models.Length; i++)
        {
            if (Definitions[i] == null || Definitions[i].modelPrefab == null) continue;
            Object.Instantiate(Definitions[i].modelPrefab, mount, false).TryGetComponent(out Models[i]);
            PvpSightDefinition sight = Definitions[i].GetSight(SightIds[i]);
            SightIds[i] = sight != null ? sight.sightId : (byte)0;
            if (Models[i] != null) Models[i].SelectAttachments(SightIds[i], MuzzleIds[i], UnderbarrelIds[i]);
        }
    }

    public Transform ActivateSlot(byte slotIndex)
    {
        Slot = slotIndex == 1 ? (byte)1 : (byte)0;
        for (int i = 0; i < Models.Length; i++)
        {
            if (Models[i] == null) continue;
            bool show = Visible && i == Slot;
            if (!show) Models[i].SetLaserVisible(false);
            Models[i].gameObject.SetActive(show);
        }
        return ActiveModel != null ? ActiveModel.SelectAttachments(SightIds[Slot], MuzzleIds[Slot], UnderbarrelIds[Slot]) : null;
    }

    public void SetVisible(bool isVisible)
    {
        Visible = isVisible;
        for (int i = 0; i < Models.Length; i++)
            if (Models[i] != null) Models[i].gameObject.SetActive(isVisible && i == Slot);
    }

    public float ResolveSightEyeRelief()
    {
        if (ActiveModel == null || ActiveModel.sights == null) return 0.12f;
        for (int i = 0; i < ActiveModel.sights.Length; i++)
            if (ActiveModel.sights[i].sightId == SightIds[Slot]) return Mathf.Max(0.12f, ActiveModel.sights[i].eyeRelief);
        return 0.12f;
    }

    public void Clear()
    {
        for (int i = 0; i < Models.Length; i++)
        {
            if (Models[i] != null) { Models[i].gameObject.SetActive(false); Object.Destroy(Models[i].gameObject); }
            Models[i] = null;
        }
    }
}

/// <summary>第一人称开镜瞄具近裁剪面防穿模解算器：测量瞄具后端顶点深度并在贴近近平面时沿视线前推枪身。</summary>
internal sealed class PvpWeaponSightClearanceSolver
{
    private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>(8);
    private PvpWeaponModel _cachedModel;
    private Vector3[] _nearEyePoints;
    private byte _cachedSightId;
    private bool _initialized;

    public float LastDepth { get; private set; } = float.PositiveInfinity;
    public float LastCorrection { get; private set; }
    public void Invalidate() => _initialized = false;

    public Vector3 Constrain(PvpWeaponModel model, byte sightId, Transform selectedSight, float ads, Vector3 eyePos, Quaternion aimRot, float nearClip)
    {
        LastDepth = float.PositiveInfinity; LastCorrection = 0f;
        if (model == null || ads <= 0.5f) return Vector3.zero;
        RefreshCacheIfNeeded(model, sightId);
        Vector3 forward = aimRot * Vector3.forward;
        float nearest = MeasureNearestDepth(model, sightId, selectedSight, eyePos, forward);
        if (float.IsPositiveInfinity(nearest)) return Vector3.zero;
        float correction = Mathf.Max(0f, Mathf.Max(0.001f, nearClip) + 0.01f - nearest) * Mathf.SmoothStep(0f, 1f, (ads - 0.5f) * 2f);
        LastDepth = nearest + correction; LastCorrection = correction;
        return correction > 0f ? forward * correction : Vector3.zero;
    }

    private void RefreshCacheIfNeeded(PvpWeaponModel model, byte sightId)
    {
        if (_initialized && _cachedModel == model && _cachedSightId == sightId) return;
        _initialized = true; _cachedModel = model; _cachedSightId = sightId;
        _renderers.Clear(); _nearEyePoints = null;
        if (model.sights == null) return;
        for (int i = 0; i < model.sights.Length; i++)
        {
            if (model.sights[i].sightId != sightId || model.sights[i].visual == null) continue;
            model.sights[i].visual.GetComponentsInChildren(true, _renderers);
            _nearEyePoints = model.sights[i].nearEyePoints;
            break;
        }
    }

    private float MeasureNearestDepth(PvpWeaponModel model, byte sightId, Transform selectedSight, Vector3 eyePos, Vector3 forward)
    {
        float nearest = sightId == 0 && _renderers.Count == 0 && selectedSight != null
            ? Vector3.Dot(selectedSight.position - eyePos, forward)
            : float.PositiveInfinity;
        if (_nearEyePoints != null)
            for (int i = 0; i < _nearEyePoints.Length; i++)
                nearest = Mathf.Min(nearest, Vector3.Dot(model.transform.TransformPoint(_nearEyePoints[i]) - eyePos, forward));
        for (int i = 0; i < _renderers.Count; i++)
        {
            MeshRenderer renderer = _renderers[i];
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            Bounds bounds = renderer.localBounds;
            Vector3 min = bounds.min, max = bounds.max;
            for (int j = 0; j < 8; j++)
            {
                Vector3 corner = new Vector3((j & 1) == 0 ? min.x : max.x, (j & 2) == 0 ? min.y : max.y, (j & 4) == 0 ? min.z : max.z);
                nearest = Mathf.Min(nearest, Vector3.Dot(renderer.transform.TransformPoint(corner) - eyePos, forward));
            }
        }
        return nearest;
    }
}

/// <summary>全身共享骨骼双槽机械武器挂架视图：协调主副武器模型切换、瞄具近裁剪防穿模、程序化运动解算与声光抛壳表现。</summary>
public sealed class PvpWeaponRig : MonoBehaviour
{
    private readonly PvpWeaponSlotRack _rack = new PvpWeaponSlotRack();
    private readonly PvpWeaponSightClearanceSolver _clearance = new PvpWeaponSightClearanceSolver();
    private readonly PvpWeaponProceduralMotion _motion = new PvpWeaponProceduralMotion();
    private readonly PvpWeaponCueAndCasingPlayer _effects = new PvpWeaponCueAndCasingPlayer();
    private Transform _selectedSight;
    private float _reloadTime, _reloadLength;
    private bool _reloading;

    public PvpWeaponDefinition ActiveDefinition => _rack.ActiveDefinition;
    public byte ActiveWeaponId => ActiveDefinition != null ? ActiveDefinition.weaponId : (byte)0;
    public byte ActiveSightId => _rack.SightIds[_rack.Slot];
    public byte ActiveMuzzleId => _rack.MuzzleIds[_rack.Slot];
    public byte ActiveUnderbarrelId => _rack.UnderbarrelIds[_rack.Slot];
    public byte ActiveSlot => _rack.Slot;
    public PvpWeaponModel ActiveModel => _rack.ActiveModel;
    public Transform Muzzle => ActiveModel != null ? ActiveModel.EffectiveMuzzle : null;
    public bool IsInspecting => _motion.IsInspecting;
    public Transform RightGrip => ActiveModel != null ? ActiveModel.rightGrip : null;
    public Transform LeftGrip => ActiveModel == null ? null : ResolveActiveLeftGrip();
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

    /// <summary>在武器挂点对齐人眼后、解算双手 IK 前约束瞄具后端与近裁剪面的安全距离，由第一人称相机挂架在 LateUpdate 调用。</summary>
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

    /// <summary>按完整配装数据实例化主副武器模型、挂载配件并初始化音效与弹壳池，由战斗或角色外观组件调用。</summary>
    public void Configure(PvpLoadoutData loadout, Transform weaponMount)
    {
        _rack.Load(loadout.Sanitized(), weaponMount != null ? weaponMount : transform);
        _effects.EnsureAudio(gameObject);
        _effects.RebuildCasingPool(_rack.Models[0], _rack.Models[1]);
        _clearance.Invalidate();
        SelectSlot(0);
    }

    /// <summary>切换到主武器（0）或副武器（1）槽位并重置程序化姿态与拔枪表现，由武器战斗组件调用。</summary>
    public void SelectSlot(byte slotIndex)
    {
        CancelReload();
        _motion.ResetSlotState();
        _clearance.Invalidate();
        _selectedSight = _rack.ActivateSlot(slotIndex);
        _effects.PlayEquipEffects(ActiveModel, ActiveDefinition);
    }

    /// <summary>触发当前武器的检视翻转动作，由本地玩家按检视键时调用。</summary>
    public void StartInspect() { if (!_reloading && ActiveModel != null) _motion.StartInspect(); }
    /// <summary>立即中断检视翻转动作，由开火、换弹或切换武器时调用。</summary>
    public void CancelInspect() => _motion.CancelInspect();
    /// <summary>刷新下挂激光指示器射线可见性与落点，由战斗组件每帧调用。</summary>
    public void TickLaser(bool laserEnabled, Transform ownerRoot)
    {
        if (ActiveModel != null)
            ActiveModel.UpdateLaserBeam(_rack.Visible && !_reloading && laserEnabled && _motion.Ads < 0.85f, 45f, ownerRoot);
    }
    /// <summary>切换武器模型整体显隐状态（如死亡隐藏、复活恢复），由战斗与全身控制组件调用。</summary>
    public void SetVisible(bool isVisible) => _rack.SetVisible(isVisible);
    /// <summary>设置是否为本地观察者以切换 2D/3D 枪声空间混合，由全身或战斗组件在出生与开火时调用。</summary>
    public void SetLocalOwner(bool isLocalOwner) => _effects.SetLocalOwner(gameObject, isLocalOwner);

    private void FixedUpdate()
    {
        if (ActiveModel != null && ActiveDefinition != null)
            _motion.TickFixedDecay(ActiveDefinition, Time.fixedDeltaTime);
    }

    /// <summary>叠加起跳瞬间的枪械惯性下沉冲击，由全身移动控制器在起跳帧调用。</summary>
    public void PlayJump()
    {
        if (ActiveDefinition != null)
            _motion.ApplyMotionImpulse(ActiveDefinition.motion, ActiveDefinition.motion.jumpKickPosition, ActiveDefinition.motion.jumpKickRotation, Time.fixedDeltaTime);
    }

    /// <summary>按落地垂直冲击强度叠加枪械下顿震动，由全身移动控制器在着地帧调用。</summary>
    public void PlayLand(float impact)
    {
        if (ActiveDefinition == null) return;
        float scale = Mathf.Clamp(impact, 0.35f, 1.35f);
        _motion.ApplyMotionImpulse(ActiveDefinition.motion, ActiveDefinition.motion.landKickPosition * scale, ActiveDefinition.motion.landKickRotation * scale, Time.fixedDeltaTime);
    }

    /// <summary>每帧推进程序化摇曳后坐力、写入武器局部姿态并驱动换弹与音效弹壳，由全身控制器在 LateUpdate 调用。</summary>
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

    /// <summary>触发单次开火后坐力、枪口焰、消音/常规枪声与抛壳表现，由战斗组件在本地预测或远端同步开火时调用。</summary>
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
        _reloading = true;
        _reloadLength = Mathf.Max(0.1f, duration);
        _reloadTime = Mathf.Clamp(elapsedTime, 0f, _reloadLength);
        _effects.PlayReloadEffects(gameObject, ActiveModel, ActiveDefinition, _reloadLength, _reloadTime, empty);
    }
    /// <summary>中止当前换弹状态并复位枪械机械骨骼动画，由切枪、死亡或换弹完成时调用。</summary>
    public void CancelReload() { _reloading = false; _effects.StopReloadEffects(ActiveModel); }
    private Transform ResolveActiveLeftGrip() => _reloading && ActiveModel.reloadHandTarget != null ? ActiveModel.reloadHandTarget : ActiveModel.leftGrip;
    private void OnDestroy() { _rack.Clear(); _effects.Dispose(); }
}
