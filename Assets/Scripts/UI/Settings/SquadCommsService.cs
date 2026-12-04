using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>本局队友UI渲染只读描述快照（Data层传输结构）。</summary>
    public readonly struct SquadMemberDescriptor
    {
        public ulong ClientId { get; }
        public int TeamSlot { get; }
        public string DisplayName { get; }
        public bool IsPresent { get; }

        public SquadMemberDescriptor(ulong clientId, int teamSlot, string displayName, bool isPresent)
        {
            ClientId = clientId;
            TeamSlot = teamSlot;
            DisplayName = displayName;
            IsPresent = isPresent;
        }
    }

    /// <summary>单名队友本地独立音量与禁麦/文字屏蔽状态（Data层值结构）。</summary>
    public struct SquadMemberCommsState
    {
        public const float DEFAULT_VOLUME_PERCENT = 100f;

        public float VolumePercent;
        public bool IsMicMuted;
        public bool IsChatMuted;

        public static SquadMemberCommsState CreateDefault()
        {
            return new SquadMemberCommsState
            {
                VolumePercent = DEFAULT_VOLUME_PERCENT,
                IsMicMuted = false,
                IsChatMuted = false
            };
        }
    }

    /// <summary>局内小队语音与文字屏蔽会话状态库（纯C#逻辑与会话数据层），支持单人音量、禁麦与全队静音计算。</summary>
    public static class SquadCommsService
    {
        private const float MIN_MEMBER_VOLUME = 0f;
        private const float MAX_MEMBER_VOLUME = 100f;
        private const float PERCENT_DIVISOR = 100f;
        private const int CHAT_CHANNEL_ALL = 0;
        private const int CHAT_CHANNEL_TEAM_ONLY = 1;

        private static readonly Dictionary<ulong, SquadMemberCommsState> MemberStates =
            new Dictionary<ulong, SquadMemberCommsState>(8);

        public static event Action Changed;
        public static bool IsAllVoiceMuted { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearStaticState()
        {
            MemberStates.Clear();
            IsAllVoiceMuted = false;
            Changed = null;
        }

        /// <summary>查询指定客户端ID队友的当前语音音量与屏蔽状态，供局内设置小队卡片渲染调用，无副作用。</summary>
        public static SquadMemberCommsState GetMemberState(ulong clientId)
        {
            return MemberStates.TryGetValue(clientId, out SquadMemberCommsState foundState)
                ? foundState
                : SquadMemberCommsState.CreateDefault();
        }

        /// <summary>设置指定队友的本地接收语音百分比音量（0-100），由小队卡片滑条拖动调用，会触发 Changed 事件。</summary>
        public static void SetMemberVolume(ulong clientId, float volumePercent)
        {
            SquadMemberCommsState current = GetMemberState(clientId);
            float clamped = Mathf.Clamp(volumePercent, MIN_MEMBER_VOLUME, MAX_MEMBER_VOLUME);
            if (Mathf.Approximately(current.VolumePercent, clamped)) return;
            current.VolumePercent = clamped;
            MemberStates[clientId] = current;
            Changed?.Invoke();
        }

        /// <summary>切换指定队友的本地麦克风静音开关，由小队卡片麦克风按钮点击调用，会触发 Changed 事件。</summary>
        public static void ToggleMemberMicMute(ulong clientId)
        {
            SquadMemberCommsState current = GetMemberState(clientId);
            current.IsMicMuted = !current.IsMicMuted;
            MemberStates[clientId] = current;
            Changed?.Invoke();
        }

        /// <summary>切换指定队友的局内文字消息屏蔽开关，由小队卡片文字屏蔽按钮点击调用，会触发 Changed 事件。</summary>
        public static void ToggleMemberChatMute(ulong clientId)
        {
            SquadMemberCommsState current = GetMemberState(clientId);
            current.IsChatMuted = !current.IsChatMuted;
            MemberStates[clientId] = current;
            Changed?.Invoke();
        }

        /// <summary>切换或设定本局全队语音一键静音状态，由“一键静音全队语音”按钮调用，会触发 Changed 事件。</summary>
        public static void SetAllVoiceMuted(bool isMuted)
        {
            if (IsAllVoiceMuted == isMuted) return;
            IsAllVoiceMuted = isMuted;
            Changed?.Invoke();
        }

        /// <summary>结合全局主静音、小队语音总音量与队友个人状态计算最终语音增益（0-1），供语音播放端查询，无副作用。</summary>
        public static float CalculateEffectiveVoiceGain(ulong clientId, GameSettingsData settings)
        {
            if (settings == null || settings.mute || IsAllVoiceMuted) return 0f;
            SquadMemberCommsState memberState = GetMemberState(clientId);
            if (memberState.IsMicMuted) return 0f;
            float teamScale = Mathf.Clamp01(settings.teamVoice / PERCENT_DIVISOR);
            float memberScale = Mathf.Clamp01(memberState.VolumePercent / PERCENT_DIVISOR);
            return teamScale * memberScale;
        }

        /// <summary>按局内文字频道设置与发送者屏蔽状态判定是否展示其聊天消息，供聊天组件过滤调用，无副作用。</summary>
        public static bool CanDisplayTextMessage(ulong senderClientId, bool isTeammate, GameSettingsData settings)
        {
            if (settings == null) return true;
            int channel = settings.priv_matchChat;
            if (channel != CHAT_CHANNEL_ALL && (channel != CHAT_CHANNEL_TEAM_ONLY || !isTeammate))
                return false;
            return !GetMemberState(senderClientId).IsChatMuted;
        }

        /// <summary>清空本局临时静音与队友独立音量记录，供退出房间或新开对局时调用。</summary>
        public static void ResetSession()
        {
            MemberStates.Clear();
            IsAllVoiceMuted = false;
            Changed?.Invoke();
        }
    }
}
