using System.Collections.Generic;
using FPS.Settings;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>局内聊天消息对象池、历史滚动保持与触发键采样辅助器，隔离滚动列表行复用与 InputAction 重绑细节。</summary>
internal sealed class PvpChatLinePoolAndInputHelper
{
    private const string OPEN_CHAT_ACTION_NAME = "HudOpenChat";
    private const string DEFAULT_CHAT_BINDING = "<Keyboard>/enter";
    private const float BOTTOM_STICK_THRESHOLD_PX = 6f;

    private readonly InputAction _openChatAction = new InputAction(OPEN_CHAT_ACTION_NAME, InputActionType.Button);
    private readonly List<TMP_Text> _activeLines = new List<TMP_Text>(PvpMatchChatLogic.MAX_HISTORY_COUNT);

    private TMP_Text[] _pool;
    private RectTransform _contentRect;
    private ScrollRect _scrollRect;
    private string _boundChatPath = DEFAULT_CHAT_BINDING;
    private int _nextPoolIndex;

    public string BoundChatPath => _boundChatPath;

    public PvpChatLinePoolAndInputHelper()
    {
        _openChatAction.AddBinding(DEFAULT_CHAT_BINDING);
    }

    /// <summary>绑定预制体中的聊天行对象池与滚动容器引用，由 PvpMatchChatView.Awake 初始化时调用。</summary>
    public void BindScrollTargets(TMP_Text[] pool, RectTransform contentRect, ScrollRect scrollRect)
    {
        _pool = pool;
        _contentRect = contentRect;
        _scrollRect = scrollRect;
    }

    /// <summary>切换打开聊天快捷键监听的启用状态，由 PvpMatchChatView 在 OnEnable/OnDisable 时调用。</summary>
    public void SetEnabled(bool isEnabled)
    {
        if (isEnabled) _openChatAction.Enable();
        else _openChatAction.Disable();
    }

    /// <summary>释放内部创建的 InputAction 非托管资源，由 PvpMatchChatView.OnDestroy 调用。</summary>
    public void Dispose() => _openChatAction.Dispose();

    /// <summary>应用玩家设置的聊天唤醒键位路径，由设置变更回调调用，会更新内部按键覆盖绑定。</summary>
    public void ApplyBinding(string path)
    {
        _boundChatPath = string.IsNullOrEmpty(path) ? DEFAULT_CHAT_BINDING : path;
        string overridePath = SettingsBindingRules.IsScrollBinding(_boundChatPath) ? string.Empty : _boundChatPath;
        _openChatAction.ApplyBindingOverride(0, overridePath);
    }

    /// <summary>采样本帧是否触发了打开聊天的快捷键或滚轮绑定，由 PvpMatchChatView.Update 每帧查询，无副作用。</summary>
    public bool WasOpenTriggeredThisFrame()
    {
        if (SettingsBindingRules.IsScrollBinding(_boundChatPath))
            return Mouse.current != null && SettingsBindingRules.IsScrollTriggered(_boundChatPath, Mouse.current.scroll.ReadValue().y);
        if (_openChatAction.WasPressedThisFrame())
            return true;
        return _boundChatPath == DEFAULT_CHAT_BINDING && Keyboard.current != null && Keyboard.current.numpadEnterKey.wasPressedThisFrame;
    }

    /// <summary>同步历史底板、文字渐隐层的射线检测开关与 ScrollRect 启用状态，由聊天框展开或收起时调用。</summary>
    public void ApplyHistoryVisualState(CanvasGroup backdropGroup, CanvasGroup textGroup, bool isOpen)
    {
        if (backdropGroup != null)
        {
            backdropGroup.alpha = isOpen ? 1f : 0f;
            backdropGroup.blocksRaycasts = isOpen;
            backdropGroup.interactable = isOpen;
        }
        if (textGroup != null)
        {
            // 展开时必须同步开启文字层 CanvasGroup 射线检测，否则子级 Viewport 无法命中滚轮与拖拽事件
            if (isOpen) textGroup.alpha = 1f;
            textGroup.blocksRaycasts = isOpen;
            textGroup.interactable = isOpen;
        }
        if (_scrollRect != null)
            _scrollRect.enabled = isOpen;
    }

    /// <summary>停止滚动惯性并将消息列表归位至最底部最新记录处，由打开或关闭聊天框时调用。</summary>
    public void ResetScrollToBottom()
    {
        if (_scrollRect == null) return;
        _scrollRect.StopMovement();
        _scrollRect.verticalNormalizedPosition = 0f;
    }

