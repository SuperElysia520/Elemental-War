using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>单次开火相机柏林噪声震屏条目。</summary>
internal struct PvpCameraShakeEntry
{
    public float Age;
    public float Seed;
    public float Amount;
    public float Roughness;
    public float Duration;
}

/// <summary>第一人称相机后坐力、呼吸、跳跃着地弹簧与受击抖动合成器。</summary>
internal sealed class PvpCameraRecoilState
{
    private readonly List<PvpCameraShakeEntry> _shakes = new List<PvpCameraShakeEntry>(16);
    private Vector3 _cameraKick, _smoothCameraKick, _hitFlinch;
    private float _cameraSpring, _cameraSpringVelocity, _springElapsed, _recoilWeight;
    private float _breathElapsed, _jumpSpring, _jumpSpringVel, _jumpSpringTime;
    private float _landKickY, _smoothLandKickY, _landSpring, _landSpringVel, _landSpringTime;

    public Vector2 ViewRecoil { get; private set; }

    public void Reset()
    {
        ViewRecoil = Vector2.zero;
        _cameraKick = _smoothCameraKick = _hitFlinch = Vector3.zero;
        _cameraSpring = _cameraSpringVelocity = _springElapsed = _recoilWeight = 0f;
        _jumpSpring = _jumpSpringVel = _jumpSpringTime = 0f;
        _landKickY = _smoothLandKickY = _landSpring = _landSpringVel = _landSpringTime = 0f;
        _shakes.Clear();
    }

    public void ClearHitFlinch() => _hitFlinch = Vector3.zero;

    public void TickFixed(float fixedDeltaTime)
    {
        _landKickY = Mathf.Lerp(_landKickY, 0f, 35f * fixedDeltaTime);
        _smoothLandKickY = Mathf.Lerp(_smoothLandKickY, _landKickY, 10f * fixedDeltaTime);
    }

    public void TickFrame(float deltaTime)
    {
        _cameraKick = Vector3.Lerp(_cameraKick, Vector3.zero, 35f * deltaTime);
        _smoothCameraKick = Vector3.Slerp(_smoothCameraKick, _cameraKick, 10f * deltaTime);
        _cameraSpring = Mathf.SmoothDamp(_cameraSpring, 0f, ref _cameraSpringVelocity, 0.5f, Mathf.Infinity, deltaTime);
        _springElapsed += deltaTime;
        _breathElapsed += deltaTime;
        _jumpSpringTime += deltaTime * 10f;
        _jumpSpring = Mathf.SmoothDamp(_jumpSpring, 0f, ref _jumpSpringVel, 0.35f, Mathf.Infinity, deltaTime);
        _landSpringTime += deltaTime * 10f;
        _landSpring = Mathf.SmoothDamp(_landSpring, 0f, ref _landSpringVel, 0.4f, Mathf.Infinity, deltaTime);
        _hitFlinch = Vector3.Lerp(_hitFlinch, Vector3.zero, 14f * deltaTime);
        Vector3 kick = (_smoothCameraKick + new Vector3(-2f, 0f, 0f) * (Mathf.Sin(_springElapsed * 15f) * _cameraSpring * _cameraSpring)) * _recoilWeight;
        ViewRecoil = new Vector2(kick.y, -kick.x);
    }

    public void TriggerJump() { _jumpSpring = 0.56f; _jumpSpringVel = _jumpSpringTime = 0f; }

    public void TriggerLand(float scale)
    {
        _landKickY -= 0.155f * scale;
        _landSpring = 0.155f * scale;
        _landSpringVel = _landSpringTime = 0f;
    }

    public void AddHitFlinch(bool upperBody, float localDirX) =>
        _hitFlinch += new Vector3(upperBody ? -2.2f : 1.1f, localDirX * 1.4f, -localDirX * 2.2f);

