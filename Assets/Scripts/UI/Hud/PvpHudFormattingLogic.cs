using System.Text;
using UnityEngine;

/// <summary>对局 HUD 零 GC 数字缓存、倒计时格式化与残影血条插值纯逻辑层（Logic层，无引擎组件依赖）。</summary>
public static class PvpHudFormattingLogic
{
    private const int MAX_CACHED_INT = 601;
    private const float TRAIL_HOLD_THRESHOLD = 0.002f;
    private const float TRAIL_DECAY_SPEED = 0.85f;
    private const ulong ANON_MODULO = 9000UL;
    private const ulong ANON_OFFSET = 1000UL;

    private static readonly string[] CachedIntegers = BuildIntegerTable();

    private static string[] BuildIntegerTable()
    {
        var table = new string[MAX_CACHED_INT];
        for (int i = 0; i < MAX_CACHED_INT; i++)
            table[i] = i.ToString();
        return table;
    }

    /// <summary>获取非负整数的预缓存字符串（超出上限时使用传入的 StringBuilder），热路径零GC。</summary>
    public static string IntToText(int value, StringBuilder fallbackBuilder)
    {
        if ((uint)value < (uint)CachedIntegers.Length)
            return CachedIntegers[value];
        return fallbackBuilder.Clear().Append(value).ToString();
    }

    /// <summary>将剩余秒数格式化为 MM:SS 倒计时或加时状态文案，无副作用。</summary>
    public static string FormatMatchClock(int remainingSeconds, bool isSuddenDeath, bool isMatchOver, StringBuilder builder)
    {
        if (isSuddenDeath && !isMatchOver)
            return "加时 · 一击制胜";

        int clamped = Mathf.Max(0, remainingSeconds);
        int minutes = clamped / 60;
        int seconds = clamped % 60;
        builder.Clear();
        if (minutes < 10) builder.Append('0');
        builder.Append(minutes).Append(':');
        if (seconds < 10) builder.Append('0');
        builder.Append(seconds);
        return builder.ToString();
    }

    /// <summary>格式化精确到 0.1 秒的重生倒计时数字（如 4.8s），无副作用。</summary>
    public static string FormatTenthsSeconds(float secondsRemaining, bool includeUnitSuffix, StringBuilder builder)
    {
        int tenthsTotal = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(0f, secondsRemaining) * 10f), 0, 999);
        int whole = tenthsTotal / 10;
        int tenth = tenthsTotal % 10;
        builder.Clear().Append(whole).Append('.').Append(tenth);
        if (includeUnitSuffix) builder.Append('s');
        return builder.ToString();
    }

    /// <summary>推进自身血条受击白色/红色延迟残影比例，热路径零GC且无副作用。</summary>
    public static float StepDamageTrail(float currentTrailFill, float targetHealthFill, float unscaledDeltaTime)
    {
        if (targetHealthFill >= currentTrailFill - TRAIL_HOLD_THRESHOLD)
            return targetHealthFill;
        return Mathf.MoveTowards(currentTrailFill, targetHealthFill, TRAIL_DECAY_SPEED * unscaledDeltaTime);
    }

    /// <summary>按本地匿名开关解析玩家展示昵称（本人开启匿名时返回 干员#XXXX），无副作用。</summary>
    public static string ResolveDisplayName(ulong clientId, string rawName, bool isLocalSelf, bool isAnonSelfEnabled)
    {
        if (isLocalSelf && isAnonSelfEnabled)
            return "干员#" + ((clientId % ANON_MODULO) + ANON_OFFSET);
        return string.IsNullOrWhiteSpace(rawName) ? "玩家" : rawName;
    }
}
