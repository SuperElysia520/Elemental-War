using UnityEngine;

/// <summary>局内全屏战术覆盖层只读状态接口，用于解耦角色输入采样、计分板与局内设置面板。</summary>
public interface IInMatchOverlayState
{
    bool IsOverlayOpen { get; }
    bool HasEscapeControl { get; }
}

/// <summary>当前对局活跃覆盖层与聊天输入态注册表：按接口暴露 ESC 接管与操控阻断状态，消除跨 View 直接引用。</summary>
public static class InMatchOverlayRegistry
{
    private static IInMatchOverlayState _activeOverlay;
    private static int _escapeConsumedFrame = -1;

    public static bool IsInviteOpen { get; internal set; }
    public static bool IsOverlayOpen => IsInviteOpen || (_activeOverlay != null && _activeOverlay.IsOverlayOpen);
    public static bool HasEscapeController => _activeOverlay != null && _activeOverlay.HasEscapeControl;
    public static bool IsChatInputOpen { get; private set; }
    public static bool IsEscapeConsumedThisFrame => _escapeConsumedFrame == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        _activeOverlay = null;
        IsInviteOpen = false;
        IsChatInputOpen = false;
        _escapeConsumedFrame = -1;
    }

    /// <summary>注册当前场景的局内战术覆盖层控制器，由局内设置视图在启用时调用，会接管局内 ESC 键逻辑。</summary>
    public static void RegisterOverlay(IInMatchOverlayState overlayState)
    {
        _activeOverlay = overlayState;
    }

    /// <summary>注销当前场景的局内战术覆盖层控制器，由局内设置视图在停用或销毁时调用，恢复默认回退控制。</summary>
    public static void UnregisterOverlay(IInMatchOverlayState overlayState)
    {
        if (ReferenceEquals(_activeOverlay, overlayState))
            _activeOverlay = null;
    }

    /// <summary>更新局内聊天输入框激活状态，由局内聊天视图在展开或收起输入栏时调用，用于阻断角色操控与计分板热键。</summary>
    public static void SetChatInputOpen(bool isOpen)
    {
        IsChatInputOpen = isOpen;
    }

    /// <summary>标记当前帧 ESC 已被聊天输入框等前置浮层消费，由前置浮层按 ESC 关闭时调用，防止同帧弹出暂停菜单。</summary>
    public static void ConsumeEscapeForCurrentFrame()
    {
        _escapeConsumedFrame = Time.frameCount;
    }
}
