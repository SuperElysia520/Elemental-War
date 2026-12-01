using UnityEngine;

/// <summary>全身角色运动学只读配置快照（Data 层传输结构），供 PvpLocomotionLogic 无状态消费。</summary>
public readonly struct PvpLocomotionConfig
{
    public float WalkSpeed { get; }
    public float CrouchSpeed { get; }
    public float SprintSpeed { get; }
    public float MovementSmoothTime { get; }
    public float JumpSpeed { get; }
    public float Gravity { get; }
    public float MaxFallSpeed { get; }
    public bool PreserveMomentum { get; }
    public float MomentumLoss { get; }
    public bool SlideDownSlopes { get; }
    public float SlopeSlideSpeed { get; }
    public float StickToGroundForce { get; }
    public float LeaveGroundForce { get; }
    public float LeanSmoothTime { get; }

    public PvpLocomotionConfig(
        float walkSpeed, float crouchSpeed, float sprintSpeed, float movementSmoothTime,
        float jumpSpeed, float gravity, float maxFallSpeed, bool preserveMomentum, float momentumLoss,
        bool slideDownSlopes, float slopeSlideSpeed, float stickToGroundForce, float leaveGroundForce, float leanSmoothTime)
    {
        WalkSpeed = walkSpeed; CrouchSpeed = crouchSpeed; SprintSpeed = sprintSpeed;
        MovementSmoothTime = movementSmoothTime; JumpSpeed = jumpSpeed; Gravity = gravity;
        MaxFallSpeed = maxFallSpeed; PreserveMomentum = preserveMomentum; MomentumLoss = momentumLoss;
        SlideDownSlopes = slideDownSlopes; SlopeSlideSpeed = slopeSlideSpeed;
        StickToGroundForce = stickToGroundForce; LeaveGroundForce = leaveGroundForce; LeanSmoothTime = leanSmoothTime;
    }
}

/// <summary>单帧运动学解算输入快照（Data 层传输结构），隔离输入采样与物理探针细节。</summary>
public readonly struct PvpLocomotionStepInput
{
    public Vector2 MoveInput { get; }
    public Vector3 Forward { get; }
    public Vector3 Right { get; }
    public Vector3 GroundNormal { get; }
    public float SlopeAngle { get; }
    public float SlopeLimit { get; }
    public float TargetLean { get; }
    public float AimMoveMultiplier { get; }
    public float FireMoveMultiplier { get; }
    public float DeltaTime { get; }
    public bool ControllerGrounded { get; }
    public bool HasGroundHit { get; }
    public bool IsCrouching { get; }
    public bool IsAiming { get; }
    public bool WantsFire { get; }
    public bool IsSprinting { get; }
    public bool CanJump { get; }

    public PvpLocomotionStepInput(
        Vector2 moveInput, Vector3 forward, Vector3 right, Vector3 groundNormal,
        float slopeAngle, float slopeLimit, float targetLean, float aimMoveMultiplier, float fireMoveMultiplier,
        float deltaTime, bool controllerGrounded, bool hasGroundHit,
        bool isCrouching, bool isAiming, bool wantsFire, bool isSprinting, bool canJump)
    {
        MoveInput = moveInput; Forward = forward; Right = right; GroundNormal = groundNormal;
        SlopeAngle = slopeAngle; SlopeLimit = slopeLimit; TargetLean = targetLean;
        AimMoveMultiplier = aimMoveMultiplier; FireMoveMultiplier = fireMoveMultiplier; DeltaTime = deltaTime;
        ControllerGrounded = controllerGrounded; HasGroundHit = hasGroundHit; IsCrouching = isCrouching;
        IsAiming = isAiming; WantsFire = wantsFire; IsSprinting = isSprinting; CanJump = canJump;
    }
}

/// <summary>全身角色纯 C# 运动学状态机（Logic 层）：解算水平加减速、斜坡滑落、跳跃重力、侧倾阻尼与着地冲击。</summary>
public sealed class PvpLocomotionLogic
{
    private const byte POSE_AIMING = 1;
    private const byte POSE_SPRINTING = 2;
    private const byte POSE_GROUNDED = 4;
    private const byte POSE_CROUCHING = 8;
    private const byte POSE_LASER_OFF = 16;
    private const byte POSE_LEAN_LEFT = 32;
    private const byte POSE_LEAN_RIGHT = 64;

