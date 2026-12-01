using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.AI;
using UnityEngine.Serialization;
using Cinemachine;
using FPS.Settings;

/// <summary>One humanoid skeleton for local first person and remote presentation. No extra arms renderer.</summary>
[DefaultExecutionOrder(-90)]
[RequireComponent(typeof(Animator), typeof(CharacterController))]
public sealed class PvpFullBodyController : NetworkBehaviour
{
    [SerializeField] [FormerlySerializedAs("eyeHeight")] private float _eyeHeight = 1.4553922f;
    [SerializeField] [FormerlySerializedAs("crouchEyeHeight")] private float _crouchEyeHeight = 0.94f;
    [SerializeField] [FormerlySerializedAs("crouchMoveEyeHeight")] private float _crouchMoveEyeHeight = 1.15f;
    [SerializeField] [FormerlySerializedAs("eyeForwardOffset")] private float _eyeForwardOffset = 0.04f;
    [SerializeField] [FormerlySerializedAs("walkSpeed")] private float _walkSpeed = 5f;
    [SerializeField] [FormerlySerializedAs("crouchSpeed")] private float _crouchSpeed = 3f;
    [SerializeField] [FormerlySerializedAs("sprintSpeed")] private float _sprintSpeed = 10f;
    [SerializeField] [FormerlySerializedAs("movementSmoothTime")] [Min(0.01f)] private float _movementSmoothTime = 0.13f;
    [SerializeField] [FormerlySerializedAs("crouchSmoothTime")] [Min(0.01f)] private float _crouchSmoothTime = 0.13f;
    [SerializeField] [FormerlySerializedAs("crouchHeightRatio")] [Range(0.5f, 0.95f)] private float _crouchHeightRatio = 1.4f / 1.8f;
    [SerializeField] [FormerlySerializedAs("jumpSpeed")] private float _jumpSpeed = 6f;
    [SerializeField] [FormerlySerializedAs("gravity")] private float _gravity = -19.62f;
    [SerializeField] [FormerlySerializedAs("maxFallSpeed")] private float _maxFallSpeed = 240f;
    [SerializeField] [FormerlySerializedAs("preserveMomentum")] private bool _preserveMomentum = true;
    [SerializeField] [FormerlySerializedAs("momentumLoss")] [Range(0f, 1f)] private float _momentumLoss = 0.1f;
    [SerializeField] [FormerlySerializedAs("slideDownSlopes")] private bool _slideDownSlopes = true;
    [SerializeField] [FormerlySerializedAs("slopeSlideSpeed")] private float _slopeSlideSpeed = 1f;
    [SerializeField] [FormerlySerializedAs("stickToGroundForce")] private float _stickToGroundForce = 4.905f;
    [SerializeField] [FormerlySerializedAs("leaveGroundForce")] private float _leaveGroundForce = 2f;
    [SerializeField] [FormerlySerializedAs("sensitivity")] private float _sensitivity = 0.1f;
    [SerializeField] [FormerlySerializedAs("fieldOfView")] private float _fieldOfView = 75f;
    [SerializeField] [FormerlySerializedAs("leanPositionOffset")] private float _leanPositionOffset = 0.16f;
    [SerializeField] [FormerlySerializedAs("leanCameraRoll")] private float _leanCameraRoll = 4f;
    [SerializeField] [FormerlySerializedAs("leanBodyAngle")] private float _leanBodyAngle = 22f;
    [SerializeField] [FormerlySerializedAs("leanSmoothTime")] [Min(0.01f)] private float _leanSmoothTime = 0.08f;
    [SerializeField] [FormerlySerializedAs("deathCameraDistance")] private float _deathCameraDistance = 2.6f;
    [SerializeField] [FormerlySerializedAs("deathCameraHeight")] private float _deathCameraHeight = 1.35f;
    [SerializeField] [FormerlySerializedAs("deathCameraShoulderOffset")] private float _deathCameraShoulderOffset = 0.35f;
    [SerializeField] [FormerlySerializedAs("hipPosition")] private Vector3 _hipPosition = new Vector3(0.125f, -0.262f, 0.110f);
    [SerializeField] [FormerlySerializedAs("aimEyeRelief")] private float _aimEyeRelief = 0.12f;
    [SerializeField] [FormerlySerializedAs("rightHandRotationOffset")] private Vector3 _rightHandRotationOffset;
    [SerializeField] [FormerlySerializedAs("leftHandRotationOffset")] private Vector3 _leftHandRotationOffset;

    public float EyeHeight => _eyeHeight;
    public float CrouchEyeHeight => _crouchEyeHeight;
    public float CrouchMoveEyeHeight => _crouchMoveEyeHeight;
    public float EyeForwardOffset => _eyeForwardOffset;
    public float WalkSpeed => _walkSpeed;
    public float CrouchSpeed => _crouchSpeed;
    public float SprintSpeed => _sprintSpeed;
    public float FieldOfView => _fieldOfView;
    public float LeanPositionOffset => _leanPositionOffset;
    public float LeanCameraRoll => _leanCameraRoll;
    public float LeanBodyAngle => _leanBodyAngle;
    public float DeathCameraDistance => _deathCameraDistance;
    public float DeathCameraHeight => _deathCameraHeight;
    public float DeathCameraShoulderOffset => _deathCameraShoulderOffset;
    public Vector3 HipPosition => _hipPosition;
    public float AimEyeRelief => _aimEyeRelief;
    public Vector3 RightHandRotationOffset => _rightHandRotationOffset;
    public Vector3 LeftHandRotationOffset => _leftHandRotationOffset;

#if UNITY_EDITOR
    /// <summary>供编辑器角色预制体构建器一次性写入眼高、移动与双手握姿校准参数。</summary>
    public void ConfigurePrefabDefaults(float standingEye, float crouchEye, float crouchMoveEye, Vector3 leftHandEuler, Vector3 rightHandEuler)
    {
        _eyeHeight = standingEye;
        _crouchEyeHeight = crouchEye;
        _crouchMoveEyeHeight = crouchMoveEye;
        _eyeForwardOffset = 0.04f;
        _walkSpeed = 5f;
        _crouchSpeed = 3f;
        _sprintSpeed = 10f;
        _movementSmoothTime = 0.13f;
        _crouchSmoothTime = 0.13f;
        _crouchHeightRatio = 1.4f / 1.8f;
        _jumpSpeed = 6f;
        _gravity = -19.62f;
        _maxFallSpeed = 240f;
        _preserveMomentum = true;
        _momentumLoss = 0.1f;
        _slideDownSlopes = true;
        _slopeSlideSpeed = 1f;
        _stickToGroundForce = 4.905f;
        _leaveGroundForce = 2f;
        _fieldOfView = 75f;
        _leanPositionOffset = 0.16f;
        _leanCameraRoll = 4f;
        _leanBodyAngle = 22f;
        _leanSmoothTime = 0.08f;
        _deathCameraDistance = 2.6f;
        _deathCameraHeight = 1.35f;
        _deathCameraShoulderOffset = 0.35f;
        _hipPosition = new Vector3(0.125f, -0.262f, 0.110f);
        _aimEyeRelief = 0.12f;
        _leftHandRotationOffset = leftHandEuler;
        _rightHandRotationOffset = rightHandEuler;
    }
#endif

    // Keep exact 4 NetworkVariables for binary wire compatibility with existing dedicated servers.
    // poseState bits: 1=aiming, 2=sprinting, 4=grounded, 8=crouching, 16=reserved, 32=leanLeft, 64=leanRight.
    private readonly NetworkVariable<float> pitchState = new NetworkVariable<float>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<Vector2> moveState = new NetworkVariable<Vector2>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<byte> poseState = new NetworkVariable<byte>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<float> yawRecoilState = new NetworkVariable<float>(writePerm: NetworkVariableWritePermission.Owner);

