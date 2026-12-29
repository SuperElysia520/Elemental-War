using UnityEngine;

/// <summary>全身骨骼 OnAnimatorIK 求解参数包（Data 快照），避免长参数列表。</summary>
public readonly struct PvpBodyIkContext
{
    public Transform Root { get; }
    public Transform Mount { get; }
    public PvpWeaponRig Rig { get; }
    public Vector3 EyePosition { get; }
    public Quaternion AimRotation { get; }
    public Vector3 HipPosition { get; }
    public Vector3 RightHandEuler { get; }
    public Vector3 LeftHandEuler { get; }
    public float AimEyeRelief { get; }
    public float LeanBodyAngle { get; }
    public float EffectiveLean { get; }
    public float ActivePitch { get; }
    public float Ads { get; }
    public bool IsLocalOwner { get; }
    public bool IsDead { get; }

    public PvpBodyIkContext(
        Transform root, Transform mount, PvpWeaponRig rig, Vector3 eyePosition, Quaternion aimRotation,
        Vector3 hipPosition, Vector3 rightHandEuler, Vector3 leftHandEuler, float aimEyeRelief,
        float leanBodyAngle, float effectiveLean, float activePitch, float ads, bool isLocalOwner, bool isDead)
    {
        Root = root; Mount = mount; Rig = rig; EyePosition = eyePosition; AimRotation = aimRotation;
        HipPosition = hipPosition; RightHandEuler = rightHandEuler; LeftHandEuler = leftHandEuler;
        AimEyeRelief = aimEyeRelief; LeanBodyAngle = leanBodyAngle; EffectiveLean = effectiveLean;
        ActivePitch = activePitch; Ads = ads; IsLocalOwner = isLocalOwner; IsDead = isDead;
    }
}

/// <summary>全身胶囊体地面法线、脚底离地高度、侧倾防穿墙检测与网络脏状态节流辅助器。</summary>
internal sealed class PvpBodyPhysicsAndSyncHelper
{
    internal readonly RaycastHit[] HitBuffer = new RaycastHit[16];
    private Vector2 _lastSentMove;
    private float _lastSentPitch = float.NaN, _lastSentYawRecoil = float.NaN, _nextSyncTime;
    private byte _lastSentPose = 255;

    public void ResetSync()
    {
        _lastSentPose = 255; _lastSentMove = Vector2.zero;
        _lastSentPitch = _lastSentYawRecoil = float.NaN; _nextSyncTime = 0f;
    }

    public bool ProbeGround(Transform root, float controllerHeight, out Vector3 normal, out float slopeAngle)
    {
        normal = Vector3.up; slopeAngle = 0f;
        int count = Physics.RaycastNonAlloc(root.position + Vector3.up * 0.15f, Vector3.down, HitBuffer, controllerHeight * 0.5f + 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            Collider col = HitBuffer[i].collider;
            if (col == null || col.transform == root || col.transform.IsChildOf(root) || HitBuffer[i].distance >= nearest) continue;
            nearest = HitBuffer[i].distance; normal = HitBuffer[i].normal; found = true;
        }
        if (found) slopeAngle = Vector3.Angle(Vector3.up, normal);
        return found;
    }

    public bool ProbeGroundBelow(Transform root, float belowFeet)
    {
        int count = Physics.RaycastNonAlloc(root.position + Vector3.up * 0.25f, Vector3.down, HitBuffer, 0.25f + Mathf.Max(0.02f, belowFeet), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider col = HitBuffer[i].collider;
            if (col != null && col.transform != root && !col.transform.IsChildOf(root)) return true;
        }
        return false;
    }

