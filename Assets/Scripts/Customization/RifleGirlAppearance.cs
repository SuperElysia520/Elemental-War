using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 把外观档案应用到同一副 RifleGirl 骨架。衣装与对应身体网格始终成套互斥。
/// 此组件只负责显示；账号保存和联机同步由调用方负责。
/// </summary>
[DisallowMultipleComponent]
public sealed class RifleGirlAppearance : MonoBehaviour
{
    public const string ResourcePath = "Customization/RifleGirlBody";
    public const int OutfitCount = 3;
    public const int FaceCount = 5;
    public const int ClothColorCount = 5;
    public const int HairColorCount = 4;
    private const string WARDROBE_GEOMETRY_PATH = "Customization/WardrobeGeometry";

    [SerializeField] private Animator characterAnimator;
    [SerializeField] private GameObject[] outfitRoots;
    [SerializeField] private GameObject[] faceRoots;
    [SerializeField] private GameObject hatRoot;
    [SerializeField] private GameObject accessoryRoot;
    [SerializeField] private Renderer[] clothRenderers;
    [SerializeField] private Renderer hairRenderer;
    [SerializeField] private Material[] clothMaterials;
    [SerializeField] private Material[] hairMaterials;
    [SerializeField] private Renderer[] firstPersonHiddenRenderers;
    [SerializeField] private SkinnedMeshRenderer[] firstPersonBodyRenderers;
    [SerializeField] private Mesh[] thirdPersonBodyMeshes;
    [SerializeField] private Mesh[] firstPersonBodyTemplates;
    [SerializeField] private CharacterAppearanceData currentAppearance;

    private readonly FirstPersonBodyVisualSwitcher _visualSwitcher = new FirstPersonBodyVisualSwitcher();
    private WardrobeRenderer _wardrobe;
    private WardrobeGeometry _cachedWardrobeGeometry;
    private bool _isUsingWardrobe;
    private bool _isLocalFirstPerson;

    public Animator CharacterAnimator => characterAnimator;
    public CharacterAppearanceData Current => currentAppearance;
    public bool IsLocalFirstPerson => _isLocalFirstPerson;

#if UNITY_EDITOR
    /// <summary>返回指定衣柜部位与单品对应的预览渲染器，供编辑器缩略图烘焙工具调用（无副作用）。</summary>
    public Renderer WardrobeThumbnail(ClothingSlot slot, int item) => _wardrobe?.Thumbnail(slot, item);
#endif

    private void Awake()
    {
        SyncSwitcherBindings();
        _visualSwitcher.CacheShadowModes();
        Apply(currentAppearance);
    }

    /// <summary>应用完整角色外观档案并同步当前第一或第三人称可见性与图层状态，由角色资料或预览界面调用。</summary>
    public void Apply(CharacterAppearanceData data)
    {
        SyncSwitcherBindings();
        // 修改服饰或衣柜渲染器前必须先还原第一人称手臂网格、阴影模式与原始图层。
        _visualSwitcher.RestoreVisuals();
        currentAppearance = data.Sanitized();
        if (_isUsingWardrobe && currentAppearance.wardrobeItems == 0) _wardrobe.Restore();

        SetExclusive(outfitRoots, currentAppearance.outfitId);
        SetExclusive(faceRoots, currentAppearance.faceId);
        if (hatRoot != null) hatRoot.SetActive(currentAppearance.hat);
        // 原资源的战斗装配件没有运动装适配，沿用资源作者的组合限制。
        if (accessoryRoot != null)
            accessoryRoot.SetActive(currentAppearance.accessories && currentAppearance.outfitId != 2);

        ApplyBasePaletteAndWardrobe();
        ApplyFirstPersonVisibility();
    }

    /// <summary>切换本地存活第一人称（仅手臂+Overlay 图层）或第三人称全身显示，由角色出生、死亡与复活流程调用。</summary>
    public void SetLocalFirstPerson(bool isEnabled)
    {
        SyncSwitcherBindings();
        _visualSwitcher.CacheShadowModes();
        _isLocalFirstPerson = isEnabled;
        ApplyFirstPersonVisibility();
    }

