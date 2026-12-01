using System.Text;
using Unity.Netcode;
using UnityEngine;

/// <summary>PVP 角色受击血花配置参数快照（Data 传输结构）。</summary>
internal readonly struct PvpBloodFeedbackConfig
{
    public GameObject BodyPrefab { get; }
    public GameObject HeadPrefab { get; }
    public AudioClip HeadshotClip { get; }
    public float BodyScale { get; }
    public float HeadScale { get; }
    public float Lifetime { get; }
    public float HeadshotVolume { get; }

    public PvpBloodFeedbackConfig(GameObject bodyPrefab, GameObject headPrefab, AudioClip headshotClip, float bodyScale, float headScale, float lifetime, float headshotVolume)
    {
        BodyPrefab = bodyPrefab; HeadPrefab = headPrefab; HeadshotClip = headshotClip;
        BodyScale = bodyScale; HeadScale = headScale; Lifetime = lifetime; HeadshotVolume = headshotVolume;
    }
}

/// <summary>PVP 玩家昵称字节长度安全截断器。</summary>
internal static class PvpCombatNameSanitizer
{
    public static string Sanitize(string rawName)
    {
        string safe = string.IsNullOrWhiteSpace(rawName) ? "玩家" : rawName.Trim();
        if (safe.Length > 24) safe = safe.Substring(0, 24);
        while (safe.Length > 0 && Encoding.UTF8.GetByteCount(safe) > 60) safe = safe.Substring(0, safe.Length - 1);
        return safe.Length == 0 ? "玩家" : safe;
    }
}

/// <summary>PVP 角色受击血花、爆头受击声效、头部受击盒构建与死亡显隐碰撞协调器。</summary>
internal sealed class PvpHitFeedbackPresenter
{
    private static GameObject _fallbackBloodPrefab;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticFallback() => _fallbackBloodPrefab = null;

    internal PlayerNetworkSync NetworkSync;
    internal PvpFullBodyController FullBody;
    internal PvpWeaponRig WeaponRig;
    internal RifleGirlAppearance Appearance;
    internal CharacterController CharacterController;
    internal OwnerNetworkTransform OwnerNetTransform;

    private Renderer[] _renderers;
    private bool[] _rendererStates;
    private Collider[] _colliders;
    private bool[] _colliderStates;
    private AudioSource _headshotAudioSource;
    private WaitForSeconds _cachedRespawnWait;
    private float _cachedRespawnDelay = -1f;

    public int TotalSpawnedBloodCount { get; private set; }
    public float LastSpawnedBloodScale { get; private set; }

    public WaitForSeconds GetRespawnWait(float delaySeconds)
    {
        if (_cachedRespawnWait == null || !Mathf.Approximately(_cachedRespawnDelay, delaySeconds))
        {
            _cachedRespawnDelay = delaySeconds;
            _cachedRespawnWait = new WaitForSeconds(Mathf.Max(0f, delaySeconds));
        }
        return _cachedRespawnWait;
    }

    public void CacheComponents(GameObject host)
    {
        host.TryGetComponent(out NetworkSync);
        host.TryGetComponent(out FullBody);
        host.TryGetComponent(out WeaponRig);
        host.TryGetComponent(out CharacterController);
        host.TryGetComponent(out OwnerNetTransform);
        Appearance = host.GetComponentInChildren<RifleGirlAppearance>(true);
    }

