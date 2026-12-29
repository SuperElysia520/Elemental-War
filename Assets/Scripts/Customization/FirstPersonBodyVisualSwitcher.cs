using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>全身角色本地第一人称平滑封口手臂/衣袖网格切换、躯干纯阴影保留与 Overlay 专属图层切换器。</summary>
internal sealed class FirstPersonBodyVisualSwitcher
{
    private const string GLOVES_RENDERER_NAME = "WardrobeGloves";
    private const int INITIAL_RENDERER_BUFFER_CAPACITY = 32;

    private readonly List<Renderer> _rendererBuffer = new List<Renderer>(INITIAL_RENDERER_BUFFER_CAPACITY);
    private readonly Dictionary<SkinnedMeshRenderer, Mesh> _swappedMeshes = new Dictionary<SkinnedMeshRenderer, Mesh>();
    private readonly Dictionary<Renderer, ShadowCastingMode> _swappedShadows = new Dictionary<Renderer, ShadowCastingMode>();
    private readonly Dictionary<GameObject, int> _swappedLayers = new Dictionary<GameObject, int>();
    private readonly FirstPersonArmMeshCache _armMeshCache = new FirstPersonArmMeshCache();

    private Renderer[] _hiddenRenderers;
    private SkinnedMeshRenderer[] _bodyRenderers;
    private Mesh[] _thirdPersonMeshes;
    private Mesh[] _firstPersonTemplates;
    private ShadowCastingMode[] _originalShadowModes;
    private Mesh[] _privateFirstPersonMeshes;

    /// <summary>绑定头部隐藏渲染器、身体蒙皮渲染器与第一/第三人称网格数组，由宿主初始化与同步时调用（无副作用）。</summary>
    public void BindArrays(
        Renderer[] hiddenRenderers, SkinnedMeshRenderer[] bodyRenderers, Mesh[] thirdPersonMeshes, Mesh[] firstPersonTemplates)
    {
        _hiddenRenderers = hiddenRenderers;
        _bodyRenderers = bodyRenderers;
        _thirdPersonMeshes = thirdPersonMeshes;
        _firstPersonTemplates = firstPersonTemplates;
    }

    /// <summary>清空已缓存的原始阴影投射模式，供编辑器重配角色外观组件后重新采样调用。</summary>
    public void ResetCachedShadowModes() => _originalShadowModes = null;

    /// <summary>首次切换前缓存头部与饰品渲染器的原始阴影模式，由宿主唤醒与切换第一人称前调用。</summary>
    public void CacheShadowModes()
    {
        int count = _hiddenRenderers != null ? _hiddenRenderers.Length : 0;
        if (_originalShadowModes != null && _originalShadowModes.Length == count) return;
        _originalShadowModes = new ShadowCastingMode[count];
        for (int i = 0; i < count; i++)
            _originalShadowModes[i] = _hiddenRenderers[i] != null ? _hiddenRenderers[i].shadowCastingMode : ShadowCastingMode.On;
    }

    /// <summary>还原第一人称临时替换的手臂网格、纯阴影模式与渲染图层，由换装前或销毁时调用。</summary>
    public void RestoreVisuals()
    {
        foreach (KeyValuePair<SkinnedMeshRenderer, Mesh> pair in _swappedMeshes)
            if (pair.Key != null) pair.Key.sharedMesh = pair.Value;
        _swappedMeshes.Clear();

        foreach (KeyValuePair<Renderer, ShadowCastingMode> pair in _swappedShadows)
            if (pair.Key != null) pair.Key.shadowCastingMode = pair.Value;
        _swappedShadows.Clear();

        foreach (KeyValuePair<GameObject, int> pair in _swappedLayers)
            if (pair.Key != null) pair.Key.layer = pair.Value;
        _swappedLayers.Clear();
    }

    /// <summary>按本地第一或第三人称状态切换平滑封口手臂/衣袖网格、躯干纯阴影及专属图层，由外观组件调用。</summary>
    public void ApplyVisibility(Transform host, Animator animator, bool isLocalFirstPerson)
    {
        CacheShadowModes();
        RestoreVisuals();
        ApplyHeadShadowModes(isLocalFirstPerson);
        if (!isLocalFirstPerson) { RestoreFallbackThirdPersonMeshes(); return; }

        int fpLayer = PvpFirstPersonRenderLayer.ResolveLayer();
        bool canAssignLayer = Application.isPlaying;
        if (host != null && animator != null && animator.isHuman)
        {
            ApplySealedArmMeshes(host, animator, fpLayer, canAssignLayer);
            return;
        }
        ApplyTemplateFallbackMeshes(fpLayer, canAssignLayer);
    }

