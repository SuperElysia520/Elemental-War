using System.Collections.Generic;
using UnityEngine;

/// <summary>双武器槽位 24 枚弹壳刚体环形对象池，负责零 GC 发射抛壳与定时回收。</summary>
internal sealed class PvpWeaponCasingPool
{
    private const int CASINGS_PER_SLOT = 12;
    private const int TOTAL_CASINGS = CASINGS_PER_SLOT * 2;
    private const int IGNORE_RAYCAST_LAYER = 2;

    private readonly List<Transform> _hierarchyBuffer = new List<Transform>(8);
    private GameObject[] _casings;
    private Rigidbody[] _casingBodies;
    private float[] _casingExpiry;
    private int _nextCasing;

    public void Rebuild(PvpWeaponModel primaryModel, PvpWeaponModel sidearmModel)
    {
        Dispose();
        _casings = new GameObject[TOTAL_CASINGS];
        _casingBodies = new Rigidbody[TOTAL_CASINGS];
        _casingExpiry = new float[TOTAL_CASINGS];
        for (int i = 0; i < TOTAL_CASINGS; i++)
        {
            PvpWeaponModel sourceModel = i < CASINGS_PER_SLOT ? primaryModel : sidearmModel;
            if (sourceModel == null || sourceModel.casingPrefab == null) continue;
            CreatePooledCasing(i, sourceModel.casingPrefab);
        }
    }

    public void Eject(PvpWeaponModel model, byte slot)
    {
        int index = slot * CASINGS_PER_SLOT + (_nextCasing++ % CASINGS_PER_SLOT);
        if (_casings == null || _casings[index] == null || model.ejectionPort == null) return;
        GameObject casing = _casings[index];
        casing.transform.SetPositionAndRotation(model.ejectionPort.position, model.ejectionPort.rotation);
        casing.SetActive(true);
        _casingBodies[index].velocity = model.ejectionPort.right * 5f + Vector3.up;
        _casingBodies[index].angularVelocity = Random.insideUnitSphere * 15f;
        _casingExpiry[index] = Time.time + 2.5f;
    }

    public void TickExpiry(float currentTime)
    {
        if (_casings == null) return;
        for (int i = 0; i < _casings.Length; i++)
        {
            if (_casings[i] != null && _casings[i].activeSelf && currentTime >= _casingExpiry[i])
                _casings[i].SetActive(false);
        }
    }

    public void Dispose()
    {
        if (_casings == null) return;
        for (int i = 0; i < _casings.Length; i++)
        {
            if (_casings[i] != null) Object.Destroy(_casings[i]);
        }
        _casings = null;
    }

    private void CreatePooledCasing(int index, GameObject casingPrefab)
    {
        GameObject casing = Object.Instantiate(casingPrefab);
        casing.name = "PVP Casing";
        _hierarchyBuffer.Clear();
        casing.GetComponentsInChildren(true, _hierarchyBuffer);
        for (int i = 0; i < _hierarchyBuffer.Count; i++)
            _hierarchyBuffer[i].gameObject.layer = IGNORE_RAYCAST_LAYER;
        if (!casing.TryGetComponent(out Rigidbody body))
            body = casing.AddComponent<Rigidbody>();
        casing.SetActive(false);
        _casings[index] = casing;
        _casingBodies[index] = body;
    }
}

/// <summary>武器枪口焰、机械骨骼动画、时序音效序列与抛壳播放器，由 PvpWeaponRig 独占驱动。</summary>
public sealed class PvpWeaponCueAndCasingPlayer
{
    private readonly PvpWeaponCasingPool _casingPool = new PvpWeaponCasingPool();
    private AudioSource _shotAudio;
    private AudioSource _actionAudio;
    private PvpAudioCue[] _activeCues;
    private float _cueTime;
    private int _nextCue;
    private bool _localAudio;

    /// <summary>确保宿主节点挂齐射击与机械声源组件并应用空间混音配置，由 PvpWeaponRig 在配装时调用。</summary>
    public void EnsureAudio(GameObject host)
    {
        if (host == null) return;
        if (_shotAudio == null) _shotAudio = host.AddComponent<AudioSource>();
        if (_actionAudio == null) _actionAudio = host.AddComponent<AudioSource>();
        ConfigureAudioSource(_shotAudio);
        ConfigureAudioSource(_actionAudio);
    }

    /// <summary>切换本地 2D 监听或远端 3D 空间衰减声源模式，由 PvpWeaponRig.SetLocalOwner 调用。</summary>
    public void SetLocalOwner(GameObject host, bool isLocalOwner)
    {
        _localAudio = isLocalOwner;
        EnsureAudio(host);
        float blend = isLocalOwner ? 0f : 1f;
        _shotAudio.spatialBlend = blend;
        _actionAudio.spatialBlend = blend;
    }

    /// <summary>按当前主副武器模型重建 24 枚弹壳刚体池，由 PvpWeaponRig.Configure 在配装变更时调用。</summary>
    public void RebuildCasingPool(PvpWeaponModel primaryModel, PvpWeaponModel sidearmModel) =>
        _casingPool.Rebuild(primaryModel, sidearmModel);

    /// <summary>播放切枪拔栓机械动画与时序音效，由 PvpWeaponRig.SelectSlot 调用。</summary>
    public void PlayEquipEffects(PvpWeaponModel model, PvpWeaponDefinition definition)
    {
        if (model != null && definition != null)
            PlayMechanicalClip(model, model.equipAnimation, definition.equipDuration);
        StartCues(definition != null ? definition.equipCues : null);
    }

