using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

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

    private WardrobeRenderer wardrobe;
    private bool usingWardrobe;
#if UNITY_EDITOR
    public Renderer WardrobeThumbnail(ClothingSlot slot, int item) => wardrobe?.Thumbnail(slot,item);
#endif
    private ShadowCastingMode[] originalShadowModes;
    private bool localFirstPerson;
    private Mesh[] privateFirstPersonMeshes;
    private WardrobeGeometry cachedWardrobeGeometry;
    private Dictionary<Mesh, Mesh> armMeshBySource;
    private readonly Dictionary<SkinnedMeshRenderer, Mesh> swappedFirstPersonMeshes = new Dictionary<SkinnedMeshRenderer, Mesh>();
    private readonly Dictionary<Renderer, ShadowCastingMode> swappedFirstPersonShadows = new Dictionary<Renderer, ShadowCastingMode>();

    public Animator CharacterAnimator => characterAnimator;
    public CharacterAppearanceData Current => currentAppearance;
    public bool IsLocalFirstPerson => localFirstPerson;

    private void Awake()
    {
        CacheShadowModes();
        Apply(currentAppearance);
    }

    public void Apply(CharacterAppearanceData data)
    {
        // Restore third-person meshes/shadows before mutating outfit or wardrobe renderers.
        RestoreFirstPersonVisuals();
        currentAppearance = data.Sanitized();
        if (usingWardrobe && currentAppearance.wardrobeItems == 0) wardrobe.Restore();
        SetExclusive(outfitRoots, currentAppearance.outfitId);
        SetExclusive(faceRoots, currentAppearance.faceId);

        if (hatRoot != null)
            hatRoot.SetActive(currentAppearance.hat);

        // 原资源的战斗装配件没有运动装适配，沿用资源作者的组合限制。
        if (accessoryRoot != null)
            accessoryRoot.SetActive(currentAppearance.accessories && currentAppearance.outfitId != 2);

        Material clothMaterial = GetMaterial(clothMaterials, currentAppearance.clothColorId);
        if (clothMaterial != null && clothRenderers != null)
        {
            foreach (Renderer renderer in clothRenderers)
            {
                if (renderer != null)
                    renderer.sharedMaterial = clothMaterial;
            }
        }

        Material hairMaterial = GetMaterial(hairMaterials, currentAppearance.hairColorId);
        if (hairRenderer != null && hairMaterial != null)
            hairRenderer.sharedMaterial = hairMaterial;

        if (currentAppearance.wardrobeItems != 0)
        {
            if (wardrobe == null)
            {
                var geometry = EnsureWardrobeGeometry();
                if (geometry != null) wardrobe = new WardrobeRenderer(transform,outfitRoots,accessoryRoot,geometry);
            }
            wardrobe?.Apply(currentAppearance,clothMaterials,hairMaterials);
            accessoryRoot.SetActive(WardrobeItems.Item(currentAppearance,ClothingSlot.Accessory) != 0);
        }
        usingWardrobe = wardrobe != null && currentAppearance.wardrobeItems != 0;
        // sharedMaterial 只切换该 Renderer 的引用，绝不改共享材质属性或分配材质副本。
        ApplyFirstPersonVisibility();
    }

    public void SetLocalFirstPerson(bool enabled)
    {
        CacheShadowModes();
        localFirstPerson = enabled;
        ApplyFirstPersonVisibility();
    }

    private WardrobeGeometry EnsureWardrobeGeometry()
    {
        if (cachedWardrobeGeometry == null)
            cachedWardrobeGeometry = Resources.Load<WardrobeGeometry>("Customization/WardrobeGeometry");
        if (cachedWardrobeGeometry != null && armMeshBySource == null)
        {
            armMeshBySource = new Dictionary<Mesh, Mesh>();
            if (cachedWardrobeGeometry.armMeshes != null)
            {
                foreach (var entry in cachedWardrobeGeometry.armMeshes)
                {
                    if (entry.source != null && !armMeshBySource.ContainsKey(entry.source))
                        armMeshBySource.Add(entry.source, entry.arms);
                }
            }
        }
        return cachedWardrobeGeometry;
    }

    private void CacheShadowModes()
    {
        int count = firstPersonHiddenRenderers != null ? firstPersonHiddenRenderers.Length : 0;
        if (originalShadowModes != null && originalShadowModes.Length == count)
            return;

        originalShadowModes = new ShadowCastingMode[count];
        for (int i = 0; i < count; i++)
        {
            Renderer renderer = firstPersonHiddenRenderers[i];
            originalShadowModes[i] = renderer != null ? renderer.shadowCastingMode : ShadowCastingMode.On;
        }
    }

    private void RestoreFirstPersonVisuals()
    {
        foreach (var pair in swappedFirstPersonMeshes)
        {
            if (pair.Key != null)
                pair.Key.sharedMesh = pair.Value;
        }
        swappedFirstPersonMeshes.Clear();

        foreach (var pair in swappedFirstPersonShadows)
        {
            if (pair.Key != null)
                pair.Key.shadowCastingMode = pair.Value;
        }
        swappedFirstPersonShadows.Clear();
    }

    private void ApplyFirstPersonVisibility()
    {
        CacheShadowModes();
        RestoreFirstPersonVisuals();

        for (int i = 0; i < originalShadowModes.Length; i++)
        {
            Renderer renderer = firstPersonHiddenRenderers[i];
            if (renderer != null)
            {
                // 保留头部骨骼、爆头命中区及阴影；身体与手臂仍是网络角色本身。
                renderer.shadowCastingMode = localFirstPerson
                    ? ShadowCastingMode.ShadowsOnly
                    : originalShadowModes[i];
            }
        }

        if (!localFirstPerson)
        {
            int bodyCount = firstPersonBodyRenderers != null ? firstPersonBodyRenderers.Length : 0;
            for (int i = 0; i < bodyCount; i++)
            {
                SkinnedMeshRenderer body = firstPersonBodyRenderers[i];
                if (body != null && thirdPersonBodyMeshes != null && i < thirdPersonBodyMeshes.Length &&
                    privateFirstPersonMeshes != null && i < privateFirstPersonMeshes.Length &&
                    body.sharedMesh == privateFirstPersonMeshes[i])
                    body.sharedMesh = thirdPersonBodyMeshes[i];
            }
            return;
        }

        // Prefer arm-only shared meshes from WardrobeGeometry so local 1P keeps the player's
        // exact sleeves, skin, and gloves on the same skeleton while preventing collar, neck,
        // shoulder-cap, and chest clipping across all outfits, pitches, crouches, and leans.
        EnsureWardrobeGeometry();
        if (armMeshBySource != null && armMeshBySource.Count > 0)
        {
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || IsWeaponRenderer(renderer.transform)) continue;
                if (renderer.name == "WardrobeGloves") continue;

                var skin = renderer as SkinnedMeshRenderer;
                if (skin != null && skin.sharedMesh != null && armMeshBySource.TryGetValue(skin.sharedMesh, out Mesh armsMesh))
                {
                    if (armsMesh != null && armsMesh.triangles.Length > 0)
                    {
                        swappedFirstPersonMeshes[skin] = skin.sharedMesh;
                        skin.sharedMesh = armsMesh;
                    }
                    else
                    {
                        // Sleeveless garment (e.g. Utility Vest): cast shadows only in 1P.
                        swappedFirstPersonShadows[renderer] = renderer.shadowCastingMode;
                        renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                    }
                }
                else
                {
                    swappedFirstPersonShadows[renderer] = renderer.shadowCastingMode;
                    renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
            return;
        }

        // Fallback if WardrobeGeometry is unavailable: use pre-baked head-masked body templates.
        int count = firstPersonBodyRenderers != null ? firstPersonBodyRenderers.Length : 0;
        if (privateFirstPersonMeshes == null) privateFirstPersonMeshes = new Mesh[count];
        for (int i = 0; i < count; i++)
        {
            SkinnedMeshRenderer body = firstPersonBodyRenderers[i];
            if (body == null || thirdPersonBodyMeshes == null || i >= thirdPersonBodyMeshes.Length) continue;
            if (!body.gameObject.activeInHierarchy) continue;
            if (firstPersonBodyTemplates == null || i >= firstPersonBodyTemplates.Length || firstPersonBodyTemplates[i] == null) continue;
            if (privateFirstPersonMeshes[i] == null)
            {
                privateFirstPersonMeshes[i] = Instantiate(firstPersonBodyTemplates[i]);
                privateFirstPersonMeshes[i].name = body.name + "_LocalFirstPerson";
                privateFirstPersonMeshes[i].hideFlags = HideFlags.DontSave;
            }
            body.sharedMesh = privateFirstPersonMeshes[i];
        }
    }

    private static bool IsWeaponRenderer(Transform t)
    {
        while (t != null)
        {
            if (t.name == "FullBodyWeaponMount" || t.GetComponent<PvpWeaponModel>() != null)
                return true;
            t = t.parent;
        }
        return false;
    }

    private void OnDestroy()
    {
        RestoreFirstPersonVisuals();
        DisposeFirstPersonMeshes();
    }

    private void DisposeFirstPersonMeshes()
    {
        if (privateFirstPersonMeshes == null) return;
        for (int i = 0; i < privateFirstPersonMeshes.Length; i++)
        {
            Mesh mesh = privateFirstPersonMeshes[i];
            if (mesh == null) continue;
            if (firstPersonBodyRenderers != null && i < firstPersonBodyRenderers.Length && firstPersonBodyRenderers[i] != null &&
                firstPersonBodyRenderers[i].sharedMesh == mesh && thirdPersonBodyMeshes != null && i < thirdPersonBodyMeshes.Length)
                firstPersonBodyRenderers[i].sharedMesh = thirdPersonBodyMeshes[i];
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        }
        privateFirstPersonMeshes = null;
    }

    private static void SetExclusive(GameObject[] objects, int selected)
    {
        if (objects == null)
            return;
        for (int i = 0; i < objects.Length; i++)
        {
            if (objects[i] != null)
                objects[i].SetActive(i == selected);
        }
    }

    private static Material GetMaterial(Material[] materials, int index)
    {
        return materials != null && index >= 0 && index < materials.Length ? materials[index] : null;
    }