    private MyInputSystem input;
    private SettingsPlayerInput configuredInput;
    private SettingsCrouch crouch;
    private bool wantsFire;
    private Animator animator;
    private CharacterController controller;
    private PvpLoadoutCombat combat;
    private PvpWeaponRig rig;
    private RifleGirlAppearance appearance;
    private Transform mount;
    private Camera viewCamera;
    private GameObject crosshair;
    private GameObject crosshairPoint;
    private bool controlsEnabled = true;
    private bool isDead, deathFallForward;
    private float deathElapsed;
    private Vector3 deathStartCamPos;
    private float yaw, pitch, verticalSpeed, ads, remotePitch, remoteYawRecoil, remoteLean, nextContinuousSyncTime, cameraFovVelocity;
    private byte lastSentPoseState = 255;
    private Vector2 lastSentMoveState;
    private float lastSentPitch = float.NaN, lastSentYawRecoil = float.NaN;
    private Vector3 remotePrevPosition, remoteObservedVelocity;
    private bool remoteHasPrevPosition, remoteWasGrounded = true, remoteHadMoveIntent, remoteEarlyLanded;
    private float remoteAirTime, remoteLowestVerticalSpeed;
    private float remoteMoveIntentStartTime = -10f;
    private float defaultStepOffset;
    private Vector3 velocity, targetVelocity, slideVelocity, movementSmoothing;
    private Vector2 move, look;
    private Vector2 viewRecoil;
    private Vector3 cameraKick, smoothCameraKick;
    private float cameraSpring, cameraSpringVelocity, springElapsed, cameraRecoilWeight;
    private float breathElapsed;
    private float jumpSpring, jumpSpringVelocity, jumpSpringTime;
    private float landKickY, smoothLandKickY, landSpring, landSpringVelocity, landSpringTime;
    private Vector3 hitCameraFlinch;
    private Vector3 remoteHitFlinchAngles, remoteHitMountOffset;
    private float hitReactionUntil;
    private float fireAnimationUntil, fireLayerTargetWeight;
    private float leanAmount, leanVelocity;
    private float crouchMoveBlend, crouchMoveBlendVelocity;
    private readonly System.Collections.Generic.List<ShotShake> shotShakes = new System.Collections.Generic.List<ShotShake>(16);
    private readonly RaycastHit[] probeHits = new RaycastHit[16];
    private struct ShotShake { public float age, seed, amount, roughness, duration; }
    private bool sprinting, aiming, grounded, laserOff;
    private int animationState = -1;
    private int handsIkLayer;
    private float reloadClipLength = 2f;
    private float crouchReloadClipLength = 2f;
    private float equipClipLength = 1f;
    private float hitUpperClipLength = 0.45f;
    private float hitLowClipLength = 0.45f;
    private AudioSource walkingSource, runningSource, movementOneShotSource;
    private PlayerController movementAudioSettings;
    private bool audioWasGrounded, motionWasGrounded;
    private float airborneTime, lowestVerticalSpeed, motionAirTime, motionLowestVerticalSpeed;
    private CinemachineBrain cameraBrain;
    private bool originalBrainEnabled, originalCrosshairActive, ownsLocalView;
    private bool originalCrosshairPointActive;
    private float originalNearClip, originalFov;
    private Vector3 originalCameraPosition;
    private Quaternion originalCameraRotation;
    private static PvpFullBodyController localCameraOwner;

    public static PvpFullBodyController LocalPlayer => localCameraOwner;
    public bool LocalControlsEnabled => controlsEnabled && !isDead && Cursor.lockState == CursorLockMode.Locked;
    public float CrosshairActivity => move.magnitude * 4f + (wantsFire ? 5f : 0f);

    private static readonly int MoveBlend = Animator.StringToHash("MoveBlend");
    private static readonly int MoveSpeed = Animator.StringToHash("MoveSpeed");
    private static readonly int AimingX = Animator.StringToHash("AimingX");
    private static readonly int AimingY = Animator.StringToHash("AimingY");
    private static readonly int ReloadSpeed = Animator.StringToHash("ReloadSpeed");
    private static readonly int CrouchReloadSpeed = Animator.StringToHash("CrouchReloadSpeed");
    private static readonly int EquipSpeed = Animator.StringToHash("EquipSpeed");
    private static readonly int ReloadState = Animator.StringToHash("UpperBody.Reload");
    private static readonly int CrouchReloadState = Animator.StringToHash("UpperBody.CrouchReload");
    private static readonly int EquipState = Animator.StringToHash("UpperBody.Equip");
    private static readonly int FireState = Animator.StringToHash("UpperBody.Fire");
    private static readonly int CrouchFireState = Animator.StringToHash("UpperBody.CrouchFire");
    private static readonly int HitUpperState = Animator.StringToHash("UpperBody.HitUpper");
    private static readonly int HitLowState = Animator.StringToHash("UpperBody.HitLow");
    private static readonly int EmptyState = Animator.StringToHash("UpperBody.Empty");
    private static readonly int DieFrontState = Animator.StringToHash("Base Layer.DieFront");
    private static readonly int DieBackState = Animator.StringToHash("Base Layer.DieBack");
    private static readonly int[] BodyStates =
    {
        Animator.StringToHash("Base Layer.Idle"),
        Animator.StringToHash("Base Layer.Move"),
        Animator.StringToHash("Base Layer.Hover"),
        Animator.StringToHash("Base Layer.Aiming"),
        Animator.StringToHash("Base Layer.CrouchIdle"),
        Animator.StringToHash("Base Layer.CrouchMove"),
    };

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool validationForceRemote;
    private bool EffectiveIsOwner => IsOwner && !validationForceRemote;
    internal void SetValidationForceRemote(bool value) => validationForceRemote = value;
    internal void SetValidationNetworkPose(byte pose, Vector2 moveInput, float pitchDeg = 0f, float yawRecoilDeg = 0f)
    {
        poseState.Value = pose;
        moveState.Value = moveInput;
        pitchState.Value = pitchDeg;
        yawRecoilState.Value = yawRecoilDeg;
    }
    internal byte CurrentPublishedPoseState => poseState.Value;
    internal Vector2 CurrentPublishedMoveState => moveState.Value;
#else
    private bool EffectiveIsOwner => IsOwner;
#endif

    public bool IsAiming => EffectiveIsOwner ? aiming : (poseState.Value & 1) != 0;
    public bool IsSprinting => EffectiveIsOwner ? sprinting : (poseState.Value & 2) != 0;
    public bool IsGrounded => EffectiveIsOwner ? grounded : (poseState.Value & 4) != 0;
    public bool IsLaserEnabled => EffectiveIsOwner ? !laserOff : (poseState.Value & 16) == 0;
    public bool IsCrouching => crouch != null && crouch.IsCrouching;
    public float EffectiveLean => isDead ? 0f : (EffectiveIsOwner ? leanAmount : remoteLean);
    public int CurrentAnimationState => animationState;
    public bool IsFireAnimationActive => Time.time < fireAnimationUntil;
    public float BaseEyeHeight
    {
        get
        {
            float activeCrouchEye = Mathf.Lerp(_crouchEyeHeight, _crouchMoveEyeHeight, crouchMoveBlend);
            return Mathf.Lerp(_eyeHeight, activeCrouchEye, crouch != null ? crouch.CrouchFraction : 0f);
        }
    }
    public Vector3 BaseEyePosition => transform.position + Vector3.up * BaseEyeHeight + transform.forward * _eyeForwardOffset;
    public Vector3 EyePosition
    {
        get
        {
            float lean = EffectiveLean;
            return BaseEyePosition + transform.right * (lean * _leanPositionOffset) + Vector3.up * (-Mathf.Abs(lean) * 0.03f);
        }
    }
    public Quaternion AimRotation => Quaternion.Euler(
        EffectiveIsOwner ? pitch - viewRecoil.y : remotePitch,
        transform.eulerAngles.y + (EffectiveIsOwner ? viewRecoil.x : remoteYawRecoil),
        -EffectiveLean * _leanCameraRoll);
    public float AimFraction => ads;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool validationAiming, validationCrouching;
    private float validationLean;
    internal void SetValidationAiming(bool value) => validationAiming = value;
    internal void SetValidationCrouching(bool value) => validationCrouching = value;
    internal void SetValidationLean(float value) => validationLean = Mathf.Clamp(value, -1f, 1f);
    internal void SetValidationLook(float targetYaw, float targetPitch)
    {
        yaw = targetYaw;
        pitch = Mathf.Clamp(targetPitch, -80f, 80f);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }
    internal void ReconfigureLoadoutForValidation(PvpLoadoutData data)
    {
        if (rig == null || mount == null) return;
        rig.Configure(data, mount);
        rig.SetLocalOwner(EffectiveIsOwner);
    }
#endif

    private void Awake()
    {
        animator = GetComponent<Animator>();
        controller = GetComponent<CharacterController>();
        defaultStepOffset = controller.stepOffset;
        crouch = new SettingsCrouch(controller, controller.height * _crouchHeightRatio, _crouchSmoothTime);
        rig = GetComponent<PvpWeaponRig>();
        combat = GetComponent<PvpLoadoutCombat>();
        appearance = GetComponentInChildren<RifleGirlAppearance>(true);
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        handsIkLayer = animator.GetLayerIndex("HandsIK");
        if (handsIkLayer < 0) handsIkLayer = 0;
        CacheActionClipLengths();
        var agent = GetComponent<NavMeshAgent>(); if (agent != null) agent.enabled = false;
        mount = new GameObject("FullBodyWeaponMount").transform;
        mount.SetParent(transform, false);
    }

