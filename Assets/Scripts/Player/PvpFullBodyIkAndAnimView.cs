using UnityEngine;

/// <summary>全身骨骼脊柱侧倾、受击震颤、瞄具眼点对齐与双手握把 IK 求解器。</summary>
internal sealed class PvpFullBodyIkSolver
{
    public void Solve(Animator animator, in PvpBodyIkContext ctx, Vector3 remoteHitFlinchAngles, Vector3 remoteHitMountOffset, bool hitActive)
    {
        ClearFootIk(animator);
        if (ctx.IsDead || ctx.Rig == null || ctx.Rig.RightGrip == null)
        {
            ClearUpperBodyIk(animator);
            return;
        }
        ApplySpineLeanAndJolt(animator, ctx.Root, ctx.EffectiveLean, ctx.LeanBodyAngle, ctx.IsLocalOwner, remoteHitFlinchAngles);
        AlignWeaponMount(in ctx, remoteHitMountOffset);
        ctx.Rig.ConstrainAimPresentation(ctx.EyePosition, ctx.AimRotation, 0.035f);
        ApplyHandAndElbowGoals(animator, in ctx);
        animator.SetLookAtWeight(!ctx.IsLocalOwner && hitActive ? 0.12f : 0.5f, 0.35f, 0.7f, 0f, 0.6f);
        animator.SetLookAtPosition(ctx.EyePosition + ctx.AimRotation * Vector3.forward * 10f);
    }

    private static void AlignWeaponMount(in PvpBodyIkContext ctx, Vector3 remoteHitMountOffset)
    {
        float pitchUpFactor = Mathf.InverseLerp(-18f, -65f, ctx.ActivePitch);
        Vector3 effectiveHip = ctx.HipPosition + new Vector3(0.06f, -0.11f, 0.11f) * (pitchUpFactor * (1f - ctx.Ads));
        if (!ctx.IsLocalOwner) effectiveHip += remoteHitMountOffset;
        ctx.Mount.SetPositionAndRotation(ctx.EyePosition + ctx.AimRotation * effectiveHip, ctx.AimRotation);
        if (ctx.Rig.Sight == null || ctx.Ads <= 0f) return;
        Vector3 desiredSight = ctx.EyePosition + ctx.AimRotation * new Vector3(0f, 0f, Mathf.Max(ctx.AimEyeRelief, ctx.Rig.SightEyeRelief));
        PvpWeaponModel model = ctx.Rig.ActiveModel;
        Vector3 pivot = model.proceduralPivot;
        Vector3 sightInModel = model.transform.InverseTransformPoint(ctx.Rig.Sight.position);
        Quaternion neutralLeanRot = Quaternion.Euler(model.neutralEuler + model.aimEuler * ctx.Ads) * Quaternion.Euler(0f, 0f, ctx.Rig.CurrentLeanRoll);
        Vector3 neutralSight = ctx.Mount.TransformPoint(model.neutralPosition + ctx.Rig.CurrentLeanPosition + pivot + neutralLeanRot * (sightInModel - pivot));
        ctx.Mount.position += (desiredSight - neutralSight) * ctx.Ads;
    }

