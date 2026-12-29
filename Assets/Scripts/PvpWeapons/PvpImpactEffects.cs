using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using FPS.Resource;
using FPS.UI;

public enum PvpImpactSurface : byte { Stone, Metal, Wood, Character }

internal sealed class ImpactPoolRing
{
    public sealed class Entry
    {
        public GameObject Instance;
        public ParticleSystem[] Particles;
        public float ExpiresAt;
        public Transform Follow;
        public Vector3 LocalPoint;
        public Quaternion LocalRotation;
    }

    private readonly GameObject _prefab;
    private readonly Transform _parent;
    private readonly Entry[] _entries;
    private int _cursor;

    public ImpactPoolRing(GameObject prefab, Transform parent, int capacity)
    {
        _prefab = prefab;
        _parent = parent;
        _entries = new Entry[Mathf.Max(1, capacity)];
    }

    public Entry Acquire()
    {
        int index = _cursor++ % _entries.Length;
        Entry entry = _entries[index];
        if (entry != null && entry.Instance != null)
            return entry;

        GameObject created = Object.Instantiate(_prefab, _parent);
        entry = new Entry
        {
            Instance = created,
            Particles = created.GetComponentsInChildren<ParticleSystem>(true),
        };
        _entries[index] = entry;
        return entry;
    }

    public void TickActive(float now)
    {
        for (int i = 0; i < _entries.Length; i++)
        {
            Entry entry = _entries[i];
            if (entry == null || entry.Instance == null || !entry.Instance.activeSelf)
                continue;
            if (now >= entry.ExpiresAt)
            {
                entry.Instance.SetActive(false);
                entry.Follow = null;
                continue;
            }
            if (entry.Follow != null)
            {
                entry.Instance.transform.SetPositionAndRotation(
                    entry.Follow.TransformPoint(entry.LocalPoint),
                    entry.Follow.rotation * entry.LocalRotation);
            }
        }
    }
}

/// <summary>场景级弹孔与受击粒子环形对象池，按表面/预制体独立分桶复用 ParticleSystem 数组。</summary>
public sealed class PvpImpactEffects : MonoBehaviour
{
    private const int CapacityPerPool = 16;
    private static readonly string[] SurfaceResourcePaths =
    {
        PanelCatalog.Stone, PanelCatalog.Metal, PanelCatalog.Wood, PanelCatalog.Blood
    };

    private static PvpImpactEffects _instance;
    private readonly GameObject[] _surfacePrefabs = new GameObject[4];
    private readonly Dictionary<GameObject, ImpactPoolRing> _prefabPools = new Dictionary<GameObject, ImpactPoolRing>(8);
    private readonly List<ImpactPoolRing> _ringList = new List<ImpactPoolRing>(8);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _instance = null;

    /// <summary>按命中对象是否为角色播放池化弹孔或血液粒子，供武器弹道命中反馈调用。</summary>
    public static void Play(Vector3 position, Vector3 normal, bool character, Transform follow = null, float scale = 1f)
        => Play(position, normal, character ? PvpImpactSurface.Character : PvpImpactSurface.Stone, follow, scale);

    /// <summary>按表面材质类型播放池化弹孔或受击粒子，供环境与角色命中表现调用。</summary>
    public static void Play(Vector3 position, Vector3 normal, PvpImpactSurface surface, Transform follow = null, float scale = 1f)
    {
        if (Application.isBatchMode) return;
        EnsureInstance().EmitSurface(position, normal, surface, follow, scale, 5f);
    }

    /// <summary>使用指定粒子预制体在命中点播放池化特效，供角色自定义血液预制体复用。</summary>
    public static void PlayPrefab(GameObject prefab, Vector3 position, Quaternion rotation, float scale = 1f, float lifetime = 3f)
    {
        if (Application.isBatchMode || prefab == null) return;
        EnsureInstance().EmitPrefab(prefab, position, rotation, null, Vector3.zero, scale, Mathf.Max(0.1f, lifetime));
    }