    public override void OnNetworkSpawn()
    {
        if (rig == null || combat == null)
        {
            Debug.LogError("[PVP] Full body player requires PvpWeaponRig and PvpLoadoutCombat.", this);
            enabled = false;
            return;
        }
        // Keep multiplayer clients and side-by-side ParrelSync editors pumping NGO packets without background stalls.
        Application.runInBackground = true;
#if UNITY_EDITOR
        if (UnityEditor.EditorPrefs.GetInt("InteractionMode", 0) == 0)
            UnityEditor.EditorPrefs.SetInt("InteractionMode", 1);
#endif
        bool localOwner = EffectiveIsOwner;
        grounded = localOwner ? (controller.enabled && (controller.isGrounded || RemoteProbeGroundBelow(0.15f))) : IsGrounded;
        motionWasGrounded = grounded;
        remotePrevPosition = transform.position;
        remoteObservedVelocity = Vector3.zero;
        remoteHasPrevPosition = true;
        remoteWasGrounded = grounded;
        remoteEarlyLanded = false;
        remoteAirTime = remoteLowestVerticalSpeed = 0f;
        remoteHadMoveIntent = false;
        remoteMoveIntentStartTime = -10f;
        lastSentPoseState = 255;
        lastSentPitch = lastSentYawRecoil = float.NaN;
        nextContinuousSyncTime = 0f;

        poseState.OnValueChanged += HandleRemotePoseChanged;
        moveState.OnValueChanged += HandleRemoteMoveChanged;

        var profile = GetComponent<PvpCharacterProfile>();
        PvpLoadoutData data = profile != null ? profile.Loadout.Value : PvpLoadoutData.Default;
        rig.Configure(data, mount);
        rig.SetLocalOwner(localOwner);
        if (localOwner)
        {
            input = new MyInputSystem();
            configuredInput = new SettingsPlayerInput(input);
            input.Enable();
            configuredInput.Enable();
            yaw = transform.eulerAngles.y;
            ownsLocalView = true;
            localCameraOwner = this;
            viewCamera = Camera.main;
            if (viewCamera != null)
            {
                originalNearClip = viewCamera.nearClipPlane;
                originalFov = viewCamera.fieldOfView;
                originalCameraPosition = viewCamera.transform.position;
                originalCameraRotation = viewCamera.transform.rotation;
                cameraBrain = viewCamera.GetComponent<CinemachineBrain>();
                originalBrainEnabled = cameraBrain != null && cameraBrain.enabled;
                if (cameraBrain != null) cameraBrain.enabled = false;
                viewCamera.nearClipPlane = 0.035f;
                viewCamera.fieldOfView = _fieldOfView;
            }
            var old = PlayerController.instance;
            if (old != null) old.UseFullBodyCharacter(GetComponent<PlayerModel>());
            SetupMovementAudio(old);
            crosshair = GameObject.Find("CrossHair");
            originalCrosshairActive = crosshair != null && crosshair.activeSelf;
            crosshairPoint = GameObject.Find("CrossHairPoint");
            originalCrosshairPointActive = crosshairPoint != null && crosshairPoint.activeSelf;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            PublishNetworkState(true);
        }
        else
        {
            remotePitch = pitchState.Value;
            remoteYawRecoil = yawRecoilState.Value;
            remoteLean = DecodeLean(poseState.Value);
            move = moveState.Value;
            aiming = IsAiming;
            sprinting = IsSprinting;
        }
        if (profile != null) profile.ApplyAppearance();
        if (!localOwner)
        {
            if (appearance == null) appearance = GetComponentInChildren<RifleGirlAppearance>(true);
            appearance?.SetLocalFirstPerson(false);
        }
    }

    public override void OnNetworkDespawn()
    {
        poseState.OnValueChanged -= HandleRemotePoseChanged;
        moveState.OnValueChanged -= HandleRemoteMoveChanged;
        ReleaseLocalControl();
    }
    public override void OnDestroy()
    {
        poseState.OnValueChanged -= HandleRemotePoseChanged;
        moveState.OnValueChanged -= HandleRemoteMoveChanged;
        ReleaseLocalControl();
        base.OnDestroy();
    }
    private void OnDisable()
    {
        StopMovementAudio();
        if (input != null) input.Disable();
        configuredInput?.Disable();
    }
    private void OnEnable()
    {
        if (IsSpawned && EffectiveIsOwner && input != null) { input.Enable(); configuredInput?.Enable(); }
    }

    public void SetControlEnabled(bool value)
    {
        controlsEnabled = value;
        if (!value)
        {
            velocity = targetVelocity = slideVelocity = movementSmoothing = Vector3.zero;
            move = look = Vector2.zero;
            aiming = sprinting = false;
            configuredInput?.Reset();
            combat?.CancelLocalInput();
            CancelActionAnimation();
            ResetMovementAudio();
        }
    }

    public void SetDeadState(bool dead, bool fallForward)
    {
        if (dead == isDead) return;
        isDead = dead;
        deathFallForward = fallForward;
        if (dead)
        {
            deathElapsed = 0f;
            deathStartCamPos = viewCamera != null ? viewCamera.transform.position : EyePosition;
            velocity = targetVelocity = slideVelocity = movementSmoothing = Vector3.zero;
            move = look = Vector2.zero;
            aiming = sprinting = false;
            leanAmount = leanVelocity = remoteLean = 0f;
            ads = 0f;
            hitReactionUntil = 0f;
            fireAnimationUntil = 0f;
            fireLayerTargetWeight = 0f;
            hitCameraFlinch = Vector3.zero;
            remoteHitFlinchAngles = remoteHitMountOffset = Vector3.zero;
            configuredInput?.Reset();
            CancelActionAnimation();
            ResetMovementAudio();
            if (EffectiveIsOwner)
            {
                if (appearance == null) appearance = GetComponentInChildren<RifleGirlAppearance>(true);
                appearance?.SetLocalFirstPerson(false);
            }
            if (animator != null)
            {
                if (animator.layerCount > 1) animator.SetLayerWeight(1, 0f);
                animator.CrossFadeInFixedTime(fallForward ? DieFrontState : DieBackState, 0.08f, 0);
            }
            animationState = -2;
        }
        else
        {
            animationState = -1;
            if (EffectiveIsOwner)
            {
                if (appearance == null) appearance = GetComponentInChildren<RifleGirlAppearance>(true);
                appearance?.SetLocalFirstPerson(true);
            }
        }
    }

    public void PlayHitReaction(bool upperBody, Vector3 shotDirection)
    {
        if (!IsSpawned || isDead || animator == null) return;
        Vector3 localDir = transform.InverseTransformDirection(shotDirection.sqrMagnitude > 0.0001f ? shotDirection.normalized : transform.forward);
        if (EffectiveIsOwner)
        {
            hitCameraFlinch += new Vector3(upperBody ? -2.2f : 1.1f, localDir.x * 1.4f, -localDir.x * 2.2f);
        }
        else
        {
            // Drive an immediate 3P torso and weapon jolt so hits read clearly on frame 0 despite hand IK.
            float pushPitch = Mathf.Clamp(localDir.z, -1f, 1f) * (upperBody ? 16f : 10f);
            float pushRoll = Mathf.Clamp(-localDir.x, -1f, 1f) * (upperBody ? 13f : 8f);
            float pushYaw = Mathf.Clamp(localDir.x, -1f, 1f) * 9f;
            remoteHitFlinchAngles = Vector3.ClampMagnitude(remoteHitFlinchAngles + new Vector3(pushPitch, pushYaw, pushRoll), 24f);
            remoteHitMountOffset = Vector3.ClampMagnitude(remoteHitMountOffset + new Vector3(localDir.x * 0.045f, upperBody ? -0.045f : -0.025f, localDir.z * 0.055f), 0.09f);
        }
        if (animator.layerCount < 2 || (combat != null && (combat.IsReloading || combat.IsSwitching))) return;
        float clipLength = upperBody ? hitUpperClipLength : hitLowClipLength;
        hitReactionUntil = Time.time + Mathf.Clamp(clipLength * 0.45f, 0.22f, 0.48f);
        float weight = EffectiveIsOwner ? 0.22f : 0.95f;
        animator.SetLayerWeight(1, Mathf.Max(animator.GetLayerWeight(1), weight));
        animator.CrossFadeInFixedTime(upperBody ? HitUpperState : HitLowState, 0.02f, 1, 0f);
    }