    public void AddShotRecoil(PvpWeaponDefinition definition, float recoilScale, ref float yaw, ref float pitch)
    {
        yaw += definition.verticalRecoil * 1.005f * recoilScale;
        pitch = Mathf.Clamp(pitch - definition.horizontalRecoil * 1.005f * recoilScale, -80f, 80f);
        _cameraKick += new Vector3(-3f, 0f, 1f + Random.Range(-5f, 5f));
        _recoilWeight = definition.cameraRecoil * recoilScale;
        _cameraSpring = 0.35f;
        _cameraSpringVelocity = _springElapsed = 0f;
        if (_shakes.Count == 32) _shakes.RemoveAt(0);
        _shakes.Add(new PvpCameraShakeEntry
        {
            Seed = Random.Range(0f, 100f),
            Amount = definition.cameraShakeAmount * recoilScale,
            Roughness = definition.cameraShakeRoughness,
            Duration = definition.cameraShakeDuration
        });
    }

    public void EvaluatePoseOffsets(float ads, float deltaTime, out Vector3 positionOffset, out Vector3 eulerOffset)
    {
        Vector3 shake = StepShakes(deltaTime);
        shake.z += _smoothCameraKick.z * _recoilWeight;
        float breathWeight = Mathf.Lerp(0.7f, 0.2f, ads);
        Vector3 breathRot = new Vector3(Mathf.Sin(_breathElapsed * 0.4f) * 0.35f, Mathf.Sin(_breathElapsed * 0.8f) * 0.14f, 0f) * breathWeight;
        float jumpBounce = Mathf.Sin(_jumpSpringTime) * _jumpSpring * _jumpSpring;
        float landBounce = Mathf.Sin(_landSpringTime) * _landSpring * _landSpring;
        Vector3 motionRot = new Vector3(-jumpBounce * 1.4f + landBounce * 6.5f, 0f, 0f);
        positionOffset = Vector3.up * (_smoothLandKickY * 0.65f + jumpBounce * 0.035f - landBounce * 0.09f);
        eulerOffset = shake + breathRot + motionRot + _hitFlinch;
    }

    private Vector3 StepShakes(float deltaTime)
    {
        Vector3 total = Vector3.zero;
        for (int i = _shakes.Count - 1; i >= 0; i--)
        {
            PvpCameraShakeEntry entry = _shakes[i];
            entry.Age += deltaTime * 2f;
            if (entry.Age >= entry.Duration + 0.1f) { _shakes.RemoveAt(i); continue; }
            float fade = entry.Age < entry.Duration
                ? entry.Age / Mathf.Max(0.001f, entry.Duration)
                : 1f - (entry.Age - entry.Duration) / 0.1f;
            entry.Seed += deltaTime * 2f * entry.Roughness * 5f * (entry.Age < entry.Duration ? 1f : fade);
            float sample = entry.Seed;
            Vector3 noise = new Vector3(Mathf.PerlinNoise(sample, 0f) - 0.5f, Mathf.PerlinNoise(0f, sample) - 0.5f, Mathf.PerlinNoise(sample, sample) - 0.5f);
            total += noise * (entry.Amount * fade * 5f);
            _shakes[i] = entry;
        }
        return total;
    }
}

/// <summary>第一人称与死亡第三人称相机挂架：管理主相机接管归还、FOV 过渡、准心显隐与防穿墙环绕视角。</summary>
public sealed class PvpFirstPersonCameraRig
{
    private static readonly List<GameObject> SceneRootBuffer = new List<GameObject>(16);
    private readonly PvpCameraRecoilState _recoil = new PvpCameraRecoilState();
    private Camera _viewCamera;
    private CinemachineBrain _cameraBrain;
    private GameObject _crosshair, _crosshairPoint;
    private Vector3 _originalCamPos, _deathStartCamPos;
    private Quaternion _originalCamRot;
    private float _originalNearClip, _originalFov, _fovVelocity, _deathElapsed;
    private bool _originalBrainEnabled, _originalCrosshairActive, _originalCrosshairPointActive, _ownsLocalView;

    public Camera ViewCamera => _viewCamera;
    public Vector2 ViewRecoil => _recoil.ViewRecoil;

