using Unity.Netcode;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>单骨骼全身第一人称与远端网络同步控制器：承载 NGO 网络变量与预制体序列化配置，协调运行期各子模块。</summary>
[DefaultExecutionOrder(-90)]
[RequireComponent(typeof(Animator), typeof(CharacterController))]
public sealed class PvpFullBodyController : NetworkBehaviour, ICrosshairStateProvider
{
    [SerializeField, FormerlySerializedAs("eyeHeight")] private float _eyeHeight = 1.4553922f;
    [SerializeField, FormerlySerializedAs("crouchEyeHeight")] private float _crouchEyeHeight = 0.94f;
    [SerializeField, FormerlySerializedAs("crouchMoveEyeHeight")] private float _crouchMoveEyeHeight = 1.15f;
    [SerializeField, FormerlySerializedAs("eyeForwardOffset")] private float _eyeForwardOffset = 0.04f;
    [SerializeField, FormerlySerializedAs("walkSpeed")] private float _walkSpeed = 5f;
    [SerializeField, FormerlySerializedAs("crouchSpeed")] private float _crouchSpeed = 3f;
    [SerializeField, FormerlySerializedAs("sprintSpeed")] private float _sprintSpeed = 10f;
    [SerializeField, FormerlySerializedAs("movementSmoothTime"), Min(0.01f)] private float _movementSmoothTime = 0.13f;
    [SerializeField, FormerlySerializedAs("crouchSmoothTime"), Min(0.01f)] private float _crouchSmoothTime = 0.13f;
    [SerializeField, FormerlySerializedAs("crouchHeightRatio"), Range(0.5f, 0.95f)] private float _crouchHeightRatio = 1.4f / 1.8f;
    [SerializeField, FormerlySerializedAs("jumpSpeed")] private float _jumpSpeed = 6f;
    [SerializeField, FormerlySerializedAs("gravity")] private float _gravity = -19.62f;
    [SerializeField, FormerlySerializedAs("maxFallSpeed")] private float _maxFallSpeed = 240f;
    [SerializeField, FormerlySerializedAs("preserveMomentum")] private bool _preserveMomentum = true;
    [SerializeField, FormerlySerializedAs("momentumLoss"), Range(0f, 1f)] private float _momentumLoss = 0.1f;
    [SerializeField, FormerlySerializedAs("slideDownSlopes")] private bool _slideDownSlopes = true;
    [SerializeField, FormerlySerializedAs("slopeSlideSpeed")] private float _slopeSlideSpeed = 1f;
    [SerializeField, FormerlySerializedAs("stickToGroundForce")] private float _stickToGroundForce = 4.905f;
    [SerializeField, FormerlySerializedAs("leaveGroundForce")] private float _leaveGroundForce = 2f;
    [SerializeField, FormerlySerializedAs("sensitivity")] private float _sensitivity = 0.1f;
    [SerializeField, FormerlySerializedAs("fieldOfView")] private float _fieldOfView = 75f;
    [SerializeField, FormerlySerializedAs("leanPositionOffset")] private float _leanPositionOffset = 0.16f;
    [SerializeField, FormerlySerializedAs("leanCameraRoll")] private float _leanCameraRoll = 4f;
    [SerializeField, FormerlySerializedAs("leanBodyAngle")] private float _leanBodyAngle = 22f;
    [SerializeField, FormerlySerializedAs("leanSmoothTime"), Min(0.01f)] private float _leanSmoothTime = 0.08f;
    [SerializeField, FormerlySerializedAs("deathCameraDistance")] private float _deathCameraDistance = 2.6f;
    [SerializeField, FormerlySerializedAs("deathCameraHeight")] private float _deathCameraHeight = 1.35f;
    [SerializeField, FormerlySerializedAs("deathCameraShoulderOffset")] private float _deathCameraShoulderOffset = 0.35f;
    [SerializeField, FormerlySerializedAs("hipPosition")] private Vector3 _hipPosition = new Vector3(0.125f, -0.262f, 0.110f);
    [SerializeField, FormerlySerializedAs("aimEyeRelief")] private float _aimEyeRelief = 0.12f;
    [SerializeField, FormerlySerializedAs("rightHandRotationOffset")] private Vector3 _rightHandRotationOffset;
    [SerializeField, FormerlySerializedAs("leftHandRotationOffset")] private Vector3 _leftHandRotationOffset;
    [SerializeField] private PvpMovementAudioSettings _movementAudio = PvpMovementAudioSettings.DefaultVolumes;

