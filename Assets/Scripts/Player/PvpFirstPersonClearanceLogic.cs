using UnityEngine;

/// <summary>武器挂点与左右手握持空间求解输入参数包（Data 层）。</summary>
public readonly struct PvpWeaponGripInput
{
    private const byte FLAG_LOCAL_OWNER = 1;
    private const byte FLAG_RELOADING = 2;

    public Vector3 BaseHipPosition { get; }
    public float ActivePitch { get; }
    public float Ads { get; }
    public float SprintProgress { get; }
    public float EffectiveLean { get; }
    public byte WeaponId { get; }
    public bool IsLocalOwner { get; }
    public bool IsReloading { get; }

    public PvpWeaponGripInput(Vector3 baseHipPosition, Vector4 pitchAdsSprintLean, byte weaponId, byte stateFlags)
    {
        BaseHipPosition = baseHipPosition;
        ActivePitch = pitchAdsSprintLean.x;
        Ads = pitchAdsSprintLean.y;
        SprintProgress = pitchAdsSprintLean.z;
        EffectiveLean = pitchAdsSprintLean.w;
        WeaponId = weaponId;
        IsLocalOwner = (stateFlags & FLAG_LOCAL_OWNER) != 0;
        IsReloading = (stateFlags & FLAG_RELOADING) != 0;
    }

    /// <summary>打包本地持有者与换弹布尔状态为单字节位掩码，供 IK 求解构建输入包调用（无副作用）。</summary>
    public static byte PackFlags(bool isLocalOwner, bool isReloading) =>
        (byte)((isLocalOwner ? FLAG_LOCAL_OWNER : 0) | (isReloading ? FLAG_RELOADING : 0));
}

/// <summary>武器挂点、左右手握把模型空间接触偏移、托举翻腕角与手肘战术内收目标解算结果（Data 层）。</summary>
public readonly struct PvpWeaponGripSolution
{
    public Vector3 MountHipPosition { get; }
    public Vector3 RightGripModelOffset { get; }
    public Vector3 LeftGripModelOffset { get; }
    public Vector3 RightElbowAimOffset { get; }
    public Vector3 LeftElbowAimOffset { get; }
    public float LeftForendRollDegrees { get; }

    public PvpWeaponGripSolution(
        Vector3 mountHipPosition, Vector3 rightGripOffset, Vector3 leftGripOffset, Vector3 leftElbowOffset)
    {
        MountHipPosition = mountHipPosition;
        RightGripModelOffset = rightGripOffset;
        LeftGripModelOffset = leftGripOffset;
        RightElbowAimOffset = PvpUpperBodyPoseLogic.TuckedRightElbowAimOffset;
        LeftElbowAimOffset = leftElbowOffset;
        LeftForendRollDegrees = 0f;
    }

    /// <summary>返回附加指定护木托举翻腕角的新握姿解算副本，供武器握姿求解器链式构造调用（无副作用）。</summary>
    public PvpWeaponGripSolution WithForendRoll(float rollDegrees) =>
        new PvpWeaponGripSolution(MountHipPosition, RightGripModelOffset, LeftGripModelOffset, RightElbowAimOffset, LeftElbowAimOffset, rollDegrees);

    /// <summary>返回替换右肘引导偏移后的新握姿解算副本，供第一人称避让引导点修正调用（无副作用）。</summary>
    public PvpWeaponGripSolution WithRightElbow(Vector3 rightElbowOffset) =>
        new PvpWeaponGripSolution(MountHipPosition, RightGripModelOffset, LeftGripModelOffset, rightElbowOffset, LeftElbowAimOffset, LeftForendRollDegrees);

    private PvpWeaponGripSolution(
        Vector3 mountHip, Vector3 rightGrip, Vector3 leftGrip, Vector3 rightElbow, Vector3 leftElbow, float roll)
    {
        MountHipPosition = mountHip;
        RightGripModelOffset = rightGrip;
        LeftGripModelOffset = leftGrip;
        RightElbowAimOffset = rightElbow;
        LeftElbowAimOffset = leftElbow;
        LeftForendRollDegrees = roll;
    }
}

/// <summary>本地第一人称俯视与冲刺防断臂暴露、防枪械穿模纯数学解算器（Logic 层）。</summary>
internal static class PvpFirstPersonClearanceLogic
{
    private const byte PISTOL_WEAPON_ID = 1;
    private const float PITCH_UP_START_DEG = -10f;
    private const float PITCH_UP_FULL_DEG = -80f;
    private const float PITCH_DOWN_FULL_DEG = 80f;
    private const float DEFAULT_TOTAL_PITCH_WEIGHT = 0.66f;