    /// <summary>本地玩家出生时接管主相机、关闭 CinemachineBrain 并绑定场景准心节点。</summary>
    public void AcquireLocalCamera(Scene ownerScene, float baseFov)
    {
        _ownsLocalView = true;
        _viewCamera = Camera.main;
        if (_viewCamera != null)
        {
            _originalNearClip = _viewCamera.nearClipPlane;
            _originalFov = _viewCamera.fieldOfView;
            _originalCamPos = _viewCamera.transform.position;
            _originalCamRot = _viewCamera.transform.rotation;
            _viewCamera.TryGetComponent(out _cameraBrain);
            _originalBrainEnabled = _cameraBrain != null && _cameraBrain.enabled;
            if (_cameraBrain != null) _cameraBrain.enabled = false;
            _viewCamera.nearClipPlane = 0.035f;
            _viewCamera.fieldOfView = baseFov;
        }
        _crosshair = FindInScene(ownerScene, "CrossHair");
        _originalCrosshairActive = _crosshair != null && _crosshair.activeSelf;
        _crosshairPoint = FindInScene(ownerScene, "CrossHairPoint");
        _originalCrosshairPointActive = _crosshairPoint != null && _crosshairPoint.activeSelf;
    }

    /// <summary>销毁或断网时安全归还相机裁剪面、视场角与准心激活状态（仅当当前仍持有相机所有权时恢复）。</summary>
    public void ReleaseLocalCamera(bool isCurrentOwner)
    {
        if (!_ownsLocalView) return;
        _ownsLocalView = false;
        if (!isCurrentOwner) return;
        if (_viewCamera != null)
        {
            _viewCamera.nearClipPlane = _originalNearClip;
            _viewCamera.fieldOfView = _originalFov;
            _viewCamera.transform.SetPositionAndRotation(_originalCamPos, _originalCamRot);
        }
        if (_cameraBrain != null) _cameraBrain.enabled = _originalBrainEnabled;
        if (_crosshair != null) _crosshair.SetActive(_originalCrosshairActive);
        if (_crosshairPoint != null) _crosshairPoint.SetActive(_originalCrosshairPointActive);
    }

    /// <summary>视角重置时清空全部后坐力、震屏与 FOV 速度，由宿主 ResetView 调用。</summary>
    public void ResetState() { _recoil.Reset(); _fovVelocity = 0f; }

    /// <summary>进入死亡状态时记录相机起始位置并清零受击抖动，由宿主 SetDeadState 调用。</summary>
    public void BeginDeathCamera(Vector3 fallbackEyePos)
    {
        _deathElapsed = 0f;
        _deathStartCamPos = _viewCamera != null ? _viewCamera.transform.position : fallbackEyePos;
        _recoil.ClearHitFlinch();
    }

    /// <summary>死亡期间推进第三人称镜头过渡计时并隐藏准心，由宿主 Update 调用。</summary>
    public void TickDeadFrame(float deltaTime)
    {
        _deathElapsed += deltaTime;
        SetCrosshairVisible(false);
    }

    /// <summary>按瞄准进度或死亡态刷新场景准心显隐，由宿主 Update 调用。</summary>
    public void SetCrosshairVisible(bool allowHipCrosshair)
    {
        if (_crosshair != null) _crosshair.SetActive(allowHipCrosshair && _originalCrosshairActive);
        if (_crosshairPoint != null) _crosshairPoint.SetActive(allowHipCrosshair && _originalCrosshairPointActive);
    }

    /// <summary>固定物理帧衰减着地相机下沉，由宿主 FixedUpdate 调用。</summary>
    public void TickFixed(float fixedDeltaTime) => _recoil.TickFixed(fixedDeltaTime);

    /// <summary>每帧推进相机弹簧、呼吸与受击恢复，由宿主 Update 调用。</summary>
    public void TickFrame(float deltaTime) => _recoil.TickFrame(deltaTime);

    /// <summary>触发跳跃起跳相机弹性上扬，由宿主起跳帧调用。</summary>
    public void TriggerJump() => _recoil.TriggerJump();

    /// <summary>触发着地冲击相机下顿，由宿主着地帧调用。</summary>
    public void TriggerLand(float scale) => _recoil.TriggerLand(scale);

    /// <summary>注入本地第一人称受击镜头偏转，由宿主 PlayHitReaction 调用。</summary>
    public void AddHitFlinch(bool upperBody, float localDirX) => _recoil.AddHitFlinch(upperBody, localDirX);

    /// <summary>注入开火镜头上跳与柏林震屏，由宿主 AddShotRecoil 调用。</summary>
    public void AddShotRecoil(PvpWeaponDefinition definition, float recoilScale, ref float yaw, ref float pitch) =>
        _recoil.AddShotRecoil(definition, recoilScale, ref yaw, ref pitch);

