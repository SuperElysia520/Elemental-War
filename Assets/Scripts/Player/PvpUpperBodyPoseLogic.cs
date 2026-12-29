using UnityEngine;

/// <summary>上半身多节脊椎俯仰、侧倾、冲刺避让与远端受击震颤的纯值类型求解输入（Data 层）。</summary>
public readonly struct PvpTorsoPoseInput
{
    private const byte FLAG_HAS_UPPER_CHEST = 1;
    private const byte FLAG_LOCAL_OWNER = 2;

    public float ActivePitch { get; }
    public float LeanTiltDegrees { get; }
    public float EffectiveLean { get; }
    public float SprintProgress { get; }
    public Vector3 RemoteJoltAngles { get; }
    public bool HasUpperChest { get; }
    public bool IsLocalOwner { get; }

    public PvpTorsoPoseInput(
        Vector2 pitchAndLeanTilt, Vector2 effectiveLeanAndSprint, Vector3 remoteJoltAngles, byte torsoFlags)
    {
        ActivePitch = pitchAndLeanTilt.x;
        LeanTiltDegrees = pitchAndLeanTilt.y;
        EffectiveLean = effectiveLeanAndSprint.x;
        SprintProgress = effectiveLeanAndSprint.y;
        RemoteJoltAngles = remoteJoltAngles;
        HasUpperChest = (torsoFlags & FLAG_HAS_UPPER_CHEST) != 0;
        IsLocalOwner = (torsoFlags & FLAG_LOCAL_OWNER) != 0;
    }

    /// <summary>打包上胸骨骼存在标记与本地持有者标记为单字节位掩码，供 IK 求解构建输入包调用（无副作用）。</summary>
    public static byte PackFlags(bool hasUpperChest, bool isLocalOwner) =>
        (byte)((hasUpperChest ? FLAG_HAS_UPPER_CHEST : 0) | (isLocalOwner ? FLAG_LOCAL_OWNER : 0));
}

/// <summary>根节点世界坐标系轴向快照，供纯 C# 骨骼旋转链转换使用（Data 层）。</summary>
public readonly struct PvpRootAxes
{
    public Vector3 Right { get; }
    public Vector3 Up { get; }
    public Vector3 Forward { get; }

    public PvpRootAxes(Vector3 right, Vector3 up, Vector3 forward)
    {
        Right = right;
        Up = up;
        Forward = forward;
    }
}

/// <summary>单节骨骼在父节点旋转链中的原始姿态快照（Data 层）。</summary>
public readonly struct PvpBonePoseSnapshot
{
    public Quaternion ParentWorldRotation { get; }
    public Quaternion BoneWorldRotation { get; }
    public Quaternion BoneLocalRotation { get; }

    public PvpBonePoseSnapshot(Quaternion parentWorldRotation, Quaternion boneWorldRotation, Quaternion boneLocalRotation)
    {
        ParentWorldRotation = parentWorldRotation;
        BoneWorldRotation = boneWorldRotation;
        BoneLocalRotation = boneLocalRotation;
    }
}

/// <summary>全身角色同心俯仰眼点、多节脊椎与锁骨协同及双手托枪握姿纯数学求解器（Logic 层）。</summary>
public static class PvpUpperBodyPoseLogic
{
    private const byte PISTOL_WEAPON_ID = 1;
    private const byte SNIPER_WEAPON_ID = 2;
    private const float MIN_ANGLE_EPSILON = 0.001f;
    private const float MIN_AXIS_SQR_MAGNITUDE = 0.0001f;
    private const float EYE_PITCH_FOLLOW_RATIO = 0.65f;
    private const float EYE_PIVOT_DROP_METERS = 0.255f;
    private const float EYE_PIVOT_BACK_METERS = 0.035f;
    private const float MAX_EYE_FORWARD_SHIFT = 0.192f;
    private const float MAX_EYE_BACKWARD_SHIFT = 0.262f;

    private const float SPINE_PITCH_WEIGHT = 0.06f;
    private const float CHEST_PITCH_WEIGHT = 0.22f;
    private const float UPPER_CHEST_PITCH_WEIGHT = 0.38f;
    private const float SPINE_FALLBACK_PITCH_WEIGHT = 0.24f;
    private const float CHEST_FALLBACK_PITCH_WEIGHT = 0.42f;
    private const float SPINE_LEAN_WEIGHT = 0.35f;
    private const float CHEST_LEAN_WEIGHT = 0.35f;
    private const float UPPER_CHEST_LEAN_WEIGHT = 0.30f;
    private const float FALLBACK_SPINE_LEAN_WEIGHT = 0.45f;
    private const float FALLBACK_CHEST_LEAN_WEIGHT = 0.55f;

