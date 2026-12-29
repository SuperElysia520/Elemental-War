using System;
using UnityEngine;

namespace FPS.UI
{
    /// <summary>衣橱预览拖拽累计的水平转向、俯仰角及第一人称细微检视视差角数据。</summary>
    internal struct WardrobeDragAngles
    {
        public float Yaw;
        public float Pitch;
        public float InspectYaw;
        public float InspectPitch;
    }

    /// <summary>衣橱预览计算输出的角色局部朝向与预览相机局部空间位姿数据。</summary>
    internal struct WardrobeCameraPose
    {
        public Quaternion AvatarLocalRotation;
        public Vector3 CameraLocalPosition;
        public Quaternion CameraLocalRotation;
        public float FieldOfView;
    }

    /// <summary>衣橱全身与第一人称相机轨道构图、手指松弛角与渲染分辨率纯数学计算器（Logic 层）。</summary>
    internal static class WardrobeCameraFramingMath
    {
        private const float FULL_BODY_FOV_DEGREES = 32f;
        private const float FULL_BODY_HALF_FOV_RAD = 16f * Mathf.Deg2Rad;
        private const float FULL_BODY_STATURE_MULTIPLIER = 1.13f;
        private const float FULL_BODY_DISTANCE_HEIGHT_RATIO = 0.77f;
        private const float FULL_BODY_CAMERA_HEIGHT_RATIO = 0.54f;
        private const float FULL_BODY_BASE_YAW_DEGREES = 180f;

        private const float FIRST_PERSON_FOV_DEGREES = 75f;
        private const float FIRST_PERSON_BASE_PITCH_DEGREES = 29.5f;
        private const float FIRST_PERSON_BASE_YAW_DEGREES = 18f;
        private const float FIRST_PERSON_MIN_PITCH_DEGREES = -18f;
        private const float FIRST_PERSON_MAX_PITCH_DEGREES = 18f;
        private const float FIRST_PERSON_MAX_INSPECT_YAW_DEGREES = 3.5f;
        private const float FIRST_PERSON_MAX_INSPECT_PITCH_DEGREES = 3f;
        private const float FIRST_PERSON_INSPECT_PARALLAX_SCALE = 0.18f;

        private const float DRAG_DEGREES_ACROSS_VIEWPORT = 180f;
        private const float MIN_SCALED_VIEWPORT_WIDTH = 1f;
        private const float MIN_VIEWPORT_HEIGHT = 1f;
        private const float MIN_VIEWPORT_ASPECT = 0.1f;
        private const float FALLBACK_VIEWPORT_ASPECT = 0.9f;
        private const int MIN_RENDER_HEIGHT = 320;
        private const int MAX_RENDER_HEIGHT = 1200;
        private const int MIN_RENDER_WIDTH = 192;
        private const int MAX_RENDER_WIDTH = 2048;

        private const string THUMB_02_PREFIX = "thumb_02_";
        private const string THUMB_03_PREFIX = "thumb_03_";
        private const string INDEX_PREFIX = "index_";
        private const string MIDDLE_PREFIX = "middle_";
        private const string RING_PREFIX = "ring_";
        private const string PINKY_PREFIX = "pinky_";
        private const string PHALANX_01_TOKEN = "_01_";
        private const string PHALANX_02_TOKEN = "_02_";
        private const string PHALANX_03_TOKEN = "_03_";
        private const float FINGER_PROXIMAL_CURL_DEGREES = 6f;
        private const float FINGER_INTERMEDIATE_CURL_DEGREES = 10f;
        private const float FINGER_DISTAL_CURL_DEGREES = 6f;
        private const float THUMB_DISTAL_CURL_DEGREES = 5f;

        private static readonly Vector3 FirstPersonEyeOffset = new Vector3(0.025f, -0.11f, 0.035f);

        /// <summary>根据指针拖拽位移推进全身旋转角或第一人称环视与安全视差角，由衣橱预览拖拽回调调用（无副作用）。</summary>
        public static WardrobeDragAngles StepDragAngles(
            WardrobeDragAngles current, Vector2 pointerDelta, float scaledViewportWidth, bool isFirstPerson)
        {
            float degreesPerPixel = DRAG_DEGREES_ACROSS_VIEWPORT / Mathf.Max(MIN_SCALED_VIEWPORT_WIDTH, scaledViewportWidth);
            if (!isFirstPerson)
            {
                current.Yaw -= pointerDelta.x * degreesPerPixel;
                return current;
            }

            float deltaYaw = pointerDelta.x * degreesPerPixel;
            float deltaPitch = -pointerDelta.y * degreesPerPixel;
            current.Yaw += deltaYaw;
            current.Pitch = Mathf.Clamp(current.Pitch + deltaPitch, FIRST_PERSON_MIN_PITCH_DEGREES, FIRST_PERSON_MAX_PITCH_DEGREES);
            current.InspectYaw = Mathf.Clamp(
                current.InspectYaw + deltaYaw * FIRST_PERSON_INSPECT_PARALLAX_SCALE,
                -FIRST_PERSON_MAX_INSPECT_YAW_DEGREES,
                FIRST_PERSON_MAX_INSPECT_YAW_DEGREES);
            current.InspectPitch = Mathf.Clamp(
                current.InspectPitch + deltaPitch * FIRST_PERSON_INSPECT_PARALLAX_SCALE,
                -FIRST_PERSON_MAX_INSPECT_PITCH_DEGREES,
                FIRST_PERSON_MAX_INSPECT_PITCH_DEGREES);
            return current;
        }

