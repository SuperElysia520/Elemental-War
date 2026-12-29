using System.Collections.Generic;
using UnityEngine;

namespace FPS.UI
{
    /// <summary>武器库当前激活槽位的枪械与配件同步请求参数。</summary>
    internal readonly struct ArsenalWeaponSyncRequest
    {
        public readonly byte WeaponId;
        public readonly byte SightId;
        public readonly byte MuzzleId;
        public readonly byte UnderbarrelId;

        public ArsenalWeaponSyncRequest(PvpLoadoutData loadout, byte slotIndex)
        {
            WeaponId = WeaponLoadoutRules.WeaponIdForSlot(loadout, slotIndex);
            SightId = WeaponLoadoutRules.SightForSlot(loadout, slotIndex);
            MuzzleId = WeaponLoadoutRules.MuzzleForSlot(loadout, slotIndex);
            UnderbarrelId = WeaponLoadoutRules.UnderbarrelForSlot(loadout, slotIndex);
        }
    }

    /// <summary>军械库三层发光枪匠展示台底座与运行时材质生命周期托管器。</summary>
    internal sealed class ArsenalBenchPedestal
    {
        private const string PEDESTAL_ROOT_NAME = "GunBenchPedestal";
        private const string BENCH_PIVOT_NAME = "BenchWeaponPivot";
        private const string URP_LIT_SHADER = "Universal Render Pipeline/Lit";
        private const string FALLBACK_LIT_SHADER = "Standard";
        private const string URP_UNLIT_SHADER = "Universal Render Pipeline/Unlit";
        private const string FALLBACK_UNLIT_SHADER = "Sprites/Default";
        private const string BASE_COLOR_PROPERTY = "_BaseColor";
        private const float PLATE_YAW_DEGREES = 14f;

        private readonly struct PlateSpec
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly Vector3 Scale;

            public PlateSpec(string name, Vector3 position, Vector3 scale)
            {
                Name = name;
                Position = position;
                Scale = scale;
            }
        }

        private static readonly Vector3 PedestalOffset = new Vector3(0f, 0.72f, 0f);
        private static readonly Vector3 InitialPivotOffset = new Vector3(0f, 1.00f, 0f);
        private static readonly Color32 NavyColor = new Color32(28, 92, 196, 255);
        private static readonly Color32 WhiteColor = new Color32(242, 248, 255, 255);
        private static readonly Color32 GlowColor = new Color32(126, 214, 255, 255);
        private static readonly PlateSpec BasePlate = new PlateSpec("PedestalBase", new Vector3(0f, -0.06f, 0f), new Vector3(0.76f, 0.05f, 0.48f));
        private static readonly PlateSpec DeckPlate = new PlateSpec("PedestalDeck", new Vector3(0f, -0.02f, 0f), new Vector3(0.68f, 0.045f, 0.42f));
        private static readonly PlateSpec PadPlate = new PlateSpec("PedestalPad", new Vector3(0f, 0.006f, 0f), new Vector3(0.54f, 0.008f, 0.30f));

        private GameObject _pedestalRoot;
        private Transform _benchPivot;
        private Material _navyMaterial;
        private Material _whiteMaterial;
        private Material _glowMaterial;

        public Transform BenchPivot => _benchPivot;

        /// <summary>在预览舞台下创建三层台面几何体与武器旋转枢轴，由舞台绑定流程调用。</summary>
        public void Build(Transform stageTransform)
        {
            _pedestalRoot = new GameObject(PEDESTAL_ROOT_NAME);
            _pedestalRoot.transform.SetParent(stageTransform, false);
            _pedestalRoot.transform.localPosition = PedestalOffset;

            Shader litShader = Shader.Find(URP_LIT_SHADER) ?? Shader.Find(FALLBACK_LIT_SHADER);
            Shader unlitShader = Shader.Find(URP_UNLIT_SHADER) ?? Shader.Find(FALLBACK_UNLIT_SHADER);
            _navyMaterial = CreateMaterial(litShader, NavyColor);
            _whiteMaterial = CreateMaterial(litShader, WhiteColor);
            _glowMaterial = CreateMaterial(unlitShader, GlowColor);

            CreatePlate(_pedestalRoot.transform, in BasePlate, _navyMaterial);
            CreatePlate(_pedestalRoot.transform, in DeckPlate, _whiteMaterial);
            CreatePlate(_pedestalRoot.transform, in PadPlate, _glowMaterial);

            GameObject pivotObject = new GameObject(BENCH_PIVOT_NAME);
            pivotObject.transform.SetParent(stageTransform, false);
            pivotObject.transform.localPosition = InitialPivotOffset;
            _benchPivot = pivotObject.transform;
        }

        /// <summary>切换枪匠底座与武器旋转枢轴显隐，由预览模式切换调用。</summary>
        public void SetActive(bool isActive)
        {
            if (_pedestalRoot != null) _pedestalRoot.SetActive(isActive);
            if (_benchPivot != null) _benchPivot.gameObject.SetActive(isActive);
        }

