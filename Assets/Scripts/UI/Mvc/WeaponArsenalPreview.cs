using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>大厅武器配装军械库 3D 离屏预览视图：协调持枪角色、枪匠台面与第一人称检视/开镜预览模式。</summary>
    public sealed class WeaponArsenalPreview : MonoBehaviour, IDragHandler
    {
        private const int DEFAULT_WEAPON_PREFAB_COUNT = 3;
        private const byte SECONDARY_SLOT_INDEX = 1;
        private const byte LASER_UNDERBARREL_ID = 1;
        private const float DEFAULT_EYE_HEIGHT = 1.455f;
        private const float FALLBACK_CANVAS_SCALE = 1f;
        private const float LASER_PREVIEW_MAX_DISTANCE = 12f;

        [SerializeField, FormerlySerializedAs("image")] private RawImage _image;
        [SerializeField, FormerlySerializedAs("idle")] private RuntimeAnimatorController _idleController;
        [SerializeField, FormerlySerializedAs("weaponPrefabs")] private GameObject[] _weaponPrefabs = new GameObject[DEFAULT_WEAPON_PREFAB_COUNT];
        [SerializeField, FormerlySerializedAs("eyeHeight")] private float _eyeHeight = DEFAULT_EYE_HEIGHT;

        private readonly ArsenalAvatarStageHost _avatarHost = new ArsenalAvatarStageHost();
        private readonly WardrobeRenderSurface _surface = new WardrobeRenderSurface();
        private readonly WeaponArsenalStageRig _stageRig = new WeaponArsenalStageRig();
        private Canvas _parentCanvas;
        private PvpLoadoutData _displayedLoadout;
        private Vector2 _yawPitch;
        private ArsenalPreviewMode _mode = ArsenalPreviewMode.CharacterHold;
        private byte _displayedSlot;
        private bool _isFirstPersonAim;

        public ArsenalPreviewMode Mode => _mode;
        public bool IsFirstPersonAim => _isFirstPersonAim;
        public bool FirstPersonAim => _isFirstPersonAim;
        public RifleGirlAppearance Avatar => _avatarHost.Avatar;
        public PvpWeaponModel ActiveWeaponModel => _mode == ArsenalPreviewMode.GunBench ? _stageRig.BenchWeapon : _stageRig.CharacterWeapon;
        public Camera PreviewCamera => _surface.Lens;

        public RawImage image { get => _image; set => _image = value; }
        public RuntimeAnimatorController idle { get => _idleController; set => _idleController = value; }
        public GameObject[] weaponPrefabs { get => _weaponPrefabs; set => _weaponPrefabs = value; }
        public float eyeHeight { get => _eyeHeight; set => _eyeHeight = value; }

        private void Awake()
        {
            _parentCanvas = GetComponentInParent<Canvas>();
            if (!Application.isPlaying) return;
            if (_image == null) Debug.LogError("[WeaponArsenalPreview] Missing RawImage reference (_image) on " + name, this);
            if (_idleController == null) Debug.LogError("[WeaponArsenalPreview] Missing idle controller (_idleController) on " + name, this);
        }

        /// <summary>在指定大厅环境站台下一次性实例化预览角色、枪匠台底座与离屏相机，由军械库视图打开时调用。</summary>
        public void Bind(GameObject station)
        {
            if (_avatarHost.Stage != null || station == null) return;
            GameObject bodyPrefab = Resources.Load<GameObject>(RifleGirlAppearance.ResourcePath);
            if (bodyPrefab == null)
            {
                Debug.LogError("[WeaponArsenalPreview] Failed to load body prefab at " + RifleGirlAppearance.ResourcePath, this);
                return;
            }
            if (!_avatarHost.TryCreateStage(station.transform, bodyPrefab, _idleController)) return;

            Transform stageTransform = _avatarHost.Stage.transform;
            _stageRig.BuildPedestal(stageTransform);
            _surface.CreateCamera(stageTransform);
            WeaponArsenalStageRig.SetLayerRecursively(stageTransform, PvpFirstPersonRenderLayer.UI_PREVIEW_LAYER_INDEX);
            _surface.Resize(_image, ResolveCanvasScaleFactor());
            ApplyModePresentation();
        }

        /// <summary>同步角色穿搭外观与当前配装槽位的武器配件模型并刷新构图，由军械库界面绘制流程调用。</summary>
        public void ApplyState(CharacterAppearanceData appearance, PvpLoadoutData loadout, byte activeSlot)
        {
            if (_avatarHost.Stage == null) return;
            _displayedLoadout = loadout.Sanitized();
            _displayedSlot = activeSlot == SECONDARY_SLOT_INDEX ? SECONDARY_SLOT_INDEX : (byte)0;
            _avatarHost.ApplyAppearanceIfChanged(appearance);

            ArsenalWeaponSyncRequest syncRequest = new ArsenalWeaponSyncRequest(_displayedLoadout, _displayedSlot);
            if (Avatar != null) _stageRig.SyncWeapons(Avatar.transform, _weaponPrefabs, in syncRequest);
            UpdatePoseAndFraming();
        }

        /// <summary>切换持枪角色、枪匠台面或第一人称检视模式并重置视角偏移，由顶部模式按钮或导轨页签调用。</summary>
        public void SetMode(ArsenalPreviewMode nextMode, bool keepSubAim = false)
        {
            if (_mode != nextMode)
            {
                _mode = nextMode;
                _yawPitch = Vector2.zero;
                if (!keepSubAim) _isFirstPersonAim = false;
            }
            ApplyModePresentation();
        }

        /// <summary>在第一人称预览下切换持枪检视或光学瞄具开镜视野，由第一人称子栏按钮调用。</summary>
        public void SetFirstPersonAim(bool isAiming)
        {
            _isFirstPersonAim = isAiming;
            _yawPitch = Vector2.zero;
            if (_mode != ArsenalPreviewMode.FirstPerson) _mode = ArsenalPreviewMode.FirstPerson;
            ApplyModePresentation();
        }

        /// <summary>在枪匠台面模式下计算瞄具、枪口与下挂标注点的归一化屏幕坐标，由军械库视图 LateUpdate 调用（无副作用）。</summary>
        public bool TryProjectCallouts(out Vector2 opticUv, out Vector2 muzzleUv, out Vector2 underUv)
        {
            ArsenalCalloutUvs defaults = WeaponArsenalFramingMath.CreateDefaultCalloutUvs();
            opticUv = defaults.Optic;
            muzzleUv = defaults.Muzzle;
            underUv = defaults.Underbarrel;
            if (_mode != ArsenalPreviewMode.GunBench) return false;

            byte sightId = WeaponLoadoutRules.SightForSlot(_displayedLoadout, _displayedSlot);
            if (!_stageRig.TryProjectBenchCallouts(_surface.Lens, sightId, out ArsenalCalloutUvs projected)) return false;
            opticUv = projected.Optic;
            muzzleUv = projected.Muzzle;
            underUv = projected.Underbarrel;
            return true;
        }

        /// <summary>响应预览区指针拖拽以旋转持枪角色、枪台武器或第一人称环视视角，由 EventSystem 调用。</summary>
        public void OnDrag(PointerEventData eventData)
        {
            if (_surface.Lens == null || _image == null || eventData == null) return;
            float scaledWidth = _image.rectTransform.rect.width * ResolveCanvasScaleFactor();
            _yawPitch = WeaponArsenalFramingMath.StepDragAngles(_mode, _yawPitch, eventData.delta, scaledWidth);
            UpdatePoseAndFraming();
        }

        private void Update()
        {
            if (_avatarHost.Stage == null) return;
            PvpWeaponModel activeModel = ActiveWeaponModel;
            if (activeModel == null) return;
            bool isFirstPersonAds = _mode == ArsenalPreviewMode.FirstPerson && _isFirstPersonAim;
            bool shouldShowLaser = activeModel.ActiveUnderbarrelId == LASER_UNDERBARREL_ID && !isFirstPersonAds;
            activeModel.UpdateLaserBeam(shouldShowLaser, LASER_PREVIEW_MAX_DISTANCE, Avatar != null ? Avatar.transform : null);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled) _surface.Resize(_image, ResolveCanvasScaleFactor());
        }

        private void OnDisable()
        {
            _avatarHost.Dispose();
            _yawPitch = Vector2.zero;
            _stageRig.Dispose();
            _surface.Dispose(_image);
            _mode = ArsenalPreviewMode.CharacterHold;
            _isFirstPersonAim = false;
        }

        private void ApplyModePresentation()
        {
            if (_avatarHost.Stage == null) return;
            bool isBench = _mode == ArsenalPreviewMode.GunBench;
            _avatarHost.SetPresentation(!isBench, _mode == ArsenalPreviewMode.FirstPerson);
            _stageRig.SetBenchActive(isBench);
            UpdatePoseAndFraming();
        }

        private void UpdatePoseAndFraming()
        {
            if (_surface.Lens == null) return;
            byte weaponId = WeaponLoadoutRules.WeaponIdForSlot(_displayedLoadout, _displayedSlot);
            byte sightId = WeaponLoadoutRules.SightForSlot(_displayedLoadout, _displayedSlot);
            PvpWeaponDefinition weaponDefinition = PvpWeaponCatalog.Get(weaponId);
            PvpSightDefinition sightDefinition = weaponDefinition != null ? weaponDefinition.GetSight(sightId) : null;

            ArsenalPoseRequest poseRequest = new ArsenalPoseRequest(_mode, _isFirstPersonAim, _eyeHeight, _yawPitch).WithSight(sightDefinition);
            ArsenalEvaluatedPose pose = WeaponArsenalFramingMath.EvaluatePose(in poseRequest);
            ApplyEvaluatedPose(in pose, weaponId, sightId);
        }

        private void ApplyEvaluatedPose(in ArsenalEvaluatedPose pose, byte weaponId, byte sightId)
        {
            if (Avatar != null && _mode != ArsenalPreviewMode.GunBench)
                Avatar.transform.localRotation = pose.AvatarLocalRotation;
            if (_mode == ArsenalPreviewMode.GunBench)
                _stageRig.ApplyBenchPose(pose.BenchLocalPosition, pose.BenchLocalRotation);

            WardrobeCameraPose cameraPose = pose.ToCameraPose();
            _surface.ApplyCameraPose(in cameraPose);
            if (_avatarHost.IkDriver == null || _mode == ArsenalPreviewMode.GunBench) return;

            _avatarHost.IkDriver.Configure(new ArsenalWeaponIkContext(_stageRig.CharacterWeapon, in pose, weaponId, sightId));
            if (pose.IsFirstPerson && Avatar != null && Avatar.CharacterAnimator != null)
                Avatar.CharacterAnimator.Update(0f);
        }

        private float ResolveCanvasScaleFactor()
        {
            if (_parentCanvas == null && _image != null) _parentCanvas = _image.canvas;
            return _parentCanvas != null ? _parentCanvas.scaleFactor : FALLBACK_CANVAS_SCALE;
        }
    }
}
