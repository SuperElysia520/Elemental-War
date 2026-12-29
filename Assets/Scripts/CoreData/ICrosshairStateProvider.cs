using UnityEngine;

/// <summary>设置准心视图读取的本地角色状态。</summary>
public interface ICrosshairStateProvider
{
    bool IsCrosshairVisible { get; }
    float CrosshairDynamicSpread { get; }
}

public static class CrosshairStateRegistry
{
    public static ICrosshairStateProvider ActiveProvider { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticRegistry() => ActiveProvider = null;

    public static void Register(ICrosshairStateProvider provider) => ActiveProvider = provider;

    public static void Unregister(ICrosshairStateProvider provider)
    {
        if (ReferenceEquals(ActiveProvider, provider)) ActiveProvider = null;
    }
}