    private static void ApplyHandAndElbowGoals(Animator animator, in PvpBodyIkContext ctx)
    {
        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0.85f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, ctx.EyePosition + ctx.AimRotation * new Vector3(0.36f, -0.46f, -0.02f));
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKPosition(AvatarIKGoal.RightHand, ctx.Rig.RightGrip.position);
        animator.SetIKRotation(AvatarIKGoal.RightHand, ctx.Rig.RightGrip.rotation * Quaternion.Euler(ctx.RightHandEuler));
        if (ctx.Rig.LeftGrip == null)
        {
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            return;
        }
        animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0.85f);
        animator.SetIKHintPosition(AvatarIKHint.LeftElbow, ctx.EyePosition + ctx.AimRotation * new Vector3(-0.22f, -0.56f, 0.06f));
        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, ctx.Rig.LeftGrip.position);
        animator.SetIKRotation(AvatarIKGoal.LeftHand, ctx.Rig.LeftGrip.rotation * Quaternion.Euler(ctx.LeftHandEuler));
    }

    private static void ApplySpineLeanAndJolt(Animator animator, Transform root, float lean, float leanBodyAngle, bool isLocalOwner, Vector3 joltAngles)
    {
        if (Mathf.Abs(lean) > 0.001f)
        {
            ApplyBoneTilt(animator, root, HumanBodyBones.Spine, -lean * leanBodyAngle * 0.45f);
            ApplyBoneTilt(animator, root, HumanBodyBones.Chest, -lean * leanBodyAngle * 0.55f);
        }
        if (!isLocalOwner && joltAngles.sqrMagnitude > 0.01f)
        {
            ApplyBoneLocalJolt(animator, root, HumanBodyBones.Spine, joltAngles * 0.45f);
            ApplyBoneLocalJolt(animator, root, HumanBodyBones.Chest, joltAngles * 0.55f);
        }
    }

    private static void ApplyBoneTilt(Animator animator, Transform root, HumanBodyBones boneId, float angleDegrees)
    {
        Transform bone = animator.GetBoneTransform(boneId);
        if (bone == null || bone.parent == null) return;
        Vector3 localFwd = bone.parent.InverseTransformDirection(root.forward);
        if (localFwd.sqrMagnitude >= 0.0001f)
            animator.SetBoneLocalRotation(boneId, Quaternion.AngleAxis(angleDegrees, localFwd.normalized) * bone.localRotation);
    }

    private static void ApplyBoneLocalJolt(Animator animator, Transform root, HumanBodyBones boneId, Vector3 worldAngles)
    {
        Transform bone = animator.GetBoneTransform(boneId);
        if (bone == null || bone.parent == null) return;
        Quaternion jolt = Quaternion.AngleAxis(worldAngles.x, bone.parent.InverseTransformDirection(root.right).normalized) *
                          Quaternion.AngleAxis(worldAngles.y, bone.parent.InverseTransformDirection(root.up).normalized) *
                          Quaternion.AngleAxis(worldAngles.z, bone.parent.InverseTransformDirection(root.forward).normalized);
        animator.SetBoneLocalRotation(boneId, jolt * bone.localRotation);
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

/// <summary>全身角色动画状态层与上半身动作/IK 协调视图，由 PvpFullBodyController 独占持有。</summary>
public sealed class PvpFullBodyIkAndAnimView
{
    private static readonly int MoveBlend = Animator.StringToHash("MoveBlend"), MoveSpeed = Animator.StringToHash("MoveSpeed");
    private static readonly int AimingX = Animator.StringToHash("AimingX"), AimingY = Animator.StringToHash("AimingY");
    private static readonly int ReloadSpeed = Animator.StringToHash("ReloadSpeed"), CrouchReloadSpeed = Animator.StringToHash("CrouchReloadSpeed"), EquipSpeed = Animator.StringToHash("EquipSpeed");
    private static readonly int ReloadState = Animator.StringToHash("UpperBody.Reload"), CrouchReloadState = Animator.StringToHash("UpperBody.CrouchReload"), EquipState = Animator.StringToHash("UpperBody.Equip");
    private static readonly int FireState = Animator.StringToHash("UpperBody.Fire"), CrouchFireState = Animator.StringToHash("UpperBody.CrouchFire");
    private static readonly int HitUpperState = Animator.StringToHash("UpperBody.HitUpper"), HitLowState = Animator.StringToHash("UpperBody.HitLow"), EmptyState = Animator.StringToHash("UpperBody.Empty");
    private static readonly int DieFrontState = Animator.StringToHash("Base Layer.DieFront"), DieBackState = Animator.StringToHash("Base Layer.DieBack");
    private static readonly int[] BodyStates =
    {
        Animator.StringToHash("Base Layer.Idle"), Animator.StringToHash("Base Layer.Move"),
        Animator.StringToHash("Base Layer.Hover"), Animator.StringToHash("Base Layer.Aiming"),
        Animator.StringToHash("Base Layer.CrouchIdle"), Animator.StringToHash("Base Layer.CrouchMove"),
    };

    private readonly PvpFullBodyIkSolver _ikSolver = new PvpFullBodyIkSolver();
    private Animator _animator;
    private Vector3 _remoteHitFlinchAngles, _remoteHitMountOffset;
    private float _reloadClipLen = 2f, _crouchReloadClipLen = 2f, _equipClipLen = 1f, _hitUpperClipLen = 0.45f, _hitLowClipLen = 0.45f;
    private float _hitReactionUntil, _fireAnimationUntil, _fireLayerTargetWeight;
    private int _animationState = -1, _handsIkLayer;

    public int CurrentAnimationState => _animationState;
    public int HandsIkLayer => _handsIkLayer;
    public bool IsFireAnimationActive => Time.time < _fireAnimationUntil;

    /// <summary>Awake 一次性绑定 Animator、解析 IK 图层索引并缓存动作片段时长。</summary>
    public void Initialize(Animator animator)
    {
        _animator = animator;
        _animator.applyRootMotion = false;
        _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        _handsIkLayer = Mathf.Max(0, _animator.GetLayerIndex("HandsIK"));
        if (_animator.runtimeAnimatorController == null) return;
        AnimationClip[] clips = _animator.runtimeAnimatorController.animationClips;
        for (int i = 0; i < clips.Length; i++)
        {
            string clipName = clips[i].name;
            if (clipName == "Reload") _reloadClipLen = clips[i].length;
            else if (clipName == "CrouchReload") _crouchReloadClipLen = clips[i].length;
            else if (clipName == "Equip") _equipClipLen = clips[i].length;
            else if (clipName == "HitUpper") _hitUpperClipLen = clips[i].length;
            else if (clipName == "HitLow") _hitLowClipLen = clips[i].length;
        }
    }

    /// <summary>重置受击抖动、动作权重与当前状态索引，由宿主 ResetView 调用。</summary>
    public void ResetState() { _remoteHitFlinchAngles = _remoteHitMountOffset = Vector3.zero; _animationState = -1; CancelActionAnimation(); }

    /// <summary>切换死亡倒地或复活待机动画，由宿主 SetDeadState 调用。</summary>
    public void SetDeadState(bool dead, bool fallForward)
    {
        _remoteHitFlinchAngles = _remoteHitMountOffset = Vector3.zero;
        CancelActionAnimation();
        if (!dead) { _animationState = -1; return; }
        if (_animator != null)
        {
            if (_animator.layerCount > 1) _animator.SetLayerWeight(1, 0f);
            _animator.CrossFadeInFixedTime(fallForward ? DieFrontState : DieBackState, 0.08f, 0);
        }
        _animationState = -2;
    }

    /// <summary>每帧更新基础移动层混合树与上半身图层过渡权重，由宿主 Update 调用。</summary>
    public void AnimateBody(float deltaTime, bool grounded, bool crouching, bool aiming, bool sprinting, bool actionActive, bool isLocalOwner, Vector2 move)
    {
        int nextState = ResolveLocomotionState(grounded, crouching, aiming, move.sqrMagnitude > 0.001f);
        if (nextState != _animationState)
        {
            if ((nextState == 1 || nextState == 5) && (_animationState < 0 || _animationState == 0 || _animationState == 2 || _animationState == 4))
            {
                _animator.SetFloat(AimingX, move.x); _animator.SetFloat(AimingY, move.y);
                _animator.SetFloat(MoveBlend, sprinting ? 1f : 0f); _animator.SetFloat(MoveSpeed, sprinting ? 1.18f : 1f);
            }
            _animator.CrossFadeInFixedTime(BodyStates[nextState], ResolveCrossFadeDuration(nextState, _animationState), 0);
            _animationState = nextState;
        }
        _animator.SetFloat(MoveBlend, sprinting ? 1f : 0f, 0.035f, deltaTime);
        _animator.SetFloat(MoveSpeed, sprinting ? 1.18f : 1f, 0.035f, deltaTime);
        _animator.SetFloat(AimingX, move.x, 0.035f, deltaTime);
        _animator.SetFloat(AimingY, move.y, 0.035f, deltaTime);
        DecayRemoteFlinchAndLayerWeight(deltaTime, actionActive, isLocalOwner);
    }

    /// <summary>播放受击上半身动画并注入远端躯干震颤，由宿主 PlayHitReaction 调用。</summary>
    public void PlayHitReaction(bool upperBody, Vector3 localShotDir, bool isLocalOwner, bool blockUpperBodyClip)
    {
        if (!isLocalOwner)
        {
            float pushPitch = Mathf.Clamp(localShotDir.z, -1f, 1f) * (upperBody ? 16f : 10f);
            float pushRoll = Mathf.Clamp(-localShotDir.x, -1f, 1f) * (upperBody ? 13f : 8f);
            _remoteHitFlinchAngles = Vector3.ClampMagnitude(_remoteHitFlinchAngles + new Vector3(pushPitch, Mathf.Clamp(localShotDir.x, -1f, 1f) * 9f, pushRoll), 24f);
            _remoteHitMountOffset = Vector3.ClampMagnitude(_remoteHitMountOffset + new Vector3(localShotDir.x * 0.045f, upperBody ? -0.045f : -0.025f, localShotDir.z * 0.055f), 0.09f);
        }
        if (_animator == null || _animator.layerCount < 2 || blockUpperBodyClip) return;
        float clipLen = upperBody ? _hitUpperClipLen : _hitLowClipLen;
        _hitReactionUntil = Time.time + Mathf.Clamp(clipLen * 0.45f, 0.22f, 0.48f);
        _animator.SetLayerWeight(1, Mathf.Max(_animator.GetLayerWeight(1), isLocalOwner ? 0.22f : 0.95f));
        _animator.CrossFadeInFixedTime(upperBody ? HitUpperState : HitLowState, 0.02f, 1, 0f);
    }

    /// <summary>播放站立或下蹲上半身开火动作，由宿主 PlayFireAnimation 调用。</summary>
    public void PlayFireAnimation(bool aimingNow, bool crouched, bool isLocalOwner, float ads, float shotInterval)
    {
        if (_animator == null || _animator.layerCount < 2) return;
        float weight = ResolveFireLayerWeight(isLocalOwner, aimingNow, ads);
        _fireLayerTargetWeight = weight;
        _fireAnimationUntil = Time.time + Mathf.Clamp(shotInterval * 1.5f, 0.16f, 0.34f);
        if (weight <= 0.005f || Time.time < _hitReactionUntil) return;
        _animator.SetLayerWeight(1, Mathf.Max(_animator.GetLayerWeight(1), weight));
        _animator.CrossFadeInFixedTime(crouched ? CrouchFireState : FireState, 0.02f, 1, 0f);
    }

    /// <summary>按目标换弹时长与已流逝进度播放换弹上半身动画，由宿主 PlayReloadAnimation 调用。</summary>
    public void PlayReloadAnimation(float duration, float elapsed, bool crouched)
    {
        if (_animator == null || _animator.layerCount < 2) return;
        float clipLen = crouched ? _crouchReloadClipLen : _reloadClipLen;
        float safeDuration = Mathf.Max(0.1f, duration);
        _animator.SetLayerWeight(1, 1f);
        _animator.SetFloat(crouched ? CrouchReloadSpeed : ReloadSpeed, clipLen / safeDuration);
        _animator.CrossFadeInFixedTime(crouched ? CrouchReloadState : ReloadState, Mathf.Min(0.1f, safeDuration * 0.1f), 1, Mathf.Clamp01(elapsed / safeDuration) * clipLen);
    }

    /// <summary>按切枪时长播放拔枪上半身动画，由宿主 PlayEquipAnimation 调用。</summary>
    public void PlayEquipAnimation(float duration)
    {
        if (_animator == null || _animator.layerCount < 2) return;
        float safeDuration = Mathf.Max(0.1f, duration);
        _animator.SetLayerWeight(1, 1f);
        _animator.SetFloat(EquipSpeed, _equipClipLen / safeDuration);
        _animator.CrossFadeInFixedTime(EquipState, Mathf.Min(0.1f, safeDuration * 0.1f), 1, 0f);
    }

    /// <summary>立即中止上半身动作并切回空白态，由宿主 CancelActionAnimation 调用。</summary>
    public void CancelActionAnimation()
    {
        _hitReactionUntil = _fireAnimationUntil = _fireLayerTargetWeight = 0f;
        if (_animator != null && _animator.layerCount >= 2) { _animator.SetLayerWeight(1, 0f); _animator.Play(EmptyState, 1, 0f); }
    }

    /// <summary>在 HandsIK 图层执行武器挂点瞄具对齐与双手 IK 求解，由宿主 OnAnimatorIK 调用。</summary>
    public void SolveIk(in PvpBodyIkContext ctx) =>
        _ikSolver.Solve(_animator, in ctx, _remoteHitFlinchAngles, _remoteHitMountOffset, Time.time < _hitReactionUntil);

    private void DecayRemoteFlinchAndLayerWeight(float deltaTime, bool actionActive, bool isLocalOwner)
    {
        float flinchDecay = 1f - Mathf.Exp(-14f * deltaTime);
        _remoteHitFlinchAngles = Vector3.Lerp(_remoteHitFlinchAngles, Vector3.zero, flinchDecay);
        _remoteHitMountOffset = Vector3.Lerp(_remoteHitMountOffset, Vector3.zero, flinchDecay);
        if (_animator.layerCount <= 1) return;
        float targetWeight = ResolveUpperBodyTargetWeight(actionActive, isLocalOwner);
        float currentWeight = _animator.GetLayerWeight(1);
        _animator.SetLayerWeight(1, Mathf.MoveTowards(currentWeight, targetWeight, deltaTime * (targetWeight > currentWeight ? 28f : 12f)));
    }

    private float ResolveUpperBodyTargetWeight(bool actionActive, bool isLocalOwner)
    {
        if (actionActive) return 1f;
        if (Time.time < _hitReactionUntil) return isLocalOwner ? 0.22f : 0.85f;
        return Time.time < _fireAnimationUntil ? _fireLayerTargetWeight : 0f;
    }

    private static float ResolveFireLayerWeight(bool isLocalOwner, bool aimingNow, float ads)
    {
        if (!isLocalOwner) return aimingNow ? 0.65f : 0.85f;
        return ads > 0.35f || aimingNow ? 0f : 0.22f * (1f - ads);
    }

    private static int ResolveLocomotionState(bool grounded, bool crouching, bool aiming, bool moving)
    {
        if (!grounded) return 2;
        if (crouching) return moving ? 5 : 4;
        if (aiming) return 3;
        return moving ? 1 : 0;
    }

    private static float ResolveCrossFadeDuration(int nextState, int previousState)
    {
        if (nextState == 2) return 0.04f;
        return previousState == 2 ? 0.06f : 0.065f;
    }
}
