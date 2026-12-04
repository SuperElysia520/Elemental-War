using UnityEngine;

/// <summary>近距离准心汇聚与掩体阻挡判定输入快照（Data 层传输结构）。</summary>
public readonly struct PvpShotConvergenceInput
{
    public Ray AimRay { get; }
    public Vector3 MuzzlePosition { get; }
    public float EyeHitDistance { get; }
    public bool HasBarrelCoverBlock { get; }

    public PvpShotConvergenceInput(Ray aimRay, Vector3 muzzlePosition, float eyeHitDistance, bool hasBarrelCoverBlock)
    {
        AimRay = aimRay;
        MuzzlePosition = muzzlePosition;
        EyeHitDistance = eyeHitDistance;
        HasBarrelCoverBlock = hasBarrelCoverBlock;
    }
}

/// <summary>解算后的弹道发射起点与基准方向结果（Data 层传输结构）。</summary>
public readonly struct PvpResolvedShotRay
{
    public Vector3 Origin { get; }
    public Vector3 Direction { get; }
    public bool IsPointBlankEyeOrigin { get; }

    public PvpResolvedShotRay(Vector3 origin, Vector3 direction, bool isPointBlankEyeOrigin)
    {
        Origin = origin;
        Direction = direction;
        IsPointBlankEyeOrigin = isPointBlankEyeOrigin;
    }
}

/// <summary>第一人称导轨激光向准心目标点归零解算输入快照（Data 层传输结构）。</summary>
public readonly struct PvpLaserZeroingInput
{
    public Vector3 LaserOrigin { get; }
    public Vector3 LaserForward { get; }
    public Vector3 AimTargetPoint { get; }
    public float ConvergenceWeight { get; }

    public PvpLaserZeroingInput(Vector3 laserOrigin, Vector3 laserForward, Vector3 aimTargetPoint, float convergenceWeight)
    {
        LaserOrigin = laserOrigin;
        LaserForward = laserForward;
        AimTargetPoint = aimTargetPoint;
        ConvergenceWeight = convergenceWeight;
    }
}

/// <summary>单帧武器连发与移动/腾空动态散布推进输入快照（Data 层传输结构）。</summary>
public readonly struct PvpSprayStepInput
{
    private const byte FLAG_TRIGGER_HELD = 1;
    private const byte FLAG_GROUNDED = 2;

    public PvpWeaponDefinition Definition { get; }
    public Vector3 CurrentPosition { get; }
    public float ReferenceSprintSpeed { get; }
    public float DeltaTime { get; }
    public bool IsTriggerHeld => (_stateFlags & FLAG_TRIGGER_HELD) != 0;
    public bool IsGrounded => (_stateFlags & FLAG_GROUNDED) != 0;

    private readonly byte _stateFlags;

    public PvpSprayStepInput(PvpWeaponDefinition definition, Vector3 currentPosition, float referenceSprintSpeed, float deltaTime)
    {
        Definition = definition;
        CurrentPosition = currentPosition;
        ReferenceSprintSpeed = referenceSprintSpeed;
        DeltaTime = deltaTime;
        _stateFlags = FLAG_GROUNDED;
    }

    private PvpSprayStepInput(PvpWeaponDefinition definition, Vector3 currentPosition, Vector2 speedAndDelta, byte stateFlags)
    {
        Definition = definition;
        CurrentPosition = currentPosition;
        ReferenceSprintSpeed = speedAndDelta.x;
        DeltaTime = speedAndDelta.y;
        _stateFlags = stateFlags;
    }

    /// <summary>附加当前帧扳机按住状态与角色着地状态标记，返回完整散布输入快照。</summary>
    public PvpSprayStepInput WithStance(bool isTriggerHeld, bool isGrounded)
    {
        byte flags = (byte)((isTriggerHeld ? FLAG_TRIGGER_HELD : 0) | (isGrounded ? FLAG_GROUNDED : 0));
        return new PvpSprayStepInput(Definition, CurrentPosition, new Vector2(ReferenceSprintSpeed, DeltaTime), flags);
    }
}

/// <summary>复刻 Demo 贴墙自动抬枪收枪与偏角超限禁射状态机（纯 C# Logic 层）。</summary>
public sealed class PvpWallAvoidanceLogic
{
    public const float MAX_WALL_PROBE_DISTANCE = 1.45f;
    private const float WALL_SMOOTH_TIME = 0.15f;
    private const float MAX_AIM_DEVIATION_DEG = 10f;
    private const float PISTOL_WALL_RANGE = 0.60f;
    private const float RIFLE_WALL_RANGE = 0.85f;
    private const float SNIPER_WALL_RANGE = 1.30f;
    private const float SUPPRESSOR_RANGE_EXTRA = 0.10f;