    private readonly NetworkVariable<float> pitchState = new NetworkVariable<float>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<Vector2> moveState = new NetworkVariable<Vector2>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<byte> poseState = new NetworkVariable<byte>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<float> yawRecoilState = new NetworkVariable<float>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly PvpFullBodyRuntimeCoordinator _rt = new PvpFullBodyRuntimeCoordinator();
    private static PvpFullBodyController _localCameraOwner;
    private bool _validationForceRemote;

    public static PvpFullBodyController LocalPlayer => _localCameraOwner;
    public bool LocalControlsEnabled => _rt.ControlsEnabled && !_rt.IsDead && !InMatchOverlayRegistry.IsOverlayOpen && !InMatchOverlayRegistry.IsChatInputOpen && Cursor.lockState == CursorLockMode.Locked;
    public float CrosshairActivity => _rt.Move.magnitude * 4f + (_rt.WantsFire ? 5f : 0f);
    public bool IsCrosshairVisible => IsSpawned && LocalControlsEnabled && _rt.Ads < 0.7f && (_rt.Health == null || !_rt.Health.IsDead.Value);
    public float CrosshairDynamicSpread => CrosshairActivity;
    public float EyeHeight => _eyeHeight; public float CrouchEyeHeight => _crouchEyeHeight; public float CrouchMoveEyeHeight => _crouchMoveEyeHeight;
    public float EyeForwardOffset => _eyeForwardOffset; public float WalkSpeed => _walkSpeed; public float CrouchSpeed => _crouchSpeed; public float SprintSpeed => _sprintSpeed;
    public float FieldOfView => _fieldOfView; public float LeanPositionOffset => _leanPositionOffset; public float LeanCameraRoll => _leanCameraRoll; public float LeanBodyAngle => _leanBodyAngle;
    public float DeathCameraDistance => _deathCameraDistance; public float DeathCameraHeight => _deathCameraHeight; public float DeathCameraShoulderOffset => _deathCameraShoulderOffset;
    public Vector3 HipPosition => _hipPosition; public float AimEyeRelief => _aimEyeRelief; public Vector3 RightHandRotationOffset => _rightHandRotationOffset; public Vector3 LeftHandRotationOffset => _leftHandRotationOffset;
    public bool IsAiming => EffectiveIsOwner ? _rt.Aiming : (poseState.Value & 1) != 0;
    public bool IsSprinting => EffectiveIsOwner ? _rt.Sprinting : (poseState.Value & 2) != 0;
    public bool IsGrounded => EffectiveIsOwner ? _rt.Locomotion.IsGrounded : (poseState.Value & 4) != 0;
    public bool IsLaserEnabled => EffectiveIsOwner ? !_rt.LaserOff : (poseState.Value & 16) == 0;
    public bool IsCrouching => _rt.Input.IsCrouching;
    public float EffectiveLean => _rt.IsDead ? 0f : ResolveAliveLean();
    public int CurrentAnimationState => _rt.AnimView.CurrentAnimationState;
    public bool IsFireAnimationActive => _rt.AnimView.IsFireAnimationActive;
    public float AimFraction => _rt.Ads;
    public float BaseEyeHeight => Mathf.Lerp(_eyeHeight, Mathf.Lerp(_crouchEyeHeight, _crouchMoveEyeHeight, _rt.CrouchMoveBlend), _rt.Input.CrouchFraction);
    public Vector3 BaseEyePosition => transform.position + Vector3.up * BaseEyeHeight + transform.forward * _eyeForwardOffset;
    public Vector3 EyePosition => BaseEyePosition + transform.right * (EffectiveLean * _leanPositionOffset) + Vector3.up * (-Mathf.Abs(EffectiveLean) * 0.03f);
    public Quaternion AimRotation => Quaternion.Euler(EffectiveIsOwner ? _rt.Pitch - _rt.CameraRig.ViewRecoil.y : _rt.RemoteMotion.Pitch, transform.eulerAngles.y + (EffectiveIsOwner ? _rt.CameraRig.ViewRecoil.x : _rt.RemoteMotion.YawRecoil), -EffectiveLean * _leanCameraRoll);
    public PvpMovementAudioConfig MovementAudioConfig => _movementAudio.ToConfig();
    private bool EffectiveIsOwner => IsOwner && !_validationForceRemote;

#if UNITY_EDITOR
    /// <summary>供编辑器角色预制体构建器一次性写入眼高、移动、双手握姿与移动声效校准参数。</summary>
    public void ConfigurePrefabDefaults(float standingEye, float crouchEye, float crouchMoveEye, Vector3 leftHandEuler, Vector3 rightHandEuler, AudioClip walkClip = null, AudioClip runClip = null, AudioClip jumpClip = null, AudioClip landClip = null)
    {
        _eyeHeight = standingEye; _crouchEyeHeight = crouchEye; _crouchMoveEyeHeight = crouchMoveEye; _eyeForwardOffset = 0.04f;
        _walkSpeed = 5f; _crouchSpeed = 3f; _sprintSpeed = 10f; _movementSmoothTime = _crouchSmoothTime = 0.13f; _crouchHeightRatio = 1.4f / 1.8f;
        _jumpSpeed = 6f; _gravity = -19.62f; _maxFallSpeed = 240f; _preserveMomentum = true; _momentumLoss = 0.1f; _fieldOfView = 75f;
        _slideDownSlopes = true; _slopeSlideSpeed = 1f; _stickToGroundForce = 4.905f; _leaveGroundForce = 2f;
        _leanPositionOffset = 0.16f; _leanCameraRoll = 4f; _leanBodyAngle = 22f; _leanSmoothTime = 0.08f; _aimEyeRelief = 0.12f;
        _deathCameraDistance = 2.6f; _deathCameraHeight = 1.35f; _deathCameraShoulderOffset = 0.35f; _hipPosition = new Vector3(0.125f, -0.262f, 0.110f);
        _leftHandRotationOffset = leftHandEuler; _rightHandRotationOffset = rightHandEuler; _movementAudio = PvpMovementAudioSettings.Create(walkClip, runClip, jumpClip, landClip);
    }
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal byte CurrentPublishedPoseState => poseState.Value;
    internal Vector2 CurrentPublishedMoveState => moveState.Value;
    internal void SetValidationForceRemote(bool value) => _validationForceRemote = value;
    internal void SetValidationAiming(bool value) => _rt.ValidationAiming = value;
    internal void SetValidationCrouching(bool value) => _rt.ValidationCrouching = value;
    internal void SetValidationLean(float value) => _rt.ValidationLean = Mathf.Clamp(value, -1f, 1f);
    internal void SetValidationNetworkPose(byte pose, Vector2 moveInput, float pitchDeg = 0f, float yawRecoilDeg = 0f) { poseState.Value = pose; moveState.Value = moveInput; pitchState.Value = pitchDeg; yawRecoilState.Value = yawRecoilDeg; }
    internal void SetValidationLook(float targetYaw, float targetPitch) { _rt.Yaw = targetYaw; _rt.Pitch = Mathf.Clamp(targetPitch, -80f, 80f); transform.rotation = Quaternion.Euler(0f, _rt.Yaw, 0f); }
    internal void ReconfigureLoadoutForValidation(PvpLoadoutData data) { if (_rt.Rig != null && _rt.Mount != null) { _rt.Rig.Configure(data, _rt.Mount); _rt.Rig.SetLocalOwner(EffectiveIsOwner); } }
#endif