    private const float PITCH_UP_START_DEGREES = -10f;
    private const float PITCH_UP_FULL_DEGREES = -80f;
    private const float PITCH_DOWN_START_DEGREES = 14f;
    private const float PITCH_DOWN_FULL_DEGREES = 80f;
    private const float LEFT_CLAVICLE_UP_PROTRACT_DEG = 12f;
    private const float LEFT_CLAVICLE_UP_ELEVATE_DEG = -8f;
    private const float LEFT_CLAVICLE_DOWN_RETRACT_DEG = -20f;
    private const float RIGHT_CLAVICLE_DOWN_RETRACT_DEG = -8f;
    private const float REMOTE_PITCH_COMPENSATION_SCALE = 0.5f;

    private const float RIFLE_FOREND_ROLL_DEGREES = 22f;
    private const float SNIPER_STOCK_ROLL_DEGREES = 25f;

    internal static readonly Vector3 TuckedRightElbowAimOffset = new Vector3(0.24f, -0.52f, -0.04f);
    private static readonly Vector3 LongGunLeftElbowAimOffset = new Vector3(-0.14f, -0.60f, 0.10f);
    private static readonly Vector3 PistolLeftElbowAimOffset = new Vector3(-0.16f, -0.54f, 0.08f);

    private static readonly Vector3 RemotePitchUpHipDelta = new Vector3(-0.012f, 0.032f, -0.072f);
    private static readonly Vector3 RemotePitchDownHipDelta = new Vector3(0.010f, -0.014f, 0.036f);
    private static readonly Vector3 TpRifleHipDelta = new Vector3(0.024f, -0.046f, 0.026f);
    private static readonly Vector3 TpSniperHipDelta = new Vector3(0.030f, -0.056f, 0.056f);
    private static readonly Vector3 TpPistolHipDelta = new Vector3(0.010f, -0.034f, 0.062f);
    private static readonly Vector3 TpAdsCheekWeldDelta = new Vector3(-0.032f, 0.034f, -0.016f);

    private static readonly Vector3 RifleRightGripOffset = new Vector3(-0.024f, 0.012f, 0.012f);
    private static readonly Vector3 RifleLeftGripOffset = new Vector3(0.030f, -0.012f, -0.028f);
    private static readonly Vector3 SniperRightGripOffset = new Vector3(-0.022f, 0.010f, 0.012f);
    private static readonly Vector3 SniperLeftGripOffset = new Vector3(0.030f, -0.014f, -0.032f);
    private static readonly Vector3 PistolRightGripOffset = new Vector3(-0.006f, 0.008f, 0.014f);
    private static readonly Vector3 PistolLeftGripOffset = new Vector3(0.012f, 0.010f, 0.014f);

    /// <summary>按俯仰角与本地/远端身份计算角色局部空间下的眼点偏移（胶囊体安全半径内），由全身控制器调用（无副作用）。</summary>
    public static Vector3 EvaluatePitchedEyeLocalOffset(float activePitchDegrees, bool isLocalOwner = true)
    {
        if (Mathf.Abs(activePitchDegrees) <= MIN_ANGLE_EPSILON) return Vector3.zero;
        if (isLocalOwner && activePitchDegrees > 0f)
            return PvpFirstPersonClearanceLogic.EvaluateLocalDownwardEyeOffset(activePitchDegrees);

        Vector3 lever = new Vector3(0f, EYE_PIVOT_DROP_METERS, EYE_PIVOT_BACK_METERS);
        Quaternion pitchRotation = Quaternion.AngleAxis(activePitchDegrees * EYE_PITCH_FOLLOW_RATIO, Vector3.right);
        Vector3 delta = pitchRotation * lever - lever;
        delta.z = Mathf.Clamp(delta.z, -MAX_EYE_BACKWARD_SHIFT, MAX_EYE_FORWARD_SHIFT);
        return delta;
    }

