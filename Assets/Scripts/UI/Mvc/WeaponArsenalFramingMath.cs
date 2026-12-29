using UnityEngine;

namespace FPS.UI
{
    /// <summary>武器配装军械库三维预览视角模式枚举。</summary>
    public enum ArsenalPreviewMode
    {
        CharacterHold,
        GunBench,
        FirstPerson,
    }

    /// <summary>武器库构图计算输入参数封装。</summary>
    internal readonly struct ArsenalPoseRequest
    {
        public readonly ArsenalPreviewMode Mode;
        public readonly bool IsFirstPersonAim;
        public readonly bool HasSightDefinition;
        public readonly float EyeHeight;
        public readonly float Yaw;
        public readonly float Pitch;
        public readonly float SightFieldOfView;

        public ArsenalPoseRequest(
            ArsenalPreviewMode mode, bool isFirstPersonAim, float eyeHeight, Vector2 yawPitch)
        {
            Mode = mode;
            IsFirstPersonAim = isFirstPersonAim;
            HasSightDefinition = false;
            EyeHeight = eyeHeight;
            Yaw = yawPitch.x;
            Pitch = yawPitch.y;
            SightFieldOfView = 0f;
        }

        public ArsenalPoseRequest WithSight(PvpSightDefinition sight) =>
            sight == null ? this : new ArsenalPoseRequest(in this, sight.fieldOfView);

        private ArsenalPoseRequest(in ArsenalPoseRequest source, float sightFov)
        {
            Mode = source.Mode;
            IsFirstPersonAim = source.IsFirstPersonAim;
            HasSightDefinition = true;
            EyeHeight = source.EyeHeight;
            Yaw = source.Yaw;
            Pitch = source.Pitch;
            SightFieldOfView = sightFov;
        }
    }

    /// <summary>武器库构图计算输出的角色、枪台与相机局部空间位姿数据。</summary>
    internal struct ArsenalEvaluatedPose
    {
        public Quaternion AvatarLocalRotation;
        public Vector3 BenchLocalPosition;
        public Quaternion BenchLocalRotation;
        public Vector3 CameraLocalPosition;
        public Quaternion CameraLocalRotation;
        public float FieldOfView;
        public bool IsFirstPerson;
        public bool IsFirstPersonAds;

        public WardrobeCameraPose ToCameraPose() => new WardrobeCameraPose
        {
            AvatarLocalRotation = AvatarLocalRotation,
            CameraLocalPosition = CameraLocalPosition,
            CameraLocalRotation = CameraLocalRotation,
            FieldOfView = FieldOfView,
        };
    }

    /// <summary>枪匠台面光学瞄具、枪口与下挂三处 UI 标注锚点归一化屏幕坐标。</summary>
    internal struct ArsenalCalloutUvs
    {
        public Vector2 Optic;
        public Vector2 Muzzle;
        public Vector2 Underbarrel;
    }

    /// <summary>武器库三维预览轨道构图、拖拽角度推进、枪台自适应缩放与标注点限幅纯数学计算器（Logic 层）。</summary>
    internal static class WeaponArsenalFramingMath
    {
        private const float DRAG_DEGREES_ACROSS_VIEWPORT = 180f;
        private const float MIN_SCALED_VIEWPORT_WIDTH = 1f;

        private const float CHARACTER_HOLD_BASE_YAW = 180f;
        private const float CHARACTER_HOLD_STATURE_MULTIPLIER = 1.13f;
        private const float CHARACTER_HOLD_DISTANCE_RATIO = 0.77f;
        private const float CHARACTER_HOLD_CAMERA_HEIGHT_RATIO = 0.54f;
        private const float CHARACTER_HOLD_HALF_FOV_RAD = 16f * Mathf.Deg2Rad;
        private const float STANDARD_PREVIEW_FOV = 32f;

        private const float BENCH_YAW_DRAG_SPEED = 1.15f;
        private const float BENCH_PITCH_DRAG_SPEED = 0.65f;
        private const float BENCH_MAX_PITCH_DEGREES = 22f;
        private const float BENCH_PIVOT_BASE_YAW = -92f;
        private const float BENCH_PIVOT_ROLL = 3f;
        private const float BENCH_PIVOT_PITCH_SCALE = 0.6f;
        private const float BENCH_CAMERA_PITCH = 3.5f;
        private const float BENCH_MIN_BOUND_SPAN = 0.22f;
        private const float BENCH_HEIGHT_SPAN_WEIGHT = 1.6f;
        private const float BENCH_TARGET_SPAN = 0.70f;
        private const float BENCH_MIN_FIT_SCALE = 0.50f;
        private const float BENCH_MAX_FIT_SCALE = 1.65f;