    private void ApplyBasePaletteAndWardrobe()
    {
        Material clothMaterial = GetMaterial(clothMaterials, currentAppearance.clothColorId);
        if (clothMaterial != null && clothRenderers != null)
        {
            for (int i = 0; i < clothRenderers.Length; i++)
            {
                if (clothRenderers[i] != null) clothRenderers[i].sharedMaterial = clothMaterial;
            }
        }

        Material hairMaterial = GetMaterial(hairMaterials, currentAppearance.hairColorId);
        if (hairRenderer != null && hairMaterial != null)
            hairRenderer.sharedMaterial = hairMaterial;

        if (currentAppearance.wardrobeItems != 0)
        {
            if (_wardrobe == null)
            {
                WardrobeGeometry geometry = EnsureWardrobeGeometry();
                if (geometry != null) _wardrobe = new WardrobeRenderer(transform, outfitRoots, accessoryRoot, geometry);
            }
            _wardrobe?.Apply(currentAppearance, clothMaterials, hairMaterials);
            if (accessoryRoot != null)
                accessoryRoot.SetActive(WardrobeItems.Item(currentAppearance, ClothingSlot.Accessory) != 0);
        }
        _isUsingWardrobe = _wardrobe != null && currentAppearance.wardrobeItems != 0;
    }

    private void ApplyFirstPersonVisibility()
    {
        Animator resolvedAnimator = characterAnimator != null ? characterAnimator : GetComponent<Animator>();
        _visualSwitcher.ApplyVisibility(transform, resolvedAnimator, _isLocalFirstPerson);
    }

    private void SyncSwitcherBindings() =>
        _visualSwitcher.BindArrays(firstPersonHiddenRenderers, firstPersonBodyRenderers, thirdPersonBodyMeshes, firstPersonBodyTemplates);

    private WardrobeGeometry EnsureWardrobeGeometry()
    {
        if (_cachedWardrobeGeometry == null)
            _cachedWardrobeGeometry = Resources.Load<WardrobeGeometry>(WARDROBE_GEOMETRY_PATH);
        return _cachedWardrobeGeometry;
    }

    private void OnDestroy()
    {
        _visualSwitcher.RestoreVisuals();
        _visualSwitcher.DisposeMeshes();
    }

    private static void SetExclusive(GameObject[] objects, int selected)
    {
        if (objects == null) return;
        for (int i = 0; i < objects.Length; i++)
        {
            if (objects[i] != null) objects[i].SetActive(i == selected);
        }
    }

    private static Material GetMaterial(Material[] materials, int index) =>
        materials != null && index >= 0 && index < materials.Length ? materials[index] : null;

#if UNITY_EDITOR
    /// <summary>供角色资产编辑器构建器一次性注入全身骨骼、服饰槽位与第一人称模板网格引用。</summary>
    public void ConfigureForEditor(
        Animator animator, GameObject[] outfits, GameObject[] faces, GameObject hat,
        GameObject accessories, Renderer[] recoloredClothes, Renderer hair,
        Material[] clothesPalette, Material[] hairPalette, Renderer[] localHiddenRenderers,
        SkinnedMeshRenderer[] bodyRenderers, Mesh[] firstPersonTemplates)
    {
        SyncSwitcherBindings();
        _visualSwitcher.DisposeMeshes();
        characterAnimator = animator; outfitRoots = outfits; faceRoots = faces;
        hatRoot = hat; accessoryRoot = accessories; clothRenderers = recoloredClothes;
        hairRenderer = hair; clothMaterials = clothesPalette; hairMaterials = hairPalette;
        firstPersonHiddenRenderers = localHiddenRenderers;
        firstPersonBodyRenderers = bodyRenderers;
        firstPersonBodyTemplates = firstPersonTemplates;
        thirdPersonBodyMeshes = new Mesh[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++) thirdPersonBodyMeshes[i] = bodyRenderers[i].sharedMesh;
        _visualSwitcher.ResetCachedShadowModes();
        _isLocalFirstPerson = false;
        Apply(CharacterAppearanceData.Default);
    }
#endif
}
