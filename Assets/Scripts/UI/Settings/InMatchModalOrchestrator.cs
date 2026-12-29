using System;
using System.Text;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内设置弹窗流程与15秒分辨率回滚倒计时编排器，隔离确认分支以保持主视图精简清晰。</summary>
    internal sealed class InMatchModalOrchestrator
    {
        private readonly PvpInMatchSettingsView _owner;
        private readonly InMatchSettingsControllerLogic _logic;
        private readonly InMatchInputCapturePoller _poller;
        private readonly InMatchModalDialogView _modal;
        private readonly StringBuilder _builder;
        private int _lastCountdownSec = -1;

        public InMatchModalOrchestrator(PvpInMatchSettingsView owner, InMatchSettingsControllerLogic logic,
            InMatchInputCapturePoller poller, InMatchModalDialogView modal)
        {
            _owner = owner;
            _logic = logic;
            _poller = poller;
            _modal = modal;
            _builder = new StringBuilder(128);
        }

        public void BeginDisplayApply(float currentUnscaledTime)
        {
            if (!_logic.TryBeginDisplayApply(currentUnscaledTime)) return;
            _lastCountdownSec = -1;
            _modal.ShowModal(new InMatchModalContent(ClientContentEvents.Labels.KeepDisplay, string.Empty, ClientContentEvents.Labels.ApplyDisplay, false));
            TickDisplayCountdown(currentUnscaledTime);
        }

        public void OpenResetTabModal(int selectedTab)
        {
            _logic.OpenModalState(InMatchModalKind.ResetCurrentTab);
            string title = "恢复【" + InMatchSettingsTabCatalog.Tabs[selectedTab].NavTitle + "】默认设置？";
            _modal.ShowModal(new InMatchModalContent(title, "仅重置当前分类下的参数并立即同步，其他分类不受影响。", "恢复本页默认", false));
        }

        public void OpenLeaveMatchModal()
        {
            _logic.OpenModalState(InMatchModalKind.LeaveMatch);
            _modal.ShowModal(new InMatchModalContent(ClientContentEvents.Labels.LeaveRound, "确认后将断开本局PVP连接并返回大厅房间，已修改的设置会自动保留。", "离开对局", true));
        }

        public void OpenQuitDesktopModal()
        {
            _logic.OpenModalState(InMatchModalKind.QuitToDesktop);
            _modal.ShowModal(new InMatchModalContent(ClientContentEvents.Labels.ExitDesktop, "确认后将直接关闭客户端并退出当前比赛。", "退出游戏", true));
        }

        public void StepKeyCapture(GameObject captureBlocker, float currentUnscaledTime)
        {
            if (!_poller.TryPollBindingInput(out string path, out bool isCancelled)) return;
            if (isCancelled)
            {
                _logic.CancelKeyCapture();
                captureBlocker.SetActive(false);
                _owner.RefreshControls();
                return;
            }
            if (!_logic.TrySubmitCapturedBinding(path, out InMatchKeyConflictInfo conflict, out string msg))
            {
                _modal.ShowToast(msg, currentUnscaledTime);
                return;
            }
            captureBlocker.SetActive(false);
            _owner.RefreshControls();
            if (!conflict.HasConflict) { _modal.ShowToast(msg, currentUnscaledTime); return; }
            string prompt = _builder.Clear().Append(conflict.BoundKeyDisplay).Append(" 已绑定“")
                .Append(conflict.ExistingActionLabel).Append("”，是否与“").Append(conflict.TargetActionLabel).Append("”交换？").ToString();
            _modal.ShowModal(new InMatchModalContent(ClientContentEvents.Labels.ConflictTitle, prompt, ClientContentEvents.Labels.SwapKeys, false));
        }

        public void ConfirmActiveModal(int selectedTab, float currentUnscaledTime, Action onLeaveMatch)
        {
            InMatchModalKind op = _logic.ActiveModal;
            _modal.HideModal();
            if (op == InMatchModalKind.ConfirmDisplay && _logic.ConfirmDisplayChanges(out _))
                _modal.ShowToast("显示输出配置已保存", currentUnscaledTime);
            else if (op == InMatchModalKind.ResetCurrentTab && _logic.ResetTabToDefaults(selectedTab, out _))
                _modal.ShowToast("已恢复本页默认设置", currentUnscaledTime);
            else if (op == InMatchModalKind.SwapKeyBinding && _logic.ConfirmPendingKeySwap(out _))
                _modal.ShowToast(ClientContentEvents.Labels.Swapped, currentUnscaledTime);
            else if (op == InMatchModalKind.LeaveMatch) { onLeaveMatch?.Invoke(); return; }
            else if (op == InMatchModalKind.QuitToDesktop) { Application.Quit(); return; }
            _owner.RefreshControls();
        }

        public void CancelActiveModal(float currentUnscaledTime)
        {
            bool wasDisplayReverted = _logic.RevertDisplayPreviewIfNeeded();
            _modal.HideModal();
            if (wasDisplayReverted) _modal.ShowToast("已恢复之前的显示设置", currentUnscaledTime);
            _owner.RefreshControls();
        }

        public void TickDisplayCountdown(float currentUnscaledTime)
        {
            if (!_logic.IsDisplayPreviewActive) return;
            int remaining = Mathf.Max(0, Mathf.CeilToInt(_logic.DisplayDeadlineTime - currentUnscaledTime));
            if (remaining != _lastCountdownSec)
            {
                _lastCountdownSec = remaining;
                _builder.Clear().Append("请确认画面显示正常。");
                MatchTelemetryFormatter.AppendCachedInt(_builder, remaining);
                _builder.Append(" 秒后将自动回滚至原显示设置。");
                _modal.UpdateBodyText(_builder.ToString());
            }
            if (remaining == 0) CancelActiveModal(currentUnscaledTime);
        }
    }
}
