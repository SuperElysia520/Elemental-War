using System;
using System.Text;
using FPS.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace FPS.Settings
{
    internal sealed class SettingsPanelSubNodeCache
    {
        private readonly Transform[] _tabActiveEdges;
        private readonly UnityEngine.UI.Graphic[] _tabIcons;
        private readonly UnityEngine.UI.Text[] _quickLabels;
        private readonly string _preloadedHeadingChars;

        public SettingsPanelSubNodeCache(UnityEngine.UI.Button[] tabButtons, UnityEngine.UI.Button[] quickButtons)
        {
            _tabActiveEdges = new Transform[tabButtons.Length];
            _tabIcons = new UnityEngine.UI.Graphic[tabButtons.Length];
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null) continue;
                _tabActiveEdges[i] = tabButtons[i].transform.Find("ActiveEdge");
                Transform iconNode = tabButtons[i].transform.Find("Icon");
                if (iconNode != null) iconNode.TryGetComponent(out _tabIcons[i]);
            }

            _quickLabels = new UnityEngine.UI.Text[quickButtons.Length];
            for (int i = 0; i < quickButtons.Length; i++)
            {
                if (quickButtons[i] != null)
                    _quickLabels[i] = quickButtons[i].GetComponentInChildren<UnityEngine.UI.Text>(true);
            }
            _preloadedHeadingChars = string.Concat(SettingsSchema.Titles) + "设置";
        }

        public void ApplyTabVisuals(int selectedIndex, SettingsPanelView view, Color highlightColor, Color dimColor)
        {
            for (int i = 0; i < view.tabPages.Length; i++)
            {
                bool on = i == selectedIndex;
                view.tabPages[i].SetActive(on);
                view.tabHighlights[i].color = on ? highlightColor : SettingsPalette.Tab;
                if (i < _tabActiveEdges.Length && _tabActiveEdges[i] != null) _tabActiveEdges[i].gameObject.SetActive(false);
                if (i < _tabIcons.Length && _tabIcons[i] != null) _tabIcons[i].color = on ? SettingsPalette.Navy : Color.white;
                view.tabLabels[i].color = on ? SettingsPalette.Navy : dimColor;
                view.tabEnglish[i].color = SettingsPalette.Secondary;
            }
            if (view.titleText.font != null)
                view.titleText.font.RequestCharactersInTexture(_preloadedHeadingChars, view.titleText.fontSize, view.titleText.fontStyle);
        }

        public void ApplyQuickQualityVisuals(int qualityIndex, SettingsShape[] highlights, Color highlightColor)
        {
            for (int i = 0; i < highlights.Length; i++)
            {
                bool selected = i == qualityIndex;
                highlights[i].color = selected ? highlightColor : SettingsPalette.Control;
                if (i < _quickLabels.Length && _quickLabels[i] != null)
                    _quickLabels[i].color = selected ? SettingsPalette.Navy : SettingsPalette.White;
            }
        }
    }

    /// <summary>设置面板主视图：隔离编辑草稿直至应用保存，并处理改键捕获与显示模式倒计时回退。</summary>
    [DefaultExecutionOrder(-30)]
    public sealed class SettingsPanelView : LobbyPageView
    {
        private enum ModalOperation { None, CommitDisplay, ResetDefaults, DiscardAndClose, SwapBinding }

        private static readonly Color Cyan = SettingsPalette.Gold;
        private static readonly Color Dim = SettingsPalette.White;

        public GameObject[] tabPages = new GameObject[0];
        public UnityEngine.UI.Button[] tabButtons = new UnityEngine.UI.Button[0], quickButtons = new UnityEngine.UI.Button[0];
        public SettingsShape[] tabHighlights = new SettingsShape[0], quickHighlights = new SettingsShape[0];
        public UnityEngine.UI.Text[] tabLabels = new UnityEngine.UI.Text[0], tabEnglish = new UnityEngine.UI.Text[0];
        public UnityEngine.UI.ScrollRect[] scrollViews = new UnityEngine.UI.ScrollRect[0];
        public UnityEngine.UI.Text headerPlayerName;
        public UnityEngine.UI.Text titleText, titleEnglish, titleNumber, watermarkText, watermarkNumber, profileText;
        public UnityEngine.UI.Text saveStatus, saveTime, feedbackText, previewDescription, previewMode;
        public UnityEngine.UI.Button applyButton, cancelButton, resetButton, backButton;
        public SettingsCrosshairGraphic preview, zoomPreview;
        public GameObject feedback, captureBlocker, modal;
        public UnityEngine.UI.Text modalTitle, modalBody, modalConfirmLabel;
        public UnityEngine.UI.Button modalConfirm, modalCancel;
        public SettingsRowView[] rows = new SettingsRowView[0];

        public event Action CloseRequested;
        public GameSettingsData Draft { get; private set; }
        public int SelectedTab { get; private set; }
        public bool HasUnsavedChanges => Draft != null && Draft.Differences(_saved) > 0;
        public bool IsCapturing => _captureId != null;
        public int InputConsumedFrame { get; private set; } = -1;

        private readonly StringBuilder _textBuilder = new StringBuilder(96);
        private SettingsPanelSubNodeCache _subNodes;
        private UnityAction[] _tabListeners, _quickListeners;
        private GameSettingsData _saved;
        private string _captureId, _swapPreviousPath, _swapNewPath;
        private SettingDefinition _swapConflictDef, _swapTargetDef;
        private ModalOperation _modalOperation;
        private int _captureFrame, _modalOpenedFrame = -1, _lastCountdownSeconds = -1;
        private float _feedbackUntil, _displayDeadline;
        private bool _displayPreview, _listenersRegistered;

        protected override void Awake()
        {
            base.Awake();
            if (rows.Length == 0) rows = GetComponentsInChildren<SettingsRowView>(true);
            for (int i = 0; i < rows.Length; i++) rows[i].Bind(this);
            _subNodes = new SettingsPanelSubNodeCache(tabButtons, quickButtons);

            _tabListeners = new UnityAction[tabButtons.Length];
            for (int i = 0; i < tabButtons.Length; i++) { int tab = i; _tabListeners[i] = () => SelectTab(tab); }
            _quickListeners = new UnityAction[quickButtons.Length];
            for (int i = 0; i < quickButtons.Length; i++) { int quality = i; _quickListeners[i] = () => Change("quality", quality); }
        }

        private void OnEnable()
        {
            RegisterListeners();
            _saved = GameSettingsService.Current.Copy();
            Draft = _saved.Copy();
            if (rows == null || rows.Length == 0) return;
            _captureId = null; _displayPreview = false; _modalOperation = ModalOperation.None; _lastCountdownSeconds = -1;
            modal.SetActive(false); captureBlocker.SetActive(false); feedback.SetActive(false);
            SelectTab(0);
            Refresh();
        }

        private void OnDisable()
        {
            UnregisterListeners();
            if (_displayPreview && _saved != null) GameSettingsService.ApplyDisplay(_saved);
            _displayPreview = false; _captureId = null; _modalOperation = ModalOperation.None;
        }

        private void RegisterListeners()
        {
            if (_listenersRegistered) return;
            _listenersRegistered = true;
            if (_tabListeners != null)
                for (int i = 0; i < tabButtons.Length && i < _tabListeners.Length; i++) if (tabButtons[i] != null) tabButtons[i].onClick.AddListener(_tabListeners[i]);
            if (_quickListeners != null)
                for (int i = 0; i < quickButtons.Length && i < _quickListeners.Length; i++) if (quickButtons[i] != null) quickButtons[i].onClick.AddListener(_quickListeners[i]);
            if (applyButton != null) applyButton.onClick.AddListener(Apply);
            if (cancelButton != null) cancelButton.onClick.AddListener(Revert);
            if (resetButton != null) resetButton.onClick.AddListener(RequestReset);
            if (backButton != null) backButton.onClick.AddListener(RequestClose);
            if (modalConfirm != null) modalConfirm.onClick.AddListener(Confirm);
            if (modalCancel != null) modalCancel.onClick.AddListener(CancelModal);
        }

        private void UnregisterListeners()
        {
            if (!_listenersRegistered) return;
            _listenersRegistered = false;
            if (_tabListeners != null)
                for (int i = 0; i < tabButtons.Length && i < _tabListeners.Length; i++) if (tabButtons[i] != null) tabButtons[i].onClick.RemoveListener(_tabListeners[i]);
            if (_quickListeners != null)
                for (int i = 0; i < quickButtons.Length && i < _quickListeners.Length; i++) if (quickButtons[i] != null) quickButtons[i].onClick.RemoveListener(_quickListeners[i]);
            if (applyButton != null) applyButton.onClick.RemoveListener(Apply);
            if (cancelButton != null) cancelButton.onClick.RemoveListener(Revert);
            if (resetButton != null) resetButton.onClick.RemoveListener(RequestReset);
            if (backButton != null) backButton.onClick.RemoveListener(RequestClose);
            if (modalConfirm != null) modalConfirm.onClick.RemoveListener(Confirm);
            if (modalCancel != null) modalCancel.onClick.RemoveListener(CancelModal);
        }

        /// <summary>同步大厅顶栏玩家昵称，由大厅控制器在渲染页面时调用。</summary>
        public override void Render(PlayerProfileData profile, PlayerAvatarCatalog catalog, string message, bool busy)
        {
            base.Render(profile, catalog, string.Empty, busy);
            if (headerPlayerName != null) headerPlayerName.text = profile != null ? profile.DisplayName : "PLAYER";
        }

        private void Update()
        {
            if (feedback.activeSelf && Time.unscaledTime > _feedbackUntil) feedback.SetActive(false);
            TickDisplayCountdown();
            Keyboard keyboard = Keyboard.current;
            if (_captureId != null) { TickBindingCapture(keyboard); return; }
            if (TryConsumeEscapeShortcut(keyboard) || modal.activeSelf) return;
            TickTabAndSaveShortcuts(keyboard);
        }

        private void TickDisplayCountdown()
        {
            if (!_displayPreview) return;
            int seconds = Mathf.Max(0, Mathf.CeilToInt(_displayDeadline - Time.unscaledTime));
            if (seconds != _lastCountdownSeconds)
            {
                _lastCountdownSeconds = seconds;
                modalBody.text = _textBuilder.Clear().Append("请确认画面显示正常。").Append(seconds).Append(" 秒后将自动恢复之前的显示设置。").ToString();
            }
            if (seconds == 0) CancelModal();
        }

        private void TickBindingCapture(Keyboard keyboard)
        {
            if (Time.frameCount <= _captureFrame) return;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame) { EndCapture(); InputConsumedFrame = Time.frameCount; return; }
                foreach (var key in keyboard.allKeys)
                    if (key != null && key.wasPressedThisFrame) { CaptureBinding("<Keyboard>/" + key.name); return; }
            }
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.leftButton.wasPressedThisFrame) CaptureBinding("<Mouse>/leftButton");
            else if (mouse.rightButton.wasPressedThisFrame) CaptureBinding("<Mouse>/rightButton");
            else if (mouse.middleButton.wasPressedThisFrame) CaptureBinding("<Mouse>/middleButton");
            else if (mouse.forwardButton.wasPressedThisFrame) CaptureBinding("<Mouse>/forwardButton");
            else if (mouse.backButton.wasPressedThisFrame) CaptureBinding("<Mouse>/backButton");
        }

        private bool TryConsumeEscapeShortcut(Keyboard keyboard)
        {
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return false;
            if (modal.activeSelf) { CancelModal(); InputConsumedFrame = Time.frameCount; return true; }
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].dropdown != null && rows[i].dropdown.IsExpanded)
                {
                    rows[i].dropdown.Hide(); InputConsumedFrame = Time.frameCount; return true;
                }
            }
            return false;
        }

        private void TickTabAndSaveShortcuts(Keyboard keyboard)
        {
            if (keyboard == null) return;
            if (EventSystem.current != null && IsTabButtonFocused(EventSystem.current.currentSelectedGameObject))
            {
                if (keyboard.downArrowKey.wasPressedThisFrame) { SelectTab((SelectedTab + 1) % 5); tabButtons[SelectedTab].Select(); }
                else if (keyboard.upArrowKey.wasPressedThisFrame) { SelectTab((SelectedTab + 4) % 5); tabButtons[SelectedTab].Select(); }
            }
            if (keyboard.enterKey.wasPressedThisFrame && (keyboard.ctrlKey.isPressed || keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed))
                Apply();
        }

        private bool IsTabButtonFocused(GameObject selected)
        {
            if (selected == null) return false;
            for (int i = 0; i < tabButtons.Length; i++)
                if (tabButtons[i] != null && tabButtons[i].gameObject == selected) return true;
            return false;
        }

        /// <summary>切换左侧设置分类页签并重置滚动条位置，由分类按钮或方向键导航调用。</summary>
        public void SelectTab(int index)
        {
            index = Mathf.Clamp(index, 0, 4);
            EndCapture();
            for (int i = 0; i < rows.Length; i++) if (rows[i].dropdown != null) rows[i].dropdown.Hide();
            SelectedTab = index;
            if (_subNodes == null) _subNodes = new SettingsPanelSubNodeCache(tabButtons, quickButtons);
            _subNodes.ApplyTabVisuals(index, this, Cyan, Dim);
            titleText.text = SettingsSchema.Titles[index] + "设置";
            titleText.cachedTextGenerator.Invalidate(); titleText.SetAllDirty();
            if (titleEnglish != null) titleEnglish.text = SettingsSchema.Subtitles[index];
            string indexText = (index + 1).ToString("00");
            titleNumber.text = indexText; watermarkText.text = SettingsSchema.English[index]; watermarkNumber.text = indexText;
            watermarkText.gameObject.SetActive(false); watermarkNumber.gameObject.SetActive(false);
            Canvas.ForceUpdateCanvases();
            if (scrollViews[index] != null)
            {
                var scroll = scrollViews[index]; scroll.StopMovement(); scroll.verticalNormalizedPosition = 1f;
                scroll.verticalScrollbar.gameObject.SetActive(scroll.content.rect.height > scroll.viewport.rect.height + 0.5f);
            }
        }

        /// <summary>修改编辑草稿中指定字段的值并即时刷新预览，由子行控件交互调用。</summary>
        public void Change(string id, object value)
        {
            if (Draft == null || modal.activeSelf) return;
            SettingsSchema.Find(id)?.Set(Draft, value);
            Refresh();
            GameSettingsService.PlayUiClick();
        }

        /// <summary>将编辑草稿同步渲染至所有设置行、底部保存状态栏与准心预览，由面板状态变更时调用。</summary>
        public void Refresh()
        {
            if (Draft == null || _saved == null) return;
            for (int i = 0; i < rows.Length; i++) rows[i].Refresh(Draft, rows[i].settingId == _captureId);
            int changed = Draft.Differences(_saved);
            saveStatus.text = changed == 0 ? "配置已同步" : _textBuilder.Clear().Append(changed).Append(" 项未保存").ToString();
            saveStatus.color = changed == 0 ? SettingsPalette.White : Cyan;
            saveTime.text = "上次保存 · " + (GameSettingsService.LastSaved.Length > 0 ? GameSettingsService.LastSaved : "--:--:--");
            applyButton.interactable = changed > 0; cancelButton.interactable = changed > 0;
            string[] names = SettingsSchema.QualityNames;
            profileText.text = names[Mathf.Clamp(Draft.quality, 0, names.Length - 1)];
            if (_subNodes == null) _subNodes = new SettingsPanelSubNodeCache(tabButtons, quickButtons);
            _subNodes.ApplyQuickQualityVisuals(Draft.quality, quickHighlights, Cyan);
            if (preview != null) preview.Configure(Draft);
            if (zoomPreview != null) zoomPreview.Configure(Draft);
            if (previewDescription != null)
                previewDescription.text = _textBuilder.Clear().Append(SettingsSchema.Find("x_style").options[Draft.x_style]).Append(" · ")
                    .Append(SettingsSchema.Find("x_color").options[Draft.x_color]).Append(" · 长").Append(Draft.x_len).Append(" 隙").Append(Draft.x_gap).Append(" 粗").Append(Draft.x_thick).ToString();
            if (previewMode != null) previewMode.text = Draft.x_dynamic ? "动态扩散" : "静态准心";
        }

        private void LateUpdate()
        {
            if (SelectedTab != 4 || Draft == null) return;
            float spread = Draft.x_dynamic ? (1f - Mathf.Cos(Time.unscaledTime * 3.3f)) * 2.5f : 0f;
            preview.SetSpread(Draft.x_gap + spread);
            zoomPreview.SetSpread(Draft.x_gap + spread);
        }

        /// <summary>校验并保存草稿修改；若显示输出发生变化则先开启 15 秒显示确认弹窗，由应用按钮或快捷键调用。</summary>
        public void Apply()
        {
            if (!HasUnsavedChanges || _captureId != null || modal.activeSelf) return;
            Draft.Sanitize();
            if (!Draft.DisplayEquals(_saved))
            {
                GameSettingsService.ApplyDisplay(Draft);
                _displayPreview = true; _displayDeadline = Time.unscaledTime + 15f; _lastCountdownSeconds = -1;
                OpenModal("保留新的显示设置？", string.Empty, "保留并应用", ModalOperation.CommitDisplay);
                return;
            }
            Commit();
        }

        private void Commit()
        {
            _displayPreview = false;
            if (GameSettingsService.Save(Draft, out string error))
            {
                _saved = GameSettingsService.Current.Copy(); Draft = _saved.Copy();
                Notify("配置已保存 // CONFIG SAVED");
            }
            else Notify(error);
            Refresh();
        }

        /// <summary>放弃当前未保存草稿并恢复至上次已保存状态，由取消按钮调用。</summary>
        public void Revert()
        {
            if (modal.activeSelf) return;
            EndCapture(); Draft = _saved.Copy(); Refresh(); Notify("更改已还原 // REVERTED");
        }

        /// <summary>弹出恢复出厂默认设置确认框，由恢复默认按钮调用。</summary>
        public void RequestReset()
        {
            if (modal.activeSelf) return;
            OpenModal("恢复默认设置？", "所有设置将恢复默认值。点击“应用”后保存，账号数据不受影响。", "恢复默认", ModalOperation.ResetDefaults);
        }

        /// <summary>处理返回大厅请求；若有未保存修改则先弹出放弃确认框，由返回按钮或大厅返回链调用。</summary>
        public void RequestClose()
        {
            if (InputConsumedFrame == Time.frameCount) return;
            if (_captureId != null) { EndCapture(); return; }
            if (modal.activeSelf) { CancelModal(); return; }
            for (int i = 0; i < rows.Length; i++) if (rows[i].dropdown != null && rows[i].dropdown.IsExpanded) { rows[i].dropdown.Hide(); return; }
            if (HasUnsavedChanges) OpenModal("放弃尚未保存的更改？", "离开后将使用上次保存的设置。", "放弃并返回", ModalOperation.DiscardAndClose);
            else CloseRequested?.Invoke();
        }

        private void OpenModal(string title, string body, string confirm, ModalOperation operation)
        {
            EndCapture();
            modalTitle.text = title; modalBody.text = body; modalConfirmLabel.text = confirm;
            _modalOperation = operation; _modalOpenedFrame = Time.frameCount;
            modal.SetActive(true); modalConfirm.Select();
        }

        private void Confirm()
        {
            if (Time.frameCount <= _modalOpenedFrame) return;
            ModalOperation op = _modalOperation;
            _modalOperation = ModalOperation.None;
            modal.SetActive(false);
            if (op == ModalOperation.CommitDisplay) Commit();
            else if (op == ModalOperation.ResetDefaults) { Draft = GameSettingsData.Defaults(); Refresh(); }
            else if (op == ModalOperation.DiscardAndClose) { Draft = _saved.Copy(); CloseRequested?.Invoke(); }
            else if (op == ModalOperation.SwapBinding && _swapConflictDef != null && _swapTargetDef != null)
            {
                _swapConflictDef.Set(Draft, _swapPreviousPath); _swapTargetDef.Set(Draft, _swapNewPath); Refresh();
            }
        }

        /// <summary>关闭当前确认弹窗；若处于显示测试中则回滚旧显示模式，由取消按钮或倒计时归零调用。</summary>
        public void CancelModal()
        {
            if (_displayPreview)
            {
                GameSettingsService.ApplyDisplay(_saved); _displayPreview = false; _lastCountdownSeconds = -1;
                Draft.displayMode = _saved.displayMode; Draft.resolution = _saved.resolution;
                Refresh(); Notify("已恢复之前的显示设置");
            }
            modal.SetActive(false); _modalOperation = ModalOperation.None;
        }

        /// <summary>进入指定键位项的按键捕获模式，由设置行的键帽按钮点击调用。</summary>
        public void StartCapture(string id)
        {
            if (modal.activeSelf) return;
            _captureId = id; _captureFrame = Time.frameCount; captureBlocker.SetActive(true);
            Refresh(); Notify("请按下新的键位，ESC 取消");
        }

        private void EndCapture()
        {
            if (_captureId == null) return;
            _captureId = null; captureBlocker.SetActive(false); Refresh();
        }

        /// <summary>提交捕获到的键鼠输入路径并检测键位占用冲突，由输入监听或自动化测试调用。</summary>
        public void CaptureBinding(string path)
        {
            if (_captureId == null) return;
            InputConsumedFrame = Time.frameCount;
            if (!SettingsPlayerInput.ValidBinding(path)) { Notify("此键为系统保留或固定操作键，请选择其他键位。"); return; }
            SettingDefinition target = SettingsSchema.Find(_captureId);
            string previous = (string)target.Get(Draft);
            SettingDefinition conflict = FindConflictingKeyBinding(target.id, path);
            EndCapture();
            if (conflict != null)
            {
                _swapConflictDef = conflict; _swapTargetDef = target; _swapPreviousPath = previous; _swapNewPath = path;
                string prompt = _textBuilder.Clear().Append(SettingsPlayerInput.DisplayName(path)).Append(" 已绑定“").Append(conflict.label).Append("”，是否与“").Append(target.label).Append("”交换？").ToString();
                OpenModal("按键已被占用", prompt, "交换按键", ModalOperation.SwapBinding);
            }
            else
            {
                target.Set(Draft, path); Refresh();
                Notify(_textBuilder.Clear().Append("“").Append(target.label).Append("”已绑定 ").Append(SettingsPlayerInput.DisplayName(path)).ToString());
            }
        }

        private SettingDefinition FindConflictingKeyBinding(string targetId, string path)
        {
            for (int i = 0; i < SettingsSchema.Rows.Length; i++)
            {
                SettingDefinition row = SettingsSchema.Rows[i];
                if (row.kind == SettingKind.Key && row.id != targetId && (string)row.Get(Draft) == path) return row;
            }
            return null;
        }

        private void Notify(string text) { feedbackText.text = text; feedback.SetActive(true); _feedbackUntil = Time.unscaledTime + 3f; }
#if UNITY_EDITOR
        /// <summary>在编辑器离线构建/截图流程中初始化默认草稿并渲染首页签，供 SettingsPanelBuilder 调用。</summary>
        public void InitializeEditorPreview() { _saved = GameSettingsData.Defaults(); Draft = _saved.Copy(); SelectTab(0); Refresh(); }
#endif
    }
}
