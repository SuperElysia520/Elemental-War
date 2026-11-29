using System;
using System.Collections.Generic;

/// <summary>
/// Golden Sample 纯业务逻辑层（Logic 层：纯 C# 实现，生命周期归组合根管理，可直接进行单元测试）。
/// </summary>
public sealed class XxxLogic
{
    private const int MAX_RECENT_TARGET_COUNT = 16;

    private readonly XxxData _config;
    private readonly List<int> _recentHitTargetIds = new List<int>(MAX_RECENT_TARGET_COUNT);

    private int _currentAmmo;
    private float _cooldownRemainingSeconds;

    public event Action<XxxStateSnapshot> StateChanged;

    public bool CanFire => _currentAmmo > 0 && _cooldownRemainingSeconds <= 0f;
    public int RecentHitCount => _recentHitTargetIds.Count;

    /// <summary>
    /// 通过构造函数注入静态配置并初始化弹匣状态；由场景组合根在装配阶段调用。
    /// </summary>
    public XxxLogic(XxxData config)
    {
        _config = config != null ? config : throw new ArgumentNullException(nameof(config));
        _currentAmmo = _config.MagazineCapacity;
        _cooldownRemainingSeconds = 0f;
    }

    /// <summary>
    /// 获取当前弹药与开火就绪快照；由 XxxView 在 OnEnable 初始化同步或降频巡检时调用。
    /// </summary>
    public XxxStateSnapshot GetSnapshot()
    {
        return new XxxStateSnapshot(_currentAmmo, _config.MagazineCapacity, CanFire);
    }

    /// <summary>
    /// 推进射击冷却计时并在冷却归零帧通知视图；由 XxxView 在每帧 Update 中调用。
    /// </summary>
    public void TickCooldown(float deltaTime)
    {
        if (_cooldownRemainingSeconds <= 0f || deltaTime <= 0f)
            return;

        _cooldownRemainingSeconds -= deltaTime;
        if (_cooldownRemainingSeconds > 0f)
            return;

        _cooldownRemainingSeconds = 0f;
        PublishState();
    }

    /// <summary>
    /// 校验 CanFire 状态并消耗一发弹药；由 XxxView 在采样到开火输入且通过前置检查后调用。
    /// </summary>
    public bool TryConsumeShot(int hitTargetInstanceId)
    {
        if (!CanFire)
            return false;

        _currentAmmo--;
        _cooldownRemainingSeconds = _config.ShotIntervalSeconds;
        RecordHitTarget(hitTargetInstanceId);
        PublishState();
        return true;
    }

    /// <summary>
    /// 补满弹匣并复用清空本轮命中列表；由 XxxView 在采样到换弹输入时调用。
    /// </summary>
    public void Reload()
    {
        if (_currentAmmo == _config.MagazineCapacity)
            return;

        _currentAmmo = _config.MagazineCapacity;
        _cooldownRemainingSeconds = 0f;
        _recentHitTargetIds.Clear();
        PublishState();
    }

    /// <summary>
    /// 重置对局期命中缓存；仅由组合根在对局重置或销毁模型时调用。
    /// </summary>
    public void ResetSessionCache()
    {
        _recentHitTargetIds.Clear();
    }

    private void RecordHitTarget(int hitTargetInstanceId)
    {
        if (hitTargetInstanceId == 0)
            return;
        if (_recentHitTargetIds.Count >= MAX_RECENT_TARGET_COUNT)
            _recentHitTargetIds.Clear();

        _recentHitTargetIds.Add(hitTargetInstanceId);
    }

    private void PublishState()
    {
        StateChanged?.Invoke(GetSnapshot());
    }
}
