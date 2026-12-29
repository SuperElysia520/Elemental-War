using UnityEngine;

/// <summary>远端第三人称受击躯干震颤角与武器挂点偏移快照（Data 层）。</summary>
internal readonly struct PvpRemoteIkFlinch
{
    public Vector3 Angles { get; }
    public Vector3 MountOffset { get; }
    public bool IsHitActive { get; }

    public PvpRemoteIkFlinch(Vector3 angles, Vector3 mountOffset, bool isHitActive)
    {
        Angles = angles;
        MountOffset = mountOffset;
        IsHitActive = isHitActive;
    }
}

/// <summary>全身骨骼脊柱俯仰侧倾、锁骨协同、瞄具眼点对齐与双手托枪握把 IK 求解器（View 层）。</summary>
internal sealed class PvpFullBodyIkSolver
{
    private const float NEAR_CLIP_CLEARANCE_PLANE = 0.035f;
    private const float ELBOW_HINT_WEIGHT = 0.85f;
    private const float HIT_LOOK_WEIGHT = 0.20f;
    private const float NORMAL_LOOK_WEIGHT = 0.80f;
    private const float HEAD_LOOK_WEIGHT = 0.85f;
    private const float LOOK_CLAMP_WEIGHT = 0.50f;
    private const float LOOK_TARGET_DISTANCE = 10f;
    private const float MIN_ROLL_EPSILON = 0.01f;

    private readonly PvpWeaponHandFingerPoseView _boneView = new PvpWeaponHandFingerPoseView();

    /// <summary>唤醒阶段一次性初始化躯干、锁骨与十指骨骼缓存，由宿主动画视图初始化时调用。</summary>
    public void Initialize(Animator animator) => _boneView.Initialize(animator);

    /// <summary>在 LateUpdate 阶段覆盖左右手十指握持弯曲姿态，由宿主动画视图每帧后置调用。</summary>
    public void ApplyLateFingerGrip(byte weaponId, bool isReloading, bool hasActiveWeapon) =>
        _boneView.ApplyLateFingerGrip(weaponId, isReloading, hasActiveWeapon);

    /// <summary>在 OnAnimatorIK 阶段串联执行躯干锁骨避让、武器挂点对齐与双手握把 IK 求解，由宿主动画视图调用。</summary>
    public void Solve(Animator animator, in PvpBodyIkContext ctx, in PvpRemoteIkFlinch remoteFlinch)
    {
        ClearFootIk(animator);
        if (ctx.IsDead || ctx.Rig == null || ctx.Rig.RightGrip == null)
        {
            ClearUpperBodyIk(animator);
            return;
        }

        PvpWeaponGripSolution gripSolution = ApplyTorsoAndResolveGrip(animator, in ctx, remoteFlinch.Angles);
        AlignWeaponMount(in ctx, in gripSolution, remoteFlinch.MountOffset);
        if (ctx.IsLocalOwner)
            ctx.Rig.ConstrainAimPresentation(ctx.EyePosition, ctx.AimRotation, NEAR_CLIP_CLEARANCE_PLANE);
        ApplyHandAndElbowGoals(animator, in ctx, in gripSolution);

        float lookWeight = !ctx.IsLocalOwner && remoteFlinch.IsHitActive ? HIT_LOOK_WEIGHT : NORMAL_LOOK_WEIGHT;
        animator.SetLookAtWeight(lookWeight, 0f, HEAD_LOOK_WEIGHT, 0f, LOOK_CLAMP_WEIGHT);
        animator.SetLookAtPosition(ctx.EyePosition + ctx.AimRotation * Vector3.forward * LOOK_TARGET_DISTANCE);
    }

    private PvpWeaponGripSolution ApplyTorsoAndResolveGrip(
        Animator animator, in PvpBodyIkContext ctx, Vector3 remoteJoltAngles)
    {
        float sprintProgress = ctx.Rig.SprintProgress;
        byte torsoFlags = PvpTorsoPoseInput.PackFlags(_boneView.HasUpperChest, ctx.IsLocalOwner);
        PvpTorsoPoseInput torsoInput = new PvpTorsoPoseInput(
            new Vector2(ctx.ActivePitch, -ctx.EffectiveLean * ctx.LeanBodyAngle),
            new Vector2(ctx.EffectiveLean, sprintProgress), remoteJoltAngles, torsoFlags);
        _boneView.ApplyTorsoAndClavicleIk(animator, ctx.Root, in torsoInput);

        byte gripFlags = PvpWeaponGripInput.PackFlags(ctx.IsLocalOwner, ctx.Rig.IsReloading);
        PvpWeaponGripInput gripInput = new PvpWeaponGripInput(
            ctx.HipPosition, new Vector4(ctx.ActivePitch, ctx.Ads, sprintProgress, ctx.EffectiveLean),
            ctx.Rig.ActiveWeaponId, gripFlags);
        return PvpUpperBodyPoseLogic.EvaluateWeaponGrip(in gripInput);
    }