    private static readonly Vector3 RifleTuckPos = new Vector3(-0.02f, -0.05f, -0.15f);
    private static readonly Vector3 RifleTuckEuler = new Vector3(-80f, 0f, 0f);
    private static readonly Vector3 PistolTuckPos = new Vector3(0f, -0.04f, -0.15f);
    private static readonly Vector3 PistolTuckEuler = new Vector3(-75f, 0f, 0f);
    private static readonly Vector3 SniperTuckPos = new Vector3(-0.02f, -0.08f, -0.10f);
    private static readonly Vector3 SniperTuckEuler = new Vector3(-83f, 0f, 0f);

    private Vector3 _currentPosition;
    private Vector3 _currentEuler;
    private Vector3 _positionVelocity;
    private Vector3 _eulerVelocity;
    private float _tuckProgress;

    public float TuckProgress => _tuckProgress;
    public Vector3 PositionOffset => _currentPosition;
    public Vector3 RotationEulerOffset => _currentEuler;
    public bool IsFireBlocked => _currentEuler.magnitude >= MAX_AIM_DEVIATION_DEG;

    /// <summary>切枪或重置姿态时清空贴墙收枪插值缓存，由程序化运动模块调用。</summary>
    public void Reset()
    {
        _currentPosition = Vector3.zero;
        _currentEuler = Vector3.zero;
        _positionVelocity = Vector3.zero;
        _eulerVelocity = Vector3.zero;
        _tuckProgress = 0f;
    }

    /// <summary>按武器类型与前方墙体距离平滑推进收枪位姿与禁射偏角，由程序化运动每帧调用。</summary>
    public void Step(byte weaponId, byte muzzleId, float wallDistance, float deltaTime)
    {
        float detectionRange = ResolveWallRange(weaponId, muzzleId);
        bool hasNearWall = !float.IsInfinity(wallDistance) && wallDistance < detectionRange;
        float targetProgress = hasNearWall ? 1f - Mathf.Clamp01(wallDistance / detectionRange) : 0f;
        Vector3 desiredPos = ResolveTuckPosition(weaponId) * targetProgress;
        Vector3 desiredEuler = ResolveTuckEuler(weaponId) * targetProgress;
        float safeDelta = Mathf.Max(0.001f, deltaTime);

        _currentPosition = Vector3.SmoothDamp(_currentPosition, desiredPos, ref _positionVelocity, WALL_SMOOTH_TIME, Mathf.Infinity, safeDelta);
        _currentEuler = Vector3.SmoothDamp(_currentEuler, desiredEuler, ref _eulerVelocity, WALL_SMOOTH_TIME, Mathf.Infinity, safeDelta);
        float maxAngle = Mathf.Max(1f, ResolveTuckEuler(weaponId).magnitude);
        _tuckProgress = Mathf.Clamp01(_currentEuler.magnitude / maxAngle);
    }

    private static float ResolveWallRange(byte weaponId, byte muzzleId)
    {
        float extra = muzzleId == 1 ? SUPPRESSOR_RANGE_EXTRA : 0f;
        if (weaponId == 1) return PISTOL_WALL_RANGE + extra * 0.5f;
        return (weaponId == 2 ? SNIPER_WALL_RANGE : RIFLE_WALL_RANGE) + extra;
    }

    private static Vector3 ResolveTuckPosition(byte weaponId)
    {
        if (weaponId == 1) return PistolTuckPos;
        return weaponId == 2 ? SniperTuckPos : RifleTuckPos;
    }

    private static Vector3 ResolveTuckEuler(byte weaponId)
    {
        if (weaponId == 1) return PistolTuckEuler;
        return weaponId == 2 ? SniperTuckEuler : RifleTuckEuler;
    }
}

/// <summary>近距离准心汇聚、第一人称激光归零与移动/跳跃动态散布纯计算器（Logic 层）。</summary>
public static class PvpCloseQuartersBallisticLogic
{
    public const float STATIONARY_SPEED_THRESHOLD = 0.7f;
    public const float COVER_BLOCK_SEPARATION = 0.18f;
    public const float POINT_BLANK_TRACER_HIDE_DIST = 0.85f;
    private const float MIN_MUZZLE_CONVERGE_CLEARANCE = 0.25f;
    private const float MIN_LASER_FORWARD_DIST = 0.12f;
    private const float MAX_LASER_DEFLECTION_DEG = 35f;
    private const float MIN_VECTOR_SQR_MAGNITUDE = 0.0001f;
    private const float DEFAULT_SPRINT_SPEED = 6.5f;
    private const float AIRBORNE_HIP_SPREAD_FLOOR = 1f;
    private const float AIRBORNE_AIM_SPREAD_FLOOR = 0.65f;
    private const float MOVING_AIM_SPREAD_CAP = 0.55f;
    private const int FIRST_MOVING_PATTERN_INDEX = 2;

