using UnityEngine;

namespace FPS.UI
{
    /// <summary>大厅匹配状态栏纯 C# 计时同步、按钮权限与零 GC 文本格式化逻辑（Logic 层，可独立单测）。</summary>
    public sealed class LobbyMatchBannerLogic
    {
        internal FPS.Contracts.IClientRules Rules { get; set; }
        private const int SECONDS_PER_MINUTE = 60;
        private const int DIGIT_BASE = 10;

        private string _activePartyId;
        private long _activeQueuedAtUnixSeconds;
        private float _queueStartUnscaledTime;
        private bool _hasActiveQueueAnchor;

        /// <summary>根据队伍匹配状态、服务端时间戳与当前页面计算顶栏展示模型，由协调器在状态变更时调用。</summary>
        public LobbyMatchBannerPresentation Evaluate(in LobbyMatchBannerInput input)
        {
            bool hasParty = !string.IsNullOrEmpty(input.PartyId);
            bool isMatching = hasParty && input.PartyState == LobbyMatchBannerConstants.STATE_MATCHING;
            bool isMatched = hasParty && input.PartyState == LobbyMatchBannerConstants.STATE_MATCHED;

            if (!isMatching && !isMatched)
            {
                ResetQueueAnchor();
                return default;
            }

            if (isMatching)
            {
                SyncQueueAnchor(in input);
            }

            int elapsedSeconds = ComputeElapsedSeconds(input.CurrentUnscaledTime);
            int estimatedSeconds = input.EstimatedWaitSeconds > 0
                ? Mathf.Clamp(input.EstimatedWaitSeconds, 1, LobbyMatchBannerConstants.MAX_DISPLAY_SECONDS)
                : LobbyMatchBannerConstants.DEFAULT_ESTIMATED_SECONDS;
            if (Rules != null)
                estimatedSeconds = Mathf.Clamp(Rules.EstimateWait(input.EstimatedWaitSeconds,
                    LobbyMatchBannerConstants.DEFAULT_ESTIMATED_SECONDS, LobbyMatchBannerConstants.MAX_DISPLAY_SECONDS),
                    1, LobbyMatchBannerConstants.MAX_DISPLAY_SECONDS);
            bool isAwayFromHome = !input.IsOnHomePage || input.IsSocialOpen;

            return new LobbyMatchBannerPresentation
            {
                IsVisible = true,
                IsMatched = isMatched,
                IsCancelVisible = isMatching,
                CanNavigateHome = !input.IsModalOpen && (Rules?.ShowMatchNavigation(input.IsOnHomePage, input.IsSocialOpen, input.IsModalOpen) ?? isAwayFromHome),
                CanCancel = isMatching && !input.IsPartyBusy && !input.IsModalOpen,
                ElapsedSeconds = elapsedSeconds,
                EstimatedWaitSeconds = estimatedSeconds
            };
        }

        /// <summary>在仅推进本地帧时间时读取当前已匹配整秒数，供 View 层按秒降频刷新调用。</summary>
        public int SampleElapsedSeconds(float currentUnscaledTime)
        {
            if (!_hasActiveQueueAnchor) return 0;
            return ComputeElapsedSeconds(currentUnscaledTime);
        }

        /// <summary>清空排队计时锚点，由协调器在退出队伍或销毁时调用。</summary>
        public void ResetQueueAnchor()
        {
            _activePartyId = null;
            _activeQueuedAtUnixSeconds = 0;
            _queueStartUnscaledTime = 0f;
            _hasActiveQueueAnchor = false;
        }

        /// <summary>将「匹配中: MM:SS」零分配写入字符数组并返回有效长度，供 View 层 TMP_Text.SetCharArray 调用。</summary>
        public static int WriteElapsedLabel(int elapsedSeconds, char[] buffer)
        {
            return WritePrefixedClock(LobbyMatchBannerConstants.MATCHING_PREFIX, elapsedSeconds, buffer);
        }

        /// <summary>将「预计匹配时间: MM:SS」零分配写入字符数组并返回有效长度，供 View 层调用。</summary>
        public static int WriteEstimatedLabel(int estimatedSeconds, char[] buffer, string prefix = LobbyMatchBannerConstants.ESTIMATED_PREFIX)
        {
            return WritePrefixedClock(prefix, estimatedSeconds, buffer);
        }

        private void SyncQueueAnchor(in LobbyMatchBannerInput input)
        {
            bool hasServerClock = input.QueuedAtUnixSeconds > 0 && input.ServerUnixSeconds >= input.QueuedAtUnixSeconds;
            float targetAnchor = ComputeTargetAnchor(in input, hasServerClock);
            bool isNewSession = !_hasActiveQueueAnchor
                || _activePartyId != input.PartyId
                || (hasServerClock && _activeQueuedAtUnixSeconds != input.QueuedAtUnixSeconds);

            if (isNewSession)
            {
                _activePartyId = input.PartyId;
                _activeQueuedAtUnixSeconds = hasServerClock ? input.QueuedAtUnixSeconds : 0;
                _queueStartUnscaledTime = targetAnchor;
                _hasActiveQueueAnchor = true;
                return;
            }

            if (!hasServerClock) return;
            // 仅在休眠恢复等超过阈值的漂移时重对齐，避免 1 秒轮询整秒截断造成秒表抖动。
            float anchorDrift = Mathf.Abs(targetAnchor - _queueStartUnscaledTime);
            if (anchorDrift >= LobbyMatchBannerConstants.DRIFT_RESYNC_THRESHOLD_SECONDS)
            {
                _queueStartUnscaledTime = targetAnchor;
            }
        }

        private static float ComputeTargetAnchor(in LobbyMatchBannerInput input, bool hasServerClock)
        {
            if (!hasServerClock) return input.CurrentUnscaledTime;
            long rawServerElapsed = input.ServerUnixSeconds - input.QueuedAtUnixSeconds;
            float clampedElapsed = Mathf.Clamp((float)rawServerElapsed, 0f, LobbyMatchBannerConstants.MAX_DISPLAY_SECONDS);
            return input.SyncedUnscaledTime - clampedElapsed;
        }

        private int ComputeElapsedSeconds(float currentUnscaledTime)
        {
            if (!_hasActiveQueueAnchor) return 0;
            int rawSeconds = Mathf.FloorToInt(Mathf.Max(0f, currentUnscaledTime - _queueStartUnscaledTime));
            return Mathf.Clamp(rawSeconds, 0, LobbyMatchBannerConstants.MAX_DISPLAY_SECONDS);
        }

        private static int WritePrefixedClock(string prefix, int totalSeconds, char[] buffer)
        {
            if (buffer == null || buffer.Length < prefix.Length + 5) return 0;
            int clamped = Mathf.Clamp(totalSeconds, 0, LobbyMatchBannerConstants.MAX_DISPLAY_SECONDS);
            int minutes = clamped / SECONDS_PER_MINUTE;
            int seconds = clamped % SECONDS_PER_MINUTE;
            int offset = 0;

            for (int i = 0; i < prefix.Length; i++)
            {
                buffer[offset++] = prefix[i];
            }

            buffer[offset++] = (char)('0' + (minutes / DIGIT_BASE));
            buffer[offset++] = (char)('0' + (minutes % DIGIT_BASE));
            buffer[offset++] = ':';
            buffer[offset++] = (char)('0' + (seconds / DIGIT_BASE));
            buffer[offset++] = (char)('0' + (seconds % DIGIT_BASE));
            return offset;
        }
    }
}
