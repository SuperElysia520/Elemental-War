using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Settings
{
    /// <summary>纯逻辑层：负责键鼠与滚轮绑定路径合法性校验、冲突回退与隐私 UID 格式化。</summary>
    public static class SettingsBindingRules
    {
        public const string ESCAPE_PATH = "<Keyboard>/escape";
        public const string SCROLL_ANY_PATH = "<Mouse>/scroll";
        public const string SCROLL_UP_PATH = "<Mouse>/scrollUp";
        public const string SCROLL_DOWN_PATH = "<Mouse>/scrollDown";
        private const string KEYBOARD_PREFIX = "<Keyboard>/";
        private const string ALPHABET = "abcdefghijklmnopqrstuvwxyz";
        private const string FALLBACK_KEY = "<Keyboard>/f12";
        private const float SCROLL_TRIGGER_THRESHOLD = 0.1f;

        /// <summary>判断输入路径是否为唯一系统保留键（ESC），供改键监听与存档清洗调用，无副作用。</summary>
        public static bool IsReserved(string path)
        {
            return string.Equals(path, ESCAPE_PATH, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>判断绑定路径是否为鼠标滚轮类型，供运行时输入采样与改键校验调用，无副作用。</summary>
        public static bool IsScrollBinding(string path)
        {
            return path == SCROLL_ANY_PATH || path == SCROLL_UP_PATH || path == SCROLL_DOWN_PATH;
        }

        /// <summary>判断当前滚轮纵向增量是否满足绑定方向触发条件，由每帧输入采样调用，零堆分配且无副作用。</summary>
        public static bool IsScrollTriggered(string path, float scrollDeltaY)
        {
            if (path == SCROLL_ANY_PATH) return Mathf.Abs(scrollDeltaY) > SCROLL_TRIGGER_THRESHOLD;
            if (path == SCROLL_UP_PATH) return scrollDeltaY > SCROLL_TRIGGER_THRESHOLD;
            if (path == SCROLL_DOWN_PATH) return scrollDeltaY < -SCROLL_TRIGGER_THRESHOLD;
            return false;
        }

        /// <summary>校验键盘、鼠标按键或鼠标滚轮路径是否合法且非保留键，供改键捕获与存档清洗调用，无副作用。</summary>
        public static bool IsValidBinding(string path)
        {
            if (string.IsNullOrEmpty(path) || IsReserved(path)) return false;
            if (IsScrollBinding(path) || IsMouseButtonBinding(path)) return true;
            if (!path.StartsWith(KEYBOARD_PREFIX, StringComparison.Ordinal)) return false;

            string controlName = path.Substring(KEYBOARD_PREFIX.Length);
            var layout = InputSystem.LoadLayout("Keyboard");
            if (layout == null) return false;
            foreach (var control in layout.controls)
            {
                if (string.Equals(control.name.ToString(), controlName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool IsMouseButtonBinding(string path)
        {
            return path == "<Mouse>/leftButton" ||
                   path == "<Mouse>/rightButton" ||
                   path == "<Mouse>/middleButton" ||
                   path == "<Mouse>/forwardButton" ||
                   path == "<Mouse>/backButton";
        }

        /// <summary>在存档清洗遇到重复冲突时挑选首个未占用的字母后备键位，供配置自愈调用，无副作用。</summary>
        public static string FindAvailableFallback(HashSet<string> usedPaths)
        {
            for (int i = 0; i < ALPHABET.Length; i++)
            {
                string candidate = KEYBOARD_PREFIX + ALPHABET[i];
                bool isUnused = usedPaths == null || !usedPaths.Contains(candidate);
                if (!IsReserved(candidate) && isUnused) return candidate;
            }
            return FALLBACK_KEY;
        }

        /// <summary>将底层输入路径转换为界面键帽显示文本（纯映射型 switch），供设置行与提示弹窗调用，无副作用。</summary>
        public static string FormatDisplayName(string path)
        {
            switch (path)
            {
                case "<Mouse>/leftButton": return "LMB";
                case "<Mouse>/rightButton": return "RMB";
                case "<Mouse>/middleButton": return "MMB";
                case "<Mouse>/forwardButton": return "MOUSE 4";
                case "<Mouse>/backButton": return "MOUSE 5";
                case SCROLL_ANY_PATH: return "滚轮";
                case SCROLL_UP_PATH: return "滚轮上";
                case SCROLL_DOWN_PATH: return "滚轮下";
                case "<Keyboard>/leftShift": return "SHIFT";
                case "<Keyboard>/rightShift": return "R SHIFT";
                case "<Keyboard>/leftCtrl": return "CTRL";
                case "<Keyboard>/rightCtrl": return "R CTRL";
                case "<Keyboard>/leftAlt": return "ALT";
                case "<Keyboard>/rightAlt": return "R ALT";
                case "<Keyboard>/tab": return "TAB";
                case "<Keyboard>/space": return "SPACE";
                case "<Keyboard>/enter": return "ENTER";
                case "<Keyboard>/numpadEnter": return "NUM ENTER";
                default:
                    int slashIndex = (path ?? string.Empty).LastIndexOf('/');
                    return slashIndex >= 0 ? path.Substring(slashIndex + 1).ToUpperInvariant() : "—";
            }
        }

        /// <summary>按隐私显隐开关对公开 UID 字符串做中间星号打码，供隐私与账号卡片渲染调用，无副作用。</summary>
        public static string FormatUidDisplay(string rawUid, bool isMasked)
        {
            if (string.IsNullOrWhiteSpace(rawUid)) return "未登录";
            if (!isMasked || rawUid.Length <= 4) return rawUid;
            int prefixLen = Mathf.Min(3, rawUid.Length - 2);
            int suffixLen = Mathf.Min(2, rawUid.Length - prefixLen);
            return rawUid.Substring(0, prefixLen) + "****" + rawUid.Substring(rawUid.Length - suffixLen);
        }
    }
}
