using System;
using UnityEngine;

/// <summary>下挂激光指示器渲染参数包（支持远端/预览导轨直射与本地第一人称准心归零）。</summary>
public readonly struct PvpLaserBeamRequest
{
    public Ray AimRay { get; }
    public Transform IgnoreRoot { get; }
    public float MaxDistance { get; }
    public float ConvergenceWeight { get; }
    public bool IsActive { get; }
    public bool HasAimRay { get; }

    private PvpLaserBeamRequest(Ray aimRay, Transform ignoreRoot, Vector2 distAndWeight, byte flags)
    {
        AimRay = aimRay;
        IgnoreRoot = ignoreRoot;
        MaxDistance = distAndWeight.x;
        ConvergenceWeight = distAndWeight.y;
        IsActive = (flags & 1) != 0;
        HasAimRay = (flags & 2) != 0;
    }

    /// <summary>构建沿导轨物理朝向直射的激光请求，供远端角色与大厅军械库预览调用。</summary>
    public static PvpLaserBeamRequest WorldAligned(bool isActive, float maxDistance, Transform ignoreRoot) =>
        new PvpLaserBeamRequest(default, ignoreRoot, new Vector2(maxDistance, 0f), (byte)(isActive ? 1 : 0));

    /// <summary>构建向第一人称准心探测点平滑归零的激光请求，供本地玩家对局内调用。</summary>
    public static PvpLaserBeamRequest AimZeroed(bool isActive, Ray aimRay, float convergenceWeight, Transform ignoreRoot) =>
        new PvpLaserBeamRequest(aimRay, ignoreRoot, new Vector2(45f, convergenceWeight), (byte)((isActive ? 1 : 0) | 2));
}

/// <summary>Mechanical geometry and authored contact points. Contains no character skeleton.</summary>
public sealed class PvpWeaponModel : MonoBehaviour
{
    private const int UI_PREVIEW_LAYER = 30;
    private const float LASER_DOT_PULLBACK = 0.008f;

    public Transform muzzle;
    public Transform ejectionPort;
    public Transform rightGrip;
    public Transform leftGrip;
    public Transform magazine;
    public Transform reloadHandTarget;
    public Transform bolt;
    public PvpSightModel[] sights;
    public GameObject standardMuzzleVisual;
    public GameObject suppressorVisual;
    public Transform suppressorMuzzle;
    public ParticleSystem[] suppressedMuzzleEffects;
    public GameObject laserVisual;
    public Transform laserOrigin;
    public ParticleSystem[] muzzleEffects;
    public Animation mechanicalAnimation;
    public AnimationClip fireAnimation;
    public AnimationClip reloadAnimation;
    public AnimationClip equipAnimation;
    public AnimationClip idleAnimation;
    public GameObject casingPrefab;
    public Vector3 neutralPosition;
    public Vector3 neutralEuler;
    public Vector3 aimEuler;
    public Vector3 proceduralPivot;

    private byte activeMuzzleId;
    private byte activeUnderbarrelId;
    private LineRenderer runtimeLaserLine;
    private Transform runtimeLaserDot;
    private static Material sharedLaserMaterial;
    private static readonly RaycastHit[] laserHits = new RaycastHit[16];

    public byte ActiveMuzzleId => activeMuzzleId;
    public byte ActiveUnderbarrelId => activeUnderbarrelId;
    public Transform EffectiveMuzzle => activeMuzzleId == 1 && suppressorMuzzle != null ? suppressorMuzzle : muzzle;

    /// <summary>按瞄具编号切换模型上的光学瞄具显隐并返回瞄准对齐锚点。</summary>
    public Transform SelectSight(byte id)
    {
        Transform result = null;
        if (sights == null) return result;
        foreach (var entry in sights)
        {
            bool selected = entry.sightId == id;
            if (entry.visual != null) entry.visual.SetActive(selected);
            if (selected) result = entry.aimPoint;
        }
        if (result == null && sights.Length > 0)
        {
            if (sights[0].visual != null) sights[0].visual.SetActive(true);
            result = sights[0].aimPoint;
        }
        return result;
    }

    /// <summary>按配装切换枪口消音器、战术激光盒与光学瞄具显隐状态。</summary>
    public Transform SelectAttachments(byte sightId, byte muzzleId, byte underbarrelId)
    {
        activeMuzzleId = muzzleId != 0 && suppressorVisual != null ? (byte)1 : (byte)0;
        activeUnderbarrelId = underbarrelId != 0 && laserVisual != null ? (byte)1 : (byte)0;
        if (standardMuzzleVisual != null) standardMuzzleVisual.SetActive(activeMuzzleId == 0);
        if (suppressorVisual != null) suppressorVisual.SetActive(activeMuzzleId == 1);
        if (laserVisual != null) laserVisual.SetActive(activeUnderbarrelId == 1);
        if (activeUnderbarrelId == 0) SetLaserVisible(false);
        return SelectSight(sightId);
    }

    /// <summary>按导轨默认朝向刷新激光射线（兼容军械库预览与远端角色调用）。</summary>
    public void UpdateLaserBeam(bool active, float maxDistance = 45f, Transform ignoreRoot = null) =>
        UpdateLaserBeam(PvpLaserBeamRequest.WorldAligned(active, maxDistance, ignoreRoot));