    private void Awake() => _rt.InitializeComponents(gameObject, _crouchHeightRatio, _crouchSmoothTime);

    public override void OnNetworkSpawn()
    {
        if (_rt.Rig == null || _rt.Combat == null) { Debug.LogError("[PVP] Full body player requires PvpWeaponRig and PvpLoadoutCombat.", this); enabled = false; return; }
        Application.runInBackground = true;
#if UNITY_EDITOR
        if (UnityEditor.EditorPrefs.GetInt("InteractionMode", 0) == 0) UnityEditor.EditorPrefs.SetInt("InteractionMode", 1);
#endif
        bool localOwner = EffectiveIsOwner;
        poseState.OnValueChanged += HandleRemotePoseChanged; moveState.OnValueChanged += HandleRemoteMoveChanged;
        if (localOwner) { _localCameraOwner = this; CrosshairStateRegistry.SetPrimary(this); }
        _rt.SpawnSetup(this, localOwner, poseState.Value, moveState.Value, pitchState.Value, yawRecoilState.Value);
        if (localOwner) PublishNetworkState(true);
    }

    public override void OnNetworkDespawn() { UnsubscribeNetVars(); ReleaseLocalControl(); }
    public override void OnDestroy() { UnsubscribeNetVars(); ReleaseLocalControl(); base.OnDestroy(); }
    private void OnDisable() { _rt.Audio.Stop(); _rt.Input.SetEnabled(false); }
    private void OnEnable() { if (IsSpawned && EffectiveIsOwner) _rt.Input.SetEnabled(true); }
    private void UnsubscribeNetVars() { poseState.OnValueChanged -= HandleRemotePoseChanged; moveState.OnValueChanged -= HandleRemoteMoveChanged; }