    public void ResetView(Quaternion rotation)
    {
        yaw = rotation.eulerAngles.y; pitch = 0; verticalSpeed = 0;
        velocity = targetVelocity = slideVelocity = movementSmoothing = Vector3.zero;
        move = look = Vector2.zero;
        viewRecoil = Vector2.zero; ads = 0;
        cameraKick = smoothCameraKick = Vector3.zero;
        cameraSpring = cameraSpringVelocity = springElapsed = cameraFovVelocity = 0;
        jumpSpring = jumpSpringVelocity = jumpSpringTime = 0f;
        landKickY = smoothLandKickY = landSpring = landSpringVelocity = landSpringTime = 0f;
        hitCameraFlinch = Vector3.zero;
        remoteHitFlinchAngles = remoteHitMountOffset = Vector3.zero;
        hitReactionUntil = 0f;
        fireAnimationUntil = 0f;
        fireLayerTargetWeight = 0f;
        leanAmount = leanVelocity = remoteLean = 0f;
        crouchMoveBlend = crouchMoveBlendVelocity = 0f;
        sprinting = aiming = laserOff = false;
        grounded = true;
        motionWasGrounded = true;
        motionAirTime = motionLowestVerticalSpeed = 0f;
        remotePrevPosition = transform.position;
        remoteObservedVelocity = Vector3.zero;
        remoteHasPrevPosition = true;
        remoteWasGrounded = true;
        remoteEarlyLanded = false;
        remoteAirTime = remoteLowestVerticalSpeed = 0f;
        remoteHadMoveIntent = false;
        remoteMoveIntentStartTime = -10f;
        shotShakes.Clear();
        transform.rotation = Quaternion.Euler(0, yaw, 0);
        animationState = -1;
        CancelActionAnimation();
        ResetMovementAudio();
        configuredInput?.Reset();
        crouch?.Apply(false, false);
        if (IsSpawned && EffectiveIsOwner) PublishNetworkState(true);
    }

    private void FixedUpdate()
    {
        if (!IsSpawned || isDead) return;
        float dt = Time.fixedDeltaTime;
        landKickY = Mathf.Lerp(landKickY, 0f, 35f * dt);
        smoothLandKickY = Mathf.Lerp(smoothLandKickY, landKickY, 10f * dt);
    }

    private void Update()
    {
        if (!IsSpawned || rig == null || combat == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (isDead)
        {
            deathElapsed += dt;
            if (crosshair != null) crosshair.SetActive(false);
            if (crosshairPoint != null) crosshairPoint.SetActive(false);
            return;
        }

        if (EffectiveIsOwner && input != null)
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                bool lockMouse = Cursor.lockState != CursorLockMode.Locked;
                Cursor.lockState = lockMouse ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !lockMouse;
            }
            bool active = controlsEnabled && Cursor.lockState == CursorLockMode.Locked;
            configuredInput.Tick(active);
            var settings = GameSettingsService.Current;
            look = active ? input.Player.Look.ReadValue<Vector2>() : Vector2.zero;
            move = active ? Vector2.ClampMagnitude(input.Player.Move.ReadValue<Vector2>(), 1f) : Vector2.zero;
            float fovScale = viewCamera != null ? Mathf.Clamp(viewCamera.fieldOfView / Mathf.Max(1f, _fieldOfView), 0.15f, 1f) : 1f;
            float configuredSensitivity = _sensitivity * settings.sens * Mathf.Lerp(1f, settings.ads, ads);
            yaw += look.x * configuredSensitivity * fovScale;
            pitch = Mathf.Clamp(pitch - look.y * configuredSensitivity * fovScale, -80f, 80f);
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            if (combat.IsReloading || combat.IsSwitching) configuredInput.CancelAim();
            aiming = active && configuredInput.Aim && !combat.IsReloading && !combat.IsSwitching;
            wantsFire = active && input.Player.Fire.IsPressed();
            bool desiredCrouch = active && configuredInput.Crouch;
            int desiredLeanDir = active ? configuredInput.LeanDirection : 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!controlsEnabled)
            {
                if (validationAiming) aiming = !combat.IsReloading && !combat.IsSwitching;
                if (validationCrouching) desiredCrouch = true;
                if (Mathf.Abs(validationLean) > 0.01f) desiredLeanDir = validationLean > 0f ? 1 : -1;
            }
#endif
            if (active && input.Player.IsSprint.WasPressedThisFrame() && move.y > 0.1f && !desiredCrouch && !aiming && !wantsFire)
            {
                configuredInput.CancelLean();
                desiredLeanDir = 0;
            }
            crouch.Tick(desiredCrouch, dt);
            bool wantsSprint = active && configuredInput.Sprint && !crouch.IsCrouching && move.y > 0.1f && !aiming && !wantsFire && !combat.IsReloading && !combat.IsSwitching && desiredLeanDir == 0;
            sprinting = wantsSprint;
            if (!wantsSprint) configuredInput.CancelSprint();

            bool wasGrounded = grounded;
            grounded = controller.enabled && controller.isGrounded;
            bool onSlope = false, onMaxedSlope = false;
            Vector3 groundNormal = Vector3.up;
            if (grounded && ProbeGround(out groundNormal, out float slopeAngle))
            {
                onSlope = slopeAngle > 0.5f;
                onMaxedSlope = slopeAngle >= controller.slopeLimit;
            }
            if (_slideDownSlopes && onMaxedSlope)
            {
                Vector3 downSlope = Vector3.ProjectOnPlane(Vector3.down, groundNormal);
                if (downSlope.sqrMagnitude > 0.0001f) slideVelocity += downSlope.normalized * (_slopeSlideSpeed * dt);
            }
            else slideVelocity = Vector3.zero;

            float targetLean = desiredLeanDir != 0 ? desiredLeanDir * ComputeLeanClearance(desiredLeanDir) : 0f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!controlsEnabled && Mathf.Abs(validationLean) > 0.01f) targetLean = validationLean * ComputeLeanClearance(validationLean > 0f ? 1 : -1);
