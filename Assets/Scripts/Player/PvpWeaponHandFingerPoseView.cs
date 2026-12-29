using UnityEngine;

/// <summary>不同枪械左右手十指三节指骨握持弯曲角纯数学计算器（Logic 层）。</summary>
internal static class PvpFingerGripPoseLogic
{
    private const byte PISTOL_WEAPON_ID = 1;
    private const int THUMB_INDEX = 0;
    private const int TRIGGER_FINGER_INDEX = 1;

    /// <summary>按武器类型、左右手、手指序号（0=拇指..4=小指）与指节序号（0..2）计算相对绑定态的握枪旋转（无副作用）。</summary>
    public static Quaternion EvaluateJointDelta(
        byte weaponId, bool isLeftHand, Vector2Int fingerAndPhalanx, bool isReloading)
    {
        int finger = fingerAndPhalanx.x;
        int phalanx = fingerAndPhalanx.y;
        if (!isLeftHand) return EvaluateRightHandJoint(finger, phalanx);
        if (isReloading) return EvaluateLeftReloadJoint(finger, phalanx);
        if (weaponId == PISTOL_WEAPON_ID) return EvaluateLeftPistolJoint(finger, phalanx);
        return EvaluateLeftForendCradleJoint(finger, phalanx);
    }

    private static Quaternion EvaluateRightHandJoint(int finger, int phalanx)
    {
        if (finger == THUMB_INDEX)
        {
            if (phalanx == 0) return Quaternion.Euler(0f, -14f, -24f);
            return Quaternion.Euler(0f, 0f, phalanx == 1 ? -30f : -20f);
        }
        if (finger == TRIGGER_FINGER_INDEX)
        {
            float triggerCurl = phalanx == 0 ? 24f : (phalanx == 1 ? 46f : 26f);
            return Quaternion.Euler(0f, 0f, -triggerCurl);
        }
        int step = finger - 2;
        float gripCurl = phalanx == 0 ? 50f + step * 4f : (phalanx == 1 ? 60f + step * 3f : 36f + step * 3f);
        return Quaternion.Euler(0f, 0f, -gripCurl);
    }

    private static Quaternion EvaluateLeftForendCradleJoint(int finger, int phalanx)
    {
        if (finger == THUMB_INDEX)
        {
            if (phalanx == 0) return Quaternion.Euler(0f, 16f, -22f);
            return Quaternion.Euler(0f, 0f, phalanx == 1 ? -18f : -12f);
        }
        int step = finger - 1;
        float cradleCurl = phalanx == 0 ? 34f + step * 4f : (phalanx == 1 ? 44f + step * 3f : 24f + step * 2f);
        return Quaternion.Euler(0f, 0f, -cradleCurl);
    }

    private static Quaternion EvaluateLeftPistolJoint(int finger, int phalanx)
    {
        if (finger == THUMB_INDEX)
        {
            if (phalanx == 0) return Quaternion.Euler(0f, 18f, -16f);
            return Quaternion.Euler(0f, 0f, phalanx == 1 ? -12f : -8f);
        }
        float cupCurl = phalanx == 0 ? 46f : (phalanx == 1 ? 54f : 32f);
        return Quaternion.Euler(0f, 0f, -cupCurl);
    }

    private static Quaternion EvaluateLeftReloadJoint(int finger, int phalanx)
    {
        if (finger == THUMB_INDEX)
        {
            if (phalanx == 0) return Quaternion.Euler(0f, 14f, -22f);
            return Quaternion.Euler(0f, 0f, phalanx == 1 ? -24f : -16f);
        }
        float pinchCurl = phalanx == 0 ? 36f : (phalanx == 1 ? 46f : 24f);
        return Quaternion.Euler(0f, 0f, -pinchCurl);
    }
}

/// <summary>全身角色脊椎/锁骨骨骼缓存与十指握枪姿态应用视图组件（View 层），Awake 一次性缓存避免热路径查询。</summary>
internal sealed class PvpWeaponHandFingerPoseView
{
    private const float MIN_JOLT_SQR_MAGNITUDE = 0.01f;
    private const float SPINE_JOLT_SHARE = 0.35f;
    private const float CHEST_JOLT_SHARE = 0.35f;
    private const float UPPER_CHEST_JOLT_SHARE = 0.30f;
    private const float FALLBACK_SPINE_JOLT_SHARE = 0.45f;
    private const float FALLBACK_CHEST_JOLT_SHARE = 0.55f;

    private static readonly HumanBodyBones[] FingerBoneTable =
    {
        HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
        HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
        HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
        HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
        HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
        HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
        HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
        HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
        HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
        HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
    };

    private struct CachedFingerBone
    {
        public Transform Transform;
        public Quaternion BindLocalRotation;
        public int FingerIndex;
        public int PhalanxIndex;
        public bool IsLeftHand;
    }

    private readonly CachedFingerBone[] _fingers = new CachedFingerBone[30];
    private Transform _spine;
    private Transform _chest;
    private Transform _upperChest;
    private Transform _leftShoulder;
    private Transform _rightShoulder;
    private int _fingerCount;

    public bool HasUpperChest => _upperChest != null;

    /// <summary>在唤醒阶段一次性缓存脊椎、锁骨与三十节手指骨骼的初始中性局部旋转（无每帧分配）。</summary>
    public void Initialize(Animator animator)
    {
        _fingerCount = 0;
        if (animator == null || !animator.isHuman) return;

        _spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        _chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        _upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        _leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
        _rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
        CacheFingerBindRotations(animator);
    }

    private struct TorsoChainContext
    {
        public Animator Animator;
        public PvpRootAxes Axes;
        public PvpTorsoPoseInput Input;
        public Quaternion CumulativeDelta;
        public bool ApplyRemoteJolt;
    }

