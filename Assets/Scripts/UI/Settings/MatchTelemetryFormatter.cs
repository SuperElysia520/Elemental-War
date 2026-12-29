using System.Text;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内遥测数值只读快照（Data层传输结构），封装帧率、网络往返延迟与丢包百分比。</summary>
    public readonly struct MatchTelemetrySnapshot
    {
        public int Fps { get; }
        public int PingMs { get; }
        public int PacketLossPercent { get; }

        public MatchTelemetrySnapshot(int fps, int pingMs, int packetLossPercent)
        {
            Fps = fps;
            PingMs = pingMs;
            PacketLossPercent = packetLossPercent;
        }
    }

    /// <summary>对局实时帧率平滑器与零GC比分/网络遥测字符串构建器（纯C# Logic层）。</summary>
    public sealed class MatchTelemetryFormatter
    {
        private const float REFRESH_INTERVAL_SECONDS = 0.25f;
        private const float FPS_SMOOTH_WEIGHT = 0.12f;
        private const float MIN_DELTA_TIME = 0.0005f;
        private const int MAX_CACHED_NUMBER = 999;

        private static readonly string[] CachedNumbers = BuildCachedNumbers();
        private float _smoothedFps = 144f;
        private float _nextRefreshTime;

        public int CurrentSmoothedFps => Mathf.Clamp(Mathf.RoundToInt(_smoothedFps), 1, MAX_CACHED_NUMBER);

        /// <summary>每帧推入非缩放帧间隔以指数平滑实时帧率，由遥测或设置面板在 Update 中调用，零堆分配。</summary>
        public void StepFrame(float unscaledDeltaTime)
        {
            if (unscaledDeltaTime <= MIN_DELTA_TIME) return;
            float instantFps = 1f / unscaledDeltaTime;
            _smoothedFps = Mathf.Lerp(_smoothedFps, instantFps, FPS_SMOOTH_WEIGHT);
        }

        /// <summary>按固定降频周期判定本帧是否需要刷新遥测UI文本，由宿主 Update 调用，推进下次刷新时间戳。</summary>
        public bool ShouldRefreshNow(float currentUnscaledTime)
        {
            if (currentUnscaledTime < _nextRefreshTime) return false;
            _nextRefreshTime = currentUnscaledTime + REFRESH_INTERVAL_SECONDS;
            return true;
        }

        /// <summary>强制重置降频计时器以便面板刚打开时立即刷新首帧数据，由面板打开时调用。</summary>
        public void ForceImmediateRefresh()
        {
            _nextRefreshTime = 0f;
        }

        /// <summary>将帧率与延迟零GC写入 StringBuilder（无丢包时省略丢包后缀），供遥测条与设置顶栏共用。</summary>
        public static string FormatTelemetryText(StringBuilder builder, in MatchTelemetrySnapshot snapshot, FPS.Contracts.DisplayLabels labels = null)
        {
            builder.Clear();
            AppendCachedInt(builder, snapshot.Fps);
            builder.Append((labels?.Fps ?? " FPS · "));
            AppendCachedInt(builder, snapshot.PingMs);
            builder.Append((labels?.Ms ?? "ms"));
            if (snapshot.PacketLossPercent > 0)
            {
                builder.Append(" · ");
                AppendCachedInt(builder, snapshot.PacketLossPercent);
                builder.Append((labels?.Loss ?? "% 丢包"));
            }
            return builder.ToString();
        }

        /// <summary>返回预缓存整数字符串（超出范围时回退写入缓冲区），供比分块零GC显示调用。</summary>
        public static string GetCachedIntString(int value, StringBuilder fallbackBuilder)
        {
            int clamped = Mathf.Max(0, value);
            if (clamped <= MAX_CACHED_NUMBER)
                return CachedNumbers[clamped];
            fallbackBuilder.Clear().Append(clamped);
            return fallbackBuilder.ToString();
        }

        /// <summary>将蓝红双方击杀比分与获胜目标零GC写入 StringBuilder，供单文本比分条回退展示调用。</summary>
        public static string FormatScoreCapsule(StringBuilder builder, int blueKills, int redKills, int targetKills)
        {
            builder.Clear();
            AppendCachedInt(builder, blueKills);
            builder.Append("  :  ");
            AppendCachedInt(builder, targetKills);
            builder.Append("  :  ");
            AppendCachedInt(builder, redKills);
            return builder.ToString();
        }

        /// <summary>将整数按预缓存表写入 StringBuilder，避免常规范围内 ToString 产生堆分配。</summary>
        public static void AppendCachedInt(StringBuilder builder, int value)
        {
            int clamped = Mathf.Max(0, value);
            if (clamped <= MAX_CACHED_NUMBER)
            {
                builder.Append(CachedNumbers[clamped]);
                return;
            }
            builder.Append(clamped);
        }

        private static string[] BuildCachedNumbers()
        {
            var table = new string[MAX_CACHED_NUMBER + 1];
            for (int i = 0; i <= MAX_CACHED_NUMBER; i++)
                table[i] = i.ToString();
            return table;
        }
    }
}
