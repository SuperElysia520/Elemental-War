using UnityEngine;

/// <summary>武器后坐力衰减与开火/冲刺双谐振弹簧状态器，由 PvpWeaponProceduralMotion 内部组合驱动。</summary>
internal sealed class PvpWeaponRecoilSpringState
{
    private Vector3 _kickPos, _kickRot, _smoothKickPos, _smoothKickRot;
    private Vector3 _motionKickPos, _motionKickRot, _smoothMotionPos, _smoothMotionRot;
    private Vector3 _sprintTargetPos, _sprintTargetRot;
    private float _springTime, _springPosProg, _springRotProg, _springPosVel, _springRotVel;
    private float _sprintTime, _sprintPosProg, _sprintRotProg, _sprintPosVel, _sprintRotVel;
    private float _sprintPosFade = 1f, _sprintRotFade = 1f;
    private bool _wasSprintPlaying;

    public Vector3 TotalKickPosition => _smoothKickPos + _smoothMotionPos;
    public Vector3 TotalKickRotation => _smoothKickRot + _smoothMotionRot;

    public void Reset()
    {
        _kickPos = _kickRot = _smoothKickPos = _smoothKickRot = Vector3.zero;
        _motionKickPos = _motionKickRot = _smoothMotionPos = _smoothMotionRot = Vector3.zero;
        _springPosProg = _springRotProg = _springPosVel = _springRotVel = 0f;
        _sprintTime = _sprintPosProg = _sprintRotProg = _sprintPosVel = _sprintRotVel = 0f;
        _sprintTargetPos = _sprintTargetRot = Vector3.zero;
        _wasSprintPlaying = false;
    }

    public void TickFixedDecay(PvpWeaponDefinition definition, float ads, float fixedDeltaTime)
    {
        PvpKickDefinition kick = ads > 0.5f ? definition.aimKick : definition.hipKick;
        _kickPos = Vector3.Lerp(_kickPos, Vector3.zero, 35f * fixedDeltaTime);
        _kickRot = Vector3.Lerp(_kickRot, Vector3.zero, 35f * fixedDeltaTime);
        _smoothKickPos = Vector3.Slerp(_smoothKickPos, _kickPos, kick.positionRoughness * fixedDeltaTime);
        _smoothKickRot = Vector3.Slerp(_smoothKickRot, _kickRot, kick.rotationRoughness * fixedDeltaTime);

        float motionRoughness = Mathf.Max(1f, definition.motion.motionKickRoughness);
        _motionKickPos = Vector3.Lerp(_motionKickPos, Vector3.zero, 20f * fixedDeltaTime);
        _motionKickRot = Vector3.Lerp(_motionKickRot, Vector3.zero, 20f * fixedDeltaTime);
        _smoothMotionPos = Vector3.Slerp(_smoothMotionPos, _motionKickPos, motionRoughness * fixedDeltaTime);
        _smoothMotionRot = Vector3.Slerp(_smoothMotionRot, _motionKickRot, motionRoughness * fixedDeltaTime);
    }

    public void ApplyShotKick(PvpWeaponDefinition definition, float ads, float recoilScale, float fixedDeltaTime)
    {
        PvpKickDefinition hipKick = definition.hipKick;
        PvpKickDefinition aimKick = definition.aimKick;
        _kickPos += Vector3.Lerp(SampleRandomPos(hipKick), SampleRandomPos(aimKick), ads) * recoilScale;
        _kickRot += Vector3.Lerp(SampleRandomRot(hipKick), SampleRandomRot(aimKick), ads) * recoilScale;

        PvpKickDefinition activeKick = ads > 0.5f ? aimKick : hipKick;
        _smoothKickPos = Vector3.Slerp(_smoothKickPos, _kickPos, activeKick.positionRoughness * fixedDeltaTime);
        _smoothKickRot = Vector3.Slerp(_smoothKickRot, _kickRot, activeKick.rotationRoughness * fixedDeltaTime);
        _springTime = 0f;
        _springPosProg = _springRotProg = 1f;
        _springPosVel = _springRotVel = 0f;
    }

    public void ApplyMotionImpulse(PvpMotionDefinition motion, Vector3 posImpulse, Vector3 rotImpulse, float fixedDeltaTime)
    {
        _motionKickPos += posImpulse;
        _motionKickRot += rotImpulse;
        float step = Mathf.Max(1f, motion.motionKickRoughness) * fixedDeltaTime;
        _smoothMotionPos = Vector3.Slerp(_smoothMotionPos, _motionKickPos, step);
        _smoothMotionRot = Vector3.Slerp(_smoothMotionRot, _motionKickRot, step);
    }

