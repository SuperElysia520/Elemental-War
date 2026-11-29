using UnityEngine;

/// <summary>
/// Golden Sample 数据层配置资产（Data 层：仅承载序列化静态参数与只读属性，不依赖 Logic 或 View）。
/// </summary>
[CreateAssetMenu(fileName = "XxxData", menuName = "FPS/GoldenSamples/XxxData")]
public sealed class XxxData : ScriptableObject
{
    private const int MIN_MAGAZINE_CAPACITY = 1;
    private const float MIN_SHOT_INTERVAL_SECONDS = 0.02f;
    private const float MIN_SCAN_INTERVAL_SECONDS = 0.05f;

    [SerializeField] private int _magazineCapacity = 30;
    [SerializeField] private float _shotIntervalSeconds = 0.1f;
    [SerializeField] private float _maxRangeMeters = 80f;
    [SerializeField] private float _baseDamage = 28f;
    [SerializeField] private float _scanIntervalSeconds = 0.25f;

    public int MagazineCapacity => Mathf.Max(MIN_MAGAZINE_CAPACITY, _magazineCapacity);
    public float ShotIntervalSeconds => Mathf.Max(MIN_SHOT_INTERVAL_SECONDS, _shotIntervalSeconds);
    public float MaxRangeMeters => Mathf.Max(0f, _maxRangeMeters);
    public float BaseDamage => Mathf.Max(0f, _baseDamage);
    public float ScanIntervalSeconds => Mathf.Max(MIN_SCAN_INTERVAL_SECONDS, _scanIntervalSeconds);
}

/// <summary>
/// Golden Sample 只读状态快照（Data 层：使用 readonly struct 按值传参，确保热路径零堆分配）。
/// </summary>
public readonly struct XxxStateSnapshot
{
    public int CurrentAmmo { get; }
    public int MaxAmmo { get; }
    public bool IsReadyToFire { get; }

    /// <summary>
    /// 创建不可变弹药与冷却状态快照；由 XxxLogic 在状态变化或外部拉取时调用。
    /// </summary>
    public XxxStateSnapshot(int currentAmmo, int maxAmmo, bool isReadyToFire)
    {
        CurrentAmmo = currentAmmo;
        MaxAmmo = maxAmmo;
        IsReadyToFire = isReadyToFire;
    }
}
