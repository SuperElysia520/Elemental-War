using FPS.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>远端网络角色运动融合解算器（Logic 层）：融合位移速度与网络意图，消除滑步、原地踏步与落地延迟。</summary>
public sealed class PvpRemoteAvatarMotionLogic
{
    private Vector3 _prevPosition, _observedVelocity;
    private float _pitch, _yawRecoil, _lean, _airTime, _lowestVerticalSpeed, _intentStartTime = -10f;
    private bool _hasPrevPosition, _wasGrounded = true, _earlyLanded, _hadMoveIntent;

    public float Pitch => _pitch;
    public float YawRecoil => _yawRecoil;
    public float Lean => _lean;
    public bool IsGrounded { get; private set; } = true;

    /// <summary>出生或视角重置时对齐远端坐标、视角与着地初值，由宿主控制器调用。</summary>
    public void Reset(Vector3 position, bool grounded, float pitch, float yawRecoil, float lean)
    {
        _prevPosition = position; _observedVelocity = Vector3.zero;
        _hasPrevPosition = true; _wasGrounded = IsGrounded = grounded;
        _earlyLanded = _hadMoveIntent = false;
        _airTime = _lowestVerticalSpeed = 0f; _intentStartTime = -10f;
        _pitch = pitch; _yawRecoil = yawRecoil; _lean = lean;
    }

    /// <summary>仅清空远端侧倾缓存（如进入死亡态），由宿主控制器在死亡切换时调用。</summary>
    public void ClearLean() => _lean = 0f;

    /// <summary>响应网络姿态包变更以同步腾空提前落地标记，由宿主网络变量回调调用。</summary>
    public void OnNetworkPoseChanged(byte before, byte after)
    {
        if ((before & 4) != 0 && (after & 4) == 0)
        {
            _earlyLanded = false;
            if (_wasGrounded) _airTime = 0f;
        }
        else if ((after & 4) != 0) _earlyLanded = false;
    }

    /// <summary>响应网络移动意图变更以记录起步时间戳，由宿主网络变量回调调用。</summary>
    public void OnNetworkMoveChanged(Vector2 after, float unscaledTime)
    {
        bool hasIntent = after.sqrMagnitude > 0.005f;
        if (hasIntent && !_hadMoveIntent) _intentStartTime = unscaledTime;
        _hadMoveIntent = hasIntent;
    }

    /// <summary>每帧解算远端视角阻尼、局部移动混合与离地着地事件，由宿主控制器在远端分支调用。</summary>
    public Vector2 StepRemote(
        Vector3 currentPos, Quaternion currentRot, byte netPose, Vector2 netMove, float targetPitch, float targetYawRecoil,
        float walkSpeed, float refSpeed, bool groundNearFeet, bool groundWithinStep, float deltaTime, float unscaledTime,
        out bool sprinting, out bool jumped, out float landImpact)
    {
        float rotAlpha = 1f - Mathf.Exp(-24f * deltaTime);
        _pitch = Mathf.LerpAngle(_pitch, targetPitch, rotAlpha);
        _yawRecoil = Mathf.LerpAngle(_yawRecoil, targetYawRecoil, rotAlpha);
        _lean = Mathf.Lerp(_lean, PvpLocomotionLogic.DecodeLean(netPose), 1f - Mathf.Exp(-18f * deltaTime));
        sprinting = (netPose & 2) != 0;
        SampleObservedVelocity(currentPos, deltaTime);
        OnNetworkMoveChanged(netMove, unscaledTime);
        Vector2 fusedMove = FuseHorizontalMove(currentRot, netPose, netMove, walkSpeed, refSpeed, unscaledTime, ref sprinting);
        StepRemoteGrounding((netPose & 4) != 0, groundNearFeet, groundWithinStep, deltaTime, out jumped, out landImpact);
        return fusedMove;
    }