    public float ComputeLeanClearance(Transform root, Vector3 baseEyePos, float leanOffset, int direction)
    {
        if (direction == 0 || leanOffset <= 0.001f) return 0f;
        float maxDist = leanOffset + 0.08f, nearest = maxDist;
        int count = Physics.SphereCastNonAlloc(baseEyePos, 0.18f, root.right * Mathf.Sign(direction), HitBuffer, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider col = HitBuffer[i].collider;
            if (col != null && col.transform != root && !col.transform.IsChildOf(root) && HitBuffer[i].distance < nearest)
                nearest = HitBuffer[i].distance;
        }
        return Mathf.Clamp01((nearest - 0.08f) / leanOffset);
    }

    public void EvaluatePublish(bool force, byte pose, Vector2 move, float pitch, float yawRecoil, float unscaledTime,
        out bool sendPose, out bool sendMove, out bool sendPitch, out bool sendYaw)
    {
        sendPose = force || pose != _lastSentPose;
        if (sendPose) _lastSentPose = pose;
        bool movingChanged = (move.sqrMagnitude > 0.001f) != (_lastSentMove.sqrMagnitude > 0.001f);
        sendMove = force || movingChanged || (move - _lastSentMove).sqrMagnitude >= 0.015f;
        sendPitch = sendYaw = false;
        if (force || sendPose || unscaledTime >= _nextSyncTime)
        {
            sendPitch = force || float.IsNaN(_lastSentPitch) || Mathf.Abs(pitch - _lastSentPitch) >= 0.15f;
            sendYaw = force || float.IsNaN(_lastSentYawRecoil) || Mathf.Abs(yawRecoil - _lastSentYawRecoil) >= 0.15f;
            if (sendPitch) _lastSentPitch = pitch;
            if (sendYaw) _lastSentYawRecoil = yawRecoil;
            if (!sendMove && (move - _lastSentMove).sqrMagnitude > 0.0001f) sendMove = true;
            _nextSyncTime = unscaledTime + (1f / 30f);
        }
        if (sendMove) _lastSentMove = move;
    }
}

/// <summary>全身控制器运行期逐帧协调器：串联运动逻辑、输入采样、相机弹簧、贴墙收枪、动画 IK 与步伐声效。</summary>
internal sealed class PvpFullBodyRuntimeCoordinator
{
    private const float WALL_TUCK_CANCEL_ADS_THRESHOLD = 0.12f;

    internal readonly PvpLocomotionLogic Locomotion = new PvpLocomotionLogic();
    internal readonly PvpRemoteAvatarMotionLogic RemoteMotion = new PvpRemoteAvatarMotionLogic();
    internal readonly PvpLocalInputSampler Input = new PvpLocalInputSampler();
    internal readonly PvpFirstPersonCameraRig CameraRig = new PvpFirstPersonCameraRig();
    internal readonly PvpFullBodyIkAndAnimView AnimView = new PvpFullBodyIkAndAnimView();
    internal readonly PvpMovementAudioPlayer Audio = new PvpMovementAudioPlayer();
    internal readonly PvpBodyPhysicsAndSyncHelper Probe = new PvpBodyPhysicsAndSyncHelper();

    internal Animator Animator;
    internal CharacterController Controller;
    internal PvpLoadoutCombat Combat;
    internal PvpPlayerCombat Health;
    internal PvpWeaponRig Rig;
    internal RifleGirlAppearance Appearance;
    internal Transform Mount;
    internal Vector2 Move, Look;
    internal float Yaw, Pitch, Ads, CrouchMoveBlend, CrouchMoveVel, DefaultStepOffset;
    internal bool ControlsEnabled = true, IsDead, WantsFire, Sprinting, Aiming, LaserOff;
    internal bool ValidationAiming;

    public void InitializeComponents(GameObject host, float crouchHeightRatio, float crouchSmoothTime)
    {
        host.TryGetComponent(out Animator);
        host.TryGetComponent(out Controller);
        host.TryGetComponent(out Rig);
        host.TryGetComponent(out Combat);
        host.TryGetComponent(out Health);
        Appearance = host.GetComponentInChildren<RifleGirlAppearance>(true);
        DefaultStepOffset = Controller.stepOffset;
        Input.InitializeCrouch(Controller, Controller.height * crouchHeightRatio, crouchSmoothTime);
        AnimView.Initialize(Animator);
        Mount = new GameObject("FullBodyWeaponMount").transform;
        Mount.SetParent(host.transform, false);
    }