    private const float LOCAL_DOWN_EYE_PIVOT_DROP = 0.090f;
    private const float LOCAL_DOWN_EYE_PIVOT_BACK = 0.014f;
    private const float LOCAL_DOWN_EYE_FOLLOW_RATIO = 0.55f;
    private const float LOCAL_DOWN_EYE_EXTRA_FORWARD = 0.120f;
    private const float LOCAL_DOWN_EYE_MAX_FORWARD = 0.182f;

    private const float SPRINT_BASE_TORSO_RETRACT_DEG = 16.0f;
    private const float DOWN_BASE_TORSO_RETRACT_DEG = 13.0f;
    private const float DOWN_LEAN_RETRACT_DAMPING = 0.65f;
    private const float DOWN_SPRINT_EXTRA_RETRACT_DEG = 9.5f;
    private const float RETRACT_SPINE_SHARE = 0.16f;
    private const float RETRACT_CHEST_SHARE = 0.36f;
    private const float RETRACT_UPPER_CHEST_SHARE = 0.48f;
    private const float RETRACT_FALLBACK_SPINE_SHARE = 0.36f;
    private const float RETRACT_FALLBACK_CHEST_SHARE = 0.64f;

    private const float LEFT_UP_PROTRACT_DEG = 12f;
    private const float LEFT_UP_ELEVATE_DEG = -8f;
    private const float LEFT_RIGHT_LEAN_PROTRACT_DEG = 16f;
    private const float LEFT_RIGHT_LEAN_DOWN_DAMPING = 0.40f;
    private const float LEFT_DOWN_RETRACT_DEG = 30f;
    private const float LEFT_DOWN_RIGHT_LEAN_RELIEF = 0.85f;
    private const float LEFT_DOWN_SPRINT_RETRACT_DEG = 10f;
    private const float LEFT_SPRINT_BASE_RETRACT_DEG = 24f;
    private const float LEFT_DOWN_DEPRESS_ROLL_DEG = 10f;
    private const float LEFT_SPRINT_DOWN_ROLL_DEG = 4f;
    private const float LEFT_SPRINT_BASE_ROLL_DEG = 7f;

    private const float RIGHT_DOWN_RETRACT_DEG = 24f;
    private const float RIGHT_DOWN_LEFT_LEAN_RELIEF = 0.70f;
    private const float RIGHT_DOWN_SPRINT_RETRACT_DEG = 8f;
    private const float RIGHT_SPRINT_BASE_RETRACT_DEG = 12f;
    private const float RIGHT_UP_LEAN_RELIEF_DEG = 8f;
    private const float RIGHT_DOWN_DEPRESS_ROLL_DEG = 8f;
    private const float RIGHT_SPRINT_DOWN_ROLL_DEG = 4f;
    private const float SPRINT_DOWN_TAPER = 0.50f;
    private const float ELBOW_DOWN_BLEND_SCALE = 0.80f;
    private const float SPRINT_FOREND_ROLL_SCALE = 0.45f;

    private static readonly Vector3 LocalDownHipBaseDelta = new Vector3(-0.008f, -0.018f, -0.020f);
    private static readonly Vector3 LocalDownRightLeanHipDelta = new Vector3(-0.032f, 0f, -0.036f);
    private static readonly Vector3 LocalDownSprintHipDelta = new Vector3(0.038f, 0.012f, 0.044f);
    private static readonly Vector3 LocalUpBaseHipDelta = new Vector3(-0.012f, 0.032f, -0.072f);
    private static readonly Vector3 LocalUpRightLeanHipDelta = new Vector3(-0.035f, -0.020f, -0.028f);

    private static readonly Vector3 SprintLongGunLeftGripDelta = new Vector3(-0.032f, -0.026f, 0.012f);
    private static readonly Vector3 DownLongGunLeftGripDelta = new Vector3(-0.008f, -0.008f, -0.012f);
    private static readonly Vector3 BaseLongGunLeftElbow = new Vector3(-0.18f, -0.60f, 0.06f);
    private static readonly Vector3 ClearLongGunLeftElbow = new Vector3(-0.36f, -0.64f, -0.08f);
    private static readonly Vector3 BasePistolLeftElbow = new Vector3(-0.18f, -0.56f, 0.04f);
    private static readonly Vector3 ClearPistolLeftElbow = new Vector3(-0.28f, -0.60f, -0.08f);
    private static readonly Vector3 BaseRightElbow = new Vector3(0.24f, -0.52f, -0.04f);
    private static readonly Vector3 ClearRightElbow = new Vector3(0.30f, -0.56f, -0.12f);