#if UNITY_EDITOR
    public void ConfigureForEditor(
        Animator animator,
        GameObject[] outfits,
        GameObject[] faces,
        GameObject hat,
        GameObject accessories,
        Renderer[] recoloredClothes,
        Renderer hair,
        Material[] clothesPalette,
        Material[] hairPalette,
        Renderer[] localHiddenRenderers,
        SkinnedMeshRenderer[] bodyRenderers,
        Mesh[] firstPersonTemplates)
    {
        DisposeFirstPersonMeshes();
        characterAnimator = animator;
        outfitRoots = outfits;
        faceRoots = faces;
        hatRoot = hat;
        accessoryRoot = accessories;
        clothRenderers = recoloredClothes;
        hairRenderer = hair;
        clothMaterials = clothesPalette;
        hairMaterials = hairPalette;
        firstPersonHiddenRenderers = localHiddenRenderers;
        firstPersonBodyRenderers = bodyRenderers;
        firstPersonBodyTemplates = firstPersonTemplates;
        thirdPersonBodyMeshes = new Mesh[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++) thirdPersonBodyMeshes[i] = bodyRenderers[i].sharedMesh;
        originalShadowModes = null;
        localFirstPerson = false;
        Apply(CharacterAppearanceData.Default);
    }
#endif
}