    private PanelAssets _sceneAssets;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterScene()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
#if !UNITY_SERVER
        if (!DedicatedServerBootstrap.IsDedicatedServerProcess)
            SceneManager.sceneLoaded += OnSceneLoaded;
#endif
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == GameFlowScenes.PvpMatch || scene.name == GameFlowScenes.TrainingRange)
            EnsureInstance().PrepareEffects();
    }

    internal static GameObject Blood => _instance != null
        ? _instance._surfacePrefabs[(int)PvpImpactSurface.Character] : null;
    internal static AudioClip Headshot => _instance != null ? _instance._headshot : null;
    private AudioClip _headshot;

    private async void PrepareEffects()
    {
        if (_sceneAssets != null) return;
        var assets = _sceneAssets = new PanelAssets();
        for (int i = 0; i < SurfaceResourcePaths.Length; i++)
        {
            try
            {
                var prefab = await assets.LoadAsync<GameObject>(SurfaceResourcePaths[i]);
                var pool = new ImpactPoolRing(prefab, transform, CapacityPerPool);
                for (int j = 0; j < CapacityPerPool; j++) pool.Acquire().Instance.SetActive(false);
                _prefabPools.Add(prefab, pool);
                _ringList.Add(pool);
                _surfacePrefabs[i] = prefab;
            }
            catch (System.ObjectDisposedException) when (assets.Closed) { return; }
            catch (System.Exception error) { Debug.LogException(error, this); }
        }
        try { _headshot = await assets.LoadAsync<AudioClip>(PanelCatalog.Headshot); }
        catch (System.ObjectDisposedException) when (assets.Closed) { return; }
        catch (System.Exception error) { Debug.LogException(error, this); }
    }

    private static PvpImpactEffects EnsureInstance()
    {
        if (_instance == null)
            _instance = new GameObject("PVP Impact Effects").AddComponent<PvpImpactEffects>();
        return _instance;
    }

    private void EmitSurface(Vector3 position, Vector3 normal, PvpImpactSurface surface, Transform follow, float scale, float lifetime)
    {
        int surfaceIndex = Mathf.Clamp((int)surface, 0, SurfaceResourcePaths.Length - 1);
        GameObject prefab = _surfacePrefabs[surfaceIndex];
        if (prefab == null) return;

        Vector3 safeNormal = normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up;
        Quaternion rotation = Quaternion.LookRotation(safeNormal);
        Vector3 hitPosition = position + safeNormal * 0.002f;
        EmitPrefab(prefab, hitPosition, rotation, follow, hitPosition, scale, lifetime);
    }

    private void EmitPrefab(GameObject prefab, Vector3 position, Quaternion rotation, Transform follow, Vector3 followWorldPos, float scale, float lifetime)
    {
        if (!_prefabPools.TryGetValue(prefab, out ImpactPoolRing ring))
        {
            ring = new ImpactPoolRing(prefab, transform, CapacityPerPool);
            _prefabPools.Add(prefab, ring);
            _ringList.Add(ring);
        }

        ImpactPoolRing.Entry entry = ring.Acquire();
        entry.Instance.transform.localScale = prefab.transform.localScale * Mathf.Max(0.1f, scale);
        entry.Instance.transform.SetPositionAndRotation(position, rotation);
        entry.Follow = follow;
        entry.LocalPoint = follow != null ? follow.InverseTransformPoint(followWorldPos) : Vector3.zero;
        entry.LocalRotation = follow != null ? Quaternion.Inverse(follow.rotation) * rotation : Quaternion.identity;
        entry.ExpiresAt = Time.time + lifetime;
        entry.Instance.SetActive(true);

        ParticleSystem[] systems = entry.Particles;
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] == null) continue;
            systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            systems[i].Play(false);
        }
    }

    private void LateUpdate()
    {
        float now = Time.time;
        for (int i = 0; i < _ringList.Count; i++)
            _ringList[i].TickActive(now);
    }

#if FPS_TEST_PLAYER && !UNITY_SERVER
    internal bool StoneReady => _ringList.Count == SurfaceResourcePaths.Length && _headshot != null;
    internal void StartValidation() => PrepareEffects();
    internal void EmitValidation()
    {
        for (int i = 0; i < 20; i++)
            EmitSurface(Vector3.zero, Vector3.up, (PvpImpactSurface)(i % 4), null, 1f, 1f);
    }
#endif

    private void OnDestroy()
    {
        _sceneAssets?.Dispose();
        if (_instance == this)
            _instance = null;
    }
}
