using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内二次确认弹窗操作类型枚举。</summary>
    public enum InMatchModalKind
    {
        None,
        ConfirmDisplay,
        ResetCurrentTab,
        SwapKeyBinding,
        LeaveMatch,
        QuitToDesktop
    }

    /// <summary>改键占用冲突交换提示数据包（Data层传输结构）。</summary>
    public readonly struct InMatchKeyConflictInfo
    {
        public bool HasConflict { get; }
        public string BoundKeyDisplay { get; }
        public string ExistingActionLabel { get; }
        public string TargetActionLabel { get; }

        public InMatchKeyConflictInfo(bool hasConflict, string boundKeyDisplay, string existingActionLabel, string targetActionLabel)
        {
            HasConflict = hasConflict;
            BoundKeyDisplay = boundKeyDisplay;
            ExistingActionLabel = existingActionLabel;
            TargetActionLabel = targetActionLabel;
        }
    }

    /// <summary>局内单个分类页签的静态元数据描述（Data层只读结构）。</summary>
    public readonly struct InMatchTabMetadata
    {
        public string IndexCode { get; }
        public string NavTitle { get; }
        public string NavEnglish { get; }
        public string PageHeading { get; }

        public InMatchTabMetadata(string indexCode, string navTitle, string navEnglish, string pageHeading)
        {
            IndexCode = indexCode;
            NavTitle = navTitle;
            NavEnglish = navEnglish;
            PageHeading = pageHeading;
        }
    }

    /// <summary>局内单个分区标题与下属设置项ID集合描述（Data层只读结构）。</summary>
    public readonly struct InMatchSectionMetadata
    {
        public string ChineseTitle { get; }
        public string EnglishTitle { get; }
        public string[] SettingIds { get; }

        public InMatchSectionMetadata(string chineseTitle, string englishTitle, string[] settingIds)
        {
            ChineseTitle = chineseTitle;
            EnglishTitle = englishTitle;
            SettingIds = settingIds;
        }
    }

    /// <summary>方案二（去AI感·扁平机能冰白风）局内设置共享配色与分类目录表（Data层纯配置表）。</summary>
    public static class InMatchSettingsTabCatalog
    {
        public const int TAB_CONTROLS = 0;
        public const int TAB_CROSSHAIR = 1;
        public const int TAB_AUDIO_SQUAD = 2;
        public const int TAB_KEYBINDS = 3;
        public const int TAB_VIDEO = 4;
        public const int TAB_COUNT = 5;
        public const int MAX_SQUAD_TEAMMATE_SLOTS = 4;

        public static readonly Color BackdropDim = new Color32(10, 20, 36, 152);
        public static readonly Color BackdropCutoutDim = new Color32(10, 20, 36, 54);
        public static readonly Color PaperSheet = new Color32(242, 246, 251, 250);
        public static readonly Color PaperSheetCutout = new Color32(242, 246, 251, 218);
        public static readonly Color SpineNavy = new Color32(17, 35, 68, 255);
        public static readonly Color InkNavy = new Color32(19, 43, 84, 255);
        public static readonly Color SignalYellow = new Color32(255, 220, 60, 255);
        public static readonly Color CobaltFill = new Color32(31, 103, 210, 255);
        public static readonly Color RowZebraBand = new Color32(230, 238, 248, 255);
        public static readonly Color HairlineDivider = new Color32(208, 220, 236, 255);
        public static readonly Color ControlTrack = new Color32(216, 227, 242, 255);
        public static readonly Color ControlBoxWhite = new Color32(255, 255, 255, 255);
        public static readonly Color ControlBoxBorder = new Color32(184, 200, 222, 255);
        public static readonly Color SlateMuted = new Color32(92, 116, 150, 255);
        public static readonly Color SpineRowActive = new Color32(26, 50, 92, 255);
        public static readonly Color SpineIndexIdle = new Color32(58, 80, 114, 255);
        public static readonly Color SpineTextIdle = new Color32(164, 184, 212, 255);
        public static readonly Color TeamBlueBlock = new Color32(36, 112, 208, 255);
        public static readonly Color TeamRedBlock = new Color32(204, 62, 62, 255);
        public static readonly Color DangerCoral = new Color32(224, 74, 70, 255);
        public static readonly Color StatusGreen = new Color32(42, 184, 108, 255);
        public static readonly Color BrightWallTest = new Color32(232, 238, 246, 252);
        public static readonly Color DarkCorridorTest = new Color32(18, 28, 44, 252);
        public static readonly Color LiveCutoutTint = new Color32(12, 22, 38, 24);

        public static readonly InMatchTabMetadata[] Tabs =
        {
            new InMatchTabMetadata("01", "操作手感", string.Empty, "操作手感"),
            new InMatchTabMetadata("02", "准心设置", string.Empty, "准心设置"),
            new InMatchTabMetadata("03", "音频与小队", string.Empty, "音频与小队"),
            new InMatchTabMetadata("04", "键位绑定", string.Empty, "键位绑定"),
            new InMatchTabMetadata("05", "画面与性能", string.Empty, "画面与性能")
        };

        public static readonly string[] TabSubtitles =
        {
            "鼠标灵敏度与战术动作模式",
            "战场实景透视与准心参数微调",
            "战斗音频通道与本局队友快捷静音",
            "点击右侧键位框后按键或滚动滚轮即可修改（ESC 为唯一保留键）",
            "性能项即时生效，分辨率与显示模式含 15 秒自动回滚保护"
        };

        public static readonly InMatchSectionMetadata[][] SectionsByTab =
        {
            new[]
            {
                new InMatchSectionMetadata("灵敏度", string.Empty, new[] { "sens", "ads" }),
                new InMatchSectionMetadata("动作模式", string.Empty,
                    new[] { "aimMode", "sprintMode", "crouchMode", "leanMode", "scoreboardMode" })
            },
            new[]
            {
                new InMatchSectionMetadata("准心参数", string.Empty,
                    new[] { "x_style", "x_color", "x_len", "x_gap", "x_thick", "x_dot", "x_outline", "x_dynamic" })
            },
            new[]
            {
                new InMatchSectionMetadata("音频通道", string.Empty,
                    new[] { "master", "combatSfx", "teamVoice", "uiSfx", "mute", "priv_matchChat" })
            },
            new[]
            {
                new InMatchSectionMetadata("移动控制", string.Empty,
                    new[] { "kb_forward", "kb_back", "kb_left", "kb_right", "kb_jump", "kb_crouch", "kb_sprint", "kb_leanLeft", "kb_leanRight" }),
                new InMatchSectionMetadata("战斗与武器战术", string.Empty,
                    new[] { "kb_fire", "kb_aim", "kb_reload", "kb_fireMode", "kb_primaryWeapon", "kb_secondaryWeapon", "kb_quickSwitch", "kb_laser", "kb_inspect" }),
                new InMatchSectionMetadata("对局界面", string.Empty,
                    new[] { "kb_scoreboard", "kb_chat" })
            },
            new[]
            {
                new InMatchSectionMetadata("即时性能项", string.Empty,
                    new[] { "fpsCap", "quality", "vsync", "showTelemetry", "priv_anonSelf" }),
                new InMatchSectionMetadata("显示输出（需点击右下角应用）", string.Empty,
                    new[] { "displayMode", "resolution" })
            }
        };
    }
}
