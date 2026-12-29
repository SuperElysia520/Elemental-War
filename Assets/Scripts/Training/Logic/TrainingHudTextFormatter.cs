using System.Text;
using UnityEngine;

namespace FPS.Training
{
    /// <summary>统计卡刷新时复用调用方的缓冲区，返回值供本次文本更新使用。</summary>
    public static class TrainingHudTextFormatter
    {
        /// <summary>向 StringBuilder 直接追加非负十进制整数，避免 Int32.ToString 产生临时短字符串。</summary>
        public static void AppendNonNegativeInt(StringBuilder builder, int value)
        {
            int clamped = Mathf.Max(0, value);
            if (clamped < 10)
            {
                builder.Append((char)('0' + clamped));
                return;
            }

            int divisor = 1;
            while (clamped / divisor >= 10)
                divisor *= 10;
            while (divisor > 0)
            {
                int digit = (clamped / divisor) % 10;
                builder.Append((char)('0' + digit));
                divisor /= 10;
            }
        }

        /// <summary>格式化整数百分比字符串（如 85%），由练枪数据小卡片在数值变更时调用。</summary>
        public static StringBuilder FormatPercent(StringBuilder builder, int percentValue)
        {
            builder.Clear();
            AppendNonNegativeInt(builder, Mathf.Clamp(percentValue, 0, 100));
            builder.Append('%');
            return builder;
        }

        /// <summary>格式化纯非负整数字符串（如实时 DPS），由练枪数据小卡片在数值变更时调用。</summary>
        public static StringBuilder FormatInt(StringBuilder builder, int intValue)
        {
            builder.Clear();
            AppendNonNegativeInt(builder, intValue);
            return builder;
        }

        /// <summary>格式化累计命中、总发射数与爆头次数汇总行，由练枪数据小卡片在开火或命中后调用。</summary>
        public static StringBuilder FormatShotsSummary(StringBuilder builder, int hits, int shots, int headshots, FPS.Contracts.DisplayLabels labels = null)
        {
            builder.Clear();
            builder.Append((labels?.Hits ?? "命中 "));
            AppendNonNegativeInt(builder, hits);
            builder.Append(" / ");
            AppendNonNegativeInt(builder, shots);
            builder.Append((labels?.Heads ?? "  ·  爆头 "));
            AppendNonNegativeInt(builder, headshots);
            return builder;
        }

        /// <summary>格式化最近一发命中的部位与取整伤害文本，由练枪数据小卡片在命中更新时调用。</summary>
        public static StringBuilder FormatLastDamage(StringBuilder builder, int roundedDamage, bool isHeadshot, FPS.Contracts.DisplayLabels labels = null)
        {
            builder.Clear();
            if (roundedDamage <= 0)
                return builder.Append((labels?.NoHit ?? "单发伤害: --"));
            builder.Append(isHeadshot ? (labels?.HeadDamage ?? "爆头伤害: ") : (labels?.BodyDamage ?? "躯干伤害: "));
            AppendNonNegativeInt(builder, roundedDamage);
            return builder;
        }

        /// <summary>格式化移动假人当前速度档位角标文本，由练枪数据小卡片在档位切换时调用。</summary>
        public static StringBuilder FormatSpeedBadge(StringBuilder builder, int speedIndex, FPS.Contracts.DisplayLabels labels = null)
        {
            int idx = Mathf.Clamp(speedIndex, 0, TrainingRangeConfig.PatrolSpeedLabels.Length - 1);
            builder.Clear();
            builder.Append((labels?.Moving ?? "移动靶: "));
            builder.Append(TrainingRangeConfig.PatrolSpeedLabels[idx]);
            return builder;
        }
    }
}
