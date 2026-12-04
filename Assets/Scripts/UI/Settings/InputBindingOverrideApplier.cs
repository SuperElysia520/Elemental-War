using System;
using UnityEngine.InputSystem;

namespace FPS.Settings
{
    /// <summary>为新输入系统动作应用玩家自定义键鼠或滚轮覆盖路径。</summary>
    internal static class InputBindingOverrideApplier
    {
        public static string ApplySingleOverride(InputAction action, string path)
        {
            string overridePath = SettingsBindingRules.IsScrollBinding(path) ? string.Empty : path;
            action.ApplyBindingOverride(0, overridePath);
            return path;
        }

        public static void ApplyMoveOverrides(InputAction moveAction, GameSettingsData data)
        {
            for (int i = 0; i < moveAction.bindings.Count; i++)
            {
                InputBinding binding = moveAction.bindings[i];
                if (!binding.isPartOfComposite || !binding.path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase))
                    continue;
                string path = binding.name == "up" ? data.kb_forward
                    : binding.name == "down" ? data.kb_back
                    : binding.name == "left" ? data.kb_left : data.kb_right;
                moveAction.ApplyBindingOverride(i, path);
            }
        }

        public static void OverrideKeyboardOrMouse(InputAction action, string path)
        {
            string effective = SettingsBindingRules.IsScrollBinding(path) ? string.Empty : path;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                string existing = action.bindings[i].path;
                bool isKeyOrMouse = existing.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase) ||
                                    existing.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase);
                if (isKeyOrMouse) action.ApplyBindingOverride(i, effective);
            }
        }
    }
}
