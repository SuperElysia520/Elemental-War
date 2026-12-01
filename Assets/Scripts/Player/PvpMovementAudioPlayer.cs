using UnityEngine;

/// <summary>全身角色步伐循环声、跳跃声与腾空落地冲击声播放器，由 PvpFullBodyController 驱动。</summary>
public sealed class PvpMovementAudioPlayer
{
    private AudioSource _walkingSource;
    private AudioSource _runningSource;
    private AudioSource _oneShotSource;
    private PlayerController _settings;
    private float _airborneTime;
    private float _lowestVerticalSpeed;
    private bool _wasGrounded;

    /// <summary>本地玩家出生时挂载三路 2D 脚步与跳跃声源并重置着地跟踪，由宿主在出生时调用。</summary>
    public void Setup(GameObject host, CharacterController controller, PlayerController settings)
    {
        _settings = settings;
        if (_settings == null || host == null) return;
        if (_walkingSource == null) _walkingSource = CreateAudioSource(host, true);
        if (_runningSource == null) _runningSource = CreateAudioSource(host, true);
        if (_oneShotSource == null) _oneShotSource = CreateAudioSource(host, false);
        Reset(controller);
    }

    /// <summary>播放起跳单次声效，由宿主在本地起跳帧调用。</summary>
    public void PlayJump()
    {
        if (_settings == null) return;
        PlayOneShot(_settings.jumpSound, _settings.jumpVolume, 1.02f);
    }

    /// <summary>每帧按地面移动速度淡入淡出行走/冲刺循环声并结算落地冲击声，由宿主 Update 调用。</summary>
    public void Tick(CharacterController controller, bool grounded, bool sprinting, bool crouching, float verticalSpeed, float deltaTime)
    {
        if (_settings == null || controller == null) return;
        Vector3 horizontal = controller.velocity;
        horizontal.y = 0f;
        bool movingOnGround = grounded && horizontal.sqrMagnitude > 0.04f;
        UpdateLoop(_walkingSource, _settings.walkingLoopSound, movingOnGround && !sprinting ? _settings.walkingVolume : 0f, crouching ? 0.85f : 1f, deltaTime);
        UpdateLoop(_runningSource, _settings.runningLoopSound, movingOnGround && sprinting ? _settings.runningVolume : 0f, 1.03f, deltaTime);

        if (!grounded)
        {
            if (_wasGrounded) _airborneTime = _lowestVerticalSpeed = 0f;
            _airborneTime += deltaTime;
            _lowestVerticalSpeed = Mathf.Min(_lowestVerticalSpeed, verticalSpeed);
        }
        else if (!_wasGrounded)
        {
            if (_airborneTime >= _settings.minimumLandingAirTime)
            {
                float impact = Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(2f, 10f, -_lowestVerticalSpeed));
                PlayOneShot(_settings.landingSound, _settings.landingVolume * impact, Random.Range(0.96f, 1.02f));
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
        if (clip == null) targetVolume = 0f;
        else if (source.clip != clip)
        {
            source.Stop();
            source.clip = clip;
            source.volume = 0f;
        }
        source.pitch = pitchMultiplier;
        source.volume = Mathf.MoveTowards(source.volume, targetVolume, _settings.movementLoopFadeSpeed * deltaTime);
        if (targetVolume > 0f && clip != null && !source.isPlaying) source.Play();
        else if (targetVolume <= 0f && source.volume <= 0.0001f && source.isPlaying) source.Stop();
    }

    private void PlayOneShot(AudioClip clip, float volume, float pitchMultiplier)
    {
        if (clip == null || _oneShotSource == null || volume <= 0f) return;
        _oneShotSource.volume = 1f;
        _oneShotSource.pitch = pitchMultiplier;
        _oneShotSource.PlayOneShot(clip, Mathf.Clamp01(volume));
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
