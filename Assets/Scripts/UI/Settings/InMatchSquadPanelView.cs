using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内“音频与小队”页签下半区小队快捷静音矩阵与全队静音控制视图（方案二扁平机能冰白风）。</summary>
    [DisallowMultipleComponent]
    public sealed class InMatchSquadPanelView : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button _muteAllButton;
        [SerializeField] private SettingsShape _muteAllBackground;
        [SerializeField] private UnityEngine.UI.Text _muteAllLabel;
        [SerializeField] private InMatchSquadRowView[] _memberRows = new InMatchSquadRowView[0];

        private readonly InMatchSquadAndTelemetryBinder _rosterBinder = new InMatchSquadAndTelemetryBinder();
        private readonly StringBuilder _builder = new StringBuilder(64);

        public InMatchSquadRowView[] MemberRows => _memberRows;

        private void Awake()
        {
            if (_muteAllButton == null || _memberRows == null || _memberRows.Length == 0)
                Debug.LogError("[InMatchSettings] InMatchSquadPanelView 缺少全队静音按钮或成员卡片引用: " + name, this);
        }

        private void OnEnable()
        {
            SquadCommsService.Changed += HandleCommsStateChanged;
            if (_muteAllButton != null)
                _muteAllButton.onClick.AddListener(HandleMuteAllButtonClicked);
            RegisterRowEvents(true);
            RefreshSquadPanel();
        }

        private void OnDisable()
        {
            SquadCommsService.Changed -= HandleCommsStateChanged;
            if (_muteAllButton != null)
                _muteAllButton.onClick.RemoveListener(HandleMuteAllButtonClicked);
            RegisterRowEvents(false);
        }

        /// <summary>注入对局玩家注册表以供实时查询同队干员列表，由主设置面板初始化时调用。</summary>
        public void BindPlayerRegistry(PvpPlayerRegistry registry)
        {
            _rosterBinder.SetPlayerRegistry(registry);
        }

        /// <summary>设置离线预览或自动化校验使用的模拟队友数据，由编辑器预览或验证工具调用。</summary>
        public void SetSimulatedTeammates(IReadOnlyList<SquadMemberDescriptor> simulatedMembers)
        {
            _rosterBinder.SetSimulatedTeammates(simulatedMembers);
            if (isActiveAndEnabled) RefreshSquadPanel();
        }

        /// <summary>同步最新同队玩家列表与每人静音/独立音量状态至UI卡片，由主视图周期或事件触发调用。</summary>
        public void RefreshSquadPanel()
        {
            bool isAllMuted = SquadCommsService.IsAllVoiceMuted;
            if (_muteAllBackground != null)
            {
                _muteAllBackground.color = isAllMuted
                    ? InMatchSettingsTabCatalog.DangerCoral
                    : InMatchSettingsTabCatalog.ControlBoxWhite;
            }
            if (_muteAllLabel != null)
            {
                _muteAllLabel.text = isAllMuted ? ClientContentEvents.Labels.RestoreAll : ClientContentEvents.Labels.MuteAll;
                _muteAllLabel.color = isAllMuted ? Color.white : InMatchSettingsTabCatalog.InkNavy;
            }
            _rosterBinder.RefreshSquadCards(_memberRows, _builder);
        }

        private void RegisterRowEvents(bool isSubscribing)
        {
            if (_memberRows == null) return;
            for (int i = 0; i < _memberRows.Length; i++)
            {
                InMatchSquadRowView row = _memberRows[i];
                if (row == null) continue;
                if (isSubscribing)
                {
                    row.MemberVolumeEdited += HandleMemberVolumeEdited;
                    row.MemberMicToggleClicked += HandleMemberMicToggled;
                    row.MemberChatToggleClicked += HandleMemberChatToggled;
                }
                else
                {
                    row.MemberVolumeEdited -= HandleMemberVolumeEdited;
                    row.MemberMicToggleClicked -= HandleMemberMicToggled;
                    row.MemberChatToggleClicked -= HandleMemberChatToggled;
                }
            }
        }

        private void HandleCommsStateChanged() => RefreshSquadPanel();

        private void HandleMuteAllButtonClicked()
        {
            GameSettingsService.PlayUiClick();
            SquadCommsService.SetAllVoiceMuted(!SquadCommsService.IsAllVoiceMuted);
        }

        private void HandleMemberVolumeEdited(ulong clientId, float volumePercent)
        {
            SquadCommsService.SetMemberVolume(clientId, volumePercent);
        }

        private void HandleMemberMicToggled(ulong clientId)
        {
            GameSettingsService.PlayUiClick();
            SquadCommsService.ToggleMemberMicMute(clientId);
        }

        private void HandleMemberChatToggled(ulong clientId)
        {
            GameSettingsService.PlayUiClick();
            SquadCommsService.ToggleMemberChatMute(clientId);
        }
    }
}