    /// <summary>在 OnAnimatorIK 阶段串联写入脊椎多节俯仰、侧倾、受击震颤与双侧锁骨避让旋转。</summary>
    public void ApplyTorsoAndClavicleIk(Animator animator, Transform root, in PvpTorsoPoseInput input)
    {
        if (animator == null || root == null) return;
        TorsoChainContext chain = new TorsoChainContext
        {
            Animator = animator,
            Axes = new PvpRootAxes(root.right, root.up, root.forward),
            Input = input,
            CumulativeDelta = Quaternion.identity,
            ApplyRemoteJolt = !input.IsLocalOwner && input.RemoteJoltAngles.sqrMagnitude > MIN_JOLT_SQR_MAGNITUDE,
        };
        ApplyVertebraChain(ref chain);
        ApplyClavicle(in chain, HumanBodyBones.LeftShoulder, _leftShoulder);
        ApplyClavicle(in chain, HumanBodyBones.RightShoulder, _rightShoulder);
    }

    /// <summary>在 LateUpdate（动画与 IK 结算后）覆盖手指开掌动作为贴合枪械护木与握把的握持手型。</summary>
    public void ApplyLateFingerGrip(byte weaponId, bool isReloading, bool hasActiveWeapon)
    {
        if (!hasActiveWeapon || _fingerCount == 0) return;
        for (int i = 0; i < _fingerCount; i++)
        {
            CachedFingerBone entry = _fingers[i];
            if (entry.Transform == null) continue;
            Vector2Int indexPair = new Vector2Int(entry.FingerIndex, entry.PhalanxIndex);
            Quaternion delta = PvpFingerGripPoseLogic.EvaluateJointDelta(weaponId, entry.IsLeftHand, indexPair, isReloading);
            entry.Transform.localRotation = entry.BindLocalRotation * delta;
        }
    }

    private void CacheFingerBindRotations(Animator animator)
    {
        for (int i = 0; i < FingerBoneTable.Length; i++)
        {
            Transform bone = animator.GetBoneTransform(FingerBoneTable[i]);
            if (bone == null) continue;
            bool isLeft = i < 15;
            int localIndex = isLeft ? i : i - 15;
            _fingers[_fingerCount++] = new CachedFingerBone
            {
                Transform = bone,
                BindLocalRotation = bone.localRotation,
                FingerIndex = localIndex / 3,
                PhalanxIndex = localIndex % 3,
                IsLeftHand = isLeft,
            };
        }
    }

    private void ApplyVertebraChain(ref TorsoChainContext chain)
    {
        ApplyVertebraStep(ref chain, HumanBodyBones.Spine, _spine, 0);
        ApplyVertebraStep(ref chain, HumanBodyBones.Chest, _chest, 1);
        if (_upperChest != null)
            ApplyVertebraStep(ref chain, HumanBodyBones.UpperChest, _upperChest, 2);
    }

    private static void ApplyVertebraStep(
        ref TorsoChainContext chain, HumanBodyBones boneId, Transform bone, int vertebraIndex)
    {
        if (bone == null || bone.parent == null) return;
        Vector2 pitchAndLean = PvpUpperBodyPoseLogic.ResolveVertebraPitchAndLean(in chain.Input, vertebraIndex);
        Quaternion parentWorld = chain.CumulativeDelta * bone.parent.rotation;
        Quaternion boneWorld = chain.CumulativeDelta * bone.rotation;
        PvpBonePoseSnapshot snapshot = new PvpBonePoseSnapshot(parentWorld, boneWorld, bone.localRotation);
        Quaternion localRot = PvpUpperBodyPoseLogic.EvaluateVertebraLocalRotation(
            in snapshot, in chain.Axes, new Vector3(pitchAndLean.x, pitchAndLean.y, 0f), out Quaternion updatedWorld);

        if (chain.ApplyRemoteJolt)
        {
            float joltShare = ResolveJoltShare(chain.Input.HasUpperChest, vertebraIndex);
            PvpBonePoseSnapshot postPitch = new PvpBonePoseSnapshot(parentWorld, updatedWorld, localRot);
            localRot = PvpUpperBodyPoseLogic.ApplyWorldJoltToBone(
                in postPitch, in chain.Axes, chain.Input.RemoteJoltAngles * joltShare, out updatedWorld);
        }

        chain.Animator.SetBoneLocalRotation(boneId, localRot);
        chain.CumulativeDelta = updatedWorld * Quaternion.Inverse(bone.rotation);
    }

    private static void ApplyClavicle(in TorsoChainContext chain, HumanBodyBones boneId, Transform clavicle)
    {
        if (clavicle == null || clavicle.parent == null) return;
        bool isLeft = boneId == HumanBodyBones.LeftShoulder;
        PvpBonePoseSnapshot snapshot = new PvpBonePoseSnapshot(
            chain.CumulativeDelta * clavicle.parent.rotation, chain.CumulativeDelta * clavicle.rotation, clavicle.localRotation);
        Quaternion localRot = PvpUpperBodyPoseLogic.EvaluateClavicleLocalRotation(
            in snapshot, in chain.Axes, in chain.Input, isLeft);
        chain.Animator.SetBoneLocalRotation(boneId, localRot);
    }

    private static float ResolveJoltShare(bool hasUpperChest, int vertebraIndex)
    {
        if (!hasUpperChest) return vertebraIndex == 0 ? FALLBACK_SPINE_JOLT_SHARE : FALLBACK_CHEST_JOLT_SHARE;
        return vertebraIndex == 0 ? SPINE_JOLT_SHARE : (vertebraIndex == 1 ? CHEST_JOLT_SHARE : UPPER_CHEST_JOLT_SHARE);
    }
}
