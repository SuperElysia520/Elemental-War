using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>纯数据层（规则 §1 例外：可序列化玩家本地设置数据对象），负责草稿克隆、越界收敛与差异比对。</summary>
    [Serializable]
    public sealed class GameSettingsData
    {
        private const int MIN_RES_WIDTH = 800;
        private const int MIN_RES_HEIGHT = 600;
        private const int MAX_RES_DIMENSION = 16384;
        private const int DEFAULT_FPS_CAP = 144;
        private const int DEFAULT_QUALITY_LEVEL = 2;
        private const float DEFAULT_COMBAT_SFX = 90f;
        private const float DEFAULT_TEAM_VOICE = 80f;
        private static readonly int[] ValidFpsCaps = { 60, 120, 144, 240, -1 };

        public int version = 1;
        public int displayMode = 1;
        public string resolution = "1920 × 1080";
        public int fpsCap = DEFAULT_FPS_CAP;
        public bool vsync;
        public int quality = DEFAULT_QUALITY_LEVEL;
        public bool showTelemetry = true;
        public float master = 78, music = 62, uiSfx = 70;
        public float combatSfx = DEFAULT_COMBAT_SFX, teamVoice = DEFAULT_TEAM_VOICE;
        public bool mute;
        public float sens = 1, ads = 0.85f;
        public int aimMode, sprintMode, crouchMode, leanMode, scoreboardMode;

        public string kb_forward = "<Keyboard>/w", kb_back = "<Keyboard>/s";
        public string kb_left = "<Keyboard>/a", kb_right = "<Keyboard>/d";
        public string kb_jump = "<Keyboard>/space", kb_crouch = "<Keyboard>/leftCtrl", kb_sprint = "<Keyboard>/leftShift";
        public string kb_leanLeft = "<Keyboard>/q", kb_leanRight = "<Keyboard>/e";
        public string kb_fire = "<Mouse>/leftButton", kb_aim = "<Mouse>/rightButton";
        public string kb_reload = "<Keyboard>/r";
        public string kb_fireMode = "<Keyboard>/v";
        public string kb_primaryWeapon = "<Keyboard>/1";
        public string kb_secondaryWeapon = "<Keyboard>/2";
        public string kb_quickSwitch = SettingsBindingRules.SCROLL_ANY_PATH;
        public string kb_laser = "<Keyboard>/t";
        public string kb_inspect = "<Keyboard>/f";
        public string kb_scoreboard = "<Keyboard>/tab";
        public string kb_chat = "<Keyboard>/enter";

        public int x_style = 3, x_color;
        public float x_len = 7, x_gap = 4, x_thick = 2;
        public bool x_dot = true, x_outline = true, x_dynamic = true;

        public bool priv_rememberUsername = true;
        public int priv_presence = 1;
        public int priv_partyInvite = 1;
        public int priv_friendRequest;
        public bool priv_strangerDm;
        public bool priv_anonSelf;
        public bool priv_publicLoadout = true;
        public bool priv_publicCareer = true;
        public int priv_matchChat;

        /// <summary>生成当前设置数据的深拷贝副本，供设置面板编辑草稿与回滚快照调用，无副作用。</summary>
        public GameSettingsData Copy() => JsonUtility.FromJson<GameSettingsData>(JsonUtility.ToJson(this));

        /// <summary>按当前桌面分辨率与推荐画质档位构建默认设置，供首次启动与恢复默认调用，无副作用。</summary>
        public static GameSettingsData Defaults()
        {
            var data = new GameSettingsData();
            var desktop = Screen.currentResolution;
            if (desktop.width >= MIN_RES_WIDTH && desktop.height >= MIN_RES_HEIGHT)
                data.resolution = ResolutionName(desktop.width, desktop.height);
            data.quality = Mathf.Clamp(DEFAULT_QUALITY_LEVEL, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            return data;
        }

        /// <summary>将宽高格式化为统一的分辨率显示文本，供下拉框与默认值初始化调用，无副作用。</summary>
        public static string ResolutionName(int width, int height) => width + " × " + height;

        /// <summary>解析并校验分辨率文本是否在合法像素区间内，供显示模式应用与配置清洗调用，无副作用。</summary>
        public static bool TryResolution(string text, out int width, out int height)
        {
            width = height = 0;
            string[] parts = (text ?? string.Empty).Split('×');
            if (parts.Length != 2) return false;
            bool isParsed = int.TryParse(parts[0].Trim(), out width) && int.TryParse(parts[1].Trim(), out height);
            if (!isParsed) return false;
            return width >= MIN_RES_WIDTH && height >= MIN_RES_HEIGHT && width <= MAX_RES_DIMENSION && height <= MAX_RES_DIMENSION;
        }

        /// <summary>收敛所有越界数值并修复非法或重复键位，供配置反序列化与保存提交前调用，会就地修正当前对象字段。</summary>
        public void Sanitize()
        {
            version = 1;
            displayMode = Mathf.Clamp(displayMode, 0, 2);
            if (!TryResolution(resolution, out _, out _)) resolution = Defaults().resolution;
            if (Array.IndexOf(ValidFpsCaps, fpsCap) < 0) fpsCap = DEFAULT_FPS_CAP;
            quality = Mathf.Clamp(quality, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            master = ClampFloat(master, 0, 100, 78);
            music = ClampFloat(music, 0, 100, 62);
            uiSfx = ClampFloat(uiSfx, 0, 100, 70);
            combatSfx = ClampFloat(combatSfx, 0, 100, DEFAULT_COMBAT_SFX);
            teamVoice = ClampFloat(teamVoice, 0, 100, DEFAULT_TEAM_VOICE);
            sens = ClampFloat(sens, 0.1f, 5, 1);
            ads = ClampFloat(ads, 0.1f, 2, 0.85f);
            SanitizeModesAndCrosshair();
            SanitizePrivacyOptions();
            SanitizeKeyBindings();
        }

        private void SanitizeModesAndCrosshair()
        {
            aimMode = Mathf.Clamp(aimMode, 0, 1);
            sprintMode = Mathf.Clamp(sprintMode, 0, 1);
            crouchMode = Mathf.Clamp(crouchMode, 0, 1);
            leanMode = Mathf.Clamp(leanMode, 0, 1);
            scoreboardMode = Mathf.Clamp(scoreboardMode, 0, 1);
            x_style = Mathf.Clamp(x_style, 0, 3);
            x_color = Mathf.Clamp(x_color, 0, 4);
            x_len = ClampFloat(x_len, 2, 20, 7);
            x_gap = ClampFloat(x_gap, 0, 16, 4);
            x_thick = ClampFloat(x_thick, 1, 6, 2);
        }

        private void SanitizePrivacyOptions()
        {
            priv_presence = Mathf.Clamp(priv_presence, 0, 2);
            priv_partyInvite = Mathf.Clamp(priv_partyInvite, 0, 2);
            priv_friendRequest = Mathf.Clamp(priv_friendRequest, 0, 2);
            priv_matchChat = Mathf.Clamp(priv_matchChat, 0, 2);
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

        private static float ClampFloat(float value, float min, float max, float fallback)
            => float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);

        /// <summary>统计当前配置与对比配置之间的有效变更条目数量，供未保存状态判断调用，无副作用。</summary>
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

        /// <summary>判断两份配置的显示模式与分辨率是否一致，供显示倒计时确认弹窗判定调用，无副作用。</summary>
        public bool DisplayEquals(GameSettingsData other) => displayMode == other.displayMode && resolution == other.resolution;
    }
}