    public void StepSprings(PvpWeaponDefinition definition, float ads, float hipWeight, bool sprintPlaying, float deltaTime, out Vector3 posOffset, out Vector3 rotOffset)
    {
        PvpKickDefinition kick = ads > 0.5f ? definition.aimKick : definition.hipKick;
        float springSpeed = Mathf.Max(0.001f, kick.springSpeedMultiplier);
        _springTime += deltaTime * springSpeed;
        float oldPos = _springPosProg, oldRot = _springRotProg;
        _springPosProg = Mathf.SmoothDamp(_springPosProg, 0f, ref _springPosVel, kick.springPositionFade / springSpeed, Mathf.Infinity, deltaTime);
        _springRotProg = Mathf.SmoothDamp(_springRotProg, 0f, ref _springRotVel, kick.springRotationFade / springSpeed, Mathf.Infinity, deltaTime);
        Vector3 shotPos = kick.springPosition * (Mathf.Sin(_springTime * kick.springPositionSpeed) * oldPos * _springPosProg);
        Vector3 shotRot = kick.springRotation * (Mathf.Sin(_springTime * kick.springRotationSpeed) * oldRot * _springRotProg);

        StepSprintSpring(sprintPlaying, deltaTime, out Vector3 sprintPos, out Vector3 sprintRot);
        posOffset = TotalKickPosition + shotPos + (sprintPos * hipWeight);
        rotOffset = TotalKickRotation + shotRot + (sprintRot * hipWeight);
    }

    private void StepSprintSpring(bool sprintPlaying, float deltaTime, out Vector3 sprintPos, out Vector3 sprintRot)
    {
        if (sprintPlaying != _wasSprintPlaying)
        {
            _sprintTargetPos = sprintPlaying ? new Vector3(0f, 0.015f, 0.01f) : new Vector3(0f, 0.01f, 0.005f);
            _sprintTargetRot = sprintPlaying ? new Vector3(0f, 0f, 5f) : new Vector3(0f, 0f, 3f);
            _sprintPosFade = sprintPlaying ? 1f : 0.87f;
            _sprintRotFade = 1f;
            _sprintTime = 0f;
            _sprintPosProg = _sprintRotProg = 1f;
            _sprintPosVel = _sprintRotVel = 0f;
            _wasSprintPlaying = sprintPlaying;
        }
        _sprintTime += deltaTime;
        float oldPos = _sprintPosProg, oldRot = _sprintRotProg;
        _sprintPosProg = Mathf.SmoothDamp(_sprintPosProg, 0f, ref _sprintPosVel, _sprintPosFade, Mathf.Infinity, deltaTime);
        _sprintRotProg = Mathf.SmoothDamp(_sprintRotProg, 0f, ref _sprintRotVel, _sprintRotFade, Mathf.Infinity, deltaTime);
        float wave = Mathf.Sin(_sprintTime * 10f);
        sprintPos = _sprintTargetPos * (wave * oldPos * _sprintPosProg);
        sprintRot = _sprintTargetRot * (wave * oldRot * _sprintRotProg);
    }

    private static Vector3 SampleRandomPos(PvpKickDefinition kick) => kick.staticPosition +
        new Vector3(Random.Range(-kick.randomPosition.x, kick.randomPosition.x), Random.Range(-kick.randomPosition.y, kick.randomPosition.y), kick.randomPosition.z);

    private static Vector3 SampleRandomRot(PvpKickDefinition kick) => kick.staticRotation +
        new Vector3(kick.randomRotation.x, Random.Range(-kick.randomRotation.y, kick.randomRotation.y), Random.Range(-kick.randomRotation.z, kick.randomRotation.z));
}

/// <summary>武器程序化运动解算器：纯 C# 合成后坐力弹簧、视角摇曳、呼吸步伐、侧倾、下蹲、贴墙收枪与检视偏移。</summary>
public sealed class PvpWeaponProceduralMotion
{
    private const float INSPECT_DURATION = 2.4f;
    private const float MIN_SWAY_DELTA_TIME = 0.001f;
    private const float LOOK_VELOCITY_SCALE = 0.5f;
    private const float AIM_SWAY_INPUT_SCALE = 0.015f;
    private const float AIM_SWAY_POSITION_LIMIT = 0.0006f;
    private const float AIM_SWAY_ROTATION_LIMIT = 0.12f;
    private const float AIM_SWAY_SMOOTHNESS = 28f;
    private static readonly Vector3 InspectPoseAPos = new Vector3(-0.042f, 0.036f, 0.022f);
    private static readonly Vector3 InspectPoseARot = new Vector3(7f, -24f, 27f);
    private static readonly Vector3 InspectPoseBPos = new Vector3(0.024f, 0.026f, 0.016f);
    private static readonly Vector3 InspectPoseBRot = new Vector3(4f, 16f, -15f);