    private Vector3 _velocity, _targetVelocity, _slideVelocity, _movementSmoothing;
    private float _verticalSpeed, _leanAmount, _leanVelocity, _airTime, _lowestVerticalSpeed;
    private bool _grounded = true, _wasGrounded = true;

    public Vector3 Velocity => _velocity;
    public float VerticalSpeed => _verticalSpeed;
    public float LeanAmount => _leanAmount;
    public bool IsGrounded => _grounded;
    public float HorizontalSpeed => new Vector2(_velocity.x, _velocity.z).magnitude;

    /// <summary>出生、复活或禁用控制时重置速度、侧倾或整体运动学状态，由宿主控制器调用。</summary>
    public void Reset(bool grounded, bool resetVerticalAndLean)
    {
        _velocity = _targetVelocity = _slideVelocity = _movementSmoothing = Vector3.zero;
        _grounded = grounded;
        _wasGrounded = grounded;
        _airTime = _lowestVerticalSpeed = 0f;
        if (!resetVerticalAndLean) return;
        _verticalSpeed = 0f;
        _leanAmount = _leanVelocity = 0f;
    }

    /// <summary>推进单帧水平速度、斜坡滑移、垂直起跳重力与侧倾平滑，返回本帧期望位移向量。</summary>
    public Vector3 StepKinematics(in PvpLocomotionConfig config, in PvpLocomotionStepInput input, out bool onSlope, out bool jumped)
    {
        bool wasGrounded = _grounded;
        _grounded = input.ControllerGrounded;
        onSlope = _grounded && input.HasGroundHit && input.SlopeAngle > 0.5f;
        bool onMaxedSlope = _grounded && input.HasGroundHit && input.SlopeAngle >= input.SlopeLimit;

        UpdateSlopeSlide(in config, in input, onMaxedSlope);
        UpdateLean(in config, in input);
        jumped = UpdateVerticalVelocity(in config, in input, wasGrounded);
        UpdateHorizontalVelocity(in config, in input, onSlope, onMaxedSlope);
        return (_velocity + Vector3.up * _verticalSpeed) * input.DeltaTime;
    }

    /// <summary>在 CharacterController.Move 之后结算顶头碰撞、腾空时长与着地冲击倍率，由宿主控制器调用。</summary>
    public void ApplyMoveOutcome(in PvpLocomotionConfig config, bool hitCeiling, bool controllerGrounded, bool jumped, float deltaTime, out float landImpact)
    {
        landImpact = 0f;
        if (hitCeiling && _verticalSpeed > 0f) _verticalSpeed = 0f;
        _grounded = controllerGrounded && !jumped;
        if (!_grounded)
        {
            if (_wasGrounded) { _airTime = 0f; _lowestVerticalSpeed = 0f; }
            _airTime += deltaTime;
            _lowestVerticalSpeed = Mathf.Min(_lowestVerticalSpeed, _verticalSpeed);
        }
        else if (!_wasGrounded)
        {
            if (_airTime >= 0.08f) landImpact = Mathf.InverseLerp(2f, 12f, -_lowestVerticalSpeed);
            _airTime = _lowestVerticalSpeed = 0f;
        }
        _wasGrounded = _grounded;
        if (_grounded && _verticalSpeed < 0f) _verticalSpeed = -config.StickToGroundForce;
    }

    /// <summary>将当前姿态布尔状态与侧倾量编码为单字节网络同步掩码，由宿主发布同步状态时调用。</summary>
    public byte EncodePoseState(bool aiming, bool sprinting, bool crouching, bool laserOff)
    {
        byte leanBits = 0;
        if (_leanAmount < -0.15f) leanBits = POSE_LEAN_LEFT;
        else if (_leanAmount > 0.15f) leanBits = POSE_LEAN_RIGHT;
        int mask = (aiming ? POSE_AIMING : 0) | (sprinting ? POSE_SPRINTING : 0) | (_grounded ? POSE_GROUNDED : 0) |
                   (crouching ? POSE_CROUCHING : 0) | (laserOff ? POSE_LASER_OFF : 0) | leanBits;
        return (byte)mask;
    }