    /// <summary>播放开火枪口粒子、消音变调枪声、枪机后坐动画与抛壳，由 PvpWeaponRig.PlayShot 调用。</summary>
    public void PlayShotEffects(GameObject host, PvpWeaponModel model, PvpWeaponDefinition definition, byte muzzleId, byte slot)
    {
        EnsureAudio(host);
        bool suppressed = muzzleId == 1;
        PlayMuzzleParticles(suppressed ? model.suppressedMuzzleEffects : model.muzzleEffects);
        if (definition.fireClip != null)
        {
            float basePitch = definition.firePitch + Random.Range(-definition.firePitchRandomness, definition.firePitchRandomness);
            _shotAudio.pitch = Mathf.Max(0.1f, suppressed ? basePitch * 1.18f : basePitch);
            _shotAudio.maxDistance = definition.audioMaxDistance * WeaponLoadoutRules.EffectiveAudioDistanceMultiplier(muzzleId);
            float combatScale = FPS.Settings.GameSettingsService.CombatSfxScale;
            _shotAudio.PlayOneShot(definition.fireClip, (suppressed ? definition.fireVolume * 0.62f : definition.fireVolume) * combatScale);
        }
        PlayMechanicalClip(model, model.fireAnimation, 0f);
        if (definition.fireCues != null && definition.fireCues.Length > 0)
        {
            _actionAudio.pitch = definition.firePitch;
            StartCues(definition.fireCues);
        }
        _casingPool.Eject(model, slot);
    }

    /// <summary>播放快慢机/战术附件切换提示音，由 PvpWeaponRig.PlayToggleCue 调用。</summary>
    public void PlayToggleCue(GameObject host, PvpWeaponDefinition definition)
    {
        EnsureAudio(host);
        if (definition == null || definition.equipCues == null || definition.equipCues.Length == 0) return;
        AudioClip clip = definition.equipCues[0].clip;
        if (clip == null) return;
        _actionAudio.pitch = 1.35f;
        _actionAudio.PlayOneShot(clip, 0.45f * FPS.Settings.GameSettingsService.CombatSfxScale);
    }

    /// <summary>启动换弹机械骨骼动画、主音效与快进对齐的分段卡点音效，由 PvpWeaponRig.BeginReload 调用。</summary>
    public void PlayReloadEffects(GameObject host, PvpWeaponModel model, PvpWeaponDefinition definition, float reloadLength, float reloadTime, bool empty)
    {
        EnsureAudio(host);
        PlayMechanicalClip(model, model.reloadAnimation, reloadLength);
        if (model.reloadAnimation != null && model.mechanicalAnimation != null)
        {
            AnimationState animState = model.mechanicalAnimation[model.reloadAnimation.name];
            if (animState != null)
                animState.time = model.reloadAnimation.length * (reloadTime / reloadLength);
        }
        _actionAudio.pitch = definition.reloadPitch;
        AudioClip mainClip = empty ? definition.emptyReloadClip : definition.reloadClip;
        if (mainClip != null) _actionAudio.PlayOneShot(mainClip, FPS.Settings.GameSettingsService.CombatSfxScale);
        StartCues(empty ? definition.emptyReloadCues : definition.reloadCues);
        _cueTime = reloadTime;
        while (_activeCues != null && _nextCue < _activeCues.Length && _activeCues[_nextCue].time < _cueTime)
            _nextCue++;
    }

    /// <summary>中止换弹音效并将枪械机械姿态复位到待机首帧，由 PvpWeaponRig.CancelReload 调用。</summary>
    public void StopReloadEffects(PvpWeaponModel model)
    {
        _activeCues = null;
        if (_actionAudio != null) _actionAudio.Stop();
        if (model == null || model.mechanicalAnimation == null) return;
        model.mechanicalAnimation.Stop();
        if (model.idleAnimation != null)
            model.idleAnimation.SampleAnimation(model.gameObject, 0f);
    }

    /// <summary>每帧推进分段动作音效触发并回收超时弹壳，由 PvpWeaponRig.TickPresentation 调用。</summary>
    public void Tick(float deltaTime, float currentTime)
    {
        if (_activeCues != null)
        {
            _cueTime += deltaTime;
            while (_nextCue < _activeCues.Length && _activeCues[_nextCue].time <= _cueTime)
            {
                PvpAudioCue cue = _activeCues[_nextCue++];
                if (cue.clip != null && _actionAudio != null)
                    _actionAudio.PlayOneShot(cue.clip, FPS.Settings.GameSettingsService.CombatSfxScale);
            }
        }
        _casingPool.TickExpiry(currentTime);
    }

    /// <summary>销毁全部池化弹壳实例，由 PvpWeaponRig.OnDestroy 调用。</summary>
    public void Dispose() => _casingPool.Dispose();

    private void ConfigureAudioSource(AudioSource source)
    {
        source.playOnAwake = false;
        source.spatialBlend = _localAudio ? 0f : 1f;
        source.dopplerLevel = 0f;
        source.minDistance = 1f;
        source.maxDistance = 200f;
    }

    private void StartCues(PvpAudioCue[] cues) { _activeCues = cues; _cueTime = 0f; _nextCue = 0; }

    private static void PlayMuzzleParticles(ParticleSystem[] effects)
    {
        if (effects == null) return;
        for (int i = 0; i < effects.Length; i++)
        {
            if (effects[i] != null && effects[i].gameObject.activeInHierarchy)
                effects[i].Play(true);
        }
    }

    private static void PlayMechanicalClip(PvpWeaponModel model, AnimationClip clip, float duration)
    {
        if (clip == null || model == null || model.mechanicalAnimation == null) return;
        AnimationState animState = model.mechanicalAnimation[clip.name];
        if (animState == null) return;
        animState.speed = duration > 0f ? clip.length / duration : 1f;
        animState.time = 0f;
        model.mechanicalAnimation.Play(clip.name, PlayMode.StopAll);
    }
}