    /// <summary>向循环行池追加格式化消息；若聊天框正展开且玩家已手动上滑翻阅历史则锁定当前视口行，否则滚至底部。</summary>
    public void AppendToPool(string formattedLine, bool canPreserveHistoryScroll)
    {
        if (string.IsNullOrEmpty(formattedLine) || _pool == null || _pool.Length == 0) return;

        bool isReadingHistory = canPreserveHistoryScroll && IsScrolledUpFromBottom();
        float previousScrollY = _contentRect != null ? _contentRect.anchoredPosition.y : 0f;

        TMP_Text item = AcquireSlot();
        RectTransform anchorLine = isReadingHistory ? FindFirstSurvivingLine(item.transform) : null;
        float anchorYBefore = anchorLine != null ? anchorLine.anchoredPosition.y : 0f;

        item.text = formattedLine;
        if (!item.gameObject.activeSelf) item.gameObject.SetActive(true);
        item.transform.SetAsLastSibling();
        if (_contentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRect);

        if (isReadingHistory)
        {
            RestoreHistoryScrollPosition(previousScrollY, anchorLine, anchorYBefore);
            return;
        }
        ResetScrollToBottom();
    }

    /// <summary>解析本地客户端 ID、所属队伍与当前设置快照，供消息过滤与本地回退发送调用，无副作用。</summary>
    public static PvpChatFilterContext ResolveLocalContext(PvpPlayerRegistry registry)
    {
        ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0UL;
        LobbyTeam localTeam = LobbyTeam.Blue;
        PvpPlayerRegistry resolvedRegistry = registry ?? (LobbyManager.Instance != null ? LobbyManager.Instance.Players : null);
        if (resolvedRegistry != null && resolvedRegistry.TryGetLocalPlayer(out PvpPlayerCombat localCombat) && localCombat != null)
            localTeam = localCombat.Team;
        else if (LobbyManager.Instance?.CurrentLobby != null)
            localTeam = LobbyManager.Instance.CurrentLobby.GetPlayerTeam(localId);
        return new PvpChatFilterContext(localId, localTeam, GameSettingsService.Current);
    }

    private TMP_Text AcquireSlot()
    {
        if (_activeLines.Count < _pool.Length)
        {
            TMP_Text fresh = _pool[_activeLines.Count];
            _activeLines.Add(fresh);
            return fresh;
        }
        TMP_Text recycled = _pool[_nextPoolIndex];
        _nextPoolIndex = (_nextPoolIndex + 1) % _pool.Length;
        return recycled;
    }

    private bool IsScrolledUpFromBottom()
    {
        RectTransform viewportRect = ResolveViewportRect();
        if (_contentRect == null || viewportRect == null) return false;
        float maxScrollY = _contentRect.rect.height - viewportRect.rect.height;
        if (maxScrollY <= BOTTOM_STICK_THRESHOLD_PX) return false;
        float distanceFromBottom = maxScrollY - _contentRect.anchoredPosition.y;
        return distanceFromBottom > BOTTOM_STICK_THRESHOLD_PX;
    }

    private RectTransform FindFirstSurvivingLine(Transform excludedLine)
    {
        if (_contentRect == null) return null;
        int childCount = _contentRect.childCount;
        for (int i = 0; i < childCount; i++)
        {
            Transform child = _contentRect.GetChild(i);
            if (child != excludedLine && child.gameObject.activeSelf)
                return child as RectTransform;
        }
        return null;
    }

    private void RestoreHistoryScrollPosition(float previousScrollY, RectTransform anchorLine, float anchorYBefore)
    {
        RectTransform viewportRect = ResolveViewportRect();
        if (_contentRect == null || viewportRect == null) return;
        float maxScrollY = Mathf.Max(0f, _contentRect.rect.height - viewportRect.rect.height);
        // 当满40条复用首行移至末尾时，补偿其余存活行在 Content 内的上移量，避免阅读画面跳行
        float shiftDelta = anchorLine != null ? (anchorYBefore - anchorLine.anchoredPosition.y) : 0f;
        float rawTargetY = previousScrollY + shiftDelta;
        float clampedTargetY = Mathf.Clamp(rawTargetY, 0f, maxScrollY);
        _contentRect.anchoredPosition = new Vector2(_contentRect.anchoredPosition.x, clampedTargetY);
        if (_scrollRect != null && !Mathf.Approximately(rawTargetY, clampedTargetY))
            _scrollRect.StopMovement();
    }

    private RectTransform ResolveViewportRect()
    {
        if (_scrollRect == null) return null;
        return _scrollRect.viewport != null ? _scrollRect.viewport : _scrollRect.transform as RectTransform;
    }
}