    private readonly PvpWeaponRecoilSpringState _springs = new PvpWeaponRecoilSpringState();
    private readonly PvpWallAvoidanceLogic _wallAvoidance = new PvpWallAvoidanceLogic();
    private Vector3 _swayPosition, _swayRotation;
    private float _ads, _elapsed, _walkingPhase, _walkingSpeed, _walkingAmount;
    private float _sprintProgress, _sprintVelocity, _crouchProgress, _crouchVelocity, _inspectTime;
    private bool _inspecting;

    public float Ads => _ads;
    public float SprintProgress => _sprintProgress;
    public bool IsInspecting => _inspecting;
    public float WallTuckProgress => _wallAvoidance.TuckProgress;
    public bool IsWallFireBlocked => _wallAvoidance.IsFireBlocked;
    public float LaserConvergenceWeight => Mathf.Clamp01((1f - _ads) * (1f - _sprintProgress) * (1f - _wallAvoidance.TuckProgress) * (_inspecting ? 0f : 1f));
    public Vector3 LocalPositionOffset { get; private set; }
    public Quaternion LocalRotationOffset { get; private set; } = Quaternion.identity;
    public Vector3 CurrentLeanPosition { get; private set; }
    public float CurrentLeanRoll { get; private set; }

    /// <summary>切枪时清零全部弹簧、摇曳、侧倾、贴墙收枪与检视状态，由 PvpWeaponRig.SelectSlot 调用。</summary>
    public void ResetSlotState()
    {
        CancelInspect();
        _springs.Reset();
        _wallAvoidance.Reset();
        _swayPosition = _swayRotation = Vector3.zero;
        _walkingSpeed = _walkingAmount = _sprintProgress = _sprintVelocity = _crouchProgress = _crouchVelocity = 0f;
        LocalPositionOffset = Vector3.zero;
        LocalRotationOffset = Quaternion.identity;
        CurrentLeanPosition = Vector3.zero;
        CurrentLeanRoll = 0f;
    }

    /// <summary>启动武器检视动画计时，由 PvpWeaponRig.StartInspect 在非换弹且未贴墙时调用。</summary>
    public void StartInspect() { if (_wallAvoidance.TuckProgress <= 0.08f) { _inspecting = true; _inspectTime = 0f; } }

    /// <summary>中止武器检视状态并归零计时，由开火、切枪、瞄准、冲刺或贴墙打断时调用。</summary>
    public void CancelInspect() { _inspecting = false; _inspectTime = 0f; }

    /// <summary>推进贴墙自动抬枪收枪位姿与超偏角禁射判定，由 PvpWeaponRig 每帧探测墙距后调用。</summary>
    public void StepWallAvoidance(byte weaponId, byte muzzleId, float wallDistance, float deltaTime)
    {
        _wallAvoidance.Step(weaponId, muzzleId, wallDistance, deltaTime);
        if (_wallAvoidance.TuckProgress > 0.08f) CancelInspect();
    }

    /// <summary>叠加近裁剪面防穿模推离位移至局部偏移，由 PvpWeaponRig.ConstrainAimPresentation 调用。</summary>
    public void AddPositionOffset(Vector3 localShift) => LocalPositionOffset += localShift;

    /// <summary>按固定物理步长衰减射击后坐力与起跳落地冲击，由 PvpWeaponRig.FixedUpdate 调用。</summary>
    public void TickFixedDecay(PvpWeaponDefinition definition, float fixedDeltaTime) =>
        _springs.TickFixedDecay(definition, _ads, fixedDeltaTime);

    /// <summary>注入单发射击后坐力冲量与弹簧触发量，由 PvpWeaponRig.PlayShot 在开火帧调用。</summary>
    public void ApplyShotKick(PvpWeaponDefinition definition, float recoilScale, float fixedDeltaTime) =>
        _springs.ApplyShotKick(definition, _ads, recoilScale, fixedDeltaTime);