        private const float FIRST_PERSON_DRAG_SPEED = 0.6f;
        private const float FIRST_PERSON_MAX_PITCH_DEGREES = 14f;
        private const float FIRST_PERSON_INSPECT_BASE_PITCH = 6f;
        private const float FIRST_PERSON_ADS_PITCH_SCALE = 0.4f;
        private const float FIRST_PERSON_INSPECT_FOV = 62f;
        private const float FIRST_PERSON_DEFAULT_ADS_FOV = 52f;
        private const float FIRST_PERSON_MIN_ADS_FOV = 22f;
        private const float FIRST_PERSON_MAX_ADS_FOV = 58f;

        private const float CALLOUT_MIN_U = 0.12f;
        private const float CALLOUT_MAX_U = 0.88f;
        private const float CALLOUT_MIN_V = 0.18f;
        private const float CALLOUT_MAX_V = 0.84f;

        private static readonly Vector3 BenchPivotPosition = new Vector3(-0.07f, 1.03f, 0f);
        private static readonly Vector3 BenchCameraPosition = new Vector3(0f, 1.01f, -1.68f);
        private static readonly Vector3 FirstPersonEyeOffset = new Vector3(0f, -0.04f, 0.02f);
        private static readonly Vector2 DefaultOpticUv = new Vector2(0.54f, 0.62f);
        private static readonly Vector2 DefaultMuzzleUv = new Vector2(0.22f, 0.50f);
        private static readonly Vector2 DefaultUnderbarrelUv = new Vector2(0.42f, 0.45f);

        /// <summary>返回枪台配件标注点的默认归一化坐标，供非枪台模式或空引用兜底使用（无副作用）。</summary>
        public static ArsenalCalloutUvs CreateDefaultCalloutUvs() => new ArsenalCalloutUvs
        {
            Optic = DefaultOpticUv,
            Muzzle = DefaultMuzzleUv,
            Underbarrel = DefaultUnderbarrelUv,
        };

        /// <summary>根据当前预览模式与指针拖拽位移更新水平旋转角与俯仰角（x 为 Yaw，y 为 Pitch，无副作用）。</summary>
        public static Vector2 StepDragAngles(
            ArsenalPreviewMode mode, Vector2 currentYawPitch, Vector2 pointerDelta, float scaledViewportWidth)
        {
            float degreesPerPixel = DRAG_DEGREES_ACROSS_VIEWPORT / Mathf.Max(MIN_SCALED_VIEWPORT_WIDTH, scaledViewportWidth);
            if (mode == ArsenalPreviewMode.CharacterHold)
            {
                currentYawPitch.x -= pointerDelta.x * degreesPerPixel;
                return currentYawPitch;
            }
            if (mode == ArsenalPreviewMode.GunBench)
            {
                currentYawPitch.x -= pointerDelta.x * degreesPerPixel * BENCH_YAW_DRAG_SPEED;
                currentYawPitch.y = Mathf.Clamp(
                    currentYawPitch.y - pointerDelta.y * degreesPerPixel * BENCH_PITCH_DRAG_SPEED,
                    -BENCH_MAX_PITCH_DEGREES,
                    BENCH_MAX_PITCH_DEGREES);
                return currentYawPitch;
            }

            currentYawPitch.x += pointerDelta.x * degreesPerPixel * FIRST_PERSON_DRAG_SPEED;
            currentYawPitch.y = Mathf.Clamp(
                currentYawPitch.y - pointerDelta.y * degreesPerPixel * FIRST_PERSON_DRAG_SPEED,
                -FIRST_PERSON_MAX_PITCH_DEGREES,
                FIRST_PERSON_MAX_PITCH_DEGREES);
            return currentYawPitch;
        }

