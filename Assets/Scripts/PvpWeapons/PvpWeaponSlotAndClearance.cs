using System.Collections.Generic;
using UnityEngine;

/// <summary>双武器槽位模型与配件挂载架，封装主副武器实例化、槽位显隐切换、Overlay 图层切换与出瞳距离查询。</summary>
internal sealed class PvpWeaponSlotRack
{
    internal readonly PvpWeaponModel[] Models = new PvpWeaponModel[2];
    internal readonly PvpWeaponDefinition[] Definitions = new PvpWeaponDefinition[2];
    internal readonly byte[] SightIds = new byte[2], MuzzleIds = new byte[2], UnderbarrelIds = new byte[2];
    internal byte Slot;
    internal bool Visible = true;

    private readonly List<Transform> _hierarchyBuffer = new List<Transform>(64);
    private int _worldLayer;
    private bool _isFirstPersonOverlay;

    public PvpWeaponModel ActiveModel => Models[Slot];
    public PvpWeaponDefinition ActiveDefinition => Definitions[Slot];

    public void Load(PvpLoadoutData loadout, Transform mount)
    {
        Clear();
        _worldLayer = mount != null ? mount.gameObject.layer : 0;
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
            if (Models[i] != null) Models[i].casingPrefab = PvpWeaponCatalog.Casing(Definitions[i].weaponId);
            if (Models[i] != null) Models[i].SelectAttachments(SightIds[i], MuzzleIds[i], UnderbarrelIds[i]);
        }
        ApplyActiveLayerToModels();
    }

    public void SetFirstPersonOverlay(bool isFirstPersonOverlay)
    {
        _isFirstPersonOverlay = isFirstPersonOverlay;
        ApplyActiveLayerToModels();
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

    private void ApplyActiveLayerToModels()
    {
        if (!Application.isPlaying) return;
        int targetLayer = _isFirstPersonOverlay ? PvpFirstPersonRenderLayer.ResolveLayer() : _worldLayer;
        for (int i = 0; i < Models.Length; i++)
            ApplyLayerToModelHierarchy(Models[i], targetLayer);
    }

    private void ApplyLayerToModelHierarchy(PvpWeaponModel model, int targetLayer)
    {
        if (model == null || model.gameObject.layer == PvpFirstPersonRenderLayer.UI_PREVIEW_LAYER_INDEX) return;
        _hierarchyBuffer.Clear();
        model.GetComponentsInChildren(true, _hierarchyBuffer);
        for (int i = 0; i < _hierarchyBuffer.Count; i++)
        {
            Transform node = _hierarchyBuffer[i];
            if (node != null && node.gameObject.layer != PvpFirstPersonRenderLayer.UI_PREVIEW_LAYER_INDEX)
                node.gameObject.layer = targetLayer;
        }
        _hierarchyBuffer.Clear();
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
