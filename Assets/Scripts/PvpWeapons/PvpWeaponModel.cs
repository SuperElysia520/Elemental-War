using System;
using UnityEngine;

/// <summary>Mechanical geometry and authored contact points. Contains no character skeleton.</summary>
public sealed class PvpWeaponModel : MonoBehaviour
{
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

    public void UpdateLaserBeam(bool active, float maxDistance = 45f, Transform ignoreRoot = null)
    {
        if (Application.isBatchMode || activeUnderbarrelId != 1 || !active || laserOrigin == null || !gameObject.activeInHierarchy)
        {
            SetLaserVisible(false);
            return;
        }
        EnsureLaserVisual();
        if (runtimeLaserLine == null) return;
        if (runtimeLaserLine.gameObject.layer != gameObject.layer)
        {
            runtimeLaserLine.gameObject.layer = gameObject.layer;
            if (runtimeLaserDot != null) runtimeLaserDot.gameObject.layer = gameObject.layer;
        }
        Vector3 origin = laserOrigin.position;
        Vector3 forward = laserOrigin.forward.sqrMagnitude > 0.0001f ? laserOrigin.forward.normalized : transform.forward;
        float distance = Mathf.Max(1f, maxDistance);
        Vector3 endPoint = origin + forward * distance;
        bool hitSurface = false;
        if (gameObject.layer != 30)
        {
            int count = Physics.RaycastNonAlloc(origin, forward, laserHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = distance;
            for (int i = 0; i < count; i++)
            {
                var col = laserHits[i].collider;
                if (col == null) continue;
                if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
                if (ignoreRoot != null && (col.transform == ignoreRoot || col.transform.IsChildOf(ignoreRoot))) continue;
                if (laserHits[i].distance < nearest)
                {
                    nearest = laserHits[i].distance;
                    endPoint = laserHits[i].point;
                    hitSurface = true;
                }
            }
        }
        runtimeLaserLine.enabled = true;
        runtimeLaserLine.SetPosition(0, origin);
        runtimeLaserLine.SetPosition(1, endPoint);
        if (runtimeLaserDot != null)
        {
            runtimeLaserDot.gameObject.SetActive(hitSurface);
            if (hitSurface) runtimeLaserDot.position = endPoint - forward * 0.008f;
        }
    }

    public void SetLaserVisible(bool visible)
    {
        if (runtimeLaserLine != null) runtimeLaserLine.enabled = visible;
        if (runtimeLaserDot != null && !visible) runtimeLaserDot.gameObject.SetActive(false);
    }

    private void EnsureLaserVisual()
    {
        if (runtimeLaserLine != null) return;
        if (sharedLaserMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            sharedLaserMaterial = new Material(shader) { name = "PvpRuntimeLaser" };
            Color crimson = new Color(1f, 0.16f, 0.24f, 0.85f);
            if (sharedLaserMaterial.HasProperty("_BaseColor")) sharedLaserMaterial.SetColor("_BaseColor", crimson);
            sharedLaserMaterial.color = crimson;
        }
        var beamObj = new GameObject("RuntimeLaserBeam");
        beamObj.layer = gameObject.layer;
        beamObj.transform.SetParent(transform, false);
        runtimeLaserLine = beamObj.AddComponent<LineRenderer>();
        runtimeLaserLine.sharedMaterial = sharedLaserMaterial;
        runtimeLaserLine.positionCount = 2;
        runtimeLaserLine.startWidth = 0.0042f;
        runtimeLaserLine.endWidth = 0.0016f;
        runtimeLaserLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        runtimeLaserLine.receiveShadows = false;
        runtimeLaserLine.useWorldSpace = true;

        var dotObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dotObj.name = "RuntimeLaserDot";
        dotObj.layer = gameObject.layer;
        var col = dotObj.GetComponent<Collider>();
        if (col != null) Destroy(col);
        dotObj.transform.SetParent(transform, false);
        dotObj.transform.localScale = Vector3.one * 0.018f;
        var renderer = dotObj.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = sharedLaserMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        dotObj.SetActive(false);
        runtimeLaserDot = dotObj.transform;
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
    // Model-local vertices on a near-eye receiver edge, when the sight has no separate mesh.
    public Vector3[] nearEyePoints = Array.Empty<Vector3>();
}