        /// <summary>计算全身预览模式下的角色水平朝向与相机正面全身构图位姿，由衣橱预览帧同步调用（无副作用）。</summary>
        public static WardrobeCameraPose EvaluateFullBodyPose(float eyeHeight, float yawDegrees)
        {
            float statureHeight = eyeHeight * FULL_BODY_STATURE_MULTIPLIER;
            float cameraDistance = statureHeight * FULL_BODY_DISTANCE_HEIGHT_RATIO / Mathf.Tan(FULL_BODY_HALF_FOV_RAD);
            return new WardrobeCameraPose
            {
                AvatarLocalRotation = Quaternion.Euler(0f, FULL_BODY_BASE_YAW_DEGREES + yawDegrees, 0f),
                CameraLocalPosition = new Vector3(0f, statureHeight * FULL_BODY_CAMERA_HEIGHT_RATIO, -cameraDistance),
                CameraLocalRotation = Quaternion.identity,
                FieldOfView = FULL_BODY_FOV_DEGREES,
            };
        }

        /// <summary>以胸椎枢轴同心驱动角色朝向与第一人称相机位姿，使旋转视角时双臂与袖口切面永不穿帮（无副作用）。</summary>
        public static WardrobeCameraPose EvaluateFirstPersonPose(
            float eyeHeight, Vector3 chestInAvatar, WardrobeDragAngles angles)
        {
            Quaternion bodyYaw = Quaternion.Euler(0f, angles.Yaw, 0f);
            Quaternion bodyAim = Quaternion.Euler(angles.Pitch, angles.Yaw, 0f);
            Vector3 baseEyeInAvatar = Vector3.up * eyeHeight + FirstPersonEyeOffset;
            Vector3 eyeOffsetFromChest = baseEyeInAvatar - chestInAvatar;
            Quaternion localLook = Quaternion.Euler(
                FIRST_PERSON_BASE_PITCH_DEGREES + angles.InspectPitch,
                FIRST_PERSON_BASE_YAW_DEGREES + angles.InspectYaw,
                0f);

            return new WardrobeCameraPose
            {
                AvatarLocalRotation = bodyYaw,
                CameraLocalPosition = bodyYaw * chestInAvatar + bodyAim * eyeOffsetFromChest,
                CameraLocalRotation = bodyAim * localLook,
                FieldOfView = FIRST_PERSON_FOV_DEGREES,
            };
        }

        /// <summary>按预览面板矩形与画布缩放比例计算目标离屏纹理像素宽高，由尺寸更新流程调用（无副作用）。</summary>
        public static void ComputeRenderSize(Rect viewportRect, float canvasScaleFactor, out int pixelWidth, out int pixelHeight)
        {
            float aspect = viewportRect.width / Mathf.Max(MIN_VIEWPORT_HEIGHT, viewportRect.height);
            if (aspect < MIN_VIEWPORT_ASPECT) aspect = FALLBACK_VIEWPORT_ASPECT;
            pixelHeight = Mathf.Clamp(Mathf.RoundToInt(viewportRect.height * canvasScaleFactor), MIN_RENDER_HEIGHT, MAX_RENDER_HEIGHT);
            pixelWidth = Mathf.Clamp(Mathf.RoundToInt(pixelHeight * aspect), MIN_RENDER_WIDTH, MAX_RENDER_WIDTH);
        }

        /// <summary>根据骨骼名称解析全身自然站立时的指节微屈角度，由手部绑定初始化调用（无副作用）。</summary>
        public static float ResolveFingerCurlDegrees(string boneName)
        {
            if (string.IsNullOrEmpty(boneName)) return 0f;
            bool isThumbDistal = boneName.StartsWith(THUMB_02_PREFIX, StringComparison.Ordinal) ||
                                 boneName.StartsWith(THUMB_03_PREFIX, StringComparison.Ordinal);
            if (isThumbDistal) return THUMB_DISTAL_CURL_DEGREES;

            bool isFourFinger = boneName.StartsWith(INDEX_PREFIX, StringComparison.Ordinal) ||
                                boneName.StartsWith(MIDDLE_PREFIX, StringComparison.Ordinal) ||
                                boneName.StartsWith(RING_PREFIX, StringComparison.Ordinal) ||
                                boneName.StartsWith(PINKY_PREFIX, StringComparison.Ordinal);
            if (!isFourFinger) return 0f;
            if (boneName.Contains(PHALANX_02_TOKEN)) return FINGER_INTERMEDIATE_CURL_DEGREES;
            if (boneName.Contains(PHALANX_01_TOKEN)) return FINGER_PROXIMAL_CURL_DEGREES;
            if (boneName.Contains(PHALANX_03_TOKEN)) return FINGER_DISTAL_CURL_DEGREES;
            return 0f;
        }
    }
}
