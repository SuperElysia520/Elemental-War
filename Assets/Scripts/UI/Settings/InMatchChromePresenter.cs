using System;
using System.Text;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内设置面板页头、底栏与顶栏文本序列化引用分组结构（Data引用包）。</summary>
    [Serializable]
    public struct InMatchChromeReferences
    {
        public SettingsShape BackdropShape;
        public SettingsShape ContentPanelShape;
        public UnityEngine.UI.Text ScoreCapsuleText;
        public UnityEngine.UI.Text BlueScoreText;
        public UnityEngine.UI.Text TargetScoreText;
        public UnityEngine.UI.Text RedScoreText;
        public UnityEngine.UI.Text TelemetryText;
        public UnityEngine.UI.Text PageIndexText;
        public UnityEngine.UI.Text PageHeadingText;
        public UnityEngine.UI.Text PageSubtitleText;
        public SettingsShape FooterDotShape;
        public UnityEngine.UI.Text FooterStatusText;
        public UnityEngine.UI.Button TopResumeButton;
        public UnityEngine.UI.Button HeroResumeButton;
        public UnityEngine.UI.Button LeaveMatchButton;
        public UnityEngine.UI.Button QuitDesktopButton;
        public UnityEngine.UI.Button ResetTabButton;
        public UnityEngine.UI.Button ApplyDisplayButton;
    }

    /// <summary>局内设置页签、设置行与底栏外观刷新呈现辅助器（方案二扁平机能冰白风）。</summary>
    internal static class InMatchChromePresenter
    {
        private const string INSTANT_SYNC_TEXT = "局内修改已实时生效";
        private const string DISPLAY_PENDING_TEXT = "分辨率或显示模式已变更：请点击右下角“应用显示修改”确认";

        public static void ApplyTabSelection(int selectedTab, in InMatchChromeReferences chrome,
            GameObject[] pages, InMatchTabButtonView[] tabButtons)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                bool isCurrent = i == selectedTab;
                if (pages[i] != null) pages[i].SetActive(isCurrent);
                if (i < tabButtons.Length && tabButtons[i] != null) tabButtons[i].SetSelectedState(isCurrent);
            }
            InMatchTabMetadata meta = InMatchSettingsTabCatalog.Tabs[selectedTab];
            if (chrome.PageIndexText != null) chrome.PageIndexText.text = meta.IndexCode;
            if (chrome.PageHeadingText != null) chrome.PageHeadingText.text = meta.PageHeading;
            if (chrome.PageSubtitleText != null) chrome.PageSubtitleText.text = InMatchSettingsTabCatalog.TabSubtitles[selectedTab];
        }

        public static void RefreshRowsAndFooter(InMatchSettingsControllerLogic logic, int selectedTab,
            InMatchSettingRowView[] rows, in InMatchChromeReferences chrome)
        {
            GameSettingsData draft = logic.WorkingDraft;
            if (draft == null) return;
            string captureId = logic.CaptureSettingId;
            for (int i = 0; i < rows.Length; i++)
                if (rows[i] != null) rows[i].RefreshRow(draft, rows[i].SettingId == captureId);

            bool hasDisplayDirty = logic.HasPendingDisplayChanges;
            if (chrome.ApplyDisplayButton != null)
            {
                bool canShowApply = selectedTab == InMatchSettingsTabCatalog.TAB_VIDEO || hasDisplayDirty;
                if (chrome.ApplyDisplayButton.gameObject.activeSelf != canShowApply)
                    chrome.ApplyDisplayButton.gameObject.SetActive(canShowApply);
                chrome.ApplyDisplayButton.interactable = hasDisplayDirty;
            }
            if (chrome.FooterDotShape != null)
            {
                chrome.FooterDotShape.color = hasDisplayDirty
                    ? InMatchSettingsTabCatalog.SignalYellow
                    : InMatchSettingsTabCatalog.StatusGreen;
            }
            if (chrome.FooterStatusText != null)
                chrome.FooterStatusText.text = hasDisplayDirty ? DISPLAY_PENDING_TEXT : INSTANT_SYNC_TEXT;
        }

        public static void RefreshTopBarContext(in InMatchChromeReferences chrome, int smoothedFps, StringBuilder builder)
        {
            LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
            int blue = lobby != null && lobby.GameMode == LobbyGameMode.PVP ? lobby.BlueKills.Value : 0;
            int red = lobby != null && lobby.GameMode == LobbyGameMode.PVP ? lobby.RedKills.Value : 0;
            int target = LobbyState.PvpKillTarget;

            if (chrome.BlueScoreText != null)
                chrome.BlueScoreText.text = MatchTelemetryFormatter.GetCachedIntString(blue, builder);
            if (chrome.TargetScoreText != null)
                chrome.TargetScoreText.text = MatchTelemetryFormatter.GetCachedIntString(target, builder);
            if (chrome.RedScoreText != null)
                chrome.RedScoreText.text = MatchTelemetryFormatter.GetCachedIntString(red, builder);
            if (chrome.ScoreCapsuleText != null)
                chrome.ScoreCapsuleText.text = MatchTelemetryFormatter.FormatScoreCapsule(builder, blue, red, target);

            if (chrome.TelemetryText != null)
            {
                MatchTelemetrySnapshot snap = InMatchSquadAndTelemetryBinder.SampleTelemetry(smoothedFps);
                chrome.TelemetryText.text = MatchTelemetryFormatter.FormatTelemetryText(builder, in snap, ClientContentEvents.Labels);
            }
        }

        public static void ApplyCutoutBackdrop(bool isLiveCutoutActive, in InMatchChromeReferences chrome,
            Color defaultBackdropColor, Color defaultContentColor)
        {
            if (chrome.BackdropShape != null)
            {
                chrome.BackdropShape.color = isLiveCutoutActive
                    ? InMatchSettingsTabCatalog.BackdropCutoutDim
                    : defaultBackdropColor;
            }
            if (chrome.ContentPanelShape != null)
            {
                chrome.ContentPanelShape.color = isLiveCutoutActive
                    ? InMatchSettingsTabCatalog.PaperSheetCutout
                    : defaultContentColor;
            }
        }

        public static bool CloseExpandedDropdowns(InMatchSettingRowView[] rows)
        {
            bool hasClosedAny = false;
            for (int i = 0; i < rows.Length; i++)
            {
                SettingsDropdown dropdown = rows[i] != null ? rows[i].DropdownComponent : null;
                if (dropdown != null && dropdown.IsExpanded)
                {
                    dropdown.Hide();
                    hasClosedAny = true;
                }
            }
            return hasClosedAny;
        }

        public static void BindButton(UnityEngine.UI.Button button, UnityEngine.Events.UnityAction callback, bool isSubscribing)
        {
            if (button == null) return;
            if (isSubscribing) button.onClick.AddListener(callback);
            else button.onClick.RemoveListener(callback);
        }

        public static void BindTabs(InMatchTabButtonView[] tabs, Action<int> handler, bool isSubscribing)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null) continue;
                if (isSubscribing) tabs[i].TabClicked += handler;
                else tabs[i].TabClicked -= handler;
            }
        }

        public static void BindRows(InMatchSettingRowView[] rows, Action<string, object> onEdit,
            Action<string> onKeyCapture, bool isSubscribing)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                if (isSubscribing) { rows[i].ValueEdited += onEdit; rows[i].KeyCaptureRequested += onKeyCapture; }
                else { rows[i].ValueEdited -= onEdit; rows[i].KeyCaptureRequested -= onKeyCapture; }
            }
        }

        public static bool CanLockCursorForCombat()
        {
            LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
            bool isMatchOver = lobby != null && lobby.GameMode == LobbyGameMode.PVP && lobby.IsPvpMatchOver;
            return !isMatchOver && PvpFullBodyController.LocalPlayer != null;
        }
    }
}