    /// <summary>计算本地第一人称低头时的颅底点头眼位偏移，避免相机大幅下潜贴近锁骨暴露断臂（无副作用）。</summary>
    public static Vector3 EvaluateLocalDownwardEyeOffset(float activePitchDegrees)
    {
        float downFraction = Mathf.InverseLerp(0f, PITCH_DOWN_FULL_DEG, activePitchDegrees);
        Vector3 neckLever = new Vector3(0f, LOCAL_DOWN_EYE_PIVOT_DROP, LOCAL_DOWN_EYE_PIVOT_BACK);
        Quaternion nodRotation = Quaternion.AngleAxis(activePitchDegrees * LOCAL_DOWN_EYE_FOLLOW_RATIO, Vector3.right);
        Vector3 arcDelta = nodRotation * neckLever - neckLever;
        float forwardGlide = LOCAL_DOWN_EYE_EXTRA_FORWARD * Mathf.Sin(downFraction * Mathf.PI * 0.5f);
        return new Vector3(0f, arcDelta.y, Mathf.Min(LOCAL_DOWN_EYE_MAX_FORWARD, arcDelta.z + forwardGlide));
    }

    /// <summary>解算本地第一人称单节脊椎俯仰角，抵消奔跑前倾并在低头时后收胸廓退开视锥下缘（无副作用）。</summary>
    public static float ResolveLocalVertebraPitch(in PvpTorsoPoseInput input, int vertebraIndex, float defaultPitchShare)
    {
        float upFactor = Mathf.InverseLerp(PITCH_UP_START_DEG, PITCH_UP_FULL_DEG, input.ActivePitch);
        if (input.ActivePitch <= 0f)
        {
            float sprintCounterDeg = -SPRINT_BASE_TORSO_RETRACT_DEG * input.SprintProgress * (1f - upFactor);
            return (input.ActivePitch + sprintCounterDeg / DEFAULT_TOTAL_PITCH_WEIGHT) * defaultPitchShare;
        }

        float downFactor = Mathf.InverseLerp(0f, PITCH_DOWN_FULL_DEG, input.ActivePitch);
        float leanDamp = 1f - DOWN_LEAN_RETRACT_DAMPING * Mathf.Abs(input.EffectiveLean);
        float totalRetractDeg = SPRINT_BASE_TORSO_RETRACT_DEG * input.SprintProgress +
                                (DOWN_BASE_TORSO_RETRACT_DEG * leanDamp + DOWN_SPRINT_EXTRA_RETRACT_DEG * input.SprintProgress) * downFactor;
        float share = !input.HasUpperChest
            ? (vertebraIndex == 0 ? RETRACT_FALLBACK_SPINE_SHARE : RETRACT_FALLBACK_CHEST_SHARE)
            : (vertebraIndex == 0 ? RETRACT_SPINE_SHARE : (vertebraIndex == 1 ? RETRACT_CHEST_SHARE : RETRACT_UPPER_CHEST_SHARE));
        return -totalRetractDeg * share;
    }

    /// <summary>解算本地第一人称左右锁骨后收与下沉角（x=绕Up偏航角, y=绕Forward翻滚角），消除低头与跑步断臂入镜（无副作用）。</summary>
    public static Vector2 ResolveLocalClavicleAngles(in PvpTorsoPoseInput input, bool isLeftClavicle)
    {
        float upFactor = Mathf.InverseLerp(PITCH_UP_START_DEG, PITCH_UP_FULL_DEG, input.ActivePitch);
        float downFactor = Mathf.InverseLerp(0f, PITCH_DOWN_FULL_DEG, input.ActivePitch);
        float rightLean = Mathf.Max(0f, input.EffectiveLean);
        float leftLean = Mathf.Max(0f, -input.EffectiveLean);
        float sprintBaseMask = input.SprintProgress * (1f - upFactor) * (1f - SPRINT_DOWN_TAPER * downFactor);

        if (isLeftClavicle)
        {
            float protract = LEFT_UP_PROTRACT_DEG * upFactor + LEFT_RIGHT_LEAN_PROTRACT_DEG * rightLean * (1f - LEFT_RIGHT_LEAN_DOWN_DAMPING * downFactor);
            float retract = (LEFT_DOWN_RETRACT_DEG * (1f - LEFT_DOWN_RIGHT_LEAN_RELIEF * rightLean) + LEFT_DOWN_SPRINT_RETRACT_DEG * input.SprintProgress) * downFactor;
            float leftYaw = protract - retract - LEFT_SPRINT_BASE_RETRACT_DEG * sprintBaseMask;
            float leftRoll = LEFT_UP_ELEVATE_DEG * upFactor +
                             (LEFT_DOWN_DEPRESS_ROLL_DEG + LEFT_SPRINT_DOWN_ROLL_DEG * input.SprintProgress) * downFactor +
                             LEFT_SPRINT_BASE_ROLL_DEG * input.SprintProgress * (1f - upFactor) * (1f - downFactor);
            return new Vector2(leftYaw, leftRoll);
        }

        float rightRetract = (RIGHT_DOWN_RETRACT_DEG * (1f - RIGHT_DOWN_LEFT_LEAN_RELIEF * leftLean) + RIGHT_DOWN_SPRINT_RETRACT_DEG * input.SprintProgress) * downFactor;
        float rightYaw = rightRetract + RIGHT_SPRINT_BASE_RETRACT_DEG * sprintBaseMask - RIGHT_UP_LEAN_RELIEF_DEG * rightLean * upFactor;
        float rightRoll = -(RIGHT_DOWN_DEPRESS_ROLL_DEG + RIGHT_SPRINT_DOWN_ROLL_DEG * input.SprintProgress) * downFactor;
        return new Vector2(rightYaw, rightRoll);
    }

