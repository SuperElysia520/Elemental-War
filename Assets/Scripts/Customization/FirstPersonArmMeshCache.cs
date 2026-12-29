using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>第一人称蒙皮渲染器网格裁剪类别枚举。</summary>
internal enum FirstPersonArmCutKind : byte
{
    None = 0,
    FullArmsCapped = 1,
    WristAndHandsCapped = 2,
    GarmentSleeves = 3,
}

/// <summary>第一人称手臂与衣袖平滑封口网格按需构建与生命周期缓存器。</summary>
internal sealed class FirstPersonArmMeshCache
{
    private const string BODY_RENDERER_PREFIX = "Body_";
    private const string JACKET_RENDERER_NAME = "Rifle_Jacket";
    private const string SPORTS_TOP_RENDERER_NAME = "Sportswear_Top";
    private const string VEST_MESH_NAME = "UtilityVest";
    private const string SHORT_SLEEVE_MESH_NAME = "ShortSleeves";
    private const string LAYERED_SPORT_MESH_NAME = "SportUnderJacket";
    private const string LEFT_FOREARM_TWIST_NAME = "lowerarm_twist_01_l";
    private const string RIGHT_FOREARM_TWIST_NAME = "lowerarm_twist_01_r";
    private const string WEAPON_MOUNT_NAME = "FullBodyWeaponMount";
    private const string PREVIEW_WEAPON_SOCKET_NAME = "Hand_R_Socket";
    // 过滤超过半数权重归属锁骨与上胸的肩口领圈三角面，避免大俯角或抬手时衣领残片向镜头外翻暴露断口。
    private const float SKIN_WEIGHT_THRESHOLD = 0.52f;
    private const float SLEEVE_WEIGHT_THRESHOLD = 0.62f;

    private readonly struct CacheKey : IEquatable<CacheKey>
    {
        public readonly int MeshId;
        public readonly FirstPersonArmCutKind Kind;

        public CacheKey(int meshId, FirstPersonArmCutKind kind) { MeshId = meshId; Kind = kind; }
        public bool Equals(CacheKey other) => MeshId == other.MeshId && Kind == other.Kind;
        public override bool Equals(object obj) => obj is CacheKey other && Equals(other);
        public override int GetHashCode() => (MeshId * 397) ^ (int)Kind;
    }

    private struct ArmBoneClassifier
    {
        public bool[] LeftTarget;
        public bool[] RightTarget;
        public bool[] LeftArmSide;
        public bool[] RightArmSide;
        public int LeftCapIndex;
        public int RightCapIndex;
    }

    private readonly Dictionary<CacheKey, Mesh> _cachedMeshes = new Dictionary<CacheKey, Mesh>();

