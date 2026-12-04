using System.Text;
using FPS.Settings;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>局内深色毛玻璃聊天视图（View层，布局2左中位置）：支持常态6秒无底板渐隐、按键唤醒输入、TAB切频道与滚轮翻阅。</summary>
[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public sealed class PvpMatchChatView : MonoBehaviour
{
    [SerializeField] private CanvasGroup _rootCanvasGroup;
    [SerializeField] private CanvasGroup _historyBackdropGroup;
    [SerializeField] private CanvasGroup _historyTextGroup;
    [SerializeField] private ScrollRect _scrollRect;
    [SerializeField] private RectTransform _contentRect;
    [SerializeField] private TMP_Text _passiveKeyHintText;
    [SerializeField] private GameObject _composerRoot;
    [SerializeField] private UnityEngine.UI.Button _channelButton;
    [SerializeField] private UnityEngine.UI.Image _channelBadgeBg;
    [SerializeField] private TMP_Text _channelBadgeText;
    [SerializeField] private TMP_InputField _inputField;
    [SerializeField] private TMP_Text _charCountText;
    [SerializeField] private TMP_Text[] _pooledLineTexts;

    private readonly PvpMatchChatLogic _logic = new PvpMatchChatLogic();
    private readonly PvpChatLinePoolAndInputHelper _helper = new PvpChatLinePoolAndInputHelper();
    private readonly StringBuilder _uiBuilder = new StringBuilder(48);

    private PvpPlayerRegistry _playerRegistry;
    private float _lastMessageTime = -100f;
    private int _openedOnFrame = -1;
    private bool _isInputOpen;

    public bool IsInputOpen => _isInputOpen;

    /// <summary>注入对局玩家注册表引用以解析本地阵营，由主 HUD 组合根初始化时调用。</summary>
    public void BindRegistry(PvpPlayerRegistry registry) => _playerRegistry = registry;

    private void Awake()
    {
        if (_rootCanvasGroup == null || _scrollRect == null || _contentRect == null || _inputField == null)
            Debug.LogError("[PvpChat] PvpMatchChatView 缺少核心序列化字段: " + name, this);
        if (_inputField != null) _inputField.characterLimit = PvpMatchChatLogic.MAX_INPUT_CHARS;
        ApplyVisualState(false);
    }

    private void OnEnable()
    {
        _logic.ResetSession(GameSettingsService.Current);
        ApplySettings(GameSettingsService.Current);
        GameSettingsService.Changed += ApplySettings;
        PvpMatchEventBus.ChatMessageReceived += HandleChatMessageReceived;
        if (_channelButton != null) _channelButton.onClick.AddListener(HandleChannelButtonClicked);
        if (_inputField != null) _inputField.onValueChanged.AddListener(HandleInputValueChanged);
        _helper.SetEnabled(true);
        RefreshChannelBadge();
        UpdateCharCounter(string.Empty);
    }

    private void OnDisable()
    {
        GameSettingsService.Changed -= ApplySettings;
        PvpMatchEventBus.ChatMessageReceived -= HandleChatMessageReceived;
        if (_channelButton != null) _channelButton.onClick.RemoveListener(HandleChannelButtonClicked);
        if (_inputField != null) _inputField.onValueChanged.RemoveListener(HandleInputValueChanged);
        _helper.SetEnabled(false);
        if (_isInputOpen) CloseInput(false);
        InMatchOverlayRegistry.SetChatInputOpen(false);
    }

    private void OnDestroy() => _helper.Dispose();

    private void Update()
    {
        PollMatchMilestones();
        if (InMatchOverlayRegistry.IsOverlayOpen) { if (_isInputOpen) CloseInput(false); return; }
        if (_isInputOpen) StepOpenInputFrame();
        else if (_helper.WasOpenTriggeredThisFrame()) OpenInput();
        UpdatePassiveFade();
    }

    private void StepOpenInputFrame()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) { InMatchOverlayRegistry.ConsumeEscapeForCurrentFrame(); CloseInput(true); return; }
        if (kb != null && kb.tabKey.wasPressedThisFrame) { HandleChannelButtonClicked(); FocusInputField(); return; }
        if (Time.frameCount > _openedOnFrame && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            SubmitCurrentDraftAndClose();
    }

    /// <summary>展开聊天输入框、显示历史滚动背景并解锁鼠标光标，由按下聊天快捷键调用。</summary>
    public void OpenInput()
    {
        if (_isInputOpen || InMatchOverlayRegistry.IsOverlayOpen) return;
        if (PvpMatchChatLogic.IsChatDisabledByPrivacy(GameSettingsService.Current))
        {
            AppendFormattedLine("<color=#FFD95E><b>[系统]</b></color> 局内聊天已在隐私设置中设为「全部关闭」。");
            return;
        }
        _isInputOpen = true; _openedOnFrame = Time.frameCount;
        InMatchOverlayRegistry.SetChatInputOpen(true);
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        ApplyVisualState(true); RefreshChannelBadge();
        if (_inputField != null) _inputField.SetTextWithoutNotify(string.Empty);
        UpdateCharCounter(string.Empty);
        if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 0f;
        FocusInputField();
    }

    /// <summary>收起聊天输入框并在战斗进行中恢复第一人称鼠标锁定，由发送完成或按 ESC 调用。</summary>
    public void CloseInput(bool relockCursorForCombat)
    {
        _isInputOpen = false;
        InMatchOverlayRegistry.SetChatInputOpen(false);
        if (_inputField != null) { _inputField.SetTextWithoutNotify(string.Empty); _inputField.DeactivateInputField(); }
        ApplyVisualState(false);
        if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 0f;
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (relockCursorForCombat && (lobby == null || !lobby.IsPvpMatchOver) && !InMatchOverlayRegistry.IsOverlayOpen)
        {
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }
    }

    private void SubmitCurrentDraftAndClose()
    {
        string clean = LobbyRosterQueries.SanitizeChatContent(_inputField != null ? _inputField.text : string.Empty);
        if (!string.IsNullOrEmpty(clean)) DispatchOutgoingChat(clean);
        CloseInput(true);
    }

    private void DispatchOutgoingChat(string cleanText)
    {
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (lobby != null && lobby.IsSpawned) { PvpMatchEventBus.RequestSendChat(_logic.ActiveChannel, cleanText); return; }
        PvpChatFilterContext ctx = PvpChatLinePoolAndInputHelper.ResolveLocalContext(_playerRegistry);
        HandleChatMessageReceived(new PvpChatNetMessage
        {
            SenderClientId = ctx.LocalClientId, SenderTeam = (byte)(ctx.LocalTeam == LobbyTeam.None ? LobbyTeam.Blue : ctx.LocalTeam),
            SenderSlot = 1, Channel = (byte)_logic.ActiveChannel, SenderName = new FixedString64Bytes("本地干员"), Content = new FixedString128Bytes(cleanText)
        });
    }

    private void HandleChatMessageReceived(PvpChatNetMessage msg)
    {
        if (_logic.TryFormatNetMessage(in msg, PvpChatLinePoolAndInputHelper.ResolveLocalContext(_playerRegistry), out string line))
            AppendFormattedLine(line);
    }

    private void AppendFormattedLine(string formattedLine)
    {
        _helper.AppendToPool(formattedLine, _pooledLineTexts, _contentRect, _scrollRect);
        _lastMessageTime = Time.unscaledTime;
    }

    private void PollMatchMilestones()
    {
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (lobby == null || lobby.GameMode != LobbyGameMode.PVP) return;
        string notice = _logic.PollMatchMilestoneSystemNotice(lobby.IsStarted.Value, lobby.IsPvpSuddenDeath.Value, lobby.IsPvpMatchOver, lobby.WinnerTeam);
        if (!string.IsNullOrEmpty(notice)) AppendFormattedLine(notice);
    }

    private void ApplySettings(GameSettingsData data)
    {
        if (data == null) return;
        _helper.ApplyBinding(data.kb_chat);
        _logic.SyncChannelWithPrivacy(data);
        RefreshChannelBadge();
        if (_passiveKeyHintText != null)
            _passiveKeyHintText.text = _uiBuilder.Clear().Append('[').Append(SettingsBindingRules.FormatDisplayName(_helper.BoundChatPath)).Append("] 打开聊天").ToString();
    }

    private void HandleChannelButtonClicked() { _logic.ToggleChannel(GameSettingsService.Current); RefreshChannelBadge(); }
    private void HandleInputValueChanged(string current) => UpdateCharCounter(current);

    private void RefreshChannelBadge()
    {
        bool isTeam = _logic.ActiveChannel == PvpChatChannel.Team;
        if (_channelBadgeBg != null) _channelBadgeBg.color = isTeam ? PvpDarkGlassTheme.AccentCyan : PvpDarkGlassTheme.AccentGold;
        if (_channelBadgeText != null) { _channelBadgeText.text = isTeam ? "小队 ⇄" : "全部 ⇄"; _channelBadgeText.color = PvpDarkGlassTheme.TextDarkInk; }
    }

    private void UpdateCharCounter(string text)
    {
        if (_charCountText == null) return;
        _charCountText.text = _uiBuilder.Clear().Append(string.IsNullOrEmpty(text) ? 0 : text.Length).Append('/').Append(PvpMatchChatLogic.MAX_INPUT_CHARS).ToString();
    }

    private void ApplyVisualState(bool open)
    {
        if (_historyBackdropGroup != null) { _historyBackdropGroup.alpha = open ? 1f : 0f; _historyBackdropGroup.blocksRaycasts = open; _historyBackdropGroup.interactable = open; }
        if (_scrollRect != null) _scrollRect.enabled = open;
        if (_composerRoot != null && _composerRoot.activeSelf != open) _composerRoot.SetActive(open);
        if (_passiveKeyHintText != null && _passiveKeyHintText.gameObject.activeSelf == open) _passiveKeyHintText.gameObject.SetActive(!open);
    }

    private void UpdatePassiveFade()
    {
        if (_historyTextGroup == null) return;
        float alpha = PvpMatchChatLogic.EvaluatePassiveAlpha(Time.unscaledTime, _lastMessageTime, _isInputOpen);
        if (!Mathf.Approximately(_historyTextGroup.alpha, alpha)) _historyTextGroup.alpha = alpha;
    }

    private void FocusInputField() { if (_inputField != null) { _inputField.ActivateInputField(); _inputField.MoveTextEnd(false); } }
}