    private static void AlignWeaponMount(
        in PvpBodyIkContext ctx, in PvpWeaponGripSolution grip, Vector3 remoteHitMountOffset)
    {
        Vector3 effectiveHip = grip.MountHipPosition;
        if (!ctx.IsLocalOwner) effectiveHip += remoteHitMountOffset;
        ctx.Mount.SetPositionAndRotation(ctx.EyePosition + ctx.AimRotation * effectiveHip, ctx.AimRotation);
        if (!ctx.IsLocalOwner || ctx.Rig.Sight == null || ctx.Ads <= 0f) return;

        float eyeRelief = Mathf.Max(ctx.AimEyeRelief, ctx.Rig.SightEyeRelief);
        Vector3 desiredSight = ctx.EyePosition + ctx.AimRotation * new Vector3(0f, 0f, eyeRelief);
        PvpWeaponModel model = ctx.Rig.ActiveModel;
        Vector3 pivot = model.proceduralPivot;
        Vector3 sightInModel = model.transform.InverseTransformPoint(ctx.Rig.Sight.position);
        Quaternion neutralLeanRot = Quaternion.Euler(model.neutralEuler + model.aimEuler * ctx.Ads) *
                                    Quaternion.Euler(0f, 0f, ctx.Rig.CurrentLeanRoll);
        Vector3 neutralSight = ctx.Mount.TransformPoint(
            model.neutralPosition + ctx.Rig.CurrentLeanPosition + pivot + neutralLeanRot * (sightInModel - pivot));
        ctx.Mount.position += (desiredSight - neutralSight) * ctx.Ads;
    }

    private static void ApplyHandAndElbowGoals(
        Animator animator, in PvpBodyIkContext ctx, in PvpWeaponGripSolution grip)
    {
        PvpWeaponModel model = ctx.Rig.ActiveModel;
        Transform modelTransform = model != null ? model.transform : ctx.Mount;
        Vector3 rightTarget = ctx.Rig.RightGrip.position + modelTransform.TransformVector(grip.RightGripModelOffset);
        Quaternion rightRotation = ctx.Rig.RightGrip.rotation * Quaternion.Euler(ctx.RightHandEuler);

        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, ELBOW_HINT_WEIGHT);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, ctx.EyePosition + ctx.AimRotation * grip.RightElbowAimOffset);
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKPosition(AvatarIKGoal.RightHand, rightTarget);
        animator.SetIKRotation(AvatarIKGoal.RightHand, rightRotation);
        ApplyLeftHandGoal(animator, in ctx, in grip, modelTransform);
    }

    private static void ApplyLeftHandGoal(
        Animator animator, in PvpBodyIkContext ctx, in PvpWeaponGripSolution grip, Transform modelTransform)
    {
        if (ctx.Rig.LeftGrip == null)
        {
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            return;
        }

        Vector3 leftTarget = ctx.Rig.LeftGrip.position + modelTransform.TransformVector(grip.LeftGripModelOffset);
        Quaternion cradleRoll = Mathf.Abs(grip.LeftForendRollDegrees) > MIN_ROLL_EPSILON
            ? Quaternion.AngleAxis(grip.LeftForendRollDegrees, modelTransform.forward)
            : Quaternion.identity;
        Quaternion leftRotation = cradleRoll * (ctx.Rig.LeftGrip.rotation * Quaternion.Euler(ctx.LeftHandEuler));

        animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, ELBOW_HINT_WEIGHT);
        animator.SetIKHintPosition(AvatarIKHint.LeftElbow, ctx.EyePosition + ctx.AimRotation * grip.LeftElbowAimOffset);
        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, leftTarget);
        animator.SetIKRotation(AvatarIKGoal.LeftHand, leftRotation);
    }

    private static void ClearFootIk(Animator animator)
    {
        animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
        animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
    }

    private static void ClearUpperBodyIk(Animator animator)
    {
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
        animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
        animator.SetLookAtWeight(0f);
    }
}
