using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Settings
{
    [Serializable]
    public sealed class GameSettingsData
    {
        private static readonly int[] ValidFpsCaps = { 60, 120, 144, 240, -1 };

        public int version = 1;
        public int displayMode = 1;
        public string resolution = "1920 × 1080";
        public int fpsCap = 144;
        public bool vsync;
        public int quality = 2;
        public float master = 78, music = 62, uiSfx = 70;
        public bool mute;
        public float sens = 1, ads = 0.85f;
        public int aimMode, sprintMode, crouchMode, leanMode;
        public string kb_forward = "<Keyboard>/w", kb_back = "<Keyboard>/s";
        public string kb_left = "<Keyboard>/a", kb_right = "<Keyboard>/d";
        public string kb_jump = "<Keyboard>/space", kb_crouch = "<Keyboard>/leftCtrl", kb_sprint = "<Keyboard>/leftShift";
        public string kb_leanLeft = "<Keyboard>/q", kb_leanRight = "<Keyboard>/e";
        public string kb_fire = "<Mouse>/leftButton", kb_aim = "<Mouse>/rightButton";
        public string kb_reload = "<Keyboard>/r";
        public int x_style = 3, x_color;
        public float x_len = 7, x_gap = 4, x_thick = 2;
        public bool x_dot = true, x_outline = true, x_dynamic = true;

        /// <summary>生成当前设置数据的深拷贝副本，供设置面板编辑草稿与回滚快照调用。</summary>
        public GameSettingsData Copy() => JsonUtility.FromJson<GameSettingsData>(JsonUtility.ToJson(this));

        /// <summary>按当前桌面分辨率与画质档位构建默认设置，供首次启动与恢复默认时调用。</summary>
        public static GameSettingsData Defaults()
        {
            var data = new GameSettingsData();
            var desktop = Screen.currentResolution;
            if (desktop.width >= 800 && desktop.height >= 600)
                data.resolution = ResolutionName(desktop.width, desktop.height);
            data.quality = Mathf.Clamp(2, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            return data;
        }

        /// <summary>将宽高格式化为统一的分辨率显示文本，供设置下拉框与默认值构建调用。</summary>
        public static string ResolutionName(int width, int height) => width + " × " + height;

        /// <summary>解析并校验分辨率文本的合法宽高范围，供设置加载与应用显示模式时调用。</summary>
        public static bool TryResolution(string text, out int width, out int height)
        {
            width = height = 0;
            string[] parts = (text ?? string.Empty).Split('×');
            if (parts.Length != 2) return false;
            if (!int.TryParse(parts[0].Trim(), out width) || !int.TryParse(parts[1].Trim(), out height)) return false;
            return width >= 800 && height >= 600 && width <= 16384 && height <= 16384;
        }

        /// <summary>收敛所有越界数值并修复非法或冲突键位，供配置反序列化与保存前调用。</summary>
        public void Sanitize()
        {
            version = 1;
            displayMode = Mathf.Clamp(displayMode, 0, 2);
            if (!TryResolution(resolution, out _, out _)) resolution = Defaults().resolution;
            if (Array.IndexOf(ValidFpsCaps, fpsCap) < 0) fpsCap = 144;
            quality = Mathf.Clamp(quality, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            master = Clamp(master, 0, 100, 78);
            music = Clamp(music, 0, 100, 62);
            uiSfx = Clamp(uiSfx, 0, 100, 70);
            sens = Clamp(sens, 0.1f, 5, 1);
            ads = Clamp(ads, 0.1f, 2, 0.85f);
            SanitizeModesAndCrosshair();
            SanitizeKeyBindings();
        }

        private void SanitizeModesAndCrosshair()
        {
            aimMode = Mathf.Clamp(aimMode, 0, 1);
            sprintMode = Mathf.Clamp(sprintMode, 0, 1);
            crouchMode = Mathf.Clamp(crouchMode, 0, 1);
            leanMode = Mathf.Clamp(leanMode, 0, 1);
            x_style = Mathf.Clamp(x_style, 0, 3);
            x_color = Mathf.Clamp(x_color, 0, 4);
            x_len = Clamp(x_len, 2, 20, 7);
            x_gap = Clamp(x_gap, 0, 16, 4);
            x_thick = Clamp(x_thick, 1, 6, 2);
        }

        private void SanitizeKeyBindings()
        {
            var defaults = new GameSettingsData();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < SettingsSchema.Rows.Length; i++)
            {
                SettingDefinition def = SettingsSchema.Rows[i];
                if (def.kind != SettingKind.Key) continue;
                string path = (string)def.Get(this);
                if (!SettingsBindingRules.IsValidBinding(path) || used.Contains(path))
                    path = (string)def.Get(defaults);
                if (used.Contains(path))
                    path = SettingsBindingRules.FindAvailableFallback(used);
                def.Set(this, path);
                used.Add(path);
            }
        }

        private static float Clamp(float value, float min, float max, float fallback)
            => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);

        /// <summary>统计当前配置与目标配置之间的有效变更项数量，供设置面板未保存提示调用。</summary>
        public int Differences(GameSettingsData other)
        {
            int count = 0;
            for (int i = 0; i < SettingsSchema.Rows.Length; i++)
            {
                SettingDefinition row = SettingsSchema.Rows[i];
                if (row.kind != SettingKind.Info && !Equals(row.Get(this), row.Get(other)))
                    count++;
            }
            return count;
        }

        /// <summary>判断两份配置的显示模式与分辨率是否一致，供显示确认倒计时弹窗判定调用。</summary>
        public bool DisplayEquals(GameSettingsData other) => displayMode == other.displayMode && resolution == other.resolution;
    }

    public enum SettingKind { Segment, Select, Slider, Toggle, Key, Info }

    public sealed class SettingDefinition
    {
        public readonly string id, label, english, hint;
        public readonly int tab, section;
        public readonly SettingKind kind;
        public readonly string[] options;
        public readonly float min, max, step;
        public readonly string unit;
        private readonly FieldInfo _field;

        /// <summary>构建单条设置项元数据并绑定对应字段反射句柄，由静态表初始化时调用。</summary>
        public SettingDefinition(int tab, int section, string id, string label, string english, SettingKind kind,
            string[] options = null, string hint = "", float min = 0, float max = 100, float step = 1, string unit = "")
        {
            this.tab = tab; this.section = section; this.id = id; this.label = label; this.english = english;
            this.kind = kind; this.options = options; this.hint = hint; this.min = min; this.max = max; this.step = step; this.unit = unit;
            _field = typeof(GameSettingsData).GetField(id);
        }

        /// <summary>读取指定配置对象上当前条目的字段值，供设置面板与清洗逻辑调用。</summary>
        public object Get(GameSettingsData data) => _field != null ? _field.GetValue(data) : "系统默认";

        /// <summary>向指定配置对象写入当前条目的字段值，供设置控件交互与键位清洗调用。</summary>
        public void Set(GameSettingsData data, object value)
        {
            if (_field == null) return;
            _field.SetValue(data, Convert.ChangeType(value, _field.FieldType, CultureInfo.InvariantCulture));
        }

        /// <summary>将配置字段值格式化为界面显示文本，供设置行刷新与构建器调用。</summary>
        public string Format(GameSettingsData data)
        {
            if (kind == SettingKind.Key) return SettingsBindingRules.FormatDisplayName((string)Get(data));
            if (kind != SettingKind.Slider) return Get(data).ToString();
            string numeric = Convert.ToSingle(Get(data)).ToString(step < 1 ? "0.00" : "0", CultureInfo.InvariantCulture);
            return unit.Length > 0 ? numeric + " <size=10>" + unit + "</size>" : numeric;
        }
    }

    /// <summary>纯数据层键位路径合法性、保留键判定与键帽名称格式化规则。</summary>
    public static class SettingsBindingRules
    {
        /// <summary>判断输入路径是否为系统保留键或固定武器切换键，供改键校验与配置清洗调用。</summary>
        public static bool IsReserved(string path)
        {
            return path == "<Keyboard>/escape" || path == "<Keyboard>/tab" ||
                   path == "<Keyboard>/1" || path == "<Keyboard>/2" ||
                   path == "<Keyboard>/3" || path == "<Keyboard>/v";
        }

        /// <summary>校验键鼠绑定路径是否受支持且非保留键，供改键监听与存档清洗调用。</summary>
        public static bool IsValidBinding(string path)
        {
            if (string.IsNullOrEmpty(path) || IsReserved(path)) return false;
            if (path.StartsWith("<Keyboard>/", StringComparison.Ordinal))
            {
                string controlName = path.Substring(11);
                var layout = InputSystem.LoadLayout("Keyboard");
                if (layout == null) return false;
                foreach (var control in layout.controls)
                {
                    if (string.Equals(control.name.ToString(), controlName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                return false;
            }
            return path == "<Mouse>/leftButton" || path == "<Mouse>/rightButton" ||
                   path == "<Mouse>/middleButton" || path == "<Mouse>/forwardButton" ||
                   path == "<Mouse>/backButton";
        }

        /// <summary>在发生键位冲突时从字母键中挑选首个未占用的后备键位，供配置清洗调用。</summary>
        public static string FindAvailableFallback(HashSet<string> usedPaths)
        {
            const string alphabet = "abcdefghijklmnopqrstuvwxyz";
            for (int i = 0; i < alphabet.Length; i++)
            {
                string candidate = "<Keyboard>/" + alphabet[i];
                if (!IsReserved(candidate) && (usedPaths == null || !usedPaths.Contains(candidate)))
                    return candidate;
            }
            return "<Keyboard>/f12";
        }

        /// <summary>将底层输入路径转换为简短键帽显示文本，供设置行与提示弹窗调用。</summary>
        public static string FormatDisplayName(string path)
        {
            switch (path)
            {
                case "<Mouse>/leftButton": return "LMB";
                case "<Mouse>/rightButton": return "RMB";
                case "<Mouse>/middleButton": return "MMB";
                case "<Mouse>/forwardButton": return "MOUSE 4";
                case "<Mouse>/backButton": return "MOUSE 5";
                case "<Keyboard>/leftShift": return "SHIFT";
                case "<Keyboard>/rightShift": return "R SHIFT";
                case "<Keyboard>/leftCtrl": return "CTRL";
                case "<Keyboard>/rightCtrl": return "R CTRL";
                case "<Keyboard>/leftAlt": return "ALT";
                case "<Keyboard>/rightAlt": return "R ALT";
                default:
                    int slash = (path ?? string.Empty).LastIndexOf('/');
                    return slash >= 0 ? path.Substring(slash + 1).ToUpperInvariant() : "—";
            }
        }
    }

    public static class SettingsSchema
    {
        public static readonly string[] Titles = { "画面", "音频", "操作", "按键", "准心" };
        public static readonly string[] English = { "GRAPHICS", "AUDIO", "CONTROLS", "KEY BINDINGS", "CROSSHAIR" };
        public static readonly string[] Subtitles = { "显示输出与画质", "主输出与界面声音", "灵敏度与动作模式", "点击键位可改键", "样式与实时预览" };
        public static readonly string[][] Sections = { new[] { "显示输出|DISPLAY OUTPUT", "画质|QUALITY" }, new[] { "主输出|MASTER", "局外与界面|OUT-OF-MATCH" }, new[] { "灵敏度|SENSITIVITY", "动作模式|ACTION MODE" }, new[] { "移动|MOVEMENT", "战斗|COMBAT" }, new[] { "准心参数|CROSSHAIR" } };
        public static string[] QualityNames => QualitySettings.names.Select((name, index) => index == 0 ? "流畅" : index == 1 ? "均衡" : index == 2 ? "高" : name).ToArray();
        public static string[] Resolutions => Screen.resolutions.Select(res => GameSettingsData.ResolutionName(res.width, res.height))
            .Concat(new[] { GameSettingsData.Defaults().resolution, "1280 × 720", "1600 × 900", "1920 × 1080", "2560 × 1440", "3840 × 2160" }).Distinct().ToArray();
        public static readonly SettingDefinition[] Rows =
        {
            new SettingDefinition(0,0,"displayMode","显示模式","DISPLAY MODE",SettingKind.Segment,new[]{"全屏","无边框","窗口"}),
            new SettingDefinition(0,0,"resolution","分辨率","RESOLUTION",SettingKind.Select),
            new SettingDefinition(0,0,"fpsCap","帧率上限","FRAME RATE LIMIT",SettingKind.Segment,new[]{"60","120","144","240","无限制"}),
            new SettingDefinition(0,0,"vsync","垂直同步","VERTICAL SYNC",SettingKind.Toggle,hint:"开启后由显示器刷新率决定帧率上限。"),
            new SettingDefinition(0,1,"quality","画面质量","GRAPHICS QUALITY",SettingKind.Segment),
            new SettingDefinition(1,0,"master","主音量","MASTER VOLUME",SettingKind.Slider,unit:"%"),
            new SettingDefinition(1,0,"device","输出设备","OUTPUT DEVICE",SettingKind.Info,hint:"跟随 Windows 当前默认输出设备。"),
            new SettingDefinition(1,0,"mute","全部静音","MUTE ALL",SettingKind.Toggle),
            new SettingDefinition(1,1,"music","局外音乐","MENU MUSIC",SettingKind.Slider,hint:"大厅、菜单和结算界面的音乐音量。",unit:"%"),
            new SettingDefinition(1,1,"uiSfx","界面音效","UI SOUND",SettingKind.Slider,unit:"%"),
            new SettingDefinition(2,0,"sens","鼠标灵敏度","MOUSE SENSITIVITY",SettingKind.Slider,min:0.1f,max:5,step:0.05f),
            new SettingDefinition(2,0,"ads","开镜灵敏度倍率","ADS MULTIPLIER",SettingKind.Slider,min:0.1f,max:2,step:0.05f,hint:"开镜时在基础鼠标灵敏度上乘以此倍率。"),
            new SettingDefinition(2,1,"aimMode","瞄准模式","AIM MODE",SettingKind.Segment,new[]{"按住","切换"}),
            new SettingDefinition(2,1,"sprintMode","疾跑模式","SPRINT MODE",SettingKind.Segment,new[]{"按住","切换"}),
            new SettingDefinition(2,1,"crouchMode","蹲下模式","CROUCH MODE",SettingKind.Segment,new[]{"按住","切换"}),
            new SettingDefinition(2,1,"leanMode","探头模式","LEAN MODE",SettingKind.Segment,new[]{"按住","切换"}),
            new SettingDefinition(3,0,"kb_forward","前进","FORWARD",SettingKind.Key),
            new SettingDefinition(3,0,"kb_back","后退","BACK",SettingKind.Key),
            new SettingDefinition(3,0,"kb_left","左移","STRAFE LEFT",SettingKind.Key),
            new SettingDefinition(3,0,"kb_right","右移","STRAFE RIGHT",SettingKind.Key),
            new SettingDefinition(3,0,"kb_jump","跳跃","JUMP",SettingKind.Key),
            new SettingDefinition(3,0,"kb_crouch","蹲下","CROUCH",SettingKind.Key),
            new SettingDefinition(3,0,"kb_sprint","疾跑","SPRINT",SettingKind.Key),
            new SettingDefinition(3,0,"kb_leanLeft","向左探头","LEAN LEFT",SettingKind.Key),
            new SettingDefinition(3,0,"kb_leanRight","向右探头","LEAN RIGHT",SettingKind.Key),
            new SettingDefinition(3,1,"kb_fire","开火","FIRE",SettingKind.Key),
            new SettingDefinition(3,1,"kb_aim","瞄准","AIM",SettingKind.Key),
            new SettingDefinition(3,1,"kb_reload","换弹","RELOAD",SettingKind.Key),
            new SettingDefinition(4,0,"x_style","准心样式","STYLE",SettingKind.Segment,new[]{"十字","点","圆环","十字+点"}),
            new SettingDefinition(4,0,"x_color","准心颜色","COLOR",SettingKind.Select,new[]{"青色","白色","品红","荧光绿","琥珀"}),
            new SettingDefinition(4,0,"x_len","准心长度","LENGTH",SettingKind.Slider,min:2,max:20,unit:"px"),
            new SettingDefinition(4,0,"x_gap","中心间隙","GAP",SettingKind.Slider,min:0,max:16,unit:"px"),
            new SettingDefinition(4,0,"x_thick","线条粗细","THICKNESS",SettingKind.Slider,min:1,max:6,unit:"px"),
            new SettingDefinition(4,0,"x_dot","中心点","CENTER DOT",SettingKind.Toggle),
            new SettingDefinition(4,0,"x_outline","黑色描边","OUTLINE",SettingKind.Toggle,hint:"亮背景下更容易辨认准心。"),
            new SettingDefinition(4,0,"x_dynamic","动态扩散","DYNAMIC SPREAD",SettingKind.Toggle,hint:"移动、射击时显示准心扩散。")
        };

        /// <summary>按字段标识查找对应的设置项元数据定义，供设置行与校验工具调用。</summary>
        public static SettingDefinition Find(string id) => Array.Find(Rows, row => row.id == id);
    }
}