    /// <summary>注入起跳或落地的武器惯性冲击，由 PvpWeaponRig.PlayJump 与 PlayLand 调用。</summary>
    public void ApplyMotionImpulse(PvpMotionDefinition motion, Vector3 posImpulse, Vector3 rotImpulse, float fixedDeltaTime) =>
        _springs.ApplyMotionImpulse(motion, posImpulse, rotImpulse, fixedDeltaTime);

    /// <summary>每帧合成全部程序化位移与旋转偏移，由 PvpWeaponRig.TickPresentation 调用。</summary>
    public void TickFrame(
        PvpWeaponDefinition definition, float deltaTime, float aimProgress, Vector2 lookDelta,
        float moveSpeed, bool sprint, bool grounded, bool isReloading, float lean, float crouch)
    {
        _ads = Mathf.Clamp01(aimProgress);
        _elapsed += deltaTime;
        float hipWeight = 1f - _ads;
        bool sprintPlaying = sprint && !isReloading && _ads < 0.5f && _wallAvoidance.TuckProgress < 0.2f;
        PvpMotionDefinition motion = definition.motion;

        _springs.StepSprings(definition, _ads, hipWeight, sprintPlaying, deltaTime, out Vector3 springPos, out Vector3 springRot);
        StepLookSway(motion, lookDelta, deltaTime);
        StepBreathAndBob(motion, deltaTime, hipWeight, moveSpeed, grounded, out Vector3 bobPos, out Vector3 bobRot);
        StepStanceAndLean(motion, deltaTime, hipWeight, sprintPlaying, lean, crouch, out Vector3 stancePos, out Vector3 stanceRot);
        EvaluateInspect(deltaTime, hipWeight, isReloading, sprintPlaying, out Vector3 inspectPos, out Vector3 inspectRot);

        LocalPositionOffset = springPos + _swayPosition + bobPos + CurrentLeanPosition + inspectPos + stancePos + _wallAvoidance.PositionOffset * hipWeight;
        LocalRotationOffset = Quaternion.Euler(springRot + _swayRotation + bobRot + stanceRot + inspectRot + _wallAvoidance.RotationEulerOffset * hipWeight);
    }

    private void StepLookSway(PvpMotionDefinition motion, Vector2 lookDelta, float deltaTime)
    {
        // 开镜时瞄具贴近人眼且视场收窄，需按三次方快速收紧摇曳上限并加快回正，避免大幅甩枪时枪体与准心脱节。
        float hipWeight = 1f - _ads;
        float hipSwayFactor = hipWeight * hipWeight * hipWeight;
        Vector2 lookVelocity = lookDelta / Mathf.Max(deltaTime, MIN_SWAY_DELTA_TIME) * LOOK_VELOCITY_SCALE;
        float swayScale = Mathf.Lerp(AIM_SWAY_INPUT_SCALE, 1f, hipSwayFactor) * motion.swayAmplification;
        float posLimit = Mathf.Lerp(AIM_SWAY_POSITION_LIMIT, motion.swayPositionLimit * motion.swayAmplification, hipSwayFactor);
        float rotLimit = Mathf.Lerp(AIM_SWAY_ROTATION_LIMIT, motion.swayRotationLimit * motion.swayAmplification, hipSwayFactor);

        Vector3 targetPos = ClampAxes(new Vector3(lookVelocity.x, lookVelocity.y, 0f) * (motion.swayPositionInput * swayScale), posLimit);
        Vector3 targetRot = ClampAxes(new Vector3(-lookVelocity.y, lookVelocity.x, 0f) * (motion.swayRotationInput * swayScale), rotLimit);
        float smoothRate = Mathf.Lerp(AIM_SWAY_SMOOTHNESS, motion.swaySmoothness, hipSwayFactor);
        float blendFactor = 1f - Mathf.Exp(-smoothRate * deltaTime);
        _swayPosition = ClampAxes(Vector3.Lerp(_swayPosition, targetPos, blendFactor), posLimit);
        _swayRotation = ClampAxes(Vector3.Lerp(_swayRotation, targetRot, blendFactor), rotLimit);
    }