    /// <summary>解算子弹方案 1 的发射起点与汇聚方向，兼顾全距离准心命中与矮掩体挡枪管。</summary>
    public static PvpResolvedShotRay ResolveShotRay(in PvpShotConvergenceInput input, float weaponRange)
    {
        Vector3 eyePos = input.AimRay.origin;
        Vector3 safeAimDir = input.AimRay.direction.sqrMagnitude > MIN_VECTOR_SQR_MAGNITUDE
            ? input.AimRay.direction.normalized
            : Vector3.forward;
        float maxRange = Mathf.Max(1f, weaponRange);
        float clampedDist = float.IsInfinity(input.EyeHitDistance) ? maxRange : Mathf.Clamp(input.EyeHitDistance, 0f, maxRange);
        Vector3 aimTarget = eyePos + safeAimDir * clampedDist;
        Vector3 muzzleToTarget = aimTarget - input.MuzzlePosition;
        float forwardClearance = Vector3.Dot(muzzleToTarget, safeAimDir);

        if (forwardClearance >= MIN_MUZZLE_CONVERGE_CLEARANCE && muzzleToTarget.sqrMagnitude > MIN_VECTOR_SQR_MAGNITUDE)
            return new PvpResolvedShotRay(input.MuzzlePosition, muzzleToTarget.normalized, false);

        if (input.HasBarrelCoverBlock)
            return new PvpResolvedShotRay(input.MuzzlePosition, safeAimDir, false);

        return new PvpResolvedShotRay(eyePos, safeAimDir, true);
    }

    /// <summary>解算激光方案 1 的第一人称导轨射线方向，正常距离归零至准心并在近墙收枪时平滑释放。</summary>
    public static Vector3 ResolveLaserDirection(in PvpLaserZeroingInput input)
    {
        Vector3 baseForward = input.LaserForward.sqrMagnitude > MIN_VECTOR_SQR_MAGNITUDE
            ? input.LaserForward.normalized
            : Vector3.forward;
        float clampedWeight = Mathf.Clamp01(input.ConvergenceWeight);
        if (clampedWeight <= 0.001f) return baseForward;

        Vector3 toTarget = input.AimTargetPoint - input.LaserOrigin;
        float forwardDepth = Vector3.Dot(toTarget, baseForward);
        if (forwardDepth <= MIN_LASER_FORWARD_DIST || toTarget.sqrMagnitude <= MIN_VECTOR_SQR_MAGNITUDE)
            return baseForward;

        Vector3 desiredDir = toTarget.normalized;
        Vector3 clampedDir = Vector3.RotateTowards(baseForward, desiredDir, MAX_LASER_DEFLECTION_DEG * Mathf.Deg2Rad, 0f);
        return Vector3.Slerp(baseForward, clampedDir, clampedWeight).normalized;
    }

    /// <summary>区分腰射与开镜计算移动或腾空状态的动态散布下限倍率，由散布累积器每帧调用。</summary>
    public static float ComputeStanceSpreadFloor(float passiveMultiplier, in PvpSprayStepInput step, float horizontalSpeed, bool isAiming)
    {
        if (!step.IsGrounded)
            return Mathf.Max(passiveMultiplier, isAiming ? AIRBORNE_AIM_SPREAD_FLOOR : AIRBORNE_HIP_SPREAD_FLOOR);
        if (horizontalSpeed <= STATIONARY_SPEED_THRESHOLD)
            return passiveMultiplier;
        float safeMaxSpeed = step.ReferenceSprintSpeed > 1f ? step.ReferenceSprintSpeed : DEFAULT_SPRINT_SPEED;
        float moveRatio = Mathf.Clamp01(horizontalSpeed / safeMaxSpeed);
        float maxFloor = isAiming ? Mathf.Max(passiveMultiplier, MOVING_AIM_SPREAD_CAP) : 1f;
        return Mathf.Lerp(passiveMultiplier, maxFloor, moveRatio);
    }

    /// <summary>推进弹道采样序号；移动或跳跃腰射时跳过零偏移首点以保证单发与连发均产生扩散。</summary>
    public static int ResolveSprayShotIndex(ref int burstIndex, PvpSprayDefinition spray, bool hasMobilitySpread)
    {
        if (spray == null || spray.points == null || spray.points.Length <= 1 || !hasMobilitySpread)
            return burstIndex++;
        int count = spray.points.Length;
        int expanded = spray.autoFill ? (count - 1) * 2 + 1 + (spray.loop ? 1 : 0) : count;
        if (expanded <= FIRST_MOVING_PATTERN_INDEX)
            return burstIndex++;
        if (burstIndex < FIRST_MOVING_PATTERN_INDEX || (spray.loop && burstIndex >= expanded))
            burstIndex = FIRST_MOVING_PATTERN_INDEX;
        return burstIndex++;
    }
}
