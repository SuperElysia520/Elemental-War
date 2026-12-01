using UnityEngine;

/// <summary>准心可见性与动态散布度只读状态源接口，解耦设置准心视图与两套角色控制器。</summary>
public interface ICrosshairStateProvider
{
    bool IsCrosshairVisible { get; }
    float CrosshairDynamicSpread { get; }
}

/// <summary>当前本地活跃准心状态源注册中心：优先联机全身角色，回退单机控制器。</summary>
public static class CrosshairStateRegistry
{
    private static ICrosshairStateProvider _primary;
    private static ICrosshairStateProvider _fallback;

    public static ICrosshairStateProvider ActiveProvider => _primary ?? _fallback;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticRegistry()
    {
        _primary = null;
        _fallback = null;
    }

    /// <summary>注册高优先级准心状态源（本地联机全身角色），在获得本地相机控制权时调用。</summary>
    public static void SetPrimary(ICrosshairStateProvider provider) => _primary = provider;

    /// <summary>注销高优先级准心状态源，在角色反生成或销毁释放控制权时调用。</summary>
    public static void ClearPrimary(ICrosshairStateProvider provider)
    {
        if (ReferenceEquals(_primary, provider)) _primary = null;
    }

    /// <summary>注册回退准心状态源（单机角色控制器），在其 OnEnable 时调用。</summary>
    public static void SetFallback(ICrosshairStateProvider provider) => _fallback = provider;

    /// <summary>注销回退准心状态源，在其 OnDisable 时调用。</summary>
    public static void ClearFallback(ICrosshairStateProvider provider)
    {
        if (ReferenceEquals(_fallback, provider)) _fallback = null;
    }
}