    public void SpawnSetup(PvpFullBodyController owner, bool localOwner, byte netPose, Vector2 netMove, float netPitch, float netYawRecoil)
    {
        bool startGrounded = localOwner
            ? (Controller.enabled && (Controller.isGrounded || Probe.ProbeGroundBelow(owner.transform, 0.15f)))
            : owner.IsGrounded;
        Locomotion.Reset(startGrounded, true);
        RemoteMotion.Reset(owner.transform.position, startGrounded, netPitch, netYawRecoil, PvpLocomotionLogic.DecodeLean(netPose));
        Probe.ResetSync();
        owner.TryGetComponent(out PvpCharacterProfile profile);
        Rig.Configure(profile != null ? profile.Loadout.Value : PvpLoadoutData.Default, Mount);
        Rig.SetLocalOwner(localOwner);
        Rig.SetFirstPersonOverlay(localOwner && !IsDead);
        if (localOwner)
        {
            Input.SetupLocalInput();
            Yaw = owner.transform.eulerAngles.y;
            CameraRig.AcquireLocalCamera(owner.FieldOfView);
            CameraRig.SetFirstPersonOverlayActive(!IsDead);
            PvpMovementAudioConfig audioCfg = owner.MovementAudioConfig;
            Audio.Setup(owner.gameObject, Controller, in audioCfg);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else { Move = netMove; Aiming = owner.IsAiming; Sprinting = owner.IsSprinting; }
        if (profile != null) profile.ApplyAppearance();
        if (profile == null || !localOwner) EnsureAppearance(owner)?.SetLocalFirstPerson(localOwner && !IsDead);
    }

    public void SetControlEnabled(bool isEnabled)
    {
        ControlsEnabled = isEnabled;
        if (isEnabled) return;
        Locomotion.Reset(Locomotion.IsGrounded, false);
        Move = Look = Vector2.zero; Aiming = Sprinting = false;
        Input.ResetInputs(false); Combat?.CancelLocalInput(); AnimView.CancelActionAnimation(); Audio.Reset(Controller);
    }

    public void SetDeadState(PvpFullBodyController owner, bool dead, bool fallForward, bool localOwner)
    {
        if (dead == IsDead) return;
        IsDead = dead;
        if (!dead) { AnimView.SetDeadState(false, false); ApplyLocalFirstPersonPresentation(owner, localOwner, true); return; }
        CameraRig.BeginDeathCamera(owner.EyePosition);
        Locomotion.Reset(Locomotion.IsGrounded, true); RemoteMotion.ClearLean();
        Move = Look = Vector2.zero; Aiming = Sprinting = false; Ads = 0f;
        Input.ResetInputs(false); Audio.Reset(Controller);
        ApplyLocalFirstPersonPresentation(owner, localOwner, false);
        AnimView.SetDeadState(true, fallForward);
    }

    private void ApplyLocalFirstPersonPresentation(PvpFullBodyController owner, bool isLocalOwner, bool isFirstPerson)
    {
        if (!isLocalOwner) return;
        CameraRig.SetFirstPersonOverlayActive(isFirstPerson);
        Rig?.SetFirstPersonOverlay(isFirstPerson);
        EnsureAppearance(owner)?.SetLocalFirstPerson(isFirstPerson);
    }

    public void ResetView(Transform root, Quaternion rotation)
    {
        Yaw = rotation.eulerAngles.y; Pitch = Ads = CrouchMoveBlend = CrouchMoveVel = 0f;
        Move = Look = Vector2.zero; Sprinting = Aiming = LaserOff = false;
        Locomotion.Reset(true, true); RemoteMotion.Reset(root.position, true, 0f, 0f, 0f);
        CameraRig.ResetState(); AnimView.ResetState(); Audio.Reset(Controller); Input.ResetInputs(true);
        root.rotation = Quaternion.Euler(0f, Yaw, 0f);
    }

    public void StepLocalOwner(PvpFullBodyController owner, in PvpLocomotionConfig cfg, float sensitivity, float deltaTime)
    {
        Input.ToggleEscapeCursorLock();
        bool active = ControlsEnabled && !InMatchOverlayRegistry.IsOverlayOpen &&
                      !InMatchOverlayRegistry.IsChatInputOpen && Cursor.lockState == CursorLockMode.Locked;
        float fovScale = CameraRig.ViewCamera != null ? Mathf.Clamp(CameraRig.ViewCamera.fieldOfView / Mathf.Max(1f, owner.FieldOfView), 0.15f, 1f) : 1f;
        Input.SampleStanceAndLook(active, Combat.IsReloading || Combat.IsSwitching, sensitivity, fovScale, Ads, deltaTime, !ControlsEnabled && ValidationAiming, ref Yaw, ref Pitch, out Move, out Look, out Aiming, out WantsFire, out Sprinting, out int leanDir);
        owner.transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
        StepOwnerKinematics(owner, in cfg, active, leanDir, deltaTime);

        Ray aimRay = new Ray(owner.EyePosition, owner.AimRotation * Vector3.forward);
        Rig.SampleWallAvoidance(aimRay, owner.transform, deltaTime);
        if (Rig.IsWallBlocked || Rig.WallTuckProgress > WALL_TUCK_CANCEL_ADS_THRESHOLD)
            Aiming = false;
        Input.DispatchWeaponCommands(active, Aiming, WantsFire, Sprinting, Combat, Rig, aimRay.direction, ref LaserOff);
    }

    public void StepRemoteAvatar(PvpFullBodyController owner, byte netPose, Vector2 netMove, float netPitch, float netYaw, float deltaTime)
    {
        Aiming = (netPose & 1) != 0; Look = Vector2.zero;
        bool remoteCrouch = (netPose & 8) != 0;
        Input.TickRemoteCrouch(remoteCrouch, deltaTime);
        float refSpeed = ResolveStanceSpeed(owner, (netPose & 2) != 0, remoteCrouch);
        if (Rig.ActiveDefinition != null && Aiming) refSpeed *= Mathf.Max(0.2f, Rig.ActiveDefinition.aimMovementMultiplier);
        Move = RemoteMotion.StepRemote(owner.transform.position, owner.transform.rotation, netPose, netMove, netPitch, netYaw, owner.WalkSpeed, refSpeed, Probe.ProbeGroundBelow(owner.transform, 0.10f), Probe.ProbeGroundBelow(owner.transform, 0.22f), deltaTime, Time.unscaledTime, out Sprinting, out bool jumped, out float landImpact);
        Rig.SampleWallAvoidance(new Ray(owner.EyePosition, owner.AimRotation * Vector3.forward), owner.transform, deltaTime);
        if (Rig.IsWallBlocked || Rig.WallTuckProgress > WALL_TUCK_CANCEL_ADS_THRESHOLD)
            Aiming = false;
        if (jumped) Rig?.PlayJump();
        if (landImpact > 0f) Rig?.PlayLand(landImpact);
    }

    public void TickSharedPresentation(PvpFullBodyController owner, bool localOwner, float sensitivity, float deltaTime)
    {
        bool grounded = localOwner ? Locomotion.IsGrounded : RemoteMotion.IsGrounded;
        Ads = Mathf.MoveTowards(Ads, Aiming ? 1f : 0f, deltaTime / Mathf.Max(0.04f, WeaponLoadoutRules.EffectiveAimDuration(Rig.ActiveDefinition, Combat.ActiveMuzzleId)));
        CrouchMoveBlend = Mathf.SmoothDamp(CrouchMoveBlend, Input.IsCrouching && Move.sqrMagnitude > 0.01f ? 1f : 0f, ref CrouchMoveVel, 0.1f, Mathf.Infinity, deltaTime);
        CameraRig.TickFrame(deltaTime);
        AnimView.AnimateBody(deltaTime, grounded, Input.IsCrouching, Aiming, Sprinting, ControlsEnabled && (Combat.IsReloading || Combat.IsSwitching), localOwner, Move);
        float stanceSpeed = ResolveStanceSpeed(owner, Sprinting, Input.IsCrouching);
        float presentSpeed = localOwner ? Locomotion.HorizontalSpeed : Move.magnitude * stanceSpeed;
        Rig.TickPresentation(deltaTime, Ads, Look * sensitivity, presentSpeed, Sprinting, grounded, owner.EffectiveLean, Input.CrouchFraction);
        bool isLaserActive = owner.IsLaserEnabled && !IsDead;
        if (localOwner) Rig.ScheduleLocalLaser(isLaserActive, CameraRig.ViewCamera, owner.transform);
        else Rig.TickLaser(isLaserActive, owner.transform);
    }

    private void StepOwnerKinematics(PvpFullBodyController owner, in PvpLocomotionConfig cfg, bool active, int desiredLeanDir, float deltaTime)
    {
        bool ctrlGrounded = Controller.enabled && Controller.isGrounded;
        Vector3 groundNormal = Vector3.up;
        float slopeAngle = 0f;
        bool hasGround = ctrlGrounded && Probe.ProbeGround(owner.transform, Controller.height, out groundNormal, out slopeAngle);
        float targetLean = desiredLeanDir * Probe.ComputeLeanClearance(owner.transform, owner.BaseEyePosition, owner.LeanPositionOffset, desiredLeanDir);
        PvpWeaponDefinition def = Rig.ActiveDefinition;
        PvpLocomotionStepInput stepIn = new PvpLocomotionStepInput(Move, owner.transform.forward, owner.transform.right, groundNormal, slopeAngle, Controller.slopeLimit, targetLean, def != null ? def.aimMovementMultiplier : 1f, def != null ? def.fireMovementMultiplier : 1f, deltaTime, ctrlGrounded, hasGround, Input.IsCrouching, Aiming, WantsFire, Sprinting, active && Controller.enabled && Input.JumpPressedThisFrame);
        Vector3 displacement = Locomotion.StepKinematics(in cfg, in stepIn, out bool onSlope, out bool jumped);
        if (jumped) { CameraRig.TriggerJump(); Rig?.PlayJump(); Audio.PlayJump(); }
        if (!ControlsEnabled || !Controller.enabled) { Audio.Reset(Controller); return; }
        Controller.stepOffset = (!Locomotion.IsGrounded || onSlope) ? 0f : Mathf.Min(DefaultStepOffset, Controller.height * 0.45f);
        CollisionFlags flags = Controller.Move(displacement);
        Locomotion.ApplyMoveOutcome(in cfg, (flags & CollisionFlags.Above) != 0, Controller.isGrounded, jumped, deltaTime, out float landImpact);
        if (landImpact > 0f) { float scale = Mathf.Clamp(landImpact, 0.35f, 1.25f); CameraRig.TriggerLand(scale); Rig?.PlayLand(scale); }
        Audio.Tick(Controller, Locomotion.IsGrounded, Sprinting, Input.IsCrouching, Locomotion.VerticalSpeed, deltaTime);
    }

    private static float ResolveStanceSpeed(PvpFullBodyController owner, bool sprinting, bool crouching)
    {
        if (sprinting) return owner.SprintSpeed;
        return crouching ? owner.CrouchSpeed : owner.WalkSpeed;
    }

    private RifleGirlAppearance EnsureAppearance(PvpFullBodyController owner) =>
        Appearance != null ? Appearance : (Appearance = owner.GetComponentInChildren<RifleGirlAppearance>(true));
}
