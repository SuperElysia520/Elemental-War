using UnityEngine;

/// <summary>角色预制体可序列化的步伐、起跳与着地声效配置（Data 层配置结构）。</summary>
[System.Serializable]
public struct PvpMovementAudioSettings
{
    [SerializeField] private AudioClip _walkingLoopSound;
    [SerializeField] private AudioClip _runningLoopSound;
    [SerializeField] private AudioClip _jumpSound;
    [SerializeField] private AudioClip _landingSound;
    [SerializeField, Range(0f, 1f)] private float _walkingVolume;
    [SerializeField, Range(0f, 1f)] private float _runningVolume;
    [SerializeField, Range(0f, 1f)] private float _jumpVolume;
    [SerializeField, Range(0f, 1f)] private float _landingVolume;
    [SerializeField, Min(0.1f)] private float _loopFadeSpeed;
    [SerializeField, Min(0f)] private float _minLandingAirTime;

    public static PvpMovementAudioSettings DefaultVolumes => new PvpMovementAudioSettings
    {
        _walkingVolume = 0.32f,
        _runningVolume = 0.48f,
        _jumpVolume = 0.5f,
        _landingVolume = 0.6f,
        _loopFadeSpeed = 6f,
        _minLandingAirTime = 0.12f,
    };

    public static PvpMovementAudioSettings Create(AudioClip walk, AudioClip run, AudioClip jump, AudioClip land)
    {
        PvpMovementAudioSettings settings = DefaultVolumes;
        settings._walkingLoopSound = walk;
        settings._runningLoopSound = run;
        settings._jumpSound = jump;
        settings._landingSound = land;
        return settings;
    }

    public PvpMovementAudioConfig ToConfig() => new PvpMovementAudioConfig(
        _walkingLoopSound, _runningLoopSound, _jumpSound, _landingSound,
        _walkingVolume, _runningVolume, _jumpVolume, _landingVolume,
        _loopFadeSpeed > 0f ? _loopFadeSpeed : 6f, _minLandingAirTime);
}

/// <summary>角色移动音效只读配置快照（Data 层传输结构）。</summary>
public readonly struct PvpMovementAudioConfig
{
    public AudioClip WalkingClip { get; }
    public AudioClip RunningClip { get; }
    public AudioClip JumpClip { get; }
    public AudioClip LandingClip { get; }
    public float WalkingVolume { get; }
    public float RunningVolume { get; }
    public float JumpVolume { get; }
    public float LandingVolume { get; }
    public float LoopFadeSpeed { get; }
    public float MinLandingAirTime { get; }
    public bool IsConfigured { get; }

    public PvpMovementAudioConfig(
        AudioClip walkingClip, AudioClip runningClip, AudioClip jumpClip, AudioClip landingClip,
        float walkingVolume, float runningVolume, float jumpVolume, float landingVolume,
        float loopFadeSpeed, float minLandingAirTime)
    {
        WalkingClip = walkingClip;
        RunningClip = runningClip;
        JumpClip = jumpClip;
        LandingClip = landingClip;
        WalkingVolume = walkingVolume;
        RunningVolume = runningVolume;
        JumpVolume = jumpVolume;
        LandingVolume = landingVolume;
        LoopFadeSpeed = Mathf.Max(0.01f, loopFadeSpeed);
        MinLandingAirTime = Mathf.Max(0f, minLandingAirTime);
        IsConfigured = walkingClip != null || runningClip != null || jumpClip != null || landingClip != null;
    }
}

/// <summary>全身角色步伐循环声、跳跃声与腾空落地冲击声播放器，零跨控制器类依赖。</summary>
public sealed class PvpMovementAudioPlayer
{
    private PvpMovementAudioConfig _config;
    private AudioSource _walkingSource;
    private AudioSource _runningSource;
    private AudioSource _oneShotSource;
    private float _airborneTime;
    private float _lowestVerticalSpeed;
    private bool _wasGrounded;

    /// <summary>本地玩家出生时注入移动音效配置快照、挂载三路 2D 声源并重置着地跟踪。</summary>
    public void Setup(GameObject host, CharacterController controller, in PvpMovementAudioConfig config)
    {
        _config = config;
        if (!_config.IsConfigured || host == null) return;
        if (_walkingSource == null) _walkingSource = CreateAudioSource(host, true);
        if (_runningSource == null) _runningSource = CreateAudioSource(host, true);
        if (_oneShotSource == null) _oneShotSource = CreateAudioSource(host, false);
        Reset(controller);
    }