#endif
            leanAmount = Mathf.SmoothDamp(leanAmount, targetLean, ref leanVelocity, _leanSmoothTime, Mathf.Infinity, dt);
            if (Mathf.Abs(leanAmount) < 0.0005f && desiredLeanDir == 0) leanAmount = 0f;

            bool jumped = false;
            if (grounded)
            {
                verticalSpeed = -_stickToGroundForce;
                jumped = active && controller.enabled && input.Player.IsJumping.WasPressedThisFrame();
                if (jumped)
                {
                    verticalSpeed = _jumpSpeed;
                    TriggerJumpProcedural();
                    if (movementAudioSettings != null)
                        PlayMovementOneShot(movementAudioSettings.jumpSound, movementAudioSettings.jumpVolume, 1.02f);
                }
            }
            else
            {
                if (wasGrounded) verticalSpeed = -_leaveGroundForce;
                if (Mathf.Abs(verticalSpeed) * 3.5f < _maxFallSpeed)
                    verticalSpeed += _gravity * dt;
            }

            var definition = rig.ActiveDefinition;
            float speed = onMaxedSlope ? 0f : (sprinting ? _sprintSpeed : crouch.IsCrouching ? _crouchSpeed : _walkSpeed);
            if (definition != null) speed *= aiming ? definition.aimMovementMultiplier : (wantsFire ? definition.fireMovementMultiplier : 1f);
            Vector3 forwardAxis = onSlope ? Vector3.ProjectOnPlane(transform.forward, groundNormal).normalized : transform.forward;
            Vector3 rightAxis = onSlope ? Vector3.ProjectOnPlane(transform.right, groundNormal).normalized : transform.right;
            Vector3 rawInput = forwardAxis * move.y + rightAxis * move.x;
            if (rawInput.sqrMagnitude > 0.0001f) rawInput = rawInput.normalized * (speed * move.magnitude);
            Vector3 reducedVelocity = _preserveMomentum ? velocity * (1f - _momentumLoss) : rawInput;
            if (grounded) targetVelocity = rawInput;
            velocity = slideVelocity + Vector3.SmoothDamp(velocity, grounded ? targetVelocity : reducedVelocity, ref movementSmoothing, _movementSmoothTime, Mathf.Infinity, dt);
            Vector3 horizontalVel = Vector3.ClampMagnitude(new Vector3(velocity.x, 0f, velocity.z), _sprintSpeed);
            velocity.x = horizontalVel.x;
            velocity.z = horizontalVel.z;

            if (controlsEnabled && controller.enabled)
            {
                controller.stepOffset = (!grounded || onSlope) ? 0f : Mathf.Min(defaultStepOffset, controller.height * 0.45f);
                CollisionFlags collisions = controller.Move((velocity + Vector3.up * verticalSpeed) * dt);
                if ((collisions & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                    verticalSpeed = 0f;
                grounded = controller.isGrounded && !jumped;
                if (!grounded)
                {
                    if (motionWasGrounded) { motionAirTime = 0f; motionLowestVerticalSpeed = 0f; }
                    motionAirTime += dt;
                    motionLowestVerticalSpeed = Mathf.Min(motionLowestVerticalSpeed, verticalSpeed);
                }
                else if (!motionWasGrounded)
                {
                    if (motionAirTime >= 0.08f)
                        TriggerLandProcedural(Mathf.InverseLerp(2f, 12f, -motionLowestVerticalSpeed));
                    motionAirTime = 0f;
                    motionLowestVerticalSpeed = 0f;
                }
                motionWasGrounded = grounded;
                UpdateMovementAudio(dt);
                if (grounded && verticalSpeed < 0f) verticalSpeed = -_stickToGroundForce;
            }
            else ResetMovementAudio();

            if (active)
            {
                if (input.Player.First.WasPressedThisFrame()) combat.RequestSlot(0);
                if (input.Player.Second.WasPressedThisFrame()) combat.RequestSlot(1);
                if (Mouse.current != null && Mathf.Abs(Mouse.current.scroll.ReadValue().y) > 0.1f) combat.RequestSlot((byte)(combat.ActiveSlot == 0 ? 1 : 0));
                if (configuredInput.ReloadPressed) combat.RequestReload();
                if (Keyboard.current != null && (Keyboard.current.bKey.wasPressedThisFrame || Keyboard.current.vKey.wasPressedThisFrame)) combat.RequestFireMode();
                if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame && rig.ActiveUnderbarrelId == 1)
                {
                    laserOff = !laserOff;
                    rig.PlayToggleCue();
                }
                if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame && !aiming && !wantsFire && !sprinting && !combat.IsReloading && !combat.IsSwitching)
                    rig.StartInspect();
                if (wantsFire || aiming || sprinting || combat.IsReloading || combat.IsSwitching)
                    rig.CancelInspect();
                combat.SetTrigger(wantsFire, input.Player.Fire.WasPressedThisFrame(), aiming, AimRotation * Vector3.forward);
            }
            else combat.CancelLocalInput();

            PublishNetworkState(false);
        }
        else
        {
            UpdateRemoteState(dt);
        }

        ads = Mathf.MoveTowards(ads, aiming ? 1f : 0f, dt / Mathf.Max(0.04f, WeaponLoadoutRules.EffectiveAimDuration(rig.ActiveDefinition, combat.ActiveMuzzleId)));
        float targetCrouchMove = crouch != null && crouch.IsCrouching && move.sqrMagnitude > 0.01f ? 1f : 0f;
        crouchMoveBlend = Mathf.SmoothDamp(crouchMoveBlend, targetCrouchMove, ref crouchMoveBlendVelocity, 0.1f, Mathf.Infinity, dt);
        cameraKick = Vector3.Lerp(cameraKick, Vector3.zero, 35f * dt);
        smoothCameraKick = Vector3.Slerp(smoothCameraKick, cameraKick, 10f * dt);
        cameraSpring = Mathf.SmoothDamp(cameraSpring, 0f, ref cameraSpringVelocity, 0.5f, Mathf.Infinity, dt);
        springElapsed += dt;
        breathElapsed += dt;
        jumpSpringTime += dt * 10f;
        jumpSpring = Mathf.SmoothDamp(jumpSpring, 0f, ref jumpSpringVelocity, 0.35f, Mathf.Infinity, dt);
        landSpringTime += dt * 10f;
        landSpring = Mathf.SmoothDamp(landSpring, 0f, ref landSpringVelocity, 0.4f, Mathf.Infinity, dt);
        hitCameraFlinch = Vector3.Lerp(hitCameraFlinch, Vector3.zero, 14f * dt);
        float flinchDecay = 1f - Mathf.Exp(-14f * dt);
        remoteHitFlinchAngles = Vector3.Lerp(remoteHitFlinchAngles, Vector3.zero, flinchDecay);
        remoteHitMountOffset = Vector3.Lerp(remoteHitMountOffset, Vector3.zero, flinchDecay);
        Vector3 kick = (smoothCameraKick + new Vector3(-2f, 0, 0) * (Mathf.Sin(springElapsed * 15f) * cameraSpring * cameraSpring)) * cameraRecoilWeight;
        viewRecoil = new Vector2(kick.y, -kick.x);
        AnimateBody(dt);
        float presentSpeed = EffectiveIsOwner
            ? new Vector2(velocity.x, velocity.z).magnitude
            : move.magnitude * (sprinting ? _sprintSpeed : crouch.IsCrouching ? _crouchSpeed : _walkSpeed);
        rig.TickPresentation(dt, ads, look * _sensitivity, presentSpeed, sprinting, grounded, EffectiveLean, crouch != null ? crouch.CrouchFraction : 0f);
        rig.TickLaser(IsLaserEnabled && !isDead, transform);
        if (crosshair != null) crosshair.SetActive(ads < 0.7f && originalCrosshairActive);
        if (crosshairPoint != null) crosshairPoint.SetActive(ads < 0.7f && originalCrosshairPointActive);
    }

    private void TriggerJumpProcedural()
    {
        jumpSpring = 0.56f;
        jumpSpringVelocity = 0f;
        jumpSpringTime = 0f;
        rig?.PlayJump();
    }

    private void TriggerLandProcedural(float impact)
    {
        float scale = Mathf.Clamp(impact, 0.35f, 1.25f);
        landKickY -= 0.155f * scale;
        landSpring = 0.155f * scale;
        landSpringVelocity = 0f;
        landSpringTime = 0f;
        rig?.PlayLand(scale);
    }

    private bool ProbeGround(out Vector3 normal, out float slopeAngle)
    {
        normal = Vector3.up;
        slopeAngle = 0f;
        Vector3 origin = transform.position + Vector3.up * 0.15f;
        float distance = controller.height * 0.5f + 0.35f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, probeHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            var col = probeHits[i].collider;
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (probeHits[i].distance < nearest)
            {
                nearest = probeHits[i].distance;
                normal = probeHits[i].normal;
                found = true;
            }
        }
        if (found) slopeAngle = Vector3.Angle(Vector3.up, normal);
        return found;
    }

    private float ComputeLeanClearance(int direction)
    {
        if (direction == 0 || _leanPositionOffset <= 0.001f) return 0f;
        Vector3 origin = BaseEyePosition;
        Vector3 dir = transform.right * Mathf.Sign(direction);
        const float radius = 0.18f;
        const float buffer = 0.08f;
        float maxDist = _leanPositionOffset + buffer;
        int count = Physics.SphereCastNonAlloc(origin, radius, dir, probeHits, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = maxDist;
        for (int i = 0; i < count; i++)
        {
            var col = probeHits[i].collider;
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (probeHits[i].distance < nearest) nearest = probeHits[i].distance;
        }
        return Mathf.Clamp01((nearest - buffer) / _leanPositionOffset);
    }

    private byte EncodePoseState()
    {
        byte leanBits = (byte)(leanAmount < -0.15f ? 32 : leanAmount > 0.15f ? 64 : 0);
        return (byte)((aiming ? 1 : 0) | (sprinting ? 2 : 0) | (grounded ? 4 : 0) |
                      (crouch != null && crouch.IsCrouching ? 8 : 0) | (laserOff ? 16 : 0) | leanBits);
    }

    private static float DecodeLean(byte pose)
        => (pose & 32) != 0 ? -1f : (pose & 64) != 0 ? 1f : 0f;

    private void PublishNetworkState(bool force)
    {
        if (!IsSpawned || !EffectiveIsOwner) return;

        // Send discrete pose and move-state transitions immediately on the exact frame they occur
        // so jump, land, crouch, aim, sprint, lean, and start/stop movement never stall behind a throttle.
        byte currentPose = EncodePoseState();
        bool poseChanged = force || currentPose != lastSentPoseState;
        if (poseChanged)
        {
            poseState.Value = currentPose;
            lastSentPoseState = currentPose;
        }

        bool movingNow = move.sqrMagnitude > 0.001f;
        bool movingBefore = lastSentMoveState.sqrMagnitude > 0.001f;
        bool moveChanged = force || movingNow != movingBefore || (move - lastSentMoveState).sqrMagnitude >= 0.015f;
        if (moveChanged)
        {
            moveState.Value = move;
            lastSentMoveState = move;
        }

        // Align continuous look/recoil updates with the 30 Hz NGO tick rate to eliminate 50ms beat aliasing.
        float currentPitch = pitch - viewRecoil.y;
        float currentYawRecoil = viewRecoil.x;
        if (force || poseChanged || Time.unscaledTime >= nextContinuousSyncTime)
        {
            if (force || float.IsNaN(lastSentPitch) || Mathf.Abs(currentPitch - lastSentPitch) >= 0.15f)
            {
                pitchState.Value = currentPitch;
                lastSentPitch = currentPitch;
            }
            if (force || float.IsNaN(lastSentYawRecoil) || Mathf.Abs(currentYawRecoil - lastSentYawRecoil) >= 0.15f)
            {
                yawRecoilState.Value = currentYawRecoil;
                lastSentYawRecoil = currentYawRecoil;
            }
            if (!moveChanged && (move - lastSentMoveState).sqrMagnitude > 0.0001f)
            {
                moveState.Value = move;
                lastSentMoveState = move;
            }
            nextContinuousSyncTime = Time.unscaledTime + (1f / 30f);
        }
    }

    private void HandleRemotePoseChanged(byte before, byte after)
    {
        if (EffectiveIsOwner || isDead) return;
        // Only reset remoteAirTime when transitioning from grounded; never reset if transform motion
        // already detected takeoff before the delayed poseState packet arrived.
        if ((before & 4) != 0 && (after & 4) == 0)
        {
            remoteEarlyLanded = false;
            if (remoteWasGrounded)
                remoteAirTime = 0f;
        }
        else if ((after & 4) != 0)
        {
            remoteEarlyLanded = false;
        }
    }

    private void HandleRemoteMoveChanged(Vector2 before, Vector2 after)
    {
        if (EffectiveIsOwner || isDead) return;
        bool hasIntent = after.sqrMagnitude > 0.005f;
        if (hasIntent && !remoteHadMoveIntent)
            remoteMoveIntentStartTime = Time.unscaledTime;
        remoteHadMoveIntent = hasIntent;
    }

    private void UpdateRemoteState(float dt)
    {
        byte netPose = poseState.Value;
        remotePitch = Mathf.LerpAngle(remotePitch, pitchState.Value, 1f - Mathf.Exp(-24f * dt));
        remoteYawRecoil = Mathf.LerpAngle(remoteYawRecoil, yawRecoilState.Value, 1f - Mathf.Exp(-24f * dt));
        remoteLean = Mathf.Lerp(remoteLean, DecodeLean(netPose), 1f - Mathf.Exp(-18f * dt));

        aiming = (netPose & 1) != 0;
        sprinting = (netPose & 2) != 0;
        bool remoteCrouching = (netPose & 8) != 0;
        look = Vector2.zero;
        crouch.Tick(remoteCrouching, dt, false);

        if (!remoteHasPrevPosition)
        {
            remotePrevPosition = transform.position;
            remoteObservedVelocity = Vector3.zero;
            remoteHasPrevPosition = true;
        }
        else
        {
            Vector3 delta = transform.position - remotePrevPosition;
            remotePrevPosition = transform.position;
            if (delta.sqrMagnitude > 16f)
            {
                remoteObservedVelocity = Vector3.zero;
                remoteAirTime = 0f;
                remoteLowestVerticalSpeed = 0f;
            }
            else
            {
                Vector3 instantVel = delta / Mathf.Max(0.001f, dt);
                float horizAlpha = 1f - Mathf.Exp(-24f * dt);
                float vertAlpha = 1f - Mathf.Exp(-30f * dt);
                remoteObservedVelocity.x = Mathf.Lerp(remoteObservedVelocity.x, instantVel.x, horizAlpha);
                remoteObservedVelocity.z = Mathf.Lerp(remoteObservedVelocity.z, instantVel.z, horizAlpha);
                remoteObservedVelocity.y = Mathf.Lerp(remoteObservedVelocity.y, instantVel.y, vertAlpha);
            }
        }

        // Fuse OwnerNetworkTransform visual displacement with immediate moveState intent:
        // prevents idle-sliding when transform leads moveState and prevents running in place when stopped.
        Vector2 netMove = moveState.Value;
        bool hasNetIntent = netMove.sqrMagnitude > 0.005f;
        if (hasNetIntent && !remoteHadMoveIntent)
            remoteMoveIntentStartTime = Time.unscaledTime;
        remoteHadMoveIntent = hasNetIntent;

        float refSpeed = sprinting ? _sprintSpeed
            : remoteCrouching ? _crouchSpeed
            : _walkSpeed;
        var def = rig != null ? rig.ActiveDefinition : null;
        if (def != null && aiming) refSpeed *= Mathf.Max(0.2f, def.aimMovementMultiplier);
        refSpeed = Mathf.Max(0.5f, refSpeed);

        Vector3 localHoriz = transform.InverseTransformDirection(new Vector3(remoteObservedVelocity.x, 0f, remoteObservedVelocity.z));
        Vector2 obsHoriz2D = new Vector2(localHoriz.x, localHoriz.z);
        float obsSpeed = obsHoriz2D.magnitude;
        Vector2 obsMove = Vector2.ClampMagnitude(obsHoriz2D / refSpeed, 1f);

        if (obsMove.sqrMagnitude > 0.015f)
        {
            move = hasNetIntent ? Vector2.Lerp(obsMove, netMove, 0.35f) : obsMove;
            if (!remoteCrouching && !aiming && obsSpeed > _walkSpeed * 1.35f)
                sprinting = true;
        }
        else if (hasNetIntent && Time.unscaledTime - remoteMoveIntentStartTime <= 0.12f)
        {
            move = netMove;
        }
        else
        {
            move = Vector2.zero;
        }

        // Fuse authoritative grounded flag with ground-cleared vertical motion so jumps and landings
        // stay locked to the remote avatar's actual vertical elevation without false triggers on ramps/stairs.
        bool netGrounded = (netPose & 4) != 0;
        bool groundNearFeet = RemoteProbeGroundBelow(0.10f);
        bool groundWithinStep = RemoteProbeGroundBelow(0.22f);
        float vy = remoteObservedVelocity.y;
        bool effectiveGrounded = netGrounded;
        if (netGrounded)
        {
            remoteEarlyLanded = false;
            if (!groundWithinStep && (vy > 0.9f || vy < -1.6f))
                effectiveGrounded = false;
        }
        else
        {
            if (!groundNearFeet || vy > 0.4f)
                remoteEarlyLanded = false;
            else if (remoteAirTime >= 0.12f || remoteLowestVerticalSpeed < -0.5f)
                remoteEarlyLanded = true;

            if (remoteEarlyLanded)
                effectiveGrounded = true;
        }

        if (!effectiveGrounded)
        {
            if (remoteWasGrounded)
            {
                remoteAirTime = 0f;
                remoteLowestVerticalSpeed = 0f;
                rig?.PlayJump();
            }
            remoteAirTime += dt;
            remoteLowestVerticalSpeed = Mathf.Min(remoteLowestVerticalSpeed, vy);
        }
        else if (!remoteWasGrounded)
        {
            if (remoteAirTime >= 0.08f)
                rig?.PlayLand(Mathf.InverseLerp(2f, 12f, -remoteLowestVerticalSpeed));
            remoteAirTime = 0f;
            remoteLowestVerticalSpeed = 0f;
        }

        grounded = effectiveGrounded;
        remoteWasGrounded = effectiveGrounded;
    }

    private bool RemoteProbeGroundBelow(float belowFeet)
    {
        const float startAboveFeet = 0.25f;
        Vector3 origin = transform.position + Vector3.up * startAboveFeet;
        float distance = startAboveFeet + Mathf.Max(0.02f, belowFeet);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, probeHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var col = probeHits[i].collider;
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
            return true;
        }
        return false;
    }

    private void AnimateBody(float dt)
    {
        if (isDead) return;
        int state = !grounded ? 2
            : crouch.IsCrouching ? (move.sqrMagnitude > 0.001f ? 5 : 4)
            : aiming ? 3
            : move.sqrMagnitude > 0.001f ? 1 : 0;
        if (state != animationState)
        {
            // Entering Move/CrouchMove from Idle/Hover previously blended through AimIdle (0,0) for ~150ms.
            // Prime directional blend parameters immediately on locomotion start so feet stride on frame 1.
            if ((state == 1 || state == 5) && (animationState < 0 || animationState == 0 || animationState == 2 || animationState == 4))
            {
                animator.SetFloat(AimingX, move.x);
                animator.SetFloat(AimingY, move.y);
                animator.SetFloat(MoveBlend, sprinting ? 1f : 0f);
                animator.SetFloat(MoveSpeed, sprinting ? 1.18f : 1f);
            }
            float fadeDuration = state == 2 ? 0.04f : animationState == 2 ? 0.06f : 0.065f;
            animator.CrossFadeInFixedTime(BodyStates[state], fadeDuration, 0);
            animationState = state;
        }
        const float blendDamp = 0.035f;
        animator.SetFloat(MoveBlend, sprinting ? 1f : 0f, blendDamp, dt);
        animator.SetFloat(MoveSpeed, sprinting ? 1.18f : 1f, blendDamp, dt);
        animator.SetFloat(AimingX, move.x, blendDamp, dt);
        animator.SetFloat(AimingY, move.y, blendDamp, dt);
        if (animator.layerCount > 1)
        {
            bool actionActive = controlsEnabled && (combat.IsReloading || combat.IsSwitching);
            bool hitActive = !actionActive && Time.time < hitReactionUntil;
            bool fireActive = !actionActive && !hitActive && Time.time < fireAnimationUntil;
            float targetWeight = actionActive ? 1f
                : hitActive ? (EffectiveIsOwner ? 0.22f : 0.85f)
                : fireActive ? fireLayerTargetWeight
                : 0f;
            float currentWeight = animator.GetLayerWeight(1);
            float rate = targetWeight > currentWeight ? 28f : 12f;
            animator.SetLayerWeight(1, Mathf.MoveTowards(currentWeight, targetWeight, dt * rate));
        }
    }

    public void PlayFireAnimation(bool aimingNow, float shotInterval = 0.1f)
    {
        if (animator == null || animator.layerCount < 2 || isDead) return;
        if (combat != null && (combat.IsReloading || combat.IsSwitching)) return;
        bool crouched = crouch != null && crouch.IsCrouching;
        // Keep local ADS optics 100% locked dead center while giving local hipfire subtle recoil and remote clear 3P fire posture.
        float weight = EffectiveIsOwner
            ? (ads > 0.35f || aimingNow ? 0f : 0.22f * (1f - ads))
            : (aimingNow ? 0.65f : 0.85f);
        fireLayerTargetWeight = weight;
        fireAnimationUntil = Time.time + Mathf.Clamp(shotInterval * 1.5f, 0.16f, 0.34f);
        if (weight <= 0.005f || Time.time < hitReactionUntil) return;
        animator.SetLayerWeight(1, Mathf.Max(animator.GetLayerWeight(1), weight));
        animator.CrossFadeInFixedTime(crouched ? CrouchFireState : FireState, 0.02f, 1, 0f);
    }

    public void PlayReloadAnimation(float duration, float elapsed = 0f)
    {
        if (animator.layerCount < 2 || isDead) return;
        bool crouched = crouch != null && crouch.IsCrouching;
        float clipLength = crouched ? crouchReloadClipLength : reloadClipLength;
        animator.SetLayerWeight(1, 1f);
        animator.SetFloat(crouched ? CrouchReloadSpeed : ReloadSpeed, clipLength / Mathf.Max(0.1f, duration));
        float clipOffset = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, duration)) * clipLength;
        animator.CrossFadeInFixedTime(crouched ? CrouchReloadState : ReloadState, Mathf.Min(0.1f, duration * 0.1f), 1, clipOffset);
    }

    public void PlayEquipAnimation(float duration)
    {
        if (animator.layerCount < 2 || isDead) return;
        animator.SetLayerWeight(1, 1f);
        animator.SetFloat(EquipSpeed, equipClipLength / Mathf.Max(0.1f, duration));
        animator.CrossFadeInFixedTime(EquipState, Mathf.Min(0.1f, duration * 0.1f), 1, 0f);
    }

    public void CancelActionAnimation()
    {
        hitReactionUntil = 0f;
        fireAnimationUntil = 0f;
        fireLayerTargetWeight = 0f;
        if (animator == null || animator.layerCount < 2) return;
        animator.SetLayerWeight(1, 0f);
        animator.Play(EmptyState, 1, 0f);
    }

    public void AddShotRecoil(PvpWeaponDefinition definition)
    {
        if (!EffectiveIsOwner || definition == null || isDead) return;
        float recoilScale = WeaponLoadoutRules.EffectiveRecoilMultiplier(combat != null ? combat.ActiveMuzzleId : (byte)0);
        // The reference feeds these named fields into look X/Y respectively; keep its actual behavior.
        yaw += definition.verticalRecoil * 1.005f * recoilScale;
        pitch = Mathf.Clamp(pitch - definition.horizontalRecoil * 1.005f * recoilScale, -80f, 80f);
        cameraKick += new Vector3(-3f, 0, 1f + Random.Range(-5f, 5f));
        cameraRecoilWeight = definition.cameraRecoil * recoilScale;
        cameraSpring = 0.35f; cameraSpringVelocity = springElapsed = 0;
        if (shotShakes.Count == 32) shotShakes.RemoveAt(0);
        shotShakes.Add(new ShotShake { seed = Random.Range(0f, 100f), amount = definition.cameraShakeAmount * recoilScale,
            roughness = definition.cameraShakeRoughness, duration = definition.cameraShakeDuration });
    }

    private void ApplyBodyLeanIK(float lean)
    {
        if (Mathf.Abs(lean) > 0.001f)
        {
            ApplyBoneTilt(HumanBodyBones.Spine, -lean * _leanBodyAngle * 0.45f);
            ApplyBoneTilt(HumanBodyBones.Chest, -lean * _leanBodyAngle * 0.55f);
        }
        if (!EffectiveIsOwner && remoteHitFlinchAngles.sqrMagnitude > 0.01f)
        {
            ApplyBoneLocalJolt(HumanBodyBones.Spine, remoteHitFlinchAngles * 0.45f);
            ApplyBoneLocalJolt(HumanBodyBones.Chest, remoteHitFlinchAngles * 0.55f);
        }
    }

    private void ApplyBoneLocalJolt(HumanBodyBones boneId, Vector3 worldRelativeAngles)
    {
        Transform bone = animator.GetBoneTransform(boneId);
        if (bone == null || bone.parent == null) return;
        Vector3 rightAxis = bone.parent.InverseTransformDirection(transform.right);
        Vector3 upAxis = bone.parent.InverseTransformDirection(transform.up);
        Vector3 fwdAxis = bone.parent.InverseTransformDirection(transform.forward);
        Quaternion jolt = Quaternion.AngleAxis(worldRelativeAngles.x, rightAxis.normalized) *
                          Quaternion.AngleAxis(worldRelativeAngles.y, upAxis.normalized) *
                          Quaternion.AngleAxis(worldRelativeAngles.z, fwdAxis.normalized);
        animator.SetBoneLocalRotation(boneId, jolt * bone.localRotation);
    }

    private void ApplyBoneTilt(HumanBodyBones boneId, float angleDegrees)
    {
        Transform bone = animator.GetBoneTransform(boneId);
        if (bone == null || bone.parent == null) return;
        Vector3 localForward = bone.parent.InverseTransformDirection(transform.forward);
        if (localForward.sqrMagnitude < 0.0001f) return;
        Quaternion tilt = Quaternion.AngleAxis(angleDegrees, localForward.normalized);
        animator.SetBoneLocalRotation(boneId, tilt * bone.localRotation);
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (!IsSpawned || layerIndex != handsIkLayer || !animator.isHuman) return;
        if (isDead || rig == null || rig.RightGrip == null)
        {
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            animator.SetLookAtWeight(0f);
            return;
        }
        animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
        animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
        animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);

        ApplyBodyLeanIK(EffectiveLean);

        Quaternion rotation = AimRotation;
        float pitchUpFactor = Mathf.InverseLerp(-18f, -65f, EffectiveIsOwner ? pitch - viewRecoil.y : remotePitch);
        Vector3 effectiveHip = _hipPosition + new Vector3(0.06f, -0.11f, 0.11f) * (pitchUpFactor * (1f - ads));
        if (!EffectiveIsOwner)
            effectiveHip += remoteHitMountOffset;
        mount.SetPositionAndRotation(EyePosition + rotation * effectiveHip, rotation);
        if (rig.Sight != null && ads > 0f)
        {
            Vector3 desiredSight = EyePosition + rotation * new Vector3(0, 0, Mathf.Max(_aimEyeRelief, rig.SightEyeRelief));
            // Align the neutral sight including deterministic ADS leveling and lean cant around proceduralPivot, while still preserving recoil kick and sway.
            var model = rig.ActiveModel;
            Vector3 pivot = model.proceduralPivot;
            Vector3 sightInModel = model.transform.InverseTransformPoint(rig.Sight.position);
            Quaternion neutralLeanRotation = Quaternion.Euler(model.neutralEuler + model.aimEuler * ads) * Quaternion.Euler(0f, 0f, rig.CurrentLeanRoll);
            Vector3 neutralSight = mount.TransformPoint(model.neutralPosition + rig.CurrentLeanPosition + pivot + neutralLeanRotation * (sightInModel - pivot));
            mount.position += (desiredSight - neutralSight) * ads;
        }
        rig.ConstrainAimPresentation(EyePosition, rotation, 0.035f);
        // Tuck elbows naturally downward and slightly inward so sleeves/forearms frame slimly like Test-FPS without crossing the camera.
        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0.85f);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, EyePosition + rotation * new Vector3(0.36f, -0.46f, -0.02f));
        // The gun drives both hand targets on this same skeleton, including the reload hand path.
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKPosition(AvatarIKGoal.RightHand, rig.RightGrip.position);
        animator.SetIKRotation(AvatarIKGoal.RightHand, rig.RightGrip.rotation * Quaternion.Euler(_rightHandRotationOffset));
        if (rig.LeftGrip != null)
        {
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0.85f);
            animator.SetIKHintPosition(AvatarIKHint.LeftElbow, EyePosition + rotation * new Vector3(-0.22f, -0.56f, 0.06f));
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 1f);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, rig.LeftGrip.position);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, rig.LeftGrip.rotation * Quaternion.Euler(_leftHandRotationOffset));
        }
        else
        {
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
        }
        float lookWeight = !EffectiveIsOwner && Time.time < hitReactionUntil ? 0.12f : 0.5f;
        animator.SetLookAtWeight(lookWeight, 0.35f, 0.7f, 0f, 0.6f);
        animator.SetLookAtPosition(EyePosition + rotation * Vector3.forward * 10f);
    }

    private void LateUpdate()
    {
        if (!EffectiveIsOwner || viewCamera == null || !IsSpawned || rig == null) return;
        if (isDead)
        {
            UpdateDeathCamera();
            return;
        }
        Vector3 shake = Vector3.zero;
        for (int i = shotShakes.Count - 1; i >= 0; i--)
        {
            // The reference samples a shake once for position and once for rotation each frame.
            var entry = shotShakes[i]; entry.age += Time.deltaTime * 2f;
            if (entry.age >= entry.duration + 0.1f) { shotShakes.RemoveAt(i); continue; }
            float fade = entry.age < entry.duration ? entry.age / Mathf.Max(0.001f, entry.duration) : 1f - (entry.age - entry.duration) / 0.1f;
            entry.seed += Time.deltaTime * 2f * entry.roughness * 5f * (entry.age < entry.duration ? 1f : fade);
            float tick = entry.seed;
            shake += new Vector3(Mathf.PerlinNoise(tick, 0) - 0.5f, Mathf.PerlinNoise(0, tick) - 0.5f,
                Mathf.PerlinNoise(tick, tick) - 0.5f) * (entry.amount * fade * 5f);
            shotShakes[i] = entry;
        }
        shake.z += smoothCameraKick.z * cameraRecoilWeight;

        // Demo Breath + Jump + Land camera procedural offsets
        float breathWeight = Mathf.Lerp(0.7f, 0.2f, ads);
        Vector3 breathRot = new Vector3(
            Mathf.Sin(breathElapsed * 0.4f) * 0.35f,
            Mathf.Sin(breathElapsed * 0.8f) * 0.14f,
            0f) * breathWeight;
        float jumpBounce = Mathf.Sin(jumpSpringTime) * jumpSpring * jumpSpring;
        float landBounce = Mathf.Sin(landSpringTime) * landSpring * landSpring;
        Vector3 motionRot = new Vector3(-jumpBounce * 1.4f + landBounce * 6.5f, 0f, 0f);
        Vector3 motionPos = Vector3.up * (smoothLandKickY * 0.65f + jumpBounce * 0.035f - landBounce * 0.09f);

        viewCamera.transform.SetPositionAndRotation(
            EyePosition + motionPos,
            AimRotation * Quaternion.Euler(shake + breathRot + motionRot + hitCameraFlinch));
        var sight = rig.ActiveDefinition != null ? rig.ActiveDefinition.GetSight(rig.ActiveSightId) : null;
        float target = Mathf.Lerp(_fieldOfView, sight != null ? sight.fieldOfView : 55f, ads);
        viewCamera.fieldOfView = Mathf.SmoothDamp(viewCamera.fieldOfView, target, ref cameraFovVelocity, 0.12f);
    }

    private void UpdateDeathCamera()
    {
        Transform hips = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
        Vector3 pivot = hips != null ? hips.position : transform.position + Vector3.up * 0.6f;
        pivot.y = Mathf.Max(pivot.y, transform.position.y + 0.35f) + 0.25f;
        Quaternion flatYaw = Quaternion.Euler(0f, yaw, 0f);
        Vector3 desiredOffset = flatYaw * new Vector3(_deathCameraShoulderOffset, _deathCameraHeight, -_deathCameraDistance);
        float maxDist = desiredOffset.magnitude;
        Vector3 dir = maxDist > 0.001f ? desiredOffset / maxDist : -transform.forward;
        const float radius = 0.2f;
        int count = Physics.SphereCastNonAlloc(pivot, radius, dir, probeHits, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float safeDist = maxDist;
        for (int i = 0; i < count; i++)
        {
            var col = probeHits[i].collider;
            if (col == null || col.transform == transform || col.transform.IsChildOf(transform)) continue;
            if (probeHits[i].distance < safeDist) safeDist = Mathf.Max(0.45f, probeHits[i].distance - 0.1f);
        }
        Vector3 targetPos = pivot + dir * safeDist;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(deathElapsed / 0.45f));
        Vector3 camPos = Vector3.Lerp(deathStartCamPos, targetPos, t);
        viewCamera.transform.position = camPos;
        Vector3 lookDir = pivot - camPos;
        if (lookDir.sqrMagnitude > 0.0001f) viewCamera.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
        viewCamera.fieldOfView = Mathf.SmoothDamp(viewCamera.fieldOfView, _fieldOfView, ref cameraFovVelocity, 0.15f);
    }

    private void CacheActionClipLengths()
    {
        if (animator.runtimeAnimatorController == null) return;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip.name == "Reload") reloadClipLength = clip.length;
            else if (clip.name == "CrouchReload") crouchReloadClipLength = clip.length;
            else if (clip.name == "Equip") equipClipLength = clip.length;
            else if (clip.name == "HitUpper") hitUpperClipLength = clip.length;
            else if (clip.name == "HitLow") hitLowClipLength = clip.length;
        }
    }

    private void SetupMovementAudio(PlayerController settings)
    {
        movementAudioSettings = settings;
        if (settings == null) return;
        if (walkingSource == null) walkingSource = CreateMovementAudioSource(true);
        if (runningSource == null) runningSource = CreateMovementAudioSource(true);
        if (movementOneShotSource == null) movementOneShotSource = CreateMovementAudioSource(false);
        ResetMovementAudio();
    }

    private AudioSource CreateMovementAudioSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.volume = 0f;
        return source;
    }

    private void UpdateMovementAudio(float dt)
    {
        if (movementAudioSettings == null) return;
        Vector3 horizontal = controller.velocity;
        horizontal.y = 0f;
        bool movingOnGround = grounded && horizontal.sqrMagnitude > 0.04f;
        UpdateMovementLoop(walkingSource, movementAudioSettings.walkingLoopSound,
            movingOnGround && !sprinting ? movementAudioSettings.walkingVolume : 0f, crouch.IsCrouching ? 0.85f : 1f, dt);
        UpdateMovementLoop(runningSource, movementAudioSettings.runningLoopSound,
            movingOnGround && sprinting ? movementAudioSettings.runningVolume : 0f, 1.03f, dt);

        if (!grounded)
        {
            if (audioWasGrounded) airborneTime = lowestVerticalSpeed = 0f;
            airborneTime += dt;
            lowestVerticalSpeed = Mathf.Min(lowestVerticalSpeed, verticalSpeed);
        }
        else if (!audioWasGrounded)
        {
            if (airborneTime >= movementAudioSettings.minimumLandingAirTime)
            {
                float impact = Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(2f, 10f, -lowestVerticalSpeed));
                PlayMovementOneShot(movementAudioSettings.landingSound,
                    movementAudioSettings.landingVolume * impact, Random.Range(0.96f, 1.02f));
            }
            airborneTime = lowestVerticalSpeed = 0f;
        }
        audioWasGrounded = grounded;
    }

    private void UpdateMovementLoop(AudioSource source, AudioClip clip, float volume, float pitchMultiplier, float dt)
    {
        if (source == null) return;
        if (clip == null) volume = 0f;
        else if (source.clip != clip)
        {
            source.Stop();
            source.clip = clip;
            source.volume = 0f;
        }
        source.pitch = pitchMultiplier;
        source.volume = Mathf.MoveTowards(source.volume, volume, movementAudioSettings.movementLoopFadeSpeed * dt);
        if (volume > 0f && clip != null && !source.isPlaying) source.Play();
        else if (volume <= 0f && source.volume <= 0.0001f && source.isPlaying) source.Stop();
    }

    private void PlayMovementOneShot(AudioClip clip, float volume, float pitchMultiplier)
    {
        if (clip == null || movementOneShotSource == null || volume <= 0f) return;
        movementOneShotSource.volume = 1f;
        movementOneShotSource.pitch = pitchMultiplier;
        movementOneShotSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    private void ResetMovementAudio()
    {
        StopMovementAudio();
        audioWasGrounded = controller != null && controller.enabled && controller.isGrounded;
        airborneTime = lowestVerticalSpeed = 0f;
    }

    private void StopMovementAudio()
    {
        if (walkingSource != null) { walkingSource.Stop(); walkingSource.volume = 0f; }
        if (runningSource != null) { runningSource.Stop(); runningSource.volume = 0f; }
        if (movementOneShotSource != null) movementOneShotSource.Stop();
    }

    private void ReleaseLocalControl()
    {
        StopMovementAudio();
        if (configuredInput != null) { configuredInput.Dispose(); configuredInput = null; }
        if (input != null) { input.Disable(); input.Dispose(); input = null; }
        if (!ownsLocalView) return;
        ownsLocalView = false;
        // 被新实例接管的相机不能再由已销毁的旧玩家恢复。
        if (localCameraOwner != this) return;
        localCameraOwner = null;
        if (viewCamera != null)
        {
            viewCamera.nearClipPlane = originalNearClip;
            viewCamera.fieldOfView = originalFov;
            viewCamera.transform.SetPositionAndRotation(originalCameraPosition, originalCameraRotation);
        }
        if (cameraBrain != null) cameraBrain.enabled = originalBrainEnabled;
        if (crosshair != null) crosshair.SetActive(originalCrosshairActive);
        if (crosshairPoint != null) crosshairPoint.SetActive(originalCrosshairPointActive);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
