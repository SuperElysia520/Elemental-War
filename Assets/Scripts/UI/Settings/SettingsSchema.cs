using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace FPS.Settings
{
    public enum SettingKind { Segment, Select, Slider, Toggle, Key, Info }

    /// <summary>单条设置项静态元数据定义，封装反射读写与显示文本格式化。</summary>
    public sealed class SettingDefinition
    {
        public readonly string id, label, english, hint;
        public readonly int tab, section;
        public readonly SettingKind kind;
        public readonly string[] options;
        public readonly float min, max, step;
        public readonly string unit;
        private readonly FieldInfo _field;

        /// <summary>构建单条设置项元数据并缓存目标字段反射信息，由 SettingsSchema 静态表初始化时调用，无外部副作用。</summary>
        public SettingDefinition(int tab, int section, string id, string label, string english, SettingKind kind,
            string[] options = null, string hint = "", float min = 0, float max = 100, float step = 1, string unit = "")
        {
            this.tab = tab;
            this.section = section;
            this.id = id;
            this.label = label;
            this.english = english;
            this.kind = kind;
            this.options = options;
            this.hint = hint;
            this.min = min;
            this.max = max;
            this.step = step;
            this.unit = unit;
            _field = typeof(GameSettingsData).GetField(id);
        }

        /// <summary>读取指定配置实例上当前设置项的值，供设置面板渲染与配置清洗调用，无副作用。</summary>
        public object Get(GameSettingsData data) => _field != null ? _field.GetValue(data) : "系统默认";

        /// <summary>向指定配置实例写入当前设置项的新值，供控件回调与键位清洗调用，会直接修改传入的草稿对象字段。</summary>
        public void Set(GameSettingsData data, object value)
        {
            if (_field == null) return;
            object converted = Convert.ChangeType(value, _field.FieldType, CultureInfo.InvariantCulture);
            _field.SetValue(data, converted);
        }

        /// <summary>将配置字段值格式化为界面展示字符串，供设置行刷新与构建器调用，无副作用。</summary>
        public string Format(GameSettingsData data)
        {
            if (kind == SettingKind.Key) return SettingsBindingRules.FormatDisplayName((string)Get(data));
            if (kind != SettingKind.Slider) return Get(data).ToString();
            string numeric = Convert.ToSingle(Get(data)).ToString(step < 1 ? "0.00" : "0", CultureInfo.InvariantCulture);
            return unit.Length > 0 ? numeric + " <size=10>" + unit + "</size>" : numeric;
        }
    }

    /// <summary>纯配置元数据表（规则 §1 例外：纯数据/配置类），定义六个设置页签、分区与全部可序列化条目。</summary>
    public static class SettingsSchema
    {
        public const int PRIVACY_TAB_INDEX = 5;
        public const string FIXED_KEYS_HINT = "ESC 返回菜单（唯一系统保留键） · 点击右侧键位即可按键或滚动鼠标滚轮重绑";

        private static readonly string[] HoldToggle = { "按住", "切换" };
        private static readonly string[] PresenceChoices = { "所有人", "仅好友", "隐身" };
        private static readonly string[] InviteChoices = { "所有人", "仅好友", "关闭" };
        private static readonly string[] FriendReqChoices = { "所有人", "仅同局玩家", "拒绝所有" };
        private static readonly string[] ChatChannelChoices = { "全部频道", "仅小队", "全部关闭" };

        public static readonly string[] Titles = { "画面", "音频", "操作", "按键", "准心", "隐私" };
        public static readonly string[] PageHeadings = { "画面设置", "音频设置", "操作设置", "按键设置", "准心设置", "隐私与账号" };
        public static readonly string[] English = { "GRAPHICS", "AUDIO", "CONTROLS", "KEY BINDINGS", "CROSSHAIR", "PRIVACY" };
        public static readonly string[] Subtitles =
        {
            "显示输出与画质", "主输出与界面声音", "灵敏度与动作模式",
            "点击键位可改键", "样式与实时预览", "账号会话 · 社交权限 · 资料隐私"
        };

        public static readonly string[][] Sections =
        {
            new[] { "显示输出|DISPLAY OUTPUT", "画质|QUALITY" },
            new[] { "主输出|MASTER", "局外与界面|OUT-OF-MATCH" },
            new[] { "灵敏度|SENSITIVITY", "动作模式|ACTION MODE" },
            new[] { "移动|MOVEMENT", "战斗|COMBAT", "界面|INTERFACE" },
            new[] { "准心参数|CROSSHAIR" },
            new[] { "当前账号|ACCOUNT", "社交与组队权限|SOCIAL", "资料与对局隐私|PROFILE", "通信屏蔽与数据安全|SAFETY" }
        };

        public static string[] QualityNames => QualitySettings.names
            .Select((name, index) => index == 0 ? "流畅" : index == 1 ? "均衡" : index == 2 ? "高" : name).ToArray();

        private static readonly string[] FallbackResolutions =
        {
            "1024 × 768", "1280 × 720", "1280 × 800", "1280 × 960", "1280 × 1024",
            "1366 × 768", "1440 × 900", "1600 × 900", "1680 × 1050",
            "1920 × 1080", "1920 × 1200", "2560 × 1080", "2560 × 1440",
            "3440 × 1440", "3840 × 1080", "3840 × 2160"
        };

        public static string[] Resolutions => Screen.resolutions
            .Select(res => GameSettingsData.ResolutionName(res.width, res.height))
            .Concat(new[] { GameSettingsData.Defaults().resolution })
            .Concat(FallbackResolutions)
            .Distinct().ToArray();

        public static readonly SettingDefinition[] Rows =
        {
            new SettingDefinition(0, 0, "displayMode", "显示模式", "DISPLAY MODE", SettingKind.Segment, new[] { "全屏", "无边框", "窗口" }),
            new SettingDefinition(0, 0, "resolution", "分辨率", "RESOLUTION", SettingKind.Select),
            new SettingDefinition(0, 0, "fpsCap", "帧率上限", "FRAME RATE LIMIT", SettingKind.Segment, new[] { "60", "120", "144", "240", "无限制" }),
            new SettingDefinition(0, 0, "vsync", "垂直同步", "VERTICAL SYNC", SettingKind.Toggle, hint: "开启后由显示器刷新率决定帧率上限。"),
            new SettingDefinition(0, 0, "showTelemetry", "局内性能与网络遥测", "TELEMETRY HUD", SettingKind.Toggle, hint: "局内右上角实时显示 FPS、网络延迟与丢包率。"),
            new SettingDefinition(0, 1, "quality", "画面质量", "GRAPHICS QUALITY", SettingKind.Segment),

            new SettingDefinition(1, 0, "master", "主音量", "MASTER VOLUME", SettingKind.Slider, unit: "%"),
            new SettingDefinition(1, 0, "device", "输出设备", "OUTPUT DEVICE", SettingKind.Info, hint: "跟随 Windows 当前默认输出设备。"),
            new SettingDefinition(1, 0, "mute", "全部静音", "MUTE ALL", SettingKind.Toggle),
            new SettingDefinition(1, 1, "combatSfx", "战斗音效", "COMBAT SFX", SettingKind.Slider, hint: "枪声、换弹、脚步与受击反馈音量。", unit: "%"),
            new SettingDefinition(1, 1, "teamVoice", "小队语音音量", "TEAM VOICE", SettingKind.Slider, hint: "对局内队友语音总接收音量。", unit: "%"),
            new SettingDefinition(1, 1, "music", "局外音乐", "MENU MUSIC", SettingKind.Slider, hint: "大厅、菜单和结算界面的音乐音量。", unit: "%"),
            new SettingDefinition(1, 1, "uiSfx", "界面音效", "UI SOUND", SettingKind.Slider, unit: "%"),

            new SettingDefinition(2, 0, "sens", "鼠标灵敏度", "MOUSE SENSITIVITY", SettingKind.Slider, min: 0.1f, max: 5, step: 0.05f),
            new SettingDefinition(2, 0, "ads", "开镜灵敏度倍率", "ADS MULTIPLIER", SettingKind.Slider, min: 0.1f, max: 2, step: 0.05f, hint: "开镜时在基础鼠标灵敏度上乘以此倍率。"),
            new SettingDefinition(2, 1, "aimMode", "瞄准模式", "AIM MODE", SettingKind.Segment, HoldToggle),
            new SettingDefinition(2, 1, "sprintMode", "疾跑模式", "SPRINT MODE", SettingKind.Segment, HoldToggle),
            new SettingDefinition(2, 1, "crouchMode", "蹲下模式", "CROUCH MODE", SettingKind.Segment, HoldToggle),
            new SettingDefinition(2, 1, "leanMode", "探头模式", "LEAN MODE", SettingKind.Segment, HoldToggle),
            new SettingDefinition(2, 1, "scoreboardMode", "计分板模式", "SCOREBOARD MODE", SettingKind.Segment, HoldToggle, hint: "控制局内按下计分板键时是按住显示还是切换显示。"),

            new SettingDefinition(3, 0, "kb_forward", "前进", "FORWARD", SettingKind.Key),
            new SettingDefinition(3, 0, "kb_back", "后退", "BACK", SettingKind.Key),
            new SettingDefinition(3, 0, "kb_left", "左移", "STRAFE LEFT", SettingKind.Key),
            new SettingDefinition(3, 0, "kb_right", "右移", "STRAFE RIGHT", SettingKind.Key),
            new SettingDefinition(3, 0, "kb_jump", "跳跃", "JUMP", SettingKind.Key),
            new SettingDefinition(3, 0, "kb_crouch", "蹲下", "CROUCH", SettingKind.Key),
            new SettingDefinition(3, 0, "kb_sprint", "疾跑", "SPRINT", SettingKind.Key),
            new SettingDefinition(3, 0, "kb_leanLeft", "向左探头", "LEAN LEFT", SettingKind.Key),
            new SettingDefinition(3, 0, "kb_leanRight", "向右探头", "LEAN RIGHT", SettingKind.Key),
            new SettingDefinition(3, 1, "kb_fire", "开火", "FIRE", SettingKind.Key),
            new SettingDefinition(3, 1, "kb_aim", "瞄准", "AIM", SettingKind.Key),
            new SettingDefinition(3, 1, "kb_reload", "换弹", "RELOAD", SettingKind.Key),
            new SettingDefinition(3, 1, "kb_fireMode", "切换射击模式", "FIRE MODE", SettingKind.Key),
            new SettingDefinition(3, 1, "kb_primaryWeapon", "主武器", "PRIMARY WEAPON", SettingKind.Key),
            new SettingDefinition(3, 1, "kb_secondaryWeapon", "副武器", "SECONDARY WEAPON", SettingKind.Key),
            new SettingDefinition(3, 1, "kb_quickSwitch", "快捷切枪", "QUICK SWITCH", SettingKind.Key),
            new SettingDefinition(3, 1, "kb_laser", "下挂激光开关", "TACTICAL LASER", SettingKind.Key),
            new SettingDefinition(3, 1, "kb_inspect", "武器检视", "INSPECT WEAPON", SettingKind.Key),
            new SettingDefinition(3, 2, "kb_scoreboard", "计分板", "SCOREBOARD", SettingKind.Key),
            new SettingDefinition(3, 2, "kb_chat", "打开聊天", "OPEN CHAT", SettingKind.Key, hint: "局内按下打开聊天输入框，输入时按 TAB 切换全部或小队频道。"),

            new SettingDefinition(4, 0, "x_style", "准心样式", "STYLE", SettingKind.Segment, new[] { "十字", "点", "圆环", "十字+点" }),
            new SettingDefinition(4, 0, "x_color", "准心颜色", "COLOR", SettingKind.Select, new[] { "青色", "白色", "品红", "荧光绿", "琥珀" }),
            new SettingDefinition(4, 0, "x_len", "准心长度", "LENGTH", SettingKind.Slider, min: 2, max: 20, unit: "px"),
            new SettingDefinition(4, 0, "x_gap", "中心间隙", "GAP", SettingKind.Slider, min: 0, max: 16, unit: "px"),
            new SettingDefinition(4, 0, "x_thick", "线条粗细", "THICKNESS", SettingKind.Slider, min: 1, max: 6, unit: "px"),
            new SettingDefinition(4, 0, "x_dot", "中心点", "CENTER DOT", SettingKind.Toggle),
            new SettingDefinition(4, 0, "x_outline", "黑色描边", "OUTLINE", SettingKind.Toggle, hint: "亮背景下更容易辨认准心。"),
            new SettingDefinition(4, 0, "x_dynamic", "动态扩散", "DYNAMIC SPREAD", SettingKind.Toggle, hint: "移动、射击时显示准心扩散。"),

            new SettingDefinition(5, 0, "priv_rememberUsername", "登录界面自动记住账号名", "REMEMBER USERNAME", SettingKind.Toggle, hint: "切换账号或下次启动时自动填入上次登录用户名。"),
            new SettingDefinition(5, 1, "priv_presence", "在线状态展示", "ONLINE PRESENCE", SettingKind.Segment, PresenceChoices, hint: "隐身时对好友显示为离线，不影响单人匹配对局。"),
            new SettingDefinition(5, 1, "priv_partyInvite", "允许组队邀请", "PARTY INVITES", SettingKind.Segment, InviteChoices, hint: "控制大厅与结算界面谁可以向你发送小队邀请。"),
            new SettingDefinition(5, 1, "priv_friendRequest", "好友申请权限", "FRIEND REQUESTS", SettingKind.Segment, FriendReqChoices),
            new SettingDefinition(5, 1, "priv_strangerDm", "接收陌生人私聊消息", "STRANGER MESSAGES", SettingKind.Toggle, hint: "关闭后仅接收已添加好友发送的私信。"),
            new SettingDefinition(5, 2, "priv_anonSelf", "匿名模式（局内隐藏本人昵称）", "ANONYMOUS CALLSIGN", SettingKind.Toggle, hint: "对局计分板中将本人昵称显示为特种干员代号。"),
            new SettingDefinition(5, 2, "priv_publicLoadout", "公开武器配装与角色展示", "PUBLIC LOADOUT", SettingKind.Toggle, hint: "允许其他玩家查看个人名片时浏览你的枪械配件与角色外观。"),
            new SettingDefinition(5, 2, "priv_publicCareer", "公开个人生涯战绩", "PUBLIC CAREER", SettingKind.Toggle, hint: "允许其他玩家通过个人名片查看你的胜率与历史战绩。"),
            new SettingDefinition(5, 3, "priv_matchChat", "局内文字聊天频道", "MATCH TEXT CHAT", SettingKind.Segment, ChatChannelChoices)
        };

        /// <summary>按字段唯一标识查找对应的设置项元数据定义，供设置行绑定与校验工具调用，无副作用。</summary>
        public static SettingDefinition Find(string id) => Array.Find(Rows, row => row.id == id);
    }
}