    /// <summary>LateUpdate 驱动第一人称瞄具 FOV 缩放与眼部相机位姿，由宿主 LateUpdate 调用。</summary>
    public void TickFirstPersonLate(Vector3 eyePosition, Quaternion aimRotation, PvpWeaponRig rig, float baseFov, float ads, float deltaTime)
    {
        if (_viewCamera == null) return;
        _recoil.EvaluatePoseOffsets(ads, deltaTime, out Vector3 motionPos, out Vector3 eulerOffset);
        _viewCamera.transform.SetPositionAndRotation(eyePosition + motionPos, aimRotation * Quaternion.Euler(eulerOffset));
        PvpSightDefinition sight = rig.ActiveDefinition != null ? rig.ActiveDefinition.GetSight(rig.ActiveSightId) : null;
        float targetFov = Mathf.Lerp(baseFov, sight != null ? sight.fieldOfView : 55f, ads);
        _viewCamera.fieldOfView = Mathf.SmoothDamp(_viewCamera.fieldOfView, targetFov, ref _fovVelocity, 0.12f);
    }

    /// <summary>LateUpdate 驱动死亡第三人称防穿墙拉远视角，由宿主在死亡态 LateUpdate 调用。</summary>
    public void TickDeathCameraLate(Transform ownerRoot, Animator animator, RaycastHit[] hitBuffer, float yaw, float baseFov, Vector3 shoulderHeightDist)
    {
        if (_viewCamera == null) return;
        Transform hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
        Vector3 pivot = hips != null ? hips.position : ownerRoot.position + Vector3.up * 0.6f;
        pivot.y = Mathf.Max(pivot.y, ownerRoot.position.y + 0.35f) + 0.25f;
        Vector3 desiredOffset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(shoulderHeightDist.x, shoulderHeightDist.y, -shoulderHeightDist.z);
        float maxDist = desiredOffset.magnitude;
        Vector3 direction = maxDist > 0.001f ? desiredOffset / maxDist : -ownerRoot.forward;
        float safeDist = MeasureSafeCameraDistance(ownerRoot, pivot, direction, maxDist, hitBuffer);
        float blendFactor = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_deathElapsed / 0.45f));
        Vector3 camPos = Vector3.Lerp(_deathStartCamPos, pivot + direction * safeDist, blendFactor);
        _viewCamera.transform.position = camPos;
        Vector3 lookDir = pivot - camPos;
        if (lookDir.sqrMagnitude > 0.0001f) _viewCamera.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
        _viewCamera.fieldOfView = Mathf.SmoothDamp(_viewCamera.fieldOfView, baseFov, ref _fovVelocity, 0.15f);
    }

    private static float MeasureSafeCameraDistance(Transform ownerRoot, Vector3 pivot, Vector3 direction, float maxDist, RaycastHit[] hitBuffer)
    {
        int count = Physics.SphereCastNonAlloc(pivot, 0.2f, direction, hitBuffer, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float safeDist = maxDist;
        for (int i = 0; i < count; i++)
        {
            Collider col = hitBuffer[i].collider;
            if (col == null || col.transform == ownerRoot || col.transform.IsChildOf(ownerRoot)) continue;
            if (hitBuffer[i].distance < safeDist) safeDist = Mathf.Max(0.45f, hitBuffer[i].distance - 0.1f);
        }
        return safeDist;
    }

    private static GameObject FindInScene(Scene scene, string targetName)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;
        SceneRootBuffer.Clear();
        scene.GetRootGameObjects(SceneRootBuffer);
        for (int i = 0; i < SceneRootBuffer.Count; i++)
        {
            Transform found = FindChildRecursive(SceneRootBuffer[i].transform, targetName);
            if (found != null) return found.gameObject;
        }
        return null;
    }

    private static Transform FindChildRecursive(Transform current, string targetName)
    {
        if (current.name == targetName) return current;
        for (int i = 0; i < current.childCount; i++)
        {
            Transform match = FindChildRecursive(current.GetChild(i), targetName);
            if (match != null) return match;
        }
        return null;
    }
}