    /// <summary>释放运行时生成的全部第一人称网格资源并还原身体网格，由宿主销毁或编辑器重配时调用。</summary>
    public void DisposeMeshes()
    {
        RestoreVisuals();
        _armMeshCache.DisposeAll();
        if (_privateFirstPersonMeshes == null) return;
        for (int i = 0; i < _privateFirstPersonMeshes.Length; i++)
        {
            Mesh mesh = _privateFirstPersonMeshes[i];
            if (mesh == null) continue;
            bool isUsingPrivate = _bodyRenderers != null && i < _bodyRenderers.Length &&
                                  _bodyRenderers[i] != null && _bodyRenderers[i].sharedMesh == mesh;
            if (isUsingPrivate && _thirdPersonMeshes != null && i < _thirdPersonMeshes.Length)
                _bodyRenderers[i].sharedMesh = _thirdPersonMeshes[i];
            if (Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }
        _privateFirstPersonMeshes = null;
    }

    private void ApplyHeadShadowModes(bool isLocalFirstPerson)
    {
        for (int i = 0; i < _originalShadowModes.Length; i++)
        {
            Renderer renderer = _hiddenRenderers[i];
            if (renderer != null)
                renderer.shadowCastingMode = isLocalFirstPerson ? ShadowCastingMode.ShadowsOnly : _originalShadowModes[i];
        }
    }

    private void RestoreFallbackThirdPersonMeshes()
    {
        int bodyCount = _bodyRenderers != null ? _bodyRenderers.Length : 0;
        for (int i = 0; i < bodyCount; i++)
        {
            SkinnedMeshRenderer body = _bodyRenderers[i];
            bool canRestore = body != null && _thirdPersonMeshes != null && i < _thirdPersonMeshes.Length &&
                              _privateFirstPersonMeshes != null && i < _privateFirstPersonMeshes.Length &&
                              body.sharedMesh == _privateFirstPersonMeshes[i];
            if (canRestore) body.sharedMesh = _thirdPersonMeshes[i];
        }
    }

    private void ApplySealedArmMeshes(Transform host, Animator animator, int fpLayer, bool canAssignLayer)
    {
        _rendererBuffer.Clear();
        host.GetComponentsInChildren(true, _rendererBuffer);
        bool hasLongJacket = FirstPersonArmMeshCache.HasActiveLongSleeveJacket(_rendererBuffer);
        for (int i = 0; i < _rendererBuffer.Count; i++)
        {
            Renderer renderer = _rendererBuffer[i];
            if (renderer == null || FirstPersonArmMeshCache.IsWeaponRenderer(renderer.transform)) continue;
            ApplySingleBodyRenderer(renderer, animator, new Vector2Int(fpLayer, (canAssignLayer ? 1 : 0) | (hasLongJacket ? 2 : 0)));
        }
        _rendererBuffer.Clear();
    }

    private void ApplySingleBodyRenderer(Renderer renderer, Animator animator, Vector2Int layerAndFlags)
    {
        int fpLayer = layerAndFlags.x;
        bool canAssignLayer = (layerAndFlags.y & 1) != 0;
        bool hasLongJacket = (layerAndFlags.y & 2) != 0;
        if (renderer.name == GLOVES_RENDERER_NAME)
        {
            AssignFirstPersonLayer(renderer.gameObject, fpLayer, canAssignLayer);
            return;
        }

        SkinnedMeshRenderer skin = renderer as SkinnedMeshRenderer;
        FirstPersonArmCutKind cutKind = FirstPersonArmMeshCache.ResolveCutKind(skin, hasLongJacket);
        Mesh armMesh = _armMeshCache.GetOrCreate(skin, animator, cutKind);
        if (armMesh != null)
        {
            _swappedMeshes[skin] = skin.sharedMesh;
            skin.sharedMesh = armMesh;
            AssignFirstPersonLayer(skin.gameObject, fpLayer, canAssignLayer);
            return;
        }
        if (IsHiddenHeadRenderer(renderer)) return;
        _swappedShadows[renderer] = renderer.shadowCastingMode;
        renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }

    private void ApplyTemplateFallbackMeshes(int fpLayer, bool canAssignLayer)
    {
        int count = _bodyRenderers != null ? _bodyRenderers.Length : 0;
        if (_privateFirstPersonMeshes == null) _privateFirstPersonMeshes = new Mesh[count];
        for (int i = 0; i < count; i++)
        {
            SkinnedMeshRenderer body = _bodyRenderers[i];
            bool hasTemplate = body != null && body.gameObject.activeInHierarchy &&
                               _thirdPersonMeshes != null && i < _thirdPersonMeshes.Length &&
                               _firstPersonTemplates != null && i < _firstPersonTemplates.Length && _firstPersonTemplates[i] != null;
            if (!hasTemplate) continue;
            if (_privateFirstPersonMeshes[i] == null)
            {
                _privateFirstPersonMeshes[i] = Object.Instantiate(_firstPersonTemplates[i]);
                _privateFirstPersonMeshes[i].name = body.name + "_LocalFirstPerson";
                _privateFirstPersonMeshes[i].hideFlags = HideFlags.DontSave;
            }
            body.sharedMesh = _privateFirstPersonMeshes[i];
            AssignFirstPersonLayer(body.gameObject, fpLayer, canAssignLayer);
        }
    }

    private void AssignFirstPersonLayer(GameObject targetObject, int fpLayer, bool canAssignLayer)
    {
        if (!canAssignLayer || targetObject == null) return;
        int currentLayer = targetObject.layer;
        if (currentLayer == fpLayer || currentLayer == PvpFirstPersonRenderLayer.UI_PREVIEW_LAYER_INDEX) return;
        if (!_swappedLayers.ContainsKey(targetObject)) _swappedLayers[targetObject] = currentLayer;
        targetObject.layer = fpLayer;
    }

    private bool IsHiddenHeadRenderer(Renderer candidate)
    {
        if (_hiddenRenderers == null) return false;
        for (int i = 0; i < _hiddenRenderers.Length; i++)
            if (_hiddenRenderers[i] == candidate) return true;
        return false;
    }
}