    /// <summary>启用或冻结本地输入控制与当前动作状态，由战斗复活/结算流程或烟雾探针调用。</summary>
    public void SetControlEnabled(bool isEnabled) => _rt.SetControlEnabled(isEnabled);
    /// <summary>切换死亡倒地表现或复活第一人称状态，由 PvpPlayerCombat 在生命值归零或复活时调用。</summary>
    public void SetDeadState(bool dead, bool fallForward) => _rt.SetDeadState(this, dead, fallForward, EffectiveIsOwner);
    /// <summary>出生或传送重生时重置朝向、运动速度、相机弹簧与下蹲状态，由出生流程或验证探针调用。</summary>
    public void ResetView(Quaternion rotation) { _rt.ResetView(transform, rotation); if (IsSpawned && EffectiveIsOwner) PublishNetworkState(true); }
    /// <summary>播放上半身射击回弹动画，由 PvpLoadoutCombat 开火时调用。</summary>
    public void PlayFireAnimation(bool aimingNow, float shotInterval = 0.1f) { if (!_rt.IsDead && (_rt.Combat == null || (!_rt.Combat.IsReloading && !_rt.Combat.IsSwitching))) _rt.AnimView.PlayFireAnimation(aimingNow, IsCrouching, EffectiveIsOwner, _rt.Ads, shotInterval); }
    /// <summary>播放上半身换弹动作，由 PvpLoadoutCombat 开始或同步换弹时调用。</summary>
    public void PlayReloadAnimation(float duration, float elapsed = 0f) { if (!_rt.IsDead) _rt.AnimView.PlayReloadAnimation(duration, elapsed, IsCrouching); }
    /// <summary>播放上半身切枪拔栓动作，由 PvpLoadoutCombat 切换武器槽时调用。</summary>
    public void PlayEquipAnimation(float duration) { if (!_rt.IsDead) _rt.AnimView.PlayEquipAnimation(duration); }
    /// <summary>中止当前上半身换弹、切枪或受击动作，由战斗组件打断动作时调用。</summary>
    public void CancelActionAnimation() => _rt.AnimView.CancelActionAnimation();
    /// <summary>注入本地射击视角上跳与相机震屏，由 PvpLoadoutCombat 本地开火时调用。</summary>
    public void AddShotRecoil(PvpWeaponDefinition def) { if (EffectiveIsOwner && def != null && !_rt.IsDead) _rt.CameraRig.AddShotRecoil(def, WeaponLoadoutRules.EffectiveRecoilMultiplier(_rt.Combat != null ? _rt.Combat.ActiveMuzzleId : (byte)0), ref _rt.Yaw, ref _rt.Pitch); }

    /// <summary>触发本地受击镜头偏转或远端躯干震颤与受击动画，由 PvpPlayerCombat 受击反馈调用。</summary>
    public void PlayHitReaction(bool upperBody, Vector3 shotDirection)
    {
        if (!IsSpawned || _rt.IsDead || _rt.Animator == null) return;
        Vector3 localDir = transform.InverseTransformDirection(shotDirection.sqrMagnitude > 0.0001f ? shotDirection.normalized : transform.forward);
        if (EffectiveIsOwner) _rt.CameraRig.AddHitFlinch(upperBody, localDir.x);
        _rt.AnimView.PlayHitReaction(upperBody, localDir, EffectiveIsOwner, _rt.Combat != null && (_rt.Combat.IsReloading || _rt.Combat.IsSwitching));
    }

    private void FixedUpdate() { if (IsSpawned && !_rt.IsDead) _rt.CameraRig.TickFixed(Time.fixedDeltaTime); }