    private void StepBreathAndBob(
        PvpMotionDefinition motion, float deltaTime, float hipWeight,
        float moveSpeed, bool grounded, out Vector3 breathAndBobPos, out Vector3 breathAndBobRot)
    {
        Vector3 breathPos = SampleWave(motion.aimBreathPosition, motion.aimBreathPositionFrequency, _elapsed) + Mathf.Sin(_elapsed) * motion.hipBreathPosition * hipWeight;
        Vector3 breathRot = Mathf.Sin(_elapsed) * (motion.aimBreathRotation + motion.hipBreathRotation * hipWeight);
        _walkingSpeed = Mathf.Lerp(_walkingSpeed, moveSpeed, deltaTime * 5f);
        _walkingAmount = Mathf.Lerp(_walkingAmount, grounded && moveSpeed > 1f ? moveSpeed : 0f, deltaTime * 5f);
        _walkingPhase += deltaTime * _walkingSpeed;
        float bobScale = _walkingAmount * hipWeight;
        breathAndBobPos = breathPos + SampleWave(motion.walkPosition, motion.walkPositionFrequency, _walkingPhase) * bobScale;
        breathAndBobRot = breathRot + SampleWave(motion.walkRotation, motion.walkRotationFrequency, _walkingPhase) * bobScale;
    }

    private void StepStanceAndLean(
        PvpMotionDefinition motion, float deltaTime, float hipWeight, bool sprintPlaying,
        float lean, float crouch, out Vector3 stancePos, out Vector3 stanceRot)
    {
        float clampedLean = Mathf.Clamp(lean, -1f, 1f);
        Vector3 leanOffset = clampedLean < 0f ? motion.leanHipPositionLeft * (-clampedLean) : motion.leanHipPositionRight * clampedLean;
        CurrentLeanPosition = leanOffset * hipWeight;
        CurrentLeanRoll = -clampedLean * Mathf.Lerp(motion.leanHipRoll, motion.leanAimRoll, _ads);

        _crouchProgress = Mathf.SmoothDamp(_crouchProgress, Mathf.Clamp01(crouch), ref _crouchVelocity, Mathf.Max(0.02f, motion.crouchDuration), Mathf.Infinity, deltaTime);
        _sprintProgress = Mathf.SmoothDamp(_sprintProgress, sprintPlaying ? 1f : 0f, ref _sprintVelocity, Mathf.Max(0.02f, motion.sprintDuration * 0.55f), Mathf.Infinity, deltaTime);
        stancePos = motion.crouchPosition * (_crouchProgress * hipWeight) + motion.sprintPosition * (_sprintProgress * hipWeight);
        stanceRot = new Vector3(0f, 0f, CurrentLeanRoll) +
            motion.crouchRotation * (_crouchProgress * hipWeight) +
            motion.sprintRotation * (_sprintProgress * hipWeight);
    }

    private void EvaluateInspect(float deltaTime, float hipWeight, bool isReloading, bool sprintPlaying, out Vector3 inspectPos, out Vector3 inspectRot)
    {
        inspectPos = Vector3.zero;
        inspectRot = Vector3.zero;
        if (!_inspecting) return;
        if (isReloading || sprintPlaying || _ads > 0.08f || _wallAvoidance.TuckProgress > 0.08f) { CancelInspect(); return; }
        _inspectTime += deltaTime;
        if (_inspectTime >= INSPECT_DURATION) { CancelInspect(); return; }

        float normalizedTime = _inspectTime / INSPECT_DURATION;
        float enterWeight = Mathf.Sin(Mathf.Clamp01(normalizedTime / 0.18f) * Mathf.PI * 0.5f);
        float exitWeight = Mathf.Sin(Mathf.Clamp01((1f - normalizedTime) / 0.20f) * Mathf.PI * 0.5f);
        float weight = enterWeight * exitWeight * hipWeight;
        float sideBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.68f, normalizedTime));
        inspectPos = Vector3.Lerp(InspectPoseAPos, InspectPoseBPos, sideBlend) * weight;
        inspectRot = Vector3.Lerp(InspectPoseARot, InspectPoseBRot, sideBlend) * weight;
    }

    private static Vector3 ClampAxes(Vector3 value, float limit) => new Vector3(
        Mathf.Clamp(value.x, -limit, limit), Mathf.Clamp(value.y, -limit, limit), Mathf.Clamp(value.z, -limit, limit));

    private static Vector3 SampleWave(Vector3 amount, Vector3 frequency, float phase) => new Vector3(
        amount.x * frequency.x * Mathf.Sin(phase * frequency.x),
        amount.y * frequency.y * Mathf.Sin(phase * frequency.y),
        amount.z * frequency.z * Mathf.Sin(phase * frequency.z));
}
