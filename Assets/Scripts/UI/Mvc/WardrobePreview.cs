using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>衣橱离屏预览相机与动态分辨率 RenderTexture 生命周期托管器。</summary>
    internal sealed class WardrobeRenderSurface
    {
        private const string CAMERA_OBJECT_NAME = "Fitting camera";
        private const string RENDER_TEXTURE_NAME = "Wardrobe fitting preview";
        private const float CAMERA_NEAR_CLIP = 0.035f;
        private const float CAMERA_FAR_CLIP = 120f;
        private const int RENDER_TEXTURE_DEPTH_BITS = 24;
        private const int RENDER_TEXTURE_ANTI_ALIASING = 2;

        private Camera _camera;
        private RenderTexture _renderTarget;

        public Camera Lens => _camera;

        /// <summary>在试衣舞台节点下创建专属预览图层相机，由衣橱预览绑定舞台时调用。</summary>
        public void CreateCamera(Transform stageParent)
        {
            GameObject cameraObject = new GameObject(CAMERA_OBJECT_NAME, typeof(Camera));
            cameraObject.transform.SetParent(stageParent, false);
            cameraObject.TryGetComponent(out _camera);
            _camera.cullingMask = 1 << PvpFirstPersonRenderLayer.UI_PREVIEW_LAYER_INDEX;
            _camera.clearFlags = CameraClearFlags.Skybox;
            _camera.farClipPlane = CAMERA_FAR_CLIP;
            _camera.nearClipPlane = CAMERA_NEAR_CLIP;
        }

        /// <summary>将计算好的相机视场角与局部空间位姿写入预览相机，由帧同步流程调用。</summary>
        public void ApplyCameraPose(in WardrobeCameraPose cameraPose)
        {
            if (_camera == null) return;
            _camera.fieldOfView = cameraPose.FieldOfView;
            _camera.transform.SetLocalPositionAndRotation(cameraPose.CameraLocalPosition, cameraPose.CameraLocalRotation);
        }

        /// <summary>按 RawImage 尺寸与画布缩放重建或复用离屏纹理，由绑定与尺寸变更回调调用。</summary>
        public void Resize(RawImage targetImage, float canvasScaleFactor)
        {
            if (_camera == null || targetImage == null) return;
            WardrobeCameraFramingMath.ComputeRenderSize(
                targetImage.rectTransform.rect, canvasScaleFactor, out int pixelWidth, out int pixelHeight);
            if (_renderTarget != null && _renderTarget.width == pixelWidth && _renderTarget.height == pixelHeight) return;

            ReleaseTexture(targetImage);
            _renderTarget = new RenderTexture(pixelWidth, pixelHeight, RENDER_TEXTURE_DEPTH_BITS)
            {
                antiAliasing = RENDER_TEXTURE_ANTI_ALIASING,
                name = RENDER_TEXTURE_NAME,
            };
            _renderTarget.Create();
            _camera.targetTexture = _renderTarget;
            targetImage.texture = _renderTarget;
        }

        /// <summary>解绑并销毁离屏纹理与相机引用，由预览组件禁用时调用。</summary>
        public void Dispose(RawImage targetImage)
        {
            ReleaseTexture(targetImage);
            _camera = null;
        }

        private void ReleaseTexture(RawImage targetImage)
        {
            if (_renderTarget == null) return;
            if (_camera != null) _camera.targetTexture = null;
            if (targetImage != null) targetImage.texture = null;
            _renderTarget.Release();
            Object.Destroy(_renderTarget);
            _renderTarget = null;
        }
    }

    /// <summary>大厅衣橱 3D 换装离屏预览视图：管理试衣舞台、全身/第一人称切换与拖拽环视同步。</summary>
    public sealed class WardrobePreview : MonoBehaviour, IDragHandler
    {
        private const string STAGE_OBJECT_NAME = "Wardrobe fitting stage";
        private const string HAND_SOCKET_NAME = "Hand_R_Socket";
        private const string LEFT_HANDLE_NAME = "Left_Handle";
        private const float DEFAULT_EYE_HEIGHT = 1.4553922f;
        private const float FALLBACK_CANVAS_SCALE = 1f;

        [SerializeField, FormerlySerializedAs("image")] private RawImage _image;
        [SerializeField, FormerlySerializedAs("idle")] private RuntimeAnimatorController _idleController;
        [SerializeField, FormerlySerializedAs("rifleIdle")] private AnimationClip _rifleIdleClip;
        [SerializeField, FormerlySerializedAs("riflePrefab")] private GameObject _riflePrefab;
        [SerializeField, FormerlySerializedAs("eyeHeight")] private float _eyeHeight = DEFAULT_EYE_HEIGHT;

        private readonly WardrobeRenderSurface _surface = new WardrobeRenderSurface();
        private Canvas _parentCanvas;
        private GameObject _stage;
        private RifleGirlAppearance _avatar;
        private WardrobeHandPose _handPose;
        private GameObject _rifle;
        private AnimatorOverrideController _holdingController;
        private CharacterAppearanceData _appliedAppearance;
        private WardrobeDragAngles _dragAngles;
        private bool _hasAppliedAppearance;
        private bool _isFirstPerson;

        public bool FirstPerson => _isFirstPerson;
        public RifleGirlAppearance Avatar => _avatar;

        public RawImage image { get => _image; set => _image = value; }
        public RuntimeAnimatorController idle { get => _idleController; set => _idleController = value; }
        public AnimationClip rifleIdle { get => _rifleIdleClip; set => _rifleIdleClip = value; }
        public GameObject riflePrefab { get => _riflePrefab; set => _riflePrefab = value; }
        public float eyeHeight { get => _eyeHeight; set => _eyeHeight = value; }

        private void Awake()
        {
            _parentCanvas = GetComponentInParent<Canvas>();
            if (!Application.isPlaying) return;
            if (_image == null) Debug.LogError("[WardrobePreview] Missing RawImage reference (_image) on " + name, this);
            if (_idleController == null) Debug.LogError("[WardrobePreview] Missing idle controller (_idleController) on " + name, this);
            if (_rifleIdleClip == null) Debug.LogError("[WardrobePreview] Missing rifle idle clip (_rifleIdleClip) on " + name, this);
            if (_riflePrefab == null) Debug.LogError("[WardrobePreview] Missing rifle prefab (_riflePrefab) on " + name, this);
        }

        /// <summary>在指定大厅环境节点下一次性实例化试衣角色、枪械挂点与离屏相机，由衣橱视图渲染草稿时调用。</summary>
        public void Bind(GameObject station)
        {
            if (_stage != null || station == null) return;
            GameObject bodyPrefab = Resources.Load<GameObject>(RifleGirlAppearance.ResourcePath);
            if (bodyPrefab == null)
            {
                Debug.LogError("[WardrobePreview] Failed to load body prefab at " + RifleGirlAppearance.ResourcePath, this);
                return;
            }

            _stage = new GameObject(STAGE_OBJECT_NAME);
            _stage.transform.SetParent(station.transform, false);
            InstantiateAvatarAndRifle(bodyPrefab);
            SetLayerRecursively(_stage.transform, PvpFirstPersonRenderLayer.UI_PREVIEW_LAYER_INDEX);
            _surface.CreateCamera(_stage.transform);
            _surface.Resize(_image, ResolveCanvasScaleFactor());
            SetMode(false);
        }

        /// <summary>将编辑中的角色外观数据应用至试衣角色并刷新姿态构图，由衣橱视图在穿搭或配色变化时调用。</summary>
        public void Apply(CharacterAppearanceData data)
        {
            if (_avatar == null) return;
            if (_hasAppliedAppearance && data.Equals(_appliedAppearance)) return;

            // RifleGirlAppearance 内部已统一管理第一人称衣袖/手臂裁剪网格与第三人称网格还原，避免重复替换导致衣袖被隐藏。
            _avatar.Apply(data);
            _appliedAppearance = data;
            _hasAppliedAppearance = true;
            SynchronizePoseAndCamera();
        }

        /// <summary>切换全身或第一人称试衣预览视角并重置拖拽角度，由衣橱视角切换按钮调用。</summary>
        public void SetMode(bool isFirstPerson)
        {
            _isFirstPerson = isFirstPerson;
            _dragAngles = default;
            if (_avatar == null) return;

            if (_rifle != null) _rifle.SetActive(isFirstPerson);
            _avatar.SetLocalFirstPerson(isFirstPerson);
            if (_handPose != null) _handPose.SetFirstPersonMode(isFirstPerson);

            Animator characterAnimator = _avatar.CharacterAnimator;
            characterAnimator.runtimeAnimatorController = isFirstPerson ? _holdingController : _idleController;
            characterAnimator.Update(0f);
            SynchronizePoseAndCamera();
        }

        /// <summary>响应预览区指针拖拽以旋转全身模型或驱动第一人称环视视角，由 EventSystem 拖拽事件调用。</summary>
        public void OnDrag(PointerEventData eventData)
        {
            if (_surface.Lens == null || _image == null || eventData == null) return;
            float scaledWidth = _image.rectTransform.rect.width * ResolveCanvasScaleFactor();
            _dragAngles = WardrobeCameraFramingMath.StepDragAngles(_dragAngles, eventData.delta, scaledWidth, _isFirstPerson);
            SynchronizePoseAndCamera();
        }

        private void LateUpdate()
        {
            if (_avatar == null || _surface.Lens == null) return;
            SynchronizePoseAndCamera();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled) _surface.Resize(_image, ResolveCanvasScaleFactor());
        }

        private void OnDisable()
        {
            if (_stage != null) { _stage.SetActive(false); Destroy(_stage); }
            if (_holdingController != null) Destroy(_holdingController);
            _holdingController = null;
            _rifle = null;
            _stage = null;
            _avatar = null;
            _handPose = null;
            _hasAppliedAppearance = false;
            _dragAngles = default;
            _surface.Dispose(_image);
            _isFirstPerson = false;
        }

        private void InstantiateAvatarAndRifle(GameObject bodyPrefab)
        {
            GameObject rigInstance = Instantiate(bodyPrefab, _stage.transform, false);
            rigInstance.TryGetComponent(out _avatar);
            Animator characterAnimator = _avatar.CharacterAnimator;
            characterAnimator.applyRootMotion = false;
            characterAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            _holdingController = new AnimatorOverrideController(_idleController);
            _holdingController[_idleController.animationClips[0].name] = _rifleIdleClip;

            Transform rightHand = characterAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform handSocket = rightHand != null ? rightHand.Find(HAND_SOCKET_NAME) : null;
            Transform supportHandle = MountPreviewRifle(handSocket);
            _handPose = rigInstance.AddComponent<WardrobeHandPose>();
            _handPose.Bind(characterAnimator, supportHandle);
        }

        private Transform MountPreviewRifle(Transform handSocket)
        {
            if (_riflePrefab == null || handSocket == null) return null;
            _rifle = Instantiate(_riflePrefab, handSocket, false);
            // 原步枪首个约束源即右手挂点，直接设为其子节点可使护木握点在 IK 阶段跟随动画手腕。
            if (_rifle.TryGetComponent(out ParentConstraint parentConstraint))
            {
                parentConstraint.enabled = false;
                Quaternion offsetRotation = Quaternion.Euler(parentConstraint.GetRotationOffset(0));
                _rifle.transform.SetLocalPositionAndRotation(parentConstraint.GetTranslationOffset(0), offsetRotation);
            }
            return _rifle.transform.Find(LEFT_HANDLE_NAME);
        }

        private void SynchronizePoseAndCamera()
        {
            if (_avatar == null || _surface.Lens == null) return;
            Vector3 chestInAvatar = _handPose != null ? _handPose.GetChestPositionInAvatar() : Vector3.zero;
            WardrobeCameraPose cameraPose = _isFirstPerson
                ? WardrobeCameraFramingMath.EvaluateFirstPersonPose(_eyeHeight, chestInAvatar, _dragAngles)
                : WardrobeCameraFramingMath.EvaluateFullBodyPose(_eyeHeight, _dragAngles.Yaw);

            _avatar.transform.localRotation = cameraPose.AvatarLocalRotation;
            if (_handPose != null) _handPose.ApplyLatePose(_dragAngles.Pitch);
            _surface.ApplyCameraPose(in cameraPose);
        }

        private float ResolveCanvasScaleFactor()
        {
            if (_parentCanvas == null && _image != null) _parentCanvas = _image.canvas;
            return _parentCanvas != null ? _parentCanvas.scaleFactor : FALLBACK_CANVAS_SCALE;
        }

        private static void SetLayerRecursively(Transform rootTransform, int layerIndex)
        {
            rootTransform.gameObject.layer = layerIndex;
            for (int i = 0; i < rootTransform.childCount; i++)
                SetLayerRecursively(rootTransform.GetChild(i), layerIndex);
        }
    }
}