        /// <summary>销毁运行时创建的台面材质并释放节点引用，由预览禁用时调用。</summary>
        public void Dispose()
        {
            if (_navyMaterial != null) Object.Destroy(_navyMaterial);
            if (_whiteMaterial != null) Object.Destroy(_whiteMaterial);
            if (_glowMaterial != null) Object.Destroy(_glowMaterial);
            _navyMaterial = _whiteMaterial = _glowMaterial = null;
            _pedestalRoot = null;
            _benchPivot = null;
        }

        private static Material CreateMaterial(Shader shader, Color32 tintColor)
        {
            Material material = new Material(shader) { color = tintColor };
            if (material.HasProperty(BASE_COLOR_PROPERTY)) material.SetColor(BASE_COLOR_PROPERTY, tintColor);
            return material;
        }

        private static void CreatePlate(Transform parent, in PlateSpec spec, Material sharedMaterial)
        {
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = spec.Name;
            if (plate.TryGetComponent(out Collider plateCollider)) Object.Destroy(plateCollider);
            plate.transform.SetParent(parent, false);
            plate.transform.SetLocalPositionAndRotation(spec.Position, Quaternion.Euler(0f, PLATE_YAW_DEGREES, 0f));
            plate.transform.localScale = spec.Scale;
            if (plate.TryGetComponent(out MeshRenderer meshRenderer)) meshRenderer.sharedMaterial = sharedMaterial;
        }
    }

    /// <summary>军械库双武器实例（角色持握与枪台展示）、自适应包围盒居中缩放及标注投影协调器。</summary>
    internal sealed class WeaponArsenalStageRig
    {
        private const string CHARACTER_WEAPON_NAME = "PreviewCharacterWeapon";
        private const string BENCH_WEAPON_NAME = "PreviewBenchWeapon";
        private const byte UNASSIGNED_WEAPON_ID = 255;
        private const int BOUND_CORNER_COUNT = 8;
        private const int INITIAL_RENDERER_CAPACITY = 16;

        private static readonly Vector3 FallbackWeaponBoundsSize = new Vector3(0.1f, 0.2f, 0.6f);

        private readonly ArsenalBenchPedestal _pedestal = new ArsenalBenchPedestal();
        private readonly List<MeshRenderer> _rendererBuffer = new List<MeshRenderer>(INITIAL_RENDERER_CAPACITY);
        private PvpWeaponModel _characterWeapon;
        private PvpWeaponModel _benchWeapon;
        private byte _characterWeaponId = UNASSIGNED_WEAPON_ID;
        private byte _benchWeaponId = UNASSIGNED_WEAPON_ID;

        public PvpWeaponModel CharacterWeapon => _characterWeapon;
        public PvpWeaponModel BenchWeapon => _benchWeapon;

        /// <summary>构建枪匠台底座与旋转枢轴，由预览舞台初始化调用。</summary>
        public void BuildPedestal(Transform stageTransform) => _pedestal.Build(stageTransform);

        /// <summary>切换枪匠台底座与台面武器显隐状态，由预览模式切换调用。</summary>
        public void SetBenchActive(bool isActive) => _pedestal.SetActive(isActive);

        /// <summary>更新枪台旋转枢轴局部空间位姿，由构图刷新调用。</summary>
        public void ApplyBenchPose(Vector3 localPosition, Quaternion localRotation)
        {
            if (_pedestal.BenchPivot != null)
                _pedestal.BenchPivot.SetLocalPositionAndRotation(localPosition, localRotation);
        }

        /// <summary>按配装同步角色持枪与台面武器实例、配件开关与包围盒缩放，由状态刷新调用。</summary>
        public void SyncWeapons(Transform characterParent, GameObject[] weaponPrefabs, in ArsenalWeaponSyncRequest request)
        {
            if (_characterWeapon == null || _characterWeaponId != request.WeaponId)
            {
                _characterWeapon = RespawnWeapon(_characterWeapon, weaponPrefabs, request.WeaponId, characterParent);
                if (_characterWeapon != null) _characterWeapon.gameObject.name = CHARACTER_WEAPON_NAME;
                _characterWeaponId = request.WeaponId;
            }
            if (_benchWeapon == null || _benchWeaponId != request.WeaponId)
            {
                _benchWeapon = RespawnWeapon(_benchWeapon, weaponPrefabs, request.WeaponId, _pedestal.BenchPivot);
                if (_benchWeapon != null) _benchWeapon.gameObject.name = BENCH_WEAPON_NAME;
                _benchWeaponId = request.WeaponId;
            }

            if (_characterWeapon != null)
                _characterWeapon.SelectAttachments(request.SightId, request.MuzzleId, request.UnderbarrelId);
            FitBenchWeapon(in request);
        }

        /// <summary>将台面武器的瞄具、枪口与下挂三维挂点投影为归一化视口坐标（无副作用）。</summary>
        public bool TryProjectBenchCallouts(Camera previewCamera, byte sightId, out ArsenalCalloutUvs callouts)
        {
            callouts = WeaponArsenalFramingMath.CreateDefaultCalloutUvs();
            if (previewCamera == null || _benchWeapon == null) return false;

            Transform sightPoint = _benchWeapon.SelectSight(sightId);
            if (sightPoint != null) callouts.Optic = WeaponArsenalFramingMath.ClampCalloutUv(previewCamera.WorldToViewportPoint(sightPoint.position));
            Transform muzzlePoint = _benchWeapon.EffectiveMuzzle != null ? _benchWeapon.EffectiveMuzzle : _benchWeapon.muzzle;
            if (muzzlePoint != null) callouts.Muzzle = WeaponArsenalFramingMath.ClampCalloutUv(previewCamera.WorldToViewportPoint(muzzlePoint.position));
            if (_benchWeapon.laserOrigin != null)
                callouts.Underbarrel = WeaponArsenalFramingMath.ClampCalloutUv(previewCamera.WorldToViewportPoint(_benchWeapon.laserOrigin.position));
            return true;
        }

        /// <summary>释放台面材质并清空全部武器与渲染器缓存，由预览禁用时调用。</summary>
        public void Dispose()
        {
            _pedestal.Dispose();
            _characterWeapon = _benchWeapon = null;
            _characterWeaponId = _benchWeaponId = UNASSIGNED_WEAPON_ID;
            _rendererBuffer.Clear();
        }

        private void FitBenchWeapon(in ArsenalWeaponSyncRequest request)
        {
            if (_benchWeapon == null) return;
            if (_benchWeapon.idleAnimation != null)
                _benchWeapon.idleAnimation.SampleAnimation(_benchWeapon.gameObject, 0f);

            _benchWeapon.SelectAttachments(request.SightId, request.MuzzleId, request.UnderbarrelId);
            _benchWeapon.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            Bounds localBounds = ComputeLocalWeaponBounds(_benchWeapon);
            if (_pedestal.BenchPivot != null)
                _pedestal.BenchPivot.localScale = Vector3.one * WeaponArsenalFramingMath.ComputeBenchFitScale(localBounds.size);
            _benchWeapon.transform.localPosition = -localBounds.center;
        }

        private PvpWeaponModel RespawnWeapon(PvpWeaponModel previous, GameObject[] weaponPrefabs, byte desiredId, Transform parent)
        {
            if (previous != null) Object.Destroy(previous.gameObject);
            GameObject prefab = weaponPrefabs != null && desiredId < weaponPrefabs.Length ? weaponPrefabs[desiredId] : null;
            if (prefab == null)
            {
                PvpWeaponDefinition definition = PvpWeaponCatalog.Get(desiredId);
                prefab = definition != null ? definition.modelPrefab : null;
            }
            if (prefab == null || parent == null) return null;

            GameObject instance = Object.Instantiate(prefab, parent, false);
            SetLayerRecursively(instance.transform, PvpFirstPersonRenderLayer.UI_PREVIEW_LAYER_INDEX);
            instance.TryGetComponent(out PvpWeaponModel weaponModel);
            return weaponModel;
        }

        private Bounds ComputeLocalWeaponBounds(PvpWeaponModel model)
        {
            _rendererBuffer.Clear();
            model.GetComponentsInChildren(false, _rendererBuffer);
            bool hasFirstPoint = false;
            Bounds localBounds = default;
            for (int i = 0; i < _rendererBuffer.Count; i++)
                EncapsulateRendererBounds(model.transform, _rendererBuffer[i], ref localBounds, ref hasFirstPoint);
            _rendererBuffer.Clear();
            return hasFirstPoint ? localBounds : new Bounds(Vector3.zero, FallbackWeaponBoundsSize);
        }

        private static void EncapsulateRendererBounds(Transform modelRoot, MeshRenderer renderer, ref Bounds localBounds, ref bool hasFirstPoint)
        {
            if (renderer == null || !renderer.TryGetComponent(out MeshFilter meshFilter) || meshFilter.sharedMesh == null) return;
            Bounds meshBounds = meshFilter.sharedMesh.bounds;
            Vector3 min = meshBounds.min;
            Vector3 max = meshBounds.max;
            for (int i = 0; i < BOUND_CORNER_COUNT; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                Vector3 localPoint = modelRoot.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                if (!hasFirstPoint) { localBounds = new Bounds(localPoint, Vector3.zero); hasFirstPoint = true; }
                else localBounds.Encapsulate(localPoint);
            }
        }

        public static void SetLayerRecursively(Transform rootTransform, int layerIndex)
        {
            rootTransform.gameObject.layer = layerIndex;
            for (int i = 0; i < rootTransform.childCount; i++)
                SetLayerRecursively(rootTransform.GetChild(i), layerIndex);
        }
    }
}
