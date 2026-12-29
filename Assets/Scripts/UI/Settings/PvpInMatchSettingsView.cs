using System;
using System.Text;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>方案二（去AI感·扁平机能冰白风）局内战术设置主视图（View层）：支持直接在场景编辑布局保存。</summary>
    [DefaultExecutionOrder(-40)]
    [DisallowMultipleComponent]
    public sealed class PvpInMatchSettingsView : MonoBehaviour, IInMatchOverlayState
    {
        [SerializeField] private GameObject _stageRoot;
        [SerializeField] private GameObject _captureBlocker;
        [SerializeField] private InMatchChromeReferences _chrome;
        [SerializeField] private InMatchTabButtonView[] _tabButtons = Array.Empty<InMatchTabButtonView>();
        [SerializeField] private GameObject[] _tabPages = Array.Empty<GameObject>();
        [SerializeField] private UnityEngine.UI.ScrollRect[] _tabScrolls = Array.Empty<UnityEngine.UI.ScrollRect>();
        [SerializeField] private InMatchSettingRowView[] _settingRows = Array.Empty<InMatchSettingRowView>();
        [SerializeField] private InMatchCrosshairPreviewView _crosshairPreview;
        [SerializeField] private InMatchSquadPanelView _squadPanel;
        [SerializeField] private InMatchModalDialogView _modalDialog;

        private readonly InMatchSettingsControllerLogic _logic = new InMatchSettingsControllerLogic();
        private readonly InMatchInputCapturePoller _inputPoller = new InMatchInputCapturePoller();
        private readonly MatchTelemetryFormatter _telemetry = new MatchTelemetryFormatter();
        private readonly StringBuilder _builder = new StringBuilder(128);
        private InMatchModalOrchestrator _modalOrchestrator;
        private Color _authoredBackdropColor;
        private Color _authoredContentColor;
        private int _selectedTab = InMatchSettingsTabCatalog.TAB_CONTROLS;

        public event Action LeaveMatchConfirmed;

        public bool IsOverlayOpen => _stageRoot != null && _stageRoot.activeSelf;
        public bool HasEscapeControl => isActiveAndEnabled;
        public int SelectedTab => _selectedTab;
        public bool HasPendingDisplayChanges => _logic.HasPendingDisplayChanges;
        public bool IsCapturingKey => _logic.IsCapturingKey;
        public InMatchSquadPanelView SquadPanel => _squadPanel;
        public InMatchModalDialogView ModalDialog => _modalDialog;
        public InMatchSettingRowView[] SettingRows => _settingRows;

        private void Awake()
        {
            if (_stageRoot == null || _modalDialog == null || _tabPages.Length != InMatchSettingsTabCatalog.TAB_COUNT)
                Debug.LogError("[InMatchSettings] PvpInMatchSettingsView 缺少核心层级引用: " + name, this);
            _settingRows = GetComponentsInChildren<InMatchSettingRowView>(true);
            _authoredBackdropColor = _chrome.BackdropShape != null ? _chrome.BackdropShape.color : InMatchSettingsTabCatalog.BackdropDim;
            _authoredContentColor = _chrome.ContentPanelShape != null ? _chrome.ContentPanelShape.color : InMatchSettingsTabCatalog.PaperSheet;
            _modalOrchestrator = new InMatchModalOrchestrator(this, _logic, _inputPoller, _modalDialog);
            if (_stageRoot != null) _stageRoot.SetActive(false);
        }

        private void OnEnable() { InMatchOverlayRegistry.RegisterOverlay(this); SetInteractiveListeners(true); }

        private void OnDisable()
        {
            SetInteractiveListeners(false);
            if (IsOverlayOpen) CloseOverlay(false);
            InMatchOverlayRegistry.UnregisterOverlay(this);
        }

        private void Update()
        {
            _telemetry.StepFrame(Time.unscaledDeltaTime);
            if (InMatchOverlayRegistry.IsInviteOpen) return;
            if (!IsOverlayOpen) { if (_inputPoller.WasUnconsumedEscapePressed()) OpenOverlay(); return; }
            _modalDialog.TickToast(Time.unscaledTime);
            _modalOrchestrator.TickDisplayCountdown(Time.unscaledTime);
            if (_logic.IsCapturingKey) { _modalOrchestrator.StepKeyCapture(_captureBlocker, Time.unscaledTime); return; }
            if (TryHandleOpenEscapeHierarchy()) return;
            if (InMatchInputCapturePoller.WasApplyShortcutPressed()) HandleApplyDisplayClicked();
            if (_telemetry.ShouldRefreshNow(Time.unscaledTime)) RefreshLiveMatchContext();
        }

        private void LateUpdate()
        {
            if (IsOverlayOpen && _selectedTab == InMatchSettingsTabCatalog.TAB_CROSSHAIR && _crosshairPreview != null)
                _crosshairPreview.TickDynamicSpread(_logic.WorkingDraft, Time.unscaledTime);
        }

        /// <summary>绑定对局玩家注册表以驱动小队静音卡片，由对局HUD组合根在绑定面板时调用。</summary>
        public void BindPlayerRegistry(PvpPlayerRegistry registry) => _squadPanel?.BindPlayerRegistry(registry);

        /// <summary>展开局内战术设置覆层并解锁鼠标光标，由按 ESC 或点击右上角快捷设置入口调用。</summary>
        public void OpenOverlay()
        {
            if (IsOverlayOpen) return;
            _logic.OpenSession(GameSettingsService.Current);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _stageRoot.SetActive(true);
            _captureBlocker.SetActive(false);
            _modalDialog.HideModal();
            _modalDialog.HideToast();
            _telemetry.ForceImmediateRefresh();
            SelectTab(_selectedTab);
            RefreshLiveMatchContext();
        }

        /// <summary>收起局内战术设置覆层、回滚未确认分辨率并在对局进行中恢复鼠标锁定，由 ESC 或返回战斗按钮调用。</summary>
        public void CloseOverlay(bool canRelockCursor = true)
        {
            if (!IsOverlayOpen) return;
            _logic.CancelKeyCapture();
            _logic.RevertDisplayPreviewIfNeeded();
            InMatchChromePresenter.CloseExpandedDropdowns(_settingRows);
            _captureBlocker.SetActive(false);
            _modalDialog.HideModal();
            _stageRoot.SetActive(false);
            if (canRelockCursor && InMatchChromePresenter.CanLockCursorForCombat())
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        /// <summary>切换左侧五个局内设置分类页签并刷新对应内容面板与透视底板，由导航按钮点击调用。</summary>
        public void SelectTab(int tabIndex)
        {
            _selectedTab = Mathf.Clamp(tabIndex, 0, InMatchSettingsTabCatalog.TAB_COUNT - 1);
            _logic.CancelKeyCapture();
            _captureBlocker.SetActive(false);
            InMatchChromePresenter.CloseExpandedDropdowns(_settingRows);
            InMatchChromePresenter.ApplyTabSelection(_selectedTab, in _chrome, _tabPages, _tabButtons);
            if (_selectedTab < _tabScrolls.Length && _tabScrolls[_selectedTab] != null)
                _tabScrolls[_selectedTab].verticalNormalizedPosition = 1f;
            SyncCutoutBackdrop();
            RefreshControls();
            if (_selectedTab == InMatchSettingsTabCatalog.TAB_AUDIO_SQUAD) _squadPanel?.RefreshSquadPanel();
        }

        /// <summary>同步所有设置行控件、底部状态文案与准心实时预览，由控制器或模态编排器在数据变更后调用。</summary>
        public void RefreshControls()
        {
            InMatchChromePresenter.RefreshRowsAndFooter(_logic, _selectedTab, _settingRows, in _chrome);
            _crosshairPreview?.RefreshCrosshair(_logic.WorkingDraft, _builder);
        }

        private void SetInteractiveListeners(bool isOn)
        {
            InMatchChromePresenter.BindButton(_chrome.TopResumeButton, HandleResumeClicked, isOn);
            InMatchChromePresenter.BindButton(_chrome.HeroResumeButton, HandleResumeClicked, isOn);
            InMatchChromePresenter.BindButton(_chrome.LeaveMatchButton, HandleLeaveMatchClicked, isOn);
            InMatchChromePresenter.BindButton(_chrome.QuitDesktopButton, HandleQuitDesktopClicked, isOn);
            InMatchChromePresenter.BindButton(_chrome.ResetTabButton, HandleResetTabClicked, isOn);
            InMatchChromePresenter.BindButton(_chrome.ApplyDisplayButton, HandleApplyDisplayClicked, isOn);
            InMatchChromePresenter.BindTabs(_tabButtons, HandleTabButtonClicked, isOn);
            InMatchChromePresenter.BindRows(_settingRows, HandleRowValueEdited, HandleKeyCaptureRequested, isOn);
            if (_crosshairPreview != null)
            {
                if (isOn) _crosshairPreview.BackdropModeChanged += SyncCutoutBackdrop;
                else _crosshairPreview.BackdropModeChanged -= SyncCutoutBackdrop;
            }
            if (_modalDialog == null) return;
            if (isOn) { _modalDialog.ConfirmClicked += HandleModalConfirmed; _modalDialog.CancelClicked += HandleModalCancelled; }
            else { _modalDialog.ConfirmClicked -= HandleModalConfirmed; _modalDialog.CancelClicked -= HandleModalCancelled; }
        }

        private void HandleResumeClicked() { GameSettingsService.PlayUiClick(); CloseOverlay(true); }
        private void HandleTabButtonClicked(int index) { GameSettingsService.PlayUiClick(); SelectTab(index); }
        private void HandleApplyDisplayClicked() => _modalOrchestrator.BeginDisplayApply(Time.unscaledTime);
        private void HandleResetTabClicked() => _modalOrchestrator.OpenResetTabModal(_selectedTab);
        private void HandleLeaveMatchClicked() => _modalOrchestrator.OpenLeaveMatchModal();
        private void HandleQuitDesktopClicked() => _modalOrchestrator.OpenQuitDesktopModal();
        private void HandleModalConfirmed() => _modalOrchestrator.ConfirmActiveModal(_selectedTab, Time.unscaledTime, ExecuteLeaveMatch);
        private void HandleModalCancelled() => _modalOrchestrator.CancelActiveModal(Time.unscaledTime);

        private void HandleRowValueEdited(string settingId, object value)
        {
            GameSettingsService.PlayUiClick();
            if (!_logic.ApplySettingChange(settingId, value, out string error) && error.Length > 0)
                _modalDialog.ShowToast(error, Time.unscaledTime);
            RefreshControls();
        }

        private void HandleKeyCaptureRequested(string settingId)
        {
            if (!_logic.TryBeginKeyCapture(settingId)) return;
            GameSettingsService.PlayUiClick();
            _inputPoller.MarkCaptureStarted();
            _captureBlocker.SetActive(true);
            RefreshControls();
            _modalDialog.ShowToast("请按下新键位或滚动鼠标滚轮（ESC 取消）", Time.unscaledTime);
        }

        private bool TryHandleOpenEscapeHierarchy()
        {
            if (!_inputPoller.WasUnconsumedEscapePressed()) return false;
            if (_modalDialog.IsModalVisible) { HandleModalCancelled(); _inputPoller.MarkEscapeConsumed(); return true; }
            if (InMatchChromePresenter.CloseExpandedDropdowns(_settingRows)) { _inputPoller.MarkEscapeConsumed(); return true; }
            CloseOverlay(true);
            return true;
        }

        private void ExecuteLeaveMatch()
        {
            CloseOverlay(false); SquadCommsService.ResetSession(); LeaveMatchConfirmed?.Invoke();
            if (LobbyManager.Instance != null && !LobbyManager.Instance.IsReturningToLobby) LobbyManager.Instance.LeaveRoom();
        }

        private void RefreshLiveMatchContext()
        {
            InMatchChromePresenter.RefreshTopBarContext(in _chrome, _telemetry.CurrentSmoothedFps, _builder);
            if (_selectedTab == InMatchSettingsTabCatalog.TAB_AUDIO_SQUAD) _squadPanel?.RefreshSquadPanel();
        }
        private void SyncCutoutBackdrop() => InMatchChromePresenter.ApplyCutoutBackdrop(_selectedTab == InMatchSettingsTabCatalog.TAB_CROSSHAIR && _crosshairPreview != null && _crosshairPreview.IsLiveCutoutMode, in _chrome, _authoredBackdropColor, _authoredContentColor);
    }
}