    private void SampleObservedVelocity(Vector3 currentPos, float deltaTime)
    {
        if (!_hasPrevPosition) { _prevPosition = currentPos; _observedVelocity = Vector3.zero; _hasPrevPosition = true; return; }
        Vector3 delta = currentPos - _prevPosition;
        _prevPosition = currentPos;
        if (delta.sqrMagnitude > 16f) { _observedVelocity = Vector3.zero; _airTime = _lowestVerticalSpeed = 0f; return; }
        Vector3 instantVel = delta / Mathf.Max(0.001f, deltaTime);
        float horizAlpha = 1f - Mathf.Exp(-24f * deltaTime);
        _observedVelocity.x = Mathf.Lerp(_observedVelocity.x, instantVel.x, horizAlpha);
        _observedVelocity.z = Mathf.Lerp(_observedVelocity.z, instantVel.z, horizAlpha);
        _observedVelocity.y = Mathf.Lerp(_observedVelocity.y, instantVel.y, 1f - Mathf.Exp(-30f * deltaTime));
    }

    private Vector2 FuseHorizontalMove(Quaternion rot, byte netPose, Vector2 netMove, float walkSpeed, float refSpeed, float unscaledTime, ref bool sprinting)
    {
        Vector3 localHoriz = Quaternion.Inverse(rot) * new Vector3(_observedVelocity.x, 0f, _observedVelocity.z);
        Vector2 obsHoriz2D = new Vector2(localHoriz.x, localHoriz.z);
        Vector2 obsMove = Vector2.ClampMagnitude(obsHoriz2D / Mathf.Max(0.5f, refSpeed), 1f);
        if (obsMove.sqrMagnitude > 0.015f)
        {
            if ((netPose & 9) == 0 && obsHoriz2D.magnitude > walkSpeed * 1.35f) sprinting = true;
            return _hadMoveIntent ? Vector2.Lerp(obsMove, netMove, 0.35f) : obsMove;
        }
        return _hadMoveIntent && unscaledTime - _intentStartTime <= 0.12f ? netMove : Vector2.zero;
    }

    private void StepRemoteGrounding(bool netGrounded, bool groundNearFeet, bool groundWithinStep, float deltaTime, out bool jumped, out float landImpact)
    {
        jumped = false; landImpact = 0f;
        float vy = _observedVelocity.y;
        bool effectiveGrounded = netGrounded;
        if (netGrounded)
        {
            _earlyLanded = false;
            if (!groundWithinStep && (vy > 0.9f || vy < -1.6f)) effectiveGrounded = false;
        }
        else
        {
            if (!groundNearFeet || vy > 0.4f) _earlyLanded = false;
            else if (_airTime >= 0.12f || _lowestVerticalSpeed < -0.5f) _earlyLanded = true;
            if (_earlyLanded) effectiveGrounded = true;
        }
        if (!effectiveGrounded)
        {
            if (_wasGrounded) { _airTime = _lowestVerticalSpeed = 0f; jumped = true; }
            _airTime += deltaTime;
            _lowestVerticalSpeed = Mathf.Min(_lowestVerticalSpeed, vy);
        }
        else if (!_wasGrounded)
        {
            if (_airTime >= 0.08f) landImpact = Mathf.InverseLerp(2f, 12f, -_lowestVerticalSpeed);
            _airTime = _lowestVerticalSpeed = 0f;
        }
        IsGrounded = _wasGrounded = effectiveGrounded;
    }
}

/// <summary>本地玩家新输入系统采样与姿态/武器指令分发器，隔离 InputSystem 键鼠细节。</summary>
internal sealed class PvpLocalInputSampler
{
    private MyInputSystem _input;
    private SettingsPlayerInput _configuredInput;
    private SettingsCrouch _crouch;

    public bool HasInput => _input != null;
    public bool IsCrouching => _crouch != null && _crouch.IsCrouching;
    public float CrouchFraction => _crouch != null ? _crouch.CrouchFraction : 0f;
    public bool JumpPressedThisFrame => _input != null && _input.Player.IsJumping.WasPressedThisFrame();

    public void InitializeCrouch(CharacterController controller, float crouchHeight, float smoothTime) =>
        _crouch = new SettingsCrouch(controller, crouchHeight, smoothTime);

    public void SetupLocalInput()
    {
        _input = new MyInputSystem();
        _configuredInput = new SettingsPlayerInput(_input);
        _input.Enable();
        _configuredInput.Enable();
    }

    public void SetEnabled(bool shouldEnable)
    {
        if (_input == null) return;
        if (shouldEnable) { _input.Enable(); _configuredInput?.Enable(); return; }
        _input.Disable();
        _configuredInput?.Disable();
    }

