using System;
using System.Text;
using FPS.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace FPS.Settings
{
    /// <summary>设置面板主视图：驱动六个分类页签、草稿预览刷新，并将弹窗/改键委托给交互控制器。</summary>
    [DefaultExecutionOrder(-30)]
    public sealed class SettingsPanelView : LobbyPageView
    {
        private const int CROSSHAIR_TAB_INDEX = 4;
        private const float TOAST_DURATION_SECONDS = 3f;

        public GameObject[] tabPages = new GameObject[0];
        public UnityEngine.UI.Button[] tabButtons = new UnityEngine.UI.Button[0], quickButtons = new UnityEngine.UI.Button[0];
        public SettingsShape[] tabHighlights = new SettingsShape[0], quickHighlights = new SettingsShape[0];
        public UnityEngine.UI.Text[] tabLabels = new UnityEngine.UI.Text[0], tabEnglish = new UnityEngine.UI.Text[0];
        public UnityEngine.UI.ScrollRect[] scrollViews = new UnityEngine.UI.ScrollRect[0];
        public UnityEngine.UI.Text headerPlayerName, titleText, titleEnglish, titleNumber, watermarkText, watermarkNumber, profileText;
        public UnityEngine.UI.Text saveStatus, saveTime, feedbackText, previewDescription, previewMode;
        public UnityEngine.UI.Button applyButton, cancelButton, resetButton, backButton, modalConfirm, modalCancel;
        public SettingsCrosshairGraphic preview, zoomPreview;
        public GameObject feedback, captureBlocker, modal;
        public UnityEngine.UI.Text modalTitle, modalBody, modalConfirmLabel;
        public SettingsRowView[] rows = new SettingsRowView[0];
        [SerializeField] private SettingsPrivacyAccountView _privacyView;

        public event Action CloseRequested, SwitchAccountRequested, QuitGameRequested, OpenBlockedListRequested;
        public SettingsPrivacyAccountView PrivacyView => _privacyView;
        public GameSettingsData Draft { get; private set; }
        public int SelectedTab { get; private set; }
        public bool HasUnsavedChanges => Draft != null && _saved != null && Draft.Differences(_saved) > 0;
        public bool IsCapturing => _interaction != null && _interaction.IsCapturing;
        public int InputConsumedFrame => _interaction != null ? _interaction.InputConsumedFrame : -1;

        private readonly StringBuilder _textBuilder = new StringBuilder(96);
        private SettingsModalAndCaptureController _interaction;
        private SettingsPanelSubNodeCache _subNodes;
        private UnityAction[] _tabListeners;
        private GameSettingsData _saved;
        private float _feedbackUntil;
        private bool _areListenersRegistered;

        protected override void Awake()
        {
            base.Awake();
            EnsureInitialized();
            for (int i = 0; i < rows.Length; i++) rows[i].Bind(this);
            _tabListeners = new UnityAction[tabButtons.Length];
            for (int i = 0; i < tabButtons.Length; i++) { int tab = i; _tabListeners[i] = () => SelectTab(tab); }
        }

        private void EnsureInitialized()
        {
            if (rows.Length == 0) rows = GetComponentsInChildren<SettingsRowView>(true);
            if (_privacyView == null) _privacyView = GetComponentInChildren<SettingsPrivacyAccountView>(true);
            if (_interaction == null) _interaction = new SettingsModalAndCaptureController(this, _textBuilder);
            if (_subNodes == null) _subNodes = new SettingsPanelSubNodeCache(tabButtons);
        }

        private void OnEnable()
        {
            EnsureInitialized();
            SetListenersRegistered(true);
            _saved = GameSettingsService.Current.Copy();
            Draft = _saved.Copy();
            if (rows == null || rows.Length == 0) return;
            _interaction.ResetState(_saved, false);
            modal.SetActive(false); captureBlocker.SetActive(false); feedback.SetActive(false);
            SelectTab(0); Refresh();
        }

        private void OnDisable() { SetListenersRegistered(false); _interaction?.ResetState(_saved, true); }

        private void SetListenersRegistered(bool on)
        {
            if (_areListenersRegistered == on) return;
            _areListenersRegistered = on;
            SettingsPanelSubNodeCache.SetTabListeners(tabButtons, _tabListeners, on);
            SettingsPanelSubNodeCache.BindButton(applyButton, Apply, on);
            SettingsPanelSubNodeCache.BindButton(cancelButton, Revert, on);
            SettingsPanelSubNodeCache.BindButton(resetButton, RequestReset, on);
            SettingsPanelSubNodeCache.BindButton(backButton, RequestClose, on);
            SettingsPanelSubNodeCache.BindButton(modalConfirm, HandleModalConfirm, on);
            SettingsPanelSubNodeCache.BindButton(modalCancel, CancelModal, on);
            BindPrivacyEvents(on);
        }

        private void BindPrivacyEvents(bool on)
        {
            if (_privacyView == null) return;
            if (on) { _privacyView.SwitchAccountClicked += RequestSwitchAccount; _privacyView.QuitGameClicked += RequestQuitGame; _privacyView.OpenBlockedClicked += HandleOpenBlocked; _privacyView.ClearCacheClicked += HandleClearCache; _privacyView.ToastRequested += ShowToast; return; }
            _privacyView.SwitchAccountClicked -= RequestSwitchAccount; _privacyView.QuitGameClicked -= RequestQuitGame; _privacyView.OpenBlockedClicked -= HandleOpenBlocked; _privacyView.ClearCacheClicked -= HandleClearCache; _privacyView.ToastRequested -= ShowToast;
        }

        /// <summary>同步大厅玩家资料与隐私页当前账号卡片，由大厅控制器在展示设置页时调用。</summary>
        public override void Render(PlayerProfileData profile, PlayerAvatarCatalog catalog, string message, bool busy)
        {
            base.Render(profile, catalog, string.Empty, busy);
            if (headerPlayerName != null) headerPlayerName.text = profile != null ? profile.DisplayName : "PLAYER";
            _privacyView?.RenderAccount(profile, catalog);
        }

        private void Update()
        {
            if (feedback.activeSelf && Time.unscaledTime > _feedbackUntil) feedback.SetActive(false);
            _interaction.TickDisplayCountdown(_saved);
            if (InMatchOverlayRegistry.IsInviteOpen || InMatchOverlayRegistry.IsEscapeConsumedThisFrame) return;
            Keyboard keyboard = Keyboard.current;
            if (IsCapturing) { _interaction.TickCapture(keyboard); return; }
            if (TryConsumeEscapeShortcut(keyboard) || modal.activeSelf) return;
            TickTabAndSaveShortcuts(keyboard);
        }

        private bool TryConsumeEscapeShortcut(Keyboard keyboard)
        {
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return false;
            if (modal.activeSelf) { CancelModal(); _interaction.MarkInputConsumed(); return true; }
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].dropdown != null && rows[i].dropdown.IsExpanded) { rows[i].dropdown.Hide(); _interaction.MarkInputConsumed(); return true; }
            return false;
        }

        private void TickTabAndSaveShortcuts(Keyboard keyboard)
        {
            if (keyboard == null) return;
            int count = Mathf.Max(1, tabPages.Length);
            if (EventSystem.current != null && SettingsPanelSubNodeCache.IsButtonFocused(tabButtons, EventSystem.current.currentSelectedGameObject))
            {
                if (keyboard.downArrowKey.wasPressedThisFrame) { SelectTab((SelectedTab + 1) % count); tabButtons[SelectedTab].Select(); }
                else if (keyboard.upArrowKey.wasPressedThisFrame) { SelectTab((SelectedTab + count - 1) % count); tabButtons[SelectedTab].Select(); }
            }
            if (keyboard.enterKey.wasPressedThisFrame && (keyboard.ctrlKey.isPressed || keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed)) Apply();
        }

        /// <summary>切换左侧设置分类页签并重置对应滚动视图位置，由分类按钮或方向键导航调用。</summary>
        public void SelectTab(int index)
        {
            EnsureInitialized();
            index = Mathf.Clamp(index, 0, Mathf.Max(0, tabPages.Length - 1));
            _interaction.EndCapture();
            for (int i = 0; i < rows.Length; i++) if (rows[i].dropdown != null) rows[i].dropdown.Hide();
            SelectedTab = index;
            _subNodes.ApplyTabVisuals(index, this, SettingsPalette.Gold, SettingsPalette.White);
            string heading = index < SettingsSchema.PageHeadings.Length ? SettingsSchema.PageHeadings[index] : SettingsSchema.Titles[index] + "设置";
            titleText.text = ClientContentEvents.GetRules()?.SettingsTitle(index, heading) ?? heading;
            titleText.cachedTextGenerator.Invalidate(); titleText.SetAllDirty();
            if (titleEnglish != null && index < SettingsSchema.Subtitles.Length) titleEnglish.text = SettingsSchema.Subtitles[index];
            Canvas.ForceUpdateCanvases();
            if (index < scrollViews.Length && scrollViews[index] != null)
            {
                var scroll = scrollViews[index]; scroll.StopMovement(); scroll.verticalNormalizedPosition = 1f;
                scroll.verticalScrollbar.gameObject.SetActive(scroll.content.rect.height > scroll.viewport.rect.height + 0.5f);
            }
        }

        /// <summary>修改编辑草稿中指定字段的值并即时刷新显示，由各子行控件交互调用。</summary>
        public void Change(string id, object value) { if (Draft != null && !modal.activeSelf) { SettingsSchema.Find(id)?.Set(Draft, value); Refresh(); GameSettingsService.PlayUiClick(); } }

        /// <summary>将编辑草稿同步渲染至全部设置行、底部保存状态栏与准心预览，由面板状态变更时调用。</summary>
        public void Refresh()
        {
            if (Draft == null || _saved == null) return;
            string capId = _interaction != null ? _interaction.CaptureId : null;
            for (int i = 0; i < rows.Length; i++) rows[i].Refresh(Draft, rows[i].settingId == capId);
            int changed = Draft.Differences(_saved);
            saveStatus.text = changed == 0 ? ClientContentEvents.GetRules()?.SettingDescription("saved", "配置已同步") ?? "配置已同步" : _textBuilder.Clear().Append(changed).Append(" 项未保存").ToString();
            saveStatus.color = changed == 0 ? SettingsPalette.White : SettingsPalette.Gold;
            saveTime.text = (ClientContentEvents.GetRules()?.SettingDescription("saveTime", "上次保存 · ") ?? "上次保存 · ") + (GameSettingsService.LastSaved.Length > 0 ? GameSettingsService.LastSaved : "--:--:--");
            applyButton.interactable = ClientContentEvents.GetRules()?.OfferSettingsApply(changed) ?? changed > 0;
            cancelButton.interactable = changed > 0;
            SettingsPanelSubNodeCache.RefreshCrosshairWidgets(this, Draft, _textBuilder);
        }

        private void LateUpdate() { if (SelectedTab == CROSSHAIR_TAB_INDEX && Draft != null) { float s = Draft.x_dynamic ? (1f - Mathf.Cos(Time.unscaledTime * 3.3f)) * 2.5f : 0f; preview.SetSpread(Draft.x_gap + s); zoomPreview.SetSpread(Draft.x_gap + s); } }

        /// <summary>校验并保存草稿修改；若显示输出发生变化则先开启 15 秒确认弹窗，由应用按钮调用。</summary>
        public void Apply() { if (HasUnsavedChanges && !IsCapturing && !modal.activeSelf) { Draft.Sanitize(); if (!Draft.DisplayEquals(_saved)) _interaction.BeginDisplayPreview(Draft); else CommitDraft(); } }
        internal void CommitDraft() { if (GameSettingsService.Save(Draft, out string err)) { _saved = GameSettingsService.Current.Copy(); Draft = _saved.Copy(); ShowToast("配置已保存 // CONFIG SAVED"); } else ShowToast(err); Refresh(); }
        internal void ResetDraftToDefaults() { Draft = GameSettingsData.Defaults(); Refresh(); }
        internal void DiscardDraftAndClose() { Draft = _saved.Copy(); CloseRequested?.Invoke(); }
        internal void ConfirmSwitchAccount() { Draft = _saved.Copy(); Refresh(); if (SwitchAccountRequested != null) SwitchAccountRequested.Invoke(); else ShowToast("当前为离线预览环境，无法切换账号"); }
        internal void ConfirmQuitGame() { Draft = _saved.Copy(); Refresh(); if (QuitGameRequested != null) QuitGameRequested.Invoke(); else Application.Quit(); }
        internal void ShowToast(string text) { feedbackText.text = text; feedback.SetActive(true); _feedbackUntil = Time.unscaledTime + TOAST_DURATION_SECONDS; }

        /// <summary>放弃当前未保存草稿并恢复至上次保存快照，由取消按钮调用。</summary>
        public void Revert() { if (!modal.activeSelf) { _interaction.EndCapture(); Draft = _saved.Copy(); Refresh(); ShowToast("更改已还原 // REVERTED"); } }
        /// <summary>弹出恢复推荐默认设置确认框，由恢复默认按钮调用。</summary>
        public void RequestReset() { if (!modal.activeSelf) _interaction.OpenModal("恢复默认设置？", "所有设置将恢复默认值。点击“应用设置”后保存，账号数据不受影响。", "恢复默认", SettingsModalOperation.ResetDefaults); }
        /// <summary>弹出切换登录账号二次确认弹窗，由隐私页“切换账号”按钮调用。</summary>
        public void RequestSwitchAccount() { if (!modal.activeSelf) _interaction.OpenModal("切换登录账号？", HasUnsavedChanges ? "注销当前账号并返回登录界面？尚未保存的设置修改将被丢弃。" : "确定要注销当前账号并返回登录界面吗？", "注销并切换", SettingsModalOperation.SwitchAccount); }
        /// <summary>弹出退出客户端二次确认弹窗，由隐私页“退出游戏”按钮调用。</summary>
        public void RequestQuitGame() { if (!modal.activeSelf) _interaction.OpenModal("退出游戏？", HasUnsavedChanges ? "确定要关闭客户端退出到桌面吗？尚未保存的设置修改将被丢弃。" : "确定要关闭客户端并退出到桌面吗？", "退出游戏", SettingsModalOperation.QuitGame); }
        /// <summary>处理返回大厅请求；若有未保存修改则先弹出放弃确认框，由返回按钮或 ESC 调用。</summary>
        public void RequestClose() { if (InputConsumedFrame == Time.frameCount) return; if (IsCapturing) { _interaction.EndCapture(); return; } if (modal.activeSelf) { CancelModal(); return; } for (int i = 0; i < rows.Length; i++) if (rows[i].dropdown != null && rows[i].dropdown.IsExpanded) { rows[i].dropdown.Hide(); return; } if (HasUnsavedChanges) _interaction.OpenModal("放弃尚未保存的更改？", "离开后将继续使用上次保存的设置。", "放弃并返回", SettingsModalOperation.DiscardAndClose); else CloseRequested?.Invoke(); }

        private void HandleModalConfirm() => _interaction.Confirm();
        private void HandleOpenBlocked() { GameSettingsService.PlayUiClick(); if (OpenBlockedListRequested != null) OpenBlockedListRequested.Invoke(); else ShowToast("请在大厅登录状态下查看社交黑名单"); }
        private void HandleClearCache() { int count = GameSettingsService.ClearLocalTempCache(); GameSettingsService.PlayUiClick(); ShowToast(_textBuilder.Clear().Append("本地临时缓存已清理（移除 ").Append(count).Append(" 个临时文件）").ToString()); }

        /// <summary>关闭当前确认弹窗；若处于显示测试中则回滚旧显示模式，由取消按钮或倒计时归零调用。</summary>
        public void CancelModal() => _interaction?.CancelModal(_saved);
        /// <summary>进入指定键位条目的按键或滚轮捕获模式，由设置行键帽按钮点击调用。</summary>
        public void StartCapture(string id) => _interaction?.StartCapture(id);
        /// <summary>提交捕获到的键鼠或滚轮路径并检测键位占用冲突，由输入监听或自动化测试调用。</summary>
        public void CaptureBinding(string path) => _interaction?.CaptureBinding(path);
#if UNITY_EDITOR
        /// <summary>在编辑器离线构建流程中注入隐私子视图引用，仅由编辑器构建工具调用。</summary>
        public void BindPrivacyViewInEditor(SettingsPrivacyAccountView view) => _privacyView = view;
        /// <summary>在编辑器预览与校验中初始化默认快照，仅由编辑器构建工具调用。</summary>
        public void InitializeEditorPreview() { EnsureInitialized(); _saved = GameSettingsData.Defaults(); Draft = _saved.Copy(); _privacyView?.RenderAccount(null, null); SelectTab(0); Refresh(); }
#endif
    }
}