    public void EnsureHeadHitbox(PvpPlayerCombat owner, float radius, float verticalOffset)
    {
        Animator animator = NetworkSync != null && NetworkSync.playerModel != null
            ? NetworkSync.playerModel.animator
            : owner.GetComponentInChildren<Animator>(true);
        if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.isHuman)
        {
            Debug.LogError("[PVP] 无法创建头部命中区：角色 Animator 不是有效的 Humanoid，角色=" + owner.name);
            return;
        }
        Transform headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        if (headBone == null)
        {
            Debug.LogError("[PVP] 无法创建头部命中区：未找到 Humanoid Head 骨骼，角色=" + owner.name);
            return;
        }
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        PvpHeadHitbox hitbox = owner.GetComponentInChildren<PvpHeadHitbox>(true);
        if (hitbox == null)
        {
            GameObject hitboxObj = new GameObject("__PvpHeadHitbox") { layer = owner.gameObject.layer };
            hitbox = hitboxObj.AddComponent<PvpHeadHitbox>();
        }
        hitbox.Initialize(owner, headBone, radius, verticalOffset);
    }

    public void CaptureVisualAndColliderStates(GameObject host)
    {
        _renderers = host.GetComponentsInChildren<Renderer>(true);
        _rendererStates = new bool[_renderers.Length];
        for (int i = 0; i < _renderers.Length; i++)
            _rendererStates[i] = _renderers[i] != null && _renderers[i].enabled;

        _colliders = host.GetComponentsInChildren<Collider>(true);
        _colliderStates = new bool[_colliders.Length];
        for (int i = 0; i < _colliders.Length; i++)
            _colliderStates[i] = _colliders[i] != null && _colliders[i].enabled;
    }

    public void ApplyDeadVisualsAndColliders(bool dead, bool fallForward)
    {
        bool keepRenderers = FullBody != null;
        if (_renderers != null)
        {
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].enabled = (keepRenderers || !dead) && _rendererStates[i];
        }
        if (_colliders != null)
        {
            for (int i = 0; i < _colliders.Length; i++)
                if (_colliders[i] != null) _colliders[i].enabled = !dead && _colliderStates[i];
        }
        if (dead && NetworkSync != null && NetworkSync.playerModel != null)
            NetworkSync.playerModel.externalMoveVelocity = Vector3.zero;
        if (FullBody != null) FullBody.SetDeadState(dead, fallForward);
    }

    public void SetPredictedDeadVisual(bool dead, bool fallForward)
    {
        if (WeaponRig != null) WeaponRig.SetVisible(!dead);
        if (FullBody != null) FullBody.SetDeadState(dead, fallForward);
    }

    public void SetOwnerControlEnabled(bool isOwner, bool controlEnabled)
    {
        if (!isOwner) return;
        if (FullBody != null) { FullBody.SetControlEnabled(controlEnabled); return; }
        PlayerController legacy = PlayerController.instance;
        if (legacy != null && NetworkSync != null && legacy.currentPlayerModel == NetworkSync.playerModel)
            legacy.enabled = controlEnabled;
    }

    public void ApplySpawnTransform(Transform root, Vector3 position, Quaternion rotation)
    {
        bool wasEnabled = CharacterController != null && CharacterController.enabled;
        if (wasEnabled) CharacterController.enabled = false;
        root.SetPositionAndRotation(position, rotation);
        if (FullBody != null) FullBody.ResetView(rotation);
        if (wasEnabled) CharacterController.enabled = true;
    }

    public void SpawnBloodImpact(PvpPlayerCombat owner, in PvpBloodFeedbackConfig cfg, Vector3 hitPoint, Vector3 shotDir, bool isHeadshot, bool isVictimOwner, bool forceClientPred)
    {
        if (ShouldSuppressLocalFirstPersonBlood(owner, isVictimOwner, forceClientPred)) return;
        float scale = isHeadshot ? Mathf.Max(0.1f, cfg.HeadScale) : Mathf.Max(0.1f, cfg.BodyScale);
        GameObject bloodPrefab = ResolveBloodPrefab(in cfg, isHeadshot);
        if (bloodPrefab != null)
        {
            Quaternion rot = shotDir.sqrMagnitude > 0.000001f ? Quaternion.LookRotation(-shotDir.normalized) : Quaternion.identity;
            PvpImpactEffects.PlayPrefab(bloodPrefab, hitPoint, rot, scale, Mathf.Max(0.1f, cfg.Lifetime));
        }
        LastSpawnedBloodScale = scale;
        TotalSpawnedBloodCount++;
    }

    public void PlayHeadshotReceivedCue(GameObject host, AudioClip clip, float volume)
    {
        if (clip == null) return;
        if (_headshotAudioSource == null)
        {
            _headshotAudioSource = host.AddComponent<AudioSource>();
            _headshotAudioSource.playOnAwake = false;
            _headshotAudioSource.loop = false;
            _headshotAudioSource.spatialBlend = 0f;
        }
        _headshotAudioSource.PlayOneShot(clip, volume);
    }

    public bool TryResolveTeammateNameplate(PvpPlayerCombat remoteCombat)
    {
        if (remoteCombat.IsOwner) return true;
        if (NetworkManager.Singleton == null || NetworkManager.Singleton.LocalClient == null) return false;
        NetworkObject localObj = NetworkManager.Singleton.LocalClient.PlayerObject;
        if (localObj == null || !localObj.TryGetComponent(out PvpPlayerCombat localCombat)) return false;
        LobbyTeam localTeam = localCombat.Team, remoteTeam = remoteCombat.Team;
        if (localTeam == LobbyTeam.None || remoteTeam == LobbyTeam.None || remoteCombat.TeamNumber < 1 || string.IsNullOrWhiteSpace(remoteCombat.DisplayName))
            return false;
        if (localTeam == remoteTeam)
        {
            if (!remoteCombat.TryGetComponent(out PvpTeammateNameplate nameplate))
                nameplate = remoteCombat.gameObject.AddComponent<PvpTeammateNameplate>();
            nameplate.Initialize(remoteCombat.TeamNumber, remoteCombat.DisplayName);
        }
        return true;
    }

    private bool ShouldSuppressLocalFirstPersonBlood(PvpPlayerCombat owner, bool isVictimOwner, bool forceClientPred)
    {
        if (Application.isBatchMode) return true;
        if (forceClientPred) return false;
        if (FullBody != null)
        {
            if (PvpFullBodyController.LocalPlayer != FullBody) return false;
            return Appearance == null || Appearance.IsLocalFirstPerson || !owner.IsDead.Value;
        }
        if (PlayerController.instance != null && PlayerController.instance.enabled && NetworkSync != null)
            return PlayerController.instance.currentPlayerModel == NetworkSync.playerModel && !owner.IsDead.Value;
        return isVictimOwner && owner.NetworkObject != null && owner.NetworkObject.IsPlayerObject && !owner.IsDead.Value;
    }

    private static GameObject ResolveBloodPrefab(in PvpBloodFeedbackConfig cfg, bool isHeadshot)
    {
        GameObject primary = isHeadshot ? cfg.HeadPrefab : cfg.BodyPrefab;
        GameObject secondary = isHeadshot ? cfg.BodyPrefab : cfg.HeadPrefab;
        GameObject resolved = primary != null ? primary : secondary;
        if (resolved != null) return resolved;
        if (_fallbackBloodPrefab == null)
            _fallbackBloodPrefab = Resources.Load<GameObject>("PvpWeapons/Effects/BloodImpact");
        return _fallbackBloodPrefab;
    }
}