    public void ResetInputs(bool resetCrouchPose)
    {
        _configuredInput?.Reset();
        if (resetCrouchPose) _crouch?.Apply(false, false);
    }

    public void TickRemoteCrouch(bool remoteCrouching, float deltaTime) => _crouch?.Tick(remoteCrouching, deltaTime, false);

    public void Dispose()
    {
        if (_configuredInput != null) { _configuredInput.Dispose(); _configuredInput = null; }
        if (_input != null) { _input.Disable(); _input.Dispose(); _input = null; }
    }

    public void ToggleEscapeCursorLock()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        bool lockMouse = Cursor.lockState != CursorLockMode.Locked;
        Cursor.lockState = lockMouse ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !lockMouse;
    }

    public void SampleStanceAndLook(
        bool active, bool combatBusy, float sensitivity, float fovScale, float ads, float deltaTime,
        bool valAim, bool valCrouch, float valLean, bool controlsEnabled,
        ref float yaw, ref float pitch, out Vector2 move, out Vector2 look,
        out bool aiming, out bool wantsFire, out bool sprinting, out int desiredLeanDir)
    {
        _configuredInput.Tick(active);
        GameSettingsData settings = GameSettingsService.Current;
        look = active ? _input.Player.Look.ReadValue<Vector2>() : Vector2.zero;
        move = active ? Vector2.ClampMagnitude(_input.Player.Move.ReadValue<Vector2>(), 1f) : Vector2.zero;
        float sens = sensitivity * settings.sens * Mathf.Lerp(1f, settings.ads, ads) * fovScale;
        yaw += look.x * sens;
        pitch = Mathf.Clamp(pitch - look.y * sens, -80f, 80f);
        if (combatBusy) _configuredInput.CancelAim();
        aiming = active && _configuredInput.Aim && !combatBusy;
        wantsFire = active && _input.Player.Fire.IsPressed();
        bool desiredCrouch = active && _configuredInput.Crouch;
        desiredLeanDir = active ? _configuredInput.LeanDirection : 0;
        if (!controlsEnabled)
        {
            if (valAim) aiming = !combatBusy;
            if (valCrouch) desiredCrouch = true;
            if (Mathf.Abs(valLean) > 0.01f) desiredLeanDir = valLean > 0f ? 1 : -1;
        }
        if (active && _input.Player.IsSprint.WasPressedThisFrame() && move.y > 0.1f && !desiredCrouch && !aiming && !wantsFire)
        { _configuredInput.CancelLean(); desiredLeanDir = 0; }
        _crouch.Tick(desiredCrouch, deltaTime);
        sprinting = active && _configuredInput.Sprint && !_crouch.IsCrouching && move.y > 0.1f && !aiming && !wantsFire && !combatBusy && desiredLeanDir == 0;
        if (!sprinting) _configuredInput.CancelSprint();
    }

    public void DispatchWeaponCommands(bool active, bool aiming, bool wantsFire, bool sprinting, PvpLoadoutCombat combat, PvpWeaponRig rig, Vector3 aimForward, ref bool laserOff)
    {
        if (!active) { combat.CancelLocalInput(); return; }
        if (_input.Player.First.WasPressedThisFrame()) combat.RequestSlot(0);
        if (_input.Player.Second.WasPressedThisFrame()) combat.RequestSlot(1);
        if (Mouse.current != null && Mathf.Abs(Mouse.current.scroll.ReadValue().y) > 0.1f)
            combat.RequestSlot((byte)(combat.ActiveSlot == 0 ? 1 : 0));
        if (_configuredInput.ReloadPressed) combat.RequestReload();
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.bKey.wasPressedThisFrame || keyboard.vKey.wasPressedThisFrame)) combat.RequestFireMode();
        if (keyboard != null && keyboard.tKey.wasPressedThisFrame && rig.ActiveUnderbarrelId == 1) { laserOff = !laserOff; rig.PlayToggleCue(); }
        bool busy = aiming || wantsFire || sprinting || combat.IsReloading || combat.IsSwitching;
        if (keyboard != null && keyboard.fKey.wasPressedThisFrame && !busy) rig.StartInspect();
        if (busy) rig.CancelInspect();
        combat.SetTrigger(wantsFire, _input.Player.Fire.WasPressedThisFrame(), aiming, aimForward);
    }
}