    /// <summary>计算单节脊椎骨骼叠加俯仰、侧倾后的局部旋转及更新后的世界旋转，由 IK 视图调用（无副作用）。</summary>
    public static Quaternion EvaluateVertebraLocalRotation(
        in PvpBonePoseSnapshot bone, in PvpRootAxes axes, Vector3 pitchLeanScale, out Quaternion updatedWorldRotation)
    {
        Quaternion worldDelta = Quaternion.AngleAxis(pitchLeanScale.x, axes.Right) *
                                Quaternion.AngleAxis(pitchLeanScale.y, axes.Forward);
        updatedWorldRotation = worldDelta * bone.BoneWorldRotation;
        Quaternion parentInverse = Quaternion.Inverse(bone.ParentWorldRotation);
        Quaternion localDelta = parentInverse * worldDelta * bone.ParentWorldRotation;
        return localDelta * bone.BoneLocalRotation;
    }

    /// <summary>叠加远端第三人称受击躯干震颤角至骨骼局部旋转，由 IK 视图在远端受击期间调用（无副作用）。</summary>
    public static Quaternion ApplyWorldJoltToBone(
        in PvpBonePoseSnapshot bone, in PvpRootAxes axes, Vector3 worldJoltAngles, out Quaternion updatedWorldRotation)
    {
        Quaternion worldJolt = Quaternion.AngleAxis(worldJoltAngles.x, axes.Right) *
                               Quaternion.AngleAxis(worldJoltAngles.y, axes.Up) *
                               Quaternion.AngleAxis(worldJoltAngles.z, axes.Forward);
        updatedWorldRotation = worldJolt * bone.BoneWorldRotation;
        Quaternion parentInverse = Quaternion.Inverse(bone.ParentWorldRotation);
        return (parentInverse * worldJolt * bone.ParentWorldRotation) * bone.BoneLocalRotation;
    }

    /// <summary>按脊椎层级索引（0=Spine, 1=Chest, 2=UpperChest）解算分配后的俯仰角与侧倾角，由 IK 视图调用（无副作用）。</summary>
    public static Vector2 ResolveVertebraPitchAndLean(in PvpTorsoPoseInput input, int vertebraIndex)
    {
        float pitchShare = !input.HasUpperChest
            ? (vertebraIndex == 0 ? SPINE_FALLBACK_PITCH_WEIGHT : CHEST_FALLBACK_PITCH_WEIGHT)
            : (vertebraIndex == 0 ? SPINE_PITCH_WEIGHT : (vertebraIndex == 1 ? CHEST_PITCH_WEIGHT : UPPER_CHEST_PITCH_WEIGHT));
        float leanShare = !input.HasUpperChest
            ? (vertebraIndex == 0 ? FALLBACK_SPINE_LEAN_WEIGHT : FALLBACK_CHEST_LEAN_WEIGHT)
            : (vertebraIndex == 0 ? SPINE_LEAN_WEIGHT : (vertebraIndex == 1 ? CHEST_LEAN_WEIGHT : UPPER_CHEST_LEAN_WEIGHT));
        float resolvedPitch = input.IsLocalOwner
            ? PvpFirstPersonClearanceLogic.ResolveLocalVertebraPitch(in input, vertebraIndex, pitchShare)
            : input.ActivePitch * pitchShare;
        return new Vector2(resolvedPitch, input.LeanTiltDegrees * leanShare);
    }

    /// <summary>计算仰俯与奔跑状态下的双侧锁骨协同旋转，消除低头及跑步看到断臂（无副作用）。</summary>
    public static Quaternion EvaluateClavicleLocalRotation(
        in PvpBonePoseSnapshot clavicle, in PvpRootAxes axes, in PvpTorsoPoseInput torso, bool isLeftClavicle)
    {
        if (axes.Up.sqrMagnitude < MIN_AXIS_SQR_MAGNITUDE) return clavicle.BoneLocalRotation;
        Vector2 yawAndRoll = torso.IsLocalOwner
            ? PvpFirstPersonClearanceLogic.ResolveLocalClavicleAngles(in torso, isLeftClavicle)
            : ResolveRemoteClavicleAngles(torso.ActivePitch, isLeftClavicle);
        if (Mathf.Abs(yawAndRoll.x) <= MIN_ANGLE_EPSILON && Mathf.Abs(yawAndRoll.y) <= MIN_ANGLE_EPSILON)
            return clavicle.BoneLocalRotation;

        Quaternion worldDelta = Quaternion.AngleAxis(yawAndRoll.x, axes.Up) * Quaternion.AngleAxis(yawAndRoll.y, axes.Forward);
        Quaternion parentInverse = Quaternion.Inverse(clavicle.ParentWorldRotation);
        return (parentInverse * worldDelta * clavicle.ParentWorldRotation) * clavicle.BoneLocalRotation;
    }