    private void Update()
    {
        if (!IsSpawned || _rt.Rig == null || _rt.Combat == null || Time.deltaTime <= 0f) return;
        float deltaTime = Time.deltaTime;
        if (_rt.IsDead) { _rt.CameraRig.TickDeadFrame(deltaTime); return; }
        if (EffectiveIsOwner && _rt.Input.HasInput)
        {
            PvpLocomotionConfig cfg = new PvpLocomotionConfig(_walkSpeed, _crouchSpeed, _sprintSpeed, _movementSmoothTime, _jumpSpeed, _gravity, _maxFallSpeed, _preserveMomentum, _momentumLoss, _slideDownSlopes, _slopeSlideSpeed, _stickToGroundForce, _leaveGroundForce, _leanSmoothTime);
            _rt.StepLocalOwner(this, in cfg, _sensitivity, deltaTime);
            PublishNetworkState(false);
        }
        else _rt.StepRemoteAvatar(this, poseState.Value, moveState.Value, pitchState.Value, yawRecoilState.Value, deltaTime);
        _rt.TickSharedPresentation(this, EffectiveIsOwner, _sensitivity, deltaTime);
    }

    private void PublishNetworkState(bool force)
    {
        if (!IsSpawned || !EffectiveIsOwner) return;
        byte pose = _rt.Locomotion.EncodePoseState(_rt.Aiming, _rt.Sprinting, IsCrouching, _rt.LaserOff);
        float sentPitch = _rt.Pitch - _rt.CameraRig.ViewRecoil.y, sentYaw = _rt.CameraRig.ViewRecoil.x;
        _rt.Probe.EvaluatePublish(force, pose, _rt.Move, sentPitch, sentYaw, Time.unscaledTime, out bool sendPose, out bool sendMove, out bool sendPitch, out bool sendYaw);
        if (sendPose) poseState.Value = pose;
        if (sendMove) moveState.Value = _rt.Move;
        if (sendPitch) pitchState.Value = sentPitch;
        if (sendYaw) yawRecoilState.Value = sentYaw;
    }

    private void HandleRemotePoseChanged(byte before, byte after) { if (!EffectiveIsOwner && !_rt.IsDead) _rt.RemoteMotion.OnNetworkPoseChanged(before, after); }
    private void HandleRemoteMoveChanged(Vector2 before, Vector2 after) { if (!EffectiveIsOwner && !_rt.IsDead) _rt.RemoteMotion.OnNetworkMoveChanged(after, Time.unscaledTime); }

    private void OnAnimatorIK(int layerIndex)
    {
        if (!IsSpawned || layerIndex != _rt.AnimView.HandsIkLayer || !_rt.Animator.isHuman) return;
        float activePitch = EffectiveIsOwner ? _rt.Pitch - _rt.CameraRig.ViewRecoil.y : _rt.RemoteMotion.Pitch;
        _rt.AnimView.SolveIk(new PvpBodyIkContext(transform, _rt.Mount, _rt.Rig, EyePosition, AimRotation, _hipPosition, _rightHandRotationOffset, _leftHandRotationOffset, _aimEyeRelief, _leanBodyAngle, EffectiveLean, activePitch, _rt.Ads, EffectiveIsOwner, _rt.IsDead));
    }

    private void LateUpdate()
    {
        if (!EffectiveIsOwner || !IsSpawned || _rt.Rig == null) return;
        if (_rt.IsDead) _rt.CameraRig.TickDeathCameraLate(transform, _rt.Animator, _rt.Probe.HitBuffer, _rt.Yaw, _fieldOfView, new Vector3(_deathCameraShoulderOffset, _deathCameraHeight, _deathCameraDistance));
        else _rt.CameraRig.TickFirstPersonLate(EyePosition, AimRotation, _rt.Rig, _fieldOfView, _rt.Ads, Time.deltaTime);
    }

    private void ReleaseLocalControl()
    {
        _rt.Audio.Stop(); _rt.Input.Dispose(); CrosshairStateRegistry.ClearPrimary(this);
        bool isCurrentOwner = _localCameraOwner == this;
        if (isCurrentOwner) { _localCameraOwner = null; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        _rt.CameraRig.ReleaseLocalCamera(isCurrentOwner);
    }

    private float ResolveAliveLean() => EffectiveIsOwner ? _rt.Locomotion.LeanAmount : _rt.RemoteMotion.Lean;
}
