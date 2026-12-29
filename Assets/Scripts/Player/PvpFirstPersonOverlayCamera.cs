using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>本地第一人称 URP Overlay 叠层相机管理器：隔离主相机深度缓冲，消除贴墙或靠近柱子时的手臂与枪械穿模切口。</summary>
internal sealed class PvpFirstPersonOverlayCamera
{
    private const string OVERLAY_CAMERA_NAME = "FirstPersonOverlayCamera";
    private const float OVERLAY_NEAR_CLIP = 0.015f;
    private const float OVERLAY_FAR_CLIP = 60f;

    private Camera _baseCamera;
    private Camera _overlayCamera;
    private UniversalAdditionalCameraData _baseCameraData;
    private UniversalAdditionalCameraData _overlayCameraData;
    private int _originalBaseCullingMask;
    private bool _isAttached;

    /// <summary>接管主相机时从主相机剔除第一人称层，并挂载开启深度清空的 URP Overlay 子相机。</summary>
    public void Attach(Camera baseCamera, float initialFov)
    {
        Detach(true);
        if (baseCamera == null || Application.isBatchMode) return;

        _baseCamera = baseCamera;
        _originalBaseCullingMask = baseCamera.cullingMask;
        int firstPersonMask = PvpFirstPersonRenderLayer.ResolveLayerMask();
        baseCamera.cullingMask = _originalBaseCullingMask & ~firstPersonMask;

        if (!baseCamera.TryGetComponent(out _baseCameraData))
            _baseCameraData = baseCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
        _baseCameraData.renderType = CameraRenderType.Base;

        CreateOverlayChildCamera(baseCamera, firstPersonMask, initialFov);
        RegisterInCameraStack();
        _isAttached = true;
    }

    /// <summary>释放主相机时从 URP Camera Stack 移除并销毁 Overlay 子相机，按所有权恢复主相机原始剔除掩码。</summary>
    public void Detach(bool canRestoreBaseCamera)
    {
        if (!_isAttached && _overlayCamera == null) return;
        _isAttached = false;

        UnregisterFromCameraStack();
        if (_overlayCamera != null)
        {
            Object.Destroy(_overlayCamera.gameObject);
            _overlayCamera = null;
            _overlayCameraData = null;
        }

        if (canRestoreBaseCamera && _baseCamera != null)
            _baseCamera.cullingMask = _originalBaseCullingMask;

        _baseCamera = null;
        _baseCameraData = null;
    }

    /// <summary>按存活第一人称或死亡第三人称状态切换 Overlay 相机开关，避免死亡阶段执行多余叠层渲染。</summary>
    public void SetActive(bool isActive)
    {
        if (_overlayCamera != null && _overlayCamera.enabled != isActive)
            _overlayCamera.enabled = isActive;
    }

    /// <summary>在 LateUpdate 中同步主相机当前视场角与 HDR/MSAA 状态，保证开镜瞄具与世界准心零视差。</summary>
    public void SyncFieldOfView(float fieldOfView)
    {
        if (_overlayCamera == null || _baseCamera == null) return;
        _overlayCamera.fieldOfView = fieldOfView;
        _overlayCamera.allowHDR = _baseCamera.allowHDR;
        _overlayCamera.allowMSAA = _baseCamera.allowMSAA;
    }

    private void CreateOverlayChildCamera(Camera baseCamera, int firstPersonMask, float initialFov)
    {
        GameObject overlayObject = new GameObject(OVERLAY_CAMERA_NAME);
        overlayObject.transform.SetParent(baseCamera.transform, false);
        overlayObject.transform.localPosition = Vector3.zero;
        overlayObject.transform.localRotation = Quaternion.identity;

        _overlayCamera = overlayObject.AddComponent<Camera>();
        _overlayCamera.clearFlags = CameraClearFlags.Depth;
        _overlayCamera.cullingMask = firstPersonMask;
        _overlayCamera.nearClipPlane = OVERLAY_NEAR_CLIP;
        _overlayCamera.farClipPlane = OVERLAY_FAR_CLIP;
        _overlayCamera.fieldOfView = initialFov;
        _overlayCamera.orthographic = false;
        _overlayCamera.allowHDR = baseCamera.allowHDR;
        _overlayCamera.allowMSAA = baseCamera.allowMSAA;
        _overlayCamera.useOcclusionCulling = false;

        // UniversalAdditionalCameraData 默认序列化 m_ClearDepth = true，确保绘制手臂与武器前清空场景深度。
        _overlayCameraData = overlayObject.AddComponent<UniversalAdditionalCameraData>();
        _overlayCameraData.renderType = CameraRenderType.Overlay;
        _overlayCameraData.renderShadows = true;
        _overlayCameraData.renderPostProcessing = _baseCameraData.renderPostProcessing;
        _overlayCameraData.volumeLayerMask = _baseCameraData.volumeLayerMask;
        _overlayCameraData.antialiasing = _baseCameraData.antialiasing;
        _overlayCameraData.antialiasingQuality = _baseCameraData.antialiasingQuality;
    }

    private void RegisterInCameraStack()
    {
        if (_baseCameraData == null || _overlayCamera == null) return;
        List<Camera> stack = _baseCameraData.cameraStack;
        if (stack != null && !stack.Contains(_overlayCamera))
            stack.Add(_overlayCamera);
    }

    private void UnregisterFromCameraStack()
    {
        if (_baseCameraData == null || _overlayCamera == null) return;
        if (_baseCameraData.renderType != CameraRenderType.Base) return;
        List<Camera> stack = _baseCameraData.cameraStack;
        stack?.Remove(_overlayCamera);
    }
}