        /// <summary>按当前预览模式评估角色朝向、枪台枢轴姿态与预览相机位姿，由预览视图刷新时调用（无副作用）。</summary>
        public static ArsenalEvaluatedPose EvaluatePose(in ArsenalPoseRequest request)
        {
            if (request.Mode == ArsenalPreviewMode.CharacterHold) return EvaluateCharacterHoldPose(request.EyeHeight, request.Yaw);
            if (request.Mode == ArsenalPreviewMode.GunBench) return EvaluateGunBenchPose(request.Yaw, request.Pitch);
            return EvaluateFirstPersonPose(in request);
        }

        /// <summary>根据枪械模型局部包围盒尺寸计算枪台展示的自适应缩放系数（无副作用）。</summary>
        public static float ComputeBenchFitScale(Vector3 localBoundsSize)
        {
            float maxSpan = Mathf.Max(BENCH_MIN_BOUND_SPAN, Mathf.Max(localBoundsSize.z, localBoundsSize.y * BENCH_HEIGHT_SPAN_WEIGHT));
            return Mathf.Clamp(BENCH_TARGET_SPAN / maxSpan, BENCH_MIN_FIT_SCALE, BENCH_MAX_FIT_SCALE);
        }

        /// <summary>将相机视口投影坐标限制在安全 UI 标注矩形内（无副作用）。</summary>
        public static Vector2 ClampCalloutUv(Vector3 viewportPoint) =>
            new Vector2(Mathf.Clamp(viewportPoint.x, CALLOUT_MIN_U, CALLOUT_MAX_U), Mathf.Clamp(viewportPoint.y, CALLOUT_MIN_V, CALLOUT_MAX_V));

        private static ArsenalEvaluatedPose EvaluateCharacterHoldPose(float eyeHeight, float yawDegrees)
        {
            float statureHeight = eyeHeight * CHARACTER_HOLD_STATURE_MULTIPLIER;
            float distance = statureHeight * CHARACTER_HOLD_DISTANCE_RATIO / Mathf.Tan(CHARACTER_HOLD_HALF_FOV_RAD);
            return new ArsenalEvaluatedPose
            {
                AvatarLocalRotation = Quaternion.Euler(0f, CHARACTER_HOLD_BASE_YAW + yawDegrees, 0f),
                CameraLocalPosition = new Vector3(0f, statureHeight * CHARACTER_HOLD_CAMERA_HEIGHT_RATIO, -distance),
                CameraLocalRotation = Quaternion.identity,
                FieldOfView = STANDARD_PREVIEW_FOV,
            };
        }

        private static ArsenalEvaluatedPose EvaluateGunBenchPose(float yawDegrees, float pitchDegrees) => new ArsenalEvaluatedPose
        {
            BenchLocalPosition = BenchPivotPosition,
            BenchLocalRotation = Quaternion.Euler(pitchDegrees * BENCH_PIVOT_PITCH_SCALE, BENCH_PIVOT_BASE_YAW + yawDegrees, BENCH_PIVOT_ROLL),
            CameraLocalPosition = BenchCameraPosition,
            CameraLocalRotation = Quaternion.Euler(BENCH_CAMERA_PITCH, 0f, 0f),
            FieldOfView = STANDARD_PREVIEW_FOV,
        };

        private static ArsenalEvaluatedPose EvaluateFirstPersonPose(in ArsenalPoseRequest request)
        {
            Quaternion bodyYaw = Quaternion.Euler(0f, request.Yaw, 0f);
            float effectivePitch = request.IsFirstPersonAim
                ? request.Pitch * FIRST_PERSON_ADS_PITCH_SCALE
                : FIRST_PERSON_INSPECT_BASE_PITCH + request.Pitch;
            float adsFov = request.HasSightDefinition
                ? Mathf.Clamp(request.SightFieldOfView, FIRST_PERSON_MIN_ADS_FOV, FIRST_PERSON_MAX_ADS_FOV)
                : FIRST_PERSON_DEFAULT_ADS_FOV;

            return new ArsenalEvaluatedPose
            {
                AvatarLocalRotation = bodyYaw,
                CameraLocalPosition = bodyYaw * (Vector3.up * request.EyeHeight + FirstPersonEyeOffset),
                CameraLocalRotation = Quaternion.Euler(effectivePitch, request.Yaw, 0f),
                FieldOfView = request.IsFirstPersonAim ? adsFov : FIRST_PERSON_INSPECT_FOV,
                IsFirstPerson = true,
                IsFirstPersonAds = request.IsFirstPersonAim,
            };
        }
    }
}