    /// <summary>解算当前武器的肩窝挂点、左右手模型空间握点贴合偏移、掌心托举角及手肘避让位（无副作用）。</summary>
    public static PvpWeaponGripSolution EvaluateWeaponGrip(in PvpWeaponGripInput input)
    {
        Vector3 mountHip = ResolveMountHipPosition(in input);
        bool isPistol = input.WeaponId == PISTOL_WEAPON_ID;
        bool isSniper = input.WeaponId == SNIPER_WEAPON_ID;
        Vector3 rightOffset = isPistol ? PistolRightGripOffset : isSniper ? SniperRightGripOffset : RifleRightGripOffset;
        Vector3 leftOffset = input.IsReloading
            ? Vector3.zero
            : (isPistol ? PistolLeftGripOffset : isSniper ? SniperLeftGripOffset : RifleLeftGripOffset);
        float roll = input.IsReloading || isPistol ? 0f : (isSniper ? SNIPER_STOCK_ROLL_DEGREES : RIFLE_FOREND_ROLL_DEGREES);
        if (!input.IsLocalOwner)
        {
            Vector3 remoteLeftElbow = isPistol ? PistolLeftElbowAimOffset : LongGunLeftElbowAimOffset;
            return new PvpWeaponGripSolution(mountHip, rightOffset, leftOffset, remoteLeftElbow).WithForendRoll(roll);
        }

        leftOffset = PvpFirstPersonClearanceLogic.AdjustLocalLeftGripAndRoll(in input, leftOffset, ref roll);
        PvpFirstPersonClearanceLogic.EvaluateLocalElbowOffsets(in input, out Vector3 rightElbow, out Vector3 leftElbow);
        return new PvpWeaponGripSolution(mountHip, rightOffset, leftOffset, leftElbow).WithForendRoll(roll).WithRightElbow(rightElbow);
    }

    private static Vector2 ResolveRemoteClavicleAngles(float activePitch, bool isLeftClavicle)
    {
        float upFactor = Mathf.InverseLerp(PITCH_UP_START_DEGREES, PITCH_UP_FULL_DEGREES, activePitch);
        float downFactor = Mathf.InverseLerp(PITCH_DOWN_START_DEGREES, PITCH_DOWN_FULL_DEGREES, activePitch);
        float yawDeg = isLeftClavicle
            ? LEFT_CLAVICLE_UP_PROTRACT_DEG * upFactor + LEFT_CLAVICLE_DOWN_RETRACT_DEG * downFactor
            : -RIGHT_CLAVICLE_DOWN_RETRACT_DEG * downFactor;
        float rollDeg = isLeftClavicle ? LEFT_CLAVICLE_UP_ELEVATE_DEG * upFactor : 0f;
        return new Vector2(yawDeg, rollDeg);
    }

    private static Vector3 ResolveMountHipPosition(in PvpWeaponGripInput input)
    {
        if (input.IsLocalOwner)
            return input.BaseHipPosition + PvpFirstPersonClearanceLogic.EvaluateLocalHipCompensation(in input);

        float hipWeight = 1f - input.Ads;
        float upFactor = Mathf.InverseLerp(PITCH_UP_START_DEGREES, PITCH_UP_FULL_DEGREES, input.ActivePitch);
        float downFactor = Mathf.InverseLerp(PITCH_DOWN_START_DEGREES, PITCH_DOWN_FULL_DEGREES, input.ActivePitch);
        Vector3 remotePitchDelta = (RemotePitchUpHipDelta * upFactor + RemotePitchDownHipDelta * downFactor) * hipWeight;
        Vector3 tpShoulderDelta = input.WeaponId == PISTOL_WEAPON_ID ? TpPistolHipDelta
            : input.WeaponId == SNIPER_WEAPON_ID ? TpSniperHipDelta : TpRifleHipDelta;
        return input.BaseHipPosition + tpShoulderDelta + TpAdsCheekWeldDelta * input.Ads + remotePitchDelta * REMOTE_PITCH_COMPENSATION_SCALE;
    }
}