    /// <summary>解算本地第一人称腰射与冲刺状态下的俯仰挂点补偿，兼顾右倾伸展可达性与奔跑光学瞄具让位（无副作用）。</summary>
    public static Vector3 EvaluateLocalHipCompensation(in PvpWeaponGripInput input)
    {
        float hipWeight = 1f - input.Ads;
        float upFactor = Mathf.InverseLerp(PITCH_UP_START_DEG, PITCH_UP_FULL_DEG, input.ActivePitch);
        float downFactor = Mathf.InverseLerp(0f, PITCH_DOWN_FULL_DEG, input.ActivePitch);
        float rightLean = Mathf.Max(0f, input.EffectiveLean);

        Vector3 upDelta = LocalUpBaseHipDelta + LocalUpRightLeanHipDelta * rightLean;
        Vector3 downDelta = LocalDownHipBaseDelta + LocalDownRightLeanHipDelta * rightLean;
        Vector3 sprintDownDelta = LocalDownSprintHipDelta * (downFactor * input.SprintProgress);
        return (upDelta * upFactor + downDelta * downFactor + sprintDownDelta) * hipWeight;
    }

    /// <summary>解算本地第一人称冲刺与低头时的左手护木外移下沉微调及翻腕衰减，防止袖口穿入左倾瞄具（无副作用）。</summary>
    public static Vector3 AdjustLocalLeftGripAndRoll(in PvpWeaponGripInput input, Vector3 baseLeftOffset, ref float forendRollDegrees)
    {
        if (input.IsReloading || input.WeaponId == PISTOL_WEAPON_ID) return baseLeftOffset;
        float hipWeight = 1f - input.Ads;
        float sprintWeight = input.SprintProgress * hipWeight;
        float downFactor = Mathf.InverseLerp(0f, PITCH_DOWN_FULL_DEG, input.ActivePitch) * (1f - input.SprintProgress) * hipWeight;
        forendRollDegrees *= Mathf.Lerp(1f, SPRINT_FOREND_ROLL_SCALE, sprintWeight);
        return baseLeftOffset + SprintLongGunLeftGripDelta * sprintWeight + DownLongGunLeftGripDelta * downFactor;
    }

    /// <summary>解算本地第一人称冲刺与大俯角下的双肘外展下沉引导点，使前臂自枪身下方绕开瞄具（无副作用）。</summary>
    public static void EvaluateLocalElbowOffsets(in PvpWeaponGripInput input, out Vector3 rightElbowOffset, out Vector3 leftElbowOffset)
    {
        float downFactor = Mathf.InverseLerp(0f, PITCH_DOWN_FULL_DEG, input.ActivePitch);
        bool isPistol = input.WeaponId == PISTOL_WEAPON_ID;
        float leftClearBlend = isPistol ? Mathf.Max(input.SprintProgress, downFactor) : Mathf.Max(input.SprintProgress, downFactor * ELBOW_DOWN_BLEND_SCALE);
        float rightClearBlend = Mathf.Max(input.SprintProgress, downFactor * ELBOW_DOWN_BLEND_SCALE);
        leftElbowOffset = isPistol
            ? Vector3.Lerp(BasePistolLeftElbow, ClearPistolLeftElbow, leftClearBlend)
            : Vector3.Lerp(BaseLongGunLeftElbow, ClearLongGunLeftElbow, leftClearBlend);
        rightElbowOffset = Vector3.Lerp(BaseRightElbow, ClearRightElbow, rightClearBlend);
    }
}