    /// <summary>播放起跳单次声效，由宿主在本地起跳帧调用。</summary>
    public void PlayJump()
    {
        if (!_config.IsConfigured) return;
        PlayOneShot(_config.JumpClip, _config.JumpVolume, 1.02f);
    }

    /// <summary>每帧按地面移动速度淡入淡出行走/冲刺循环声并结算落地冲击声，由宿主 Update 调用。</summary>
    public void Tick(CharacterController controller, bool grounded, bool sprinting, bool crouching, float verticalSpeed, float deltaTime)
    {
        if (!_config.IsConfigured || controller == null) return;
        Vector3 horizontal = controller.velocity;
        horizontal.y = 0f;
        bool movingOnGround = grounded && horizontal.sqrMagnitude > 0.04f;
        UpdateLoop(_walkingSource, _config.WalkingClip, movingOnGround && !sprinting ? _config.WalkingVolume : 0f, crouching ? 0.85f : 1f, deltaTime);
        UpdateLoop(_runningSource, _config.RunningClip, movingOnGround && sprinting ? _config.RunningVolume : 0f, 1.03f, deltaTime);

        if (!grounded)
        {
            if (_wasGrounded) _airborneTime = _lowestVerticalSpeed = 0f;
            _airborneTime += deltaTime;
            _lowestVerticalSpeed = Mathf.Min(_lowestVerticalSpeed, verticalSpeed);
        }
        else if (!_wasGrounded)
        {
            if (_airborneTime >= _config.MinLandingAirTime)
            {
                float impact = Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(2f, 10f, -_lowestVerticalSpeed));
                PlayOneShot(_config.LandingClip, _config.LandingVolume * impact, Random.Range(0.96f, 1.02f));
            }
            _airborneTime = _lowestVerticalSpeed = 0f;
        }
        _wasGrounded = grounded;
    }

    /// <summary>静音全部声源并重新对齐胶囊体着地状态，由宿主禁用控制、死亡或重置视角时调用。</summary>
    public void Reset(CharacterController controller)
    {
        Stop();
        _wasGrounded = controller != null && controller.enabled && controller.isGrounded;
        _airborneTime = _lowestVerticalSpeed = 0f;
    }

    /// <summary>立即停止行走、冲刺与单次移动声源，由宿主 OnDisable 或释放本地控制时调用。</summary>
    public void Stop()
    {
        if (_walkingSource != null) { _walkingSource.Stop(); _walkingSource.volume = 0f; }
        if (_runningSource != null) { _runningSource.Stop(); _runningSource.volume = 0f; }
        if (_oneShotSource != null) _oneShotSource.Stop();
    }

    private void UpdateLoop(AudioSource source, AudioClip clip, float targetVolume, float pitchMultiplier, float deltaTime)
    {
        if (source == null) return;
        targetVolume *= FPS.Settings.GameSettingsService.CombatSfxScale;
        if (clip == null) targetVolume = 0f;
        else if (source.clip != clip)
        {
            source.Stop();
            source.clip = clip;
            source.volume = 0f;
        }
        source.pitch = pitchMultiplier;
        source.volume = Mathf.MoveTowards(source.volume, targetVolume, _config.LoopFadeSpeed * deltaTime);
        if (targetVolume > 0f && clip != null && !source.isPlaying) source.Play();
        else if (targetVolume <= 0f && source.volume <= 0.0001f && source.isPlaying) source.Stop();
    }

    private void PlayOneShot(AudioClip clip, float volume, float pitchMultiplier)
    {
        float scaledVolume = volume * FPS.Settings.GameSettingsService.CombatSfxScale;
        if (clip == null || _oneShotSource == null || scaledVolume <= 0f) return;
        _oneShotSource.volume = 1f;
        _oneShotSource.pitch = pitchMultiplier;
        _oneShotSource.PlayOneShot(clip, Mathf.Clamp01(scaledVolume));
    }

    private static AudioSource CreateAudioSource(GameObject host, bool loop)
    {
        AudioSource source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.volume = 0f;
        return source;
    }
}