    /// <summary>按激光请求刷新射线起点、准心归零方向与末端红点落点。</summary>
    public void UpdateLaserBeam(in PvpLaserBeamRequest request)
    {
        if (Application.isBatchMode || activeUnderbarrelId != 1 || !request.IsActive || laserOrigin == null || !gameObject.activeInHierarchy)
        {
            SetLaserVisible(false);
            return;
        }
        EnsureLaserVisual();
        if (runtimeLaserLine == null) return;
        SyncLaserLayer();

        Vector3 origin = laserOrigin.position;
        Vector3 rawForward = laserOrigin.forward.sqrMagnitude > 0.0001f ? laserOrigin.forward.normalized : transform.forward;
        float maxDist = Mathf.Max(1f, request.MaxDistance);
        Vector3 beamDir = ResolveBeamDirection(in request, origin, rawForward, maxDist);
        Vector3 endPoint = origin + beamDir * maxDist;
        bool hasHit = gameObject.layer != UI_PREVIEW_LAYER &&
                      TryRaycastLaserSurface(new Ray(origin, beamDir), maxDist, request.IgnoreRoot, out endPoint);

        runtimeLaserLine.enabled = true;
        runtimeLaserLine.SetPosition(0, origin);
        runtimeLaserLine.SetPosition(1, endPoint);
        if (runtimeLaserDot == null) return;
        runtimeLaserDot.gameObject.SetActive(hasHit);
        if (hasHit) runtimeLaserDot.position = endPoint - beamDir * LASER_DOT_PULLBACK;
    }

    /// <summary>显式切换运行时激光束与末端红点的可见状态。</summary>
    public void SetLaserVisible(bool visible)
    {
        if (runtimeLaserLine != null) runtimeLaserLine.enabled = visible;
        if (runtimeLaserDot != null && !visible) runtimeLaserDot.gameObject.SetActive(false);
    }

    private Vector3 ResolveBeamDirection(in PvpLaserBeamRequest request, Vector3 origin, Vector3 rawForward, float maxDist)
    {
        if (!request.HasAimRay || request.ConvergenceWeight <= 0.001f || gameObject.layer == UI_PREVIEW_LAYER)
            return rawForward;
        Vector3 aimTarget = request.AimRay.origin + request.AimRay.direction * maxDist;
        if (TryRaycastLaserSurface(request.AimRay, maxDist, request.IgnoreRoot, out Vector3 hitPoint))
            aimTarget = hitPoint;
        return PvpCloseQuartersBallisticLogic.ResolveLaserDirection(
            new PvpLaserZeroingInput(origin, rawForward, aimTarget, request.ConvergenceWeight));
    }

    private bool TryRaycastLaserSurface(Ray ray, float maxDistance, Transform ignoreRoot, out Vector3 hitPoint)
    {
        hitPoint = ray.origin + ray.direction * maxDistance;
        int count = Physics.RaycastNonAlloc(ray.origin, ray.direction, laserHits, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        float nearest = maxDistance;
        bool hasSurface = false;
        for (int i = 0; i < count; i++)
        {
            Collider col = laserHits[i].collider;
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (ignoreRoot != null && (col.transform == ignoreRoot || col.transform.IsChildOf(ignoreRoot))) continue;
            if (col.isTrigger && !col.TryGetComponent(out PvpHeadHitbox _)) continue;
            if (laserHits[i].distance >= nearest) continue;
            nearest = laserHits[i].distance;
            hitPoint = laserHits[i].point;
            hasSurface = true;
        }
        return hasSurface;
    }

    private void SyncLaserLayer()
    {
        if (runtimeLaserLine.gameObject.layer == gameObject.layer) return;
        runtimeLaserLine.gameObject.layer = gameObject.layer;
        if (runtimeLaserDot != null) runtimeLaserDot.gameObject.layer = gameObject.layer;
    }

    private void EnsureLaserVisual()
    {
        if (runtimeLaserLine != null) return;
        EnsureSharedLaserMaterial();
        var beamObj = new GameObject("RuntimeLaserBeam") { layer = gameObject.layer };
        beamObj.transform.SetParent(transform, false);
        runtimeLaserLine = beamObj.AddComponent<LineRenderer>();
        runtimeLaserLine.sharedMaterial = sharedLaserMaterial;
        runtimeLaserLine.positionCount = 2;
        runtimeLaserLine.startWidth = 0.0042f;
        runtimeLaserLine.endWidth = 0.0016f;
        runtimeLaserLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        runtimeLaserLine.receiveShadows = false;
        runtimeLaserLine.useWorldSpace = true;
        runtimeLaserDot = CreateLaserDot();
    }

    private static void EnsureSharedLaserMaterial()
    {
        if (sharedLaserMaterial != null) return;
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        sharedLaserMaterial = new Material(shader) { name = "PvpRuntimeLaser" };
        Color crimson = new Color(1f, 0.16f, 0.24f, 0.85f);
        if (sharedLaserMaterial.HasProperty("_BaseColor")) sharedLaserMaterial.SetColor("_BaseColor", crimson);
        sharedLaserMaterial.color = crimson;
    }

    private Transform CreateLaserDot()
    {
        var dotObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dotObj.name = "RuntimeLaserDot";
        dotObj.layer = gameObject.layer;
        if (dotObj.TryGetComponent(out Collider dotCollider)) Destroy(dotCollider);
        dotObj.transform.SetParent(transform, false);
        dotObj.transform.localScale = Vector3.one * 0.018f;
        var renderer = dotObj.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = sharedLaserMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        dotObj.SetActive(false);
        return dotObj.transform;
    }

    private void OnDisable() => SetLaserVisible(false);
}

[Serializable]
public sealed class PvpSightModel
{
    public byte sightId;
    public GameObject visual;
    public Transform aimPoint;
    [Min(0.12f)] public float eyeRelief = 0.12f;
    public Vector3[] nearEyePoints = Array.Empty<Vector3>();
}
