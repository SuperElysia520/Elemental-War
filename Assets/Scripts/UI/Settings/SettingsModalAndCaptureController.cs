using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Settings
{
    internal enum SettingsModalOperation
    {
        None, CommitDisplay, ResetDefaults, DiscardAndClose, SwapBinding, SwitchAccount, QuitGame
    }

    /// <summary>纯控制层：管理设置面板的二次确认弹窗、15 秒显示回滚倒计时与键鼠/滚轮捕获状态机。</summary>
    internal sealed class SettingsModalAndCaptureController
    {
        private const float DISPLAY_CONFIRM_SECONDS = 15f;
        private const float SCROLL_CAPTURE_THRESHOLD = 0.1f;

        private readonly SettingsPanelView _view;
        private readonly StringBuilder _builder;
        private string _captureId, _swapPreviousPath, _swapNewPath;
        private SettingDefinition _swapConflictDef, _swapTargetDef;
        private SettingsModalOperation _operation;
        private int _captureFrame, _modalOpenedFrame = -1, _lastCountdownSeconds = -1;
        private float _displayDeadline;
        private bool _isDisplayPreview;

        public string CaptureId => _captureId;
        public bool IsCapturing => _captureId != null;
        public int InputConsumedFrame { get; private set; } = -1;

        public SettingsModalAndCaptureController(SettingsPanelView view, StringBuilder sharedBuilder)
        {
            _view = view;
            _builder = sharedBuilder;
        }

        public void ResetState(GameSettingsData savedSnapshot, bool shouldRevertDisplay)
        {
            if (shouldRevertDisplay && _isDisplayPreview && savedSnapshot != null)
                GameSettingsService.ApplyDisplay(savedSnapshot);
            _isDisplayPreview = false;
            _captureId = null;
            _operation = SettingsModalOperation.None;
            _lastCountdownSeconds = -1;
        }

        public void TickDisplayCountdown(GameSettingsData savedSnapshot)
        {
            if (!_isDisplayPreview) return;
            int seconds = Mathf.Max(0, Mathf.CeilToInt(_displayDeadline - Time.unscaledTime));
            if (seconds != _lastCountdownSeconds)
            {
                _lastCountdownSeconds = seconds;
                _view.modalBody.text = _builder.Clear().Append("请确认画面显示正常。").Append(seconds).Append(" 秒后将自动恢复之前的显示设置。").ToString();
            }
            if (seconds == 0) CancelModal(savedSnapshot);
        }

        public void TickCapture(Keyboard keyboard)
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
            if (Mathf.Abs(mouse.scroll.ReadValue().y) > SCROLL_CAPTURE_THRESHOLD) { CaptureBinding(SettingsBindingRules.SCROLL_ANY_PATH); return; }
            if (mouse.leftButton.wasPressedThisFrame) CaptureBinding("<Mouse>/leftButton");
            else if (mouse.rightButton.wasPressedThisFrame) CaptureBinding("<Mouse>/rightButton");
            else if (mouse.middleButton.wasPressedThisFrame) CaptureBinding("<Mouse>/middleButton");
            else if (mouse.forwardButton.wasPressedThisFrame) CaptureBinding("<Mouse>/forwardButton");
            else if (mouse.backButton.wasPressedThisFrame) CaptureBinding("<Mouse>/backButton");
        }

        public void BeginDisplayPreview(GameSettingsData draft)
        {
            GameSettingsService.ApplyDisplay(draft);
            _isDisplayPreview = true;
            _displayDeadline = Time.unscaledTime + DISPLAY_CONFIRM_SECONDS;
            _lastCountdownSeconds = -1;
            OpenModal("保留新的显示设置？", string.Empty, "保留并应用", SettingsModalOperation.CommitDisplay);
        }

        public void OpenModal(string title, string body, string confirmLabel, SettingsModalOperation op)
        {
            EndCapture();
            GameSettingsService.PlayUiClick();
            _view.modalTitle.text = title;
            _view.modalBody.text = body;
            _view.modalConfirmLabel.text = confirmLabel;
            _operation = op;
            _modalOpenedFrame = Time.frameCount;
            _view.modal.SetActive(true);
            _view.modalConfirm.Select();
        }

        public void Confirm()
        {
            if (Time.frameCount <= _modalOpenedFrame) return;
            SettingsModalOperation op = _operation;
            _operation = SettingsModalOperation.None;
            _view.modal.SetActive(false);
            if (op == SettingsModalOperation.CommitDisplay) { _isDisplayPreview = false; _view.CommitDraft(); }
            else if (op == SettingsModalOperation.ResetDefaults) _view.ResetDraftToDefaults();
            else if (op == SettingsModalOperation.DiscardAndClose) _view.DiscardDraftAndClose();
            else if (op == SettingsModalOperation.SwapBinding && _swapConflictDef != null && _swapTargetDef != null)
            {
                _swapConflictDef.Set(_view.Draft, _swapPreviousPath);
                _swapTargetDef.Set(_view.Draft, _swapNewPath);
                _view.Refresh();
            }
            else if (op == SettingsModalOperation.SwitchAccount) _view.ConfirmSwitchAccount();
            else if (op == SettingsModalOperation.QuitGame) _view.ConfirmQuitGame();
        }

        public void CancelModal(GameSettingsData savedSnapshot)
        {
            if (_isDisplayPreview && savedSnapshot != null)
            {
                GameSettingsService.ApplyDisplay(savedSnapshot);
                _isDisplayPreview = false;
                _lastCountdownSeconds = -1;
                _view.Draft.displayMode = savedSnapshot.displayMode;
                _view.Draft.resolution = savedSnapshot.resolution;
                _view.Refresh();
                _view.ShowToast("已恢复之前的显示设置");
            }
            _view.modal.SetActive(false);
            _operation = SettingsModalOperation.None;
        }

        public void StartCapture(string id)
        {
            if (_view.modal.activeSelf) return;
            _captureId = id;
            _captureFrame = Time.frameCount;
            _view.captureBlocker.SetActive(true);
            _view.Refresh();
            _view.ShowToast("请按下新键位或滚动鼠标滚轮，ESC 取消");
        }

        public void EndCapture()
        {
            if (_captureId == null) return;
            _captureId = null;
            _view.captureBlocker.SetActive(false);
            _view.Refresh();
        }

        public void CaptureBinding(string path)
        {
            if (_captureId == null) return;
            InputConsumedFrame = Time.frameCount;
            if (!SettingsPlayerInput.ValidBinding(path))
            {
                _view.ShowToast("此键为系统保留键（ESC），请选择其他键位。");
                return;
            }
            SettingDefinition target = SettingsSchema.Find(_captureId);
            string previous = (string)target.Get(_view.Draft);
            SettingDefinition conflict = FindConflictingBinding(target.id, path);
            EndCapture();
            if (conflict != null)
            {
                _swapConflictDef = conflict; _swapTargetDef = target; _swapPreviousPath = previous; _swapNewPath = path;
                string prompt = _builder.Clear().Append(SettingsPlayerInput.DisplayName(path)).Append(" 已绑定“")
                    .Append(conflict.label).Append("”，是否与“").Append(target.label).Append("”交换？").ToString();
                OpenModal("按键已被占用", prompt, "交换按键", SettingsModalOperation.SwapBinding);
                return;
            }
            target.Set(_view.Draft, path);
            _view.Refresh();
            _view.ShowToast(_builder.Clear().Append("“").Append(target.label).Append("”已绑定 ")
                .Append(SettingsPlayerInput.DisplayName(path)).ToString());
        }

        public void MarkInputConsumed() => InputConsumedFrame = Time.frameCount;

        private SettingDefinition FindConflictingBinding(string targetId, string path)
        {
            for (int i = 0; i < SettingsSchema.Rows.Length; i++)
            {
                SettingDefinition row = SettingsSchema.Rows[i];
                if (row.kind == SettingKind.Key && row.id != targetId && (string)row.Get(_view.Draft) == path)
                    return row;
            }
            return null;
        }
    }
}
