using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FPS.Settings
{
    /// <summary>局内设置面板的键盘快捷键与改键鼠标/滚轮输入采样器（纯输入辅助层，热路径零GC）。</summary>
    public sealed class InMatchInputCapturePoller
    {
        private const float SCROLL_CAPTURE_THRESHOLD = 0.1f;
        private int _captureStartFrame = -1;
        private int _consumedEscapeFrame = -1;

        public bool IsEscapeConsumedThisFrame => _consumedEscapeFrame == Time.frameCount;

        /// <summary>记录进入键位捕获的起始帧号，防止触发点击的同一帧误捕获鼠标左键。</summary>
        public void MarkCaptureStarted()
        {
            _captureStartFrame = Time.frameCount;
        }

        /// <summary>标记当前帧的 ESC 输入已被子弹窗、下拉列表或取消改键消费，防止同帧关闭主面板。</summary>
        public void MarkEscapeConsumed()
        {
            _consumedEscapeFrame = Time.frameCount;
        }

        /// <summary>判定当前帧是否按下了未消费的 ESC 键，供主面板开关切换调用，无副作用。</summary>
        public bool WasUnconsumedEscapePressed()
        {
            if (IsEscapeConsumedThisFrame || InMatchOverlayRegistry.IsEscapeConsumedThisFrame || InMatchOverlayRegistry.IsChatInputOpen)
                return false;
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        }

        /// <summary>判定当前帧是否按下了 Ctrl+Enter 应用显示修改快捷键，供主面板调用，无副作用。</summary>
        public static bool WasApplyShortcutPressed()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.enterKey.wasPressedThisFrame) return false;
            bool hasModifier = keyboard.ctrlKey.isPressed || keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed;
            return hasModifier;
        }

        /// <summary>在改键捕获模式下轮询键盘、鼠标五键或滚轮输入；按 ESC 返回取消标记。</summary>
        public bool TryPollBindingInput(out string capturedPath, out bool isCancelledByEscape)
        {
            capturedPath = string.Empty;
            isCancelledByEscape = false;
            if (Time.frameCount <= _captureStartFrame) return false;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    MarkEscapeConsumed();
                    isCancelledByEscape = true;
                    return true;
                }
                if (TryPollKeyboardKey(keyboard, out capturedPath))
                    return true;
            }
            return TryPollMouseOrScroll(out capturedPath);
        }

        private static bool TryPollKeyboardKey(Keyboard keyboard, out string path)
        {
            var keys = keyboard.allKeys;
            int keyCount = keys.Count;
            for (int i = 0; i < keyCount; i++)
            {
                KeyControl key = keys[i];
                if (key != null && key.wasPressedThisFrame)
                {
                    path = "<Keyboard>/" + key.name;
                    return true;
                }
            }
            path = string.Empty;
            return false;
        }

        private static bool TryPollMouseOrScroll(out string path)
        {
            path = string.Empty;
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;
            if (Mathf.Abs(mouse.scroll.ReadValue().y) > SCROLL_CAPTURE_THRESHOLD)
                path = SettingsBindingRules.SCROLL_ANY_PATH;
            else if (mouse.leftButton.wasPressedThisFrame) path = "<Mouse>/leftButton";
            else if (mouse.rightButton.wasPressedThisFrame) path = "<Mouse>/rightButton";
            else if (mouse.middleButton.wasPressedThisFrame) path = "<Mouse>/middleButton";
            else if (mouse.forwardButton.wasPressedThisFrame) path = "<Mouse>/forwardButton";
            else if (mouse.backButton.wasPressedThisFrame) path = "<Mouse>/backButton";
            return path.Length > 0;
        }
    }
}