    /// <summary>判断角色当前是否启用了长袖外套渲染器，以决定内部皮肤仅保留手腕手掌或完整双臂（无副作用）。</summary>
    public static bool HasActiveLongSleeveJacket(List<Renderer> renderers)
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            SkinnedMeshRenderer skin = renderers[i] as SkinnedMeshRenderer;
            bool isActiveJacket = skin != null && skin.enabled && skin.gameObject.activeInHierarchy &&
                                  skin.name == JACKET_RENDERER_NAME && skin.sharedMesh != null;
            if (!isActiveJacket) continue;
            string meshName = skin.sharedMesh.name;
            if (meshName != VEST_MESH_NAME && meshName != SHORT_SLEEVE_MESH_NAME)
                return true;
        }
        return false;
    }

    /// <summary>按渲染器与当前网格名称解析第一人称裁剪模式（无袖躯干返回 None 转为纯阴影）。</summary>
    public static FirstPersonArmCutKind ResolveCutKind(SkinnedMeshRenderer skin, bool hasLongSleeveJacket)
    {
        if (skin == null || skin.sharedMesh == null) return FirstPersonArmCutKind.None;
        string rendererName = skin.name;
        string meshName = skin.sharedMesh.name;
        if (rendererName.StartsWith(BODY_RENDERER_PREFIX, StringComparison.Ordinal))
            return hasLongSleeveJacket ? FirstPersonArmCutKind.WristAndHandsCapped : FirstPersonArmCutKind.FullArmsCapped;
        if (rendererName == JACKET_RENDERER_NAME)
            return meshName == VEST_MESH_NAME ? FirstPersonArmCutKind.None : FirstPersonArmCutKind.GarmentSleeves;
        if (rendererName == SPORTS_TOP_RENDERER_NAME)
            return meshName == LAYERED_SPORT_MESH_NAME ? FirstPersonArmCutKind.None : FirstPersonArmCutKind.GarmentSleeves;
        return FirstPersonArmCutKind.None;
    }

    /// <summary>获取或一次性生成指定蒙皮与裁剪模式的平滑封口第一人称网格。</summary>
    public Mesh GetOrCreate(SkinnedMeshRenderer skin, Animator animator, FirstPersonArmCutKind kind)
    {
        if (kind == FirstPersonArmCutKind.None || skin == null || skin.sharedMesh == null || animator == null)
            return null;
        Mesh source = skin.sharedMesh;
        CacheKey key = new CacheKey(source.GetInstanceID(), kind);
        if (_cachedMeshes.TryGetValue(key, out Mesh cached)) return cached;

        ArmBoneClassifier classifier = BuildBoneClassifier(skin.bones, animator, kind);
        float threshold = kind == FirstPersonArmCutKind.GarmentSleeves ? SLEEVE_WEIGHT_THRESHOLD : SKIN_WEIGHT_THRESHOLD;
        FirstPersonArmCutWeights weights = EvaluateVertexWeights(source, in classifier, threshold);
        bool sealRings = kind != FirstPersonArmCutKind.GarmentSleeves;
        Mesh built = FirstPersonArmMeshCutter.BuildClippedMesh(source, in weights, sealRings);
        _cachedMeshes[key] = built;
        return built;
    }

    /// <summary>销毁缓存内全部运行时生成的第一人称裁剪网格，由宿主外观组件销毁或重配时调用。</summary>
    public void DisposeAll()
    {
        foreach (KeyValuePair<CacheKey, Mesh> entry in _cachedMeshes)
        {
            if (entry.Value == null) continue;
            if (Application.isPlaying) Object.Destroy(entry.Value);
            else Object.DestroyImmediate(entry.Value);
        }
        _cachedMeshes.Clear();
    }

    /// <summary>判断变换节点是否从属于运行时武器挂点或预览武器节点，避免误裁剪枪械渲染器（无副作用）。</summary>
    public static bool IsWeaponRenderer(Transform node)
    {
        while (node != null)
        {
            bool isWeaponNode = node.name == WEAPON_MOUNT_NAME ||
                                node.name == PREVIEW_WEAPON_SOCKET_NAME ||
                                node.TryGetComponent(out PvpWeaponModel _);
            if (isWeaponNode) return true;
            node = node.parent;
        }
        return false;
    }

    private static ArmBoneClassifier BuildBoneClassifier(
        Transform[] bones, Animator animator, FirstPersonArmCutKind kind)
    {
        Transform leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        Transform leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        Transform rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        bool wristOnly = kind == FirstPersonArmCutKind.WristAndHandsCapped;

        ArmBoneClassifier result = new ArmBoneClassifier
        {
            LeftTarget = new bool[bones.Length],
            RightTarget = new bool[bones.Length],
            LeftArmSide = new bool[bones.Length],
            RightArmSide = new bool[bones.Length],
            LeftCapIndex = FindBoneIndex(bones, wristOnly ? leftLower : leftUpper),
            RightCapIndex = FindBoneIndex(bones, wristOnly ? rightLower : rightUpper),
        };
        PopulateTargetBoneMasks(bones, animator, wristOnly, ref result);
        return result;
    }

    private static void PopulateTargetBoneMasks(
        Transform[] bones, Animator animator, bool wristOnly, ref ArmBoneClassifier result)
    {
        Transform leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        for (int i = 0; i < bones.Length; i++)
        {
            Transform bone = bones[i];
            if (bone == null) continue;
            result.LeftArmSide[i] = IsInSubtree(bone, leftUpper);
            result.RightArmSide[i] = IsInSubtree(bone, rightUpper);
            result.LeftTarget[i] = wristOnly ? (IsInSubtree(bone, leftHand) || bone.name == LEFT_FOREARM_TWIST_NAME) : result.LeftArmSide[i];
            result.RightTarget[i] = wristOnly ? (IsInSubtree(bone, rightHand) || bone.name == RIGHT_FOREARM_TWIST_NAME) : result.RightArmSide[i];
        }
    }

    private static FirstPersonArmCutWeights EvaluateVertexWeights(
        Mesh source, in ArmBoneClassifier classifier, float threshold)
    {
        BoneWeight[] boneWeights = source.boneWeights;
        int count = source.vertexCount;
        float[] distances = new float[count];
        bool[] isLeft = new bool[count];
        for (int i = 0; i < count; i++)
        {
            BoneWeight bw = i < boneWeights.Length ? boneWeights[i] : default;
            float leftTargetSum = SumMask(in bw, classifier.LeftTarget);
            float rightTargetSum = SumMask(in bw, classifier.RightTarget);
            distances[i] = (leftTargetSum + rightTargetSum) - threshold;
            isLeft[i] = SumMask(in bw, classifier.LeftArmSide) >= SumMask(in bw, classifier.RightArmSide);
        }
        return new FirstPersonArmCutWeights(distances, isLeft, classifier.LeftCapIndex, classifier.RightCapIndex);
    }

    private static float SumMask(in BoneWeight bw, bool[] mask)
    {
        int len = mask.Length;
        float total = bw.boneIndex0 < len && mask[bw.boneIndex0] ? bw.weight0 : 0f;
        if (bw.boneIndex1 < len && mask[bw.boneIndex1]) total += bw.weight1;
        if (bw.boneIndex2 < len && mask[bw.boneIndex2]) total += bw.weight2;
        if (bw.boneIndex3 < len && mask[bw.boneIndex3]) total += bw.weight3;
        return total;
    }

    private static bool IsInSubtree(Transform candidate, Transform subtreeRoot) =>
        candidate != null && subtreeRoot != null && (candidate == subtreeRoot || candidate.IsChildOf(subtreeRoot));

    private static int FindBoneIndex(Transform[] bones, Transform target)
    {
        if (target == null) return -1;
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] == target) return i;
        return -1;
    }
}
