using System;
using System.Text;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内“音频与小队”页签中的单名队友快捷静音与独立音量卡片视图（方案二扁平机能冰白风）。</summary>
    [DisallowMultipleComponent]
    public sealed class InMatchSquadRowView : MonoBehaviour
    {
        private const float INACTIVE_ALPHA = 0.52f;
        private const string STANDBY_LABEL = "空缺槽位 · 等待队友加入";

        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private UnityEngine.UI.Text _slotBadgeText;
        [SerializeField] private UnityEngine.UI.Text _playerNameText;
        [SerializeField] private SettingsShape _voiceStatusDot;
        [SerializeField] private UnityEngine.UI.Slider _volumeSlider;
        [SerializeField] private SettingsShape _volumeFillShape;
        [SerializeField] private UnityEngine.UI.Text _volumeValueText;
        [SerializeField] private UnityEngine.UI.Button _micMuteButton;
        [SerializeField] private SettingsShape _micButtonBackground;
        [SerializeField] private UnityEngine.UI.Text _micButtonLabel;
        [SerializeField] private UnityEngine.UI.Button _chatMuteButton;
        [SerializeField] private SettingsShape _chatButtonBackground;
        [SerializeField] private UnityEngine.UI.Text _chatButtonLabel;

        private ulong _boundClientId;
        private bool _hasPresentMember;

        public event Action<ulong, float> MemberVolumeEdited;
        public event Action<ulong> MemberMicToggleClicked;
        public event Action<ulong> MemberChatToggleClicked;

        private void Awake()
        {
            if (_playerNameText == null || _volumeSlider == null || _micMuteButton == null || _chatMuteButton == null)
                Debug.LogError("[InMatchSettings] InMatchSquadRowView 缺少必要控件引用: " + name, this);
        }

        private void OnEnable()
        {
            if (_volumeSlider != null) _volumeSlider.onValueChanged.AddListener(HandleVolumeSliderChanged);
            if (_micMuteButton != null) _micMuteButton.onClick.AddListener(HandleMicMuteClicked);
            if (_chatMuteButton != null) _chatMuteButton.onClick.AddListener(HandleChatMuteClicked);
        }

        private void OnDisable()
        {
            if (_volumeSlider != null) _volumeSlider.onValueChanged.RemoveListener(HandleVolumeSliderChanged);
            if (_micMuteButton != null) _micMuteButton.onClick.RemoveListener(HandleMicMuteClicked);
            if (_chatMuteButton != null) _chatMuteButton.onClick.RemoveListener(HandleChatMuteClicked);
        }

        /// <summary>将队友槽位身份及本地独立静音/音量状态零GC渲染至卡片，由主视图刷新小队列表时调用。</summary>
        public void RenderSquadSlot(in SquadMemberDescriptor member, in SquadMemberCommsState state,
            bool isAllVoiceMuted, StringBuilder builder)
        {
            _boundClientId = member.ClientId;
            _hasPresentMember = member.IsPresent;
            SetRowInteractable(member.IsPresent);

            if (_slotBadgeText != null)
            {
                builder.Clear().Append('[');
                MatchTelemetryFormatter.AppendCachedInt(builder, Mathf.Max(1, member.TeamSlot));
                builder.Append(']');
                _slotBadgeText.text = builder.ToString();
            }

            if (!member.IsPresent)
            {
                RenderEmptySlotState();
                return;
            }
            RenderActiveMemberState(in member, in state, isAllVoiceMuted, builder);
        }

        private void SetRowInteractable(bool isPresent)
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = isPresent ? 1f : INACTIVE_ALPHA;
                _canvasGroup.interactable = isPresent;
            }
            if (_volumeSlider != null) _volumeSlider.interactable = isPresent;
            if (_micMuteButton != null) _micMuteButton.interactable = isPresent;
            if (_chatMuteButton != null) _chatMuteButton.interactable = isPresent;
        }

        private void RenderEmptySlotState()
        {
            if (_playerNameText != null) _playerNameText.text = STANDBY_LABEL;
            if (_voiceStatusDot != null) _voiceStatusDot.color = InMatchSettingsTabCatalog.ControlBoxBorder;
            if (_volumeSlider != null) _volumeSlider.SetValueWithoutNotify(100f);
            if (_volumeFillShape != null) _volumeFillShape.color = InMatchSettingsTabCatalog.ControlBoxBorder;
            if (_volumeValueText != null)
            {
                _volumeValueText.text = "--";
                _volumeValueText.color = InMatchSettingsTabCatalog.SlateMuted;
            }
            ApplyMutePill(_micButtonBackground, _micButtonLabel, false, "麦克风");
            ApplyMutePill(_chatButtonBackground, _chatButtonLabel, false, "文字");
        }

        private void RenderActiveMemberState(in SquadMemberDescriptor member, in SquadMemberCommsState state,
            bool isAllVoiceMuted, StringBuilder builder)
        {
            if (_playerNameText != null) _playerNameText.text = member.DisplayName;
            bool isEffectiveMicMuted = state.IsMicMuted || isAllVoiceMuted || state.VolumePercent <= 0.01f;
            int roundedVol = Mathf.RoundToInt(state.VolumePercent);
            if (_volumeSlider != null) _volumeSlider.SetValueWithoutNotify(roundedVol);
            ApplyMemberVoiceColors(isEffectiveMicMuted, roundedVol, builder);
            ApplyMutePill(_micButtonBackground, _micButtonLabel, isEffectiveMicMuted, isEffectiveMicMuted ? "已禁麦" : "麦克风");
            ApplyMutePill(_chatButtonBackground, _chatButtonLabel, state.IsChatMuted, state.IsChatMuted ? "已屏蔽" : "文字");
        }

        private void ApplyMemberVoiceColors(bool isMuted, int roundedVol, StringBuilder builder)
        {
            Color activeColor = isMuted ? InMatchSettingsTabCatalog.DangerCoral : InMatchSettingsTabCatalog.CobaltFill;
            if (_voiceStatusDot != null) _voiceStatusDot.color = activeColor;
            if (_volumeFillShape != null)
                _volumeFillShape.color = isMuted ? InMatchSettingsTabCatalog.ControlBoxBorder : InMatchSettingsTabCatalog.CobaltFill;
            if (_volumeValueText == null) return;
            builder.Clear();
            MatchTelemetryFormatter.AppendCachedInt(builder, isMuted ? 0 : roundedVol);
            builder.Append('%');
            _volumeValueText.text = builder.ToString();
            _volumeValueText.color = isMuted ? InMatchSettingsTabCatalog.DangerCoral : InMatchSettingsTabCatalog.InkNavy;
        }

        private static void ApplyMutePill(SettingsShape pillBg, UnityEngine.UI.Text label,
            bool isMuted, string statusText)
        {
            if (pillBg != null)
            {
                pillBg.color = isMuted
                    ? InMatchSettingsTabCatalog.DangerCoral
                    : InMatchSettingsTabCatalog.InkNavy;
            }
            if (label != null)
            {
                label.text = statusText;
                label.color = Color.white;
            }
        }

        private void HandleVolumeSliderChanged(float rawValue)
        {
            if (!_hasPresentMember) return;
            MemberVolumeEdited?.Invoke(_boundClientId, Mathf.Round(rawValue));
        }

        private void HandleMicMuteClicked()
        {
            if (_hasPresentMember) MemberMicToggleClicked?.Invoke(_boundClientId);
        }

        private void HandleChatMuteClicked()
        {
            if (_hasPresentMember) MemberChatToggleClicked?.Invoke(_boundClientId);
        }
    }
}