    /// <summary>从单字节网络姿态掩码解码侧倾方向（-1 左倾、0 居中、1 右倾），供远端角色插值调用。</summary>
    public static float DecodeLean(byte pose)
    {
        if ((pose & POSE_LEAN_LEFT) != 0) return -1f;
        return (pose & POSE_LEAN_RIGHT) != 0 ? 1f : 0f;
    }

    private void UpdateSlopeSlide(in PvpLocomotionConfig config, in PvpLocomotionStepInput input, bool onMaxedSlope)
    {
        if (!config.SlideDownSlopes || !onMaxedSlope) { _slideVelocity = Vector3.zero; return; }
        Vector3 downSlope = Vector3.ProjectOnPlane(Vector3.down, input.GroundNormal);
        if (downSlope.sqrMagnitude > 0.0001f)
            _slideVelocity += downSlope.normalized * (config.SlopeSlideSpeed * input.DeltaTime);
    }

    private void UpdateLean(in PvpLocomotionConfig config, in PvpLocomotionStepInput input)
    {
        _leanAmount = Mathf.SmoothDamp(_leanAmount, input.TargetLean, ref _leanVelocity, config.LeanSmoothTime, Mathf.Infinity, input.DeltaTime);
        if (Mathf.Abs(_leanAmount) < 0.0005f && Mathf.Abs(input.TargetLean) < 0.0001f)
            _leanAmount = 0f;
    }

    private bool UpdateVerticalVelocity(in PvpLocomotionConfig config, in PvpLocomotionStepInput input, bool wasGrounded)
    {
        if (_grounded)
        {
            _verticalSpeed = -config.StickToGroundForce;
            if (!input.CanJump) return false;
            _verticalSpeed = config.JumpSpeed;
            return true;
        }
        if (wasGrounded) _verticalSpeed = -config.LeaveGroundForce;
        if (Mathf.Abs(_verticalSpeed) * 3.5f < config.MaxFallSpeed)
            _verticalSpeed += config.Gravity * input.DeltaTime;
        return false;
    }

    private void UpdateHorizontalVelocity(in PvpLocomotionConfig config, in PvpLocomotionStepInput input, bool onSlope, bool onMaxedSlope)
    {
        float speed = ResolveBaseSpeed(in config, in input, onMaxedSlope) * ResolveWeaponMultiplier(in input);
        Vector3 forwardAxis = onSlope ? Vector3.ProjectOnPlane(input.Forward, input.GroundNormal).normalized : input.Forward;
        Vector3 rightAxis = onSlope ? Vector3.ProjectOnPlane(input.Right, input.GroundNormal).normalized : input.Right;
        Vector3 rawInput = forwardAxis * input.MoveInput.y + rightAxis * input.MoveInput.x;
        if (rawInput.sqrMagnitude > 0.0001f) rawInput = rawInput.normalized * (speed * input.MoveInput.magnitude);
        Vector3 airborneTarget = config.PreserveMomentum ? _velocity * (1f - config.MomentumLoss) : rawInput;
        if (_grounded) _targetVelocity = rawInput;
        Vector3 desired = _grounded ? _targetVelocity : airborneTarget;
        _velocity = _slideVelocity + Vector3.SmoothDamp(_velocity, desired, ref _movementSmoothing, config.MovementSmoothTime, Mathf.Infinity, input.DeltaTime);
        Vector3 clamped = Vector3.ClampMagnitude(new Vector3(_velocity.x, 0f, _velocity.z), config.SprintSpeed);
        _velocity.x = clamped.x; _velocity.z = clamped.z;
    }

    private static float ResolveWeaponMultiplier(in PvpLocomotionStepInput input)
    {
        if (input.IsAiming) return input.AimMoveMultiplier;
        return input.WantsFire ? input.FireMoveMultiplier : 1f;
    }

    private static float ResolveBaseSpeed(in PvpLocomotionConfig config, in PvpLocomotionStepInput input, bool onMaxedSlope)
    {
        if (onMaxedSlope) return 0f;
        if (input.IsSprinting) return config.SprintSpeed;
        return input.IsCrouching ? config.CrouchSpeed : config.WalkSpeed;
    }
}
