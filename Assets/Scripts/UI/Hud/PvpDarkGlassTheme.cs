using UnityEngine;

/// <summary>方案B（深色战术毛玻璃风）全局共享色彩与排版常量表（纯数据配置类）。</summary>
public static class PvpDarkGlassTheme
{
    public static readonly Color GlassDeep = new Color32(7, 16, 30, 236);
    public static readonly Color GlassPanel = new Color32(9, 20, 38, 226);
    public static readonly Color GlassSoft = new Color32(11, 24, 46, 198);
    public static readonly Color GlassHeader = new Color32(13, 31, 58, 238);
    public static readonly Color GlassOverlayDim = new Color32(5, 11, 22, 168);
    public static readonly Color GlassDeadRow = new Color32(9, 18, 34, 148);

    public static readonly Color BorderSubtle = new Color32(148, 196, 245, 38);
    public static readonly Color BorderCyan = new Color32(60, 232, 255, 128);
    public static readonly Color BorderGold = new Color32(255, 220, 60, 178);
    public static readonly Color BorderDanger = new Color32(255, 89, 89, 168);

    public static readonly Color AccentCyan = new Color32(60, 232, 255, 255);
    public static readonly Color AccentBlue = new Color32(36, 132, 255, 255);
    public static readonly Color AccentRed = new Color32(255, 89, 89, 255);
    public static readonly Color AccentGold = new Color32(255, 220, 60, 255);
    public static readonly Color AccentMint = new Color32(72, 242, 184, 255);
    public static readonly Color AccentAmber = new Color32(255, 176, 72, 255);

    public static readonly Color TextPrimary = new Color32(242, 248, 255, 255);
    public static readonly Color TextSecondary = new Color32(156, 192, 232, 255);
    public static readonly Color TextMuted = new Color32(112, 144, 182, 215);
    public static readonly Color TextDarkInk = new Color32(7, 19, 36, 255);
    public static readonly Color TextBlueTeam = new Color32(108, 212, 255, 255);
    public static readonly Color TextRedTeam = new Color32(255, 132, 132, 255);

    public static readonly Color BarTrack = new Color32(255, 255, 255, 28);
    public static readonly Color DamageTrail = new Color32(255, 107, 107, 186);

    public const string HEX_SYSTEM = "#FFD95E";
    public const string HEX_TEAM = "#4CE4FF";
    public const string HEX_ALLY_ALL = "#8CD4FF";
    public const string HEX_ENEMY_ALL = "#FF9666";
    public const string HEX_MUTED = "#8FAEC9";
}
