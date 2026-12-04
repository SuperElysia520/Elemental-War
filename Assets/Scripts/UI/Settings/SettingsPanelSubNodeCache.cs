using System.Text;
using UnityEngine;
using UnityEngine.Events;

namespace FPS.Settings
{
    /// <summary>缓存设置面板导航页签图形引用，负责标签页切换高亮、监听对等注册与准心摘要渲染。</summary>
    internal sealed class SettingsPanelSubNodeCache
    {
        private readonly Transform[] _tabActiveEdges;
        private readonly UnityEngine.UI.Graphic[] _tabIcons;
        private readonly string _preloadedHeadingChars;

        public SettingsPanelSubNodeCache(UnityEngine.UI.Button[] tabButtons)
        {
            int count = tabButtons != null ? tabButtons.Length : 0;
            _tabActiveEdges = new Transform[count];
            _tabIcons = new UnityEngine.UI.Graphic[count];
            for (int i = 0; i < count; i++)
            {
                if (tabButtons[i] == null) continue;
                _tabActiveEdges[i] = tabButtons[i].transform.Find("ActiveEdge");
                Transform iconNode = tabButtons[i].transform.Find("Icon");
                if (iconNode != null) iconNode.TryGetComponent(out _tabIcons[i]);
            }
            _preloadedHeadingChars = string.Concat(SettingsSchema.Titles) + string.Concat(SettingsSchema.PageHeadings);
        }

        public void ApplyTabVisuals(int selectedIndex, SettingsPanelView view, Color highlightColor, Color dimColor)
        {
            for (int i = 0; i < view.tabPages.Length; i++)
            {
                bool isSelected = i == selectedIndex;
                if (view.tabPages[i] != null) view.tabPages[i].SetActive(isSelected);
                if (i < view.tabHighlights.Length && view.tabHighlights[i] != null)
                    view.tabHighlights[i].color = isSelected ? highlightColor : SettingsPalette.Tab;
                if (i < _tabActiveEdges.Length && _tabActiveEdges[i] != null)
                    _tabActiveEdges[i].gameObject.SetActive(false);
                if (i < _tabIcons.Length && _tabIcons[i] != null)
                    _tabIcons[i].color = isSelected ? SettingsPalette.Navy : Color.white;
                if (i < view.tabLabels.Length && view.tabLabels[i] != null)
                    view.tabLabels[i].color = isSelected ? SettingsPalette.Navy : dimColor;
                if (i < view.tabEnglish.Length && view.tabEnglish[i] != null)
                    view.tabEnglish[i].color = SettingsPalette.Secondary;
            }
            if (view.titleText != null && view.titleText.font != null)
                view.titleText.font.RequestCharactersInTexture(_preloadedHeadingChars, view.titleText.fontSize, view.titleText.fontStyle);
        }

        public static void SetTabListeners(UnityEngine.UI.Button[] buttons, UnityAction[] listeners, bool shouldRegister)
        {
            if (buttons == null || listeners == null) return;
            for (int i = 0; i < buttons.Length && i < listeners.Length; i++)
            {
                if (buttons[i] == null) continue;
                if (shouldRegister) buttons[i].onClick.AddListener(listeners[i]);
                else buttons[i].onClick.RemoveListener(listeners[i]);
            }
        }

        public static void RefreshCrosshairWidgets(SettingsPanelView view, GameSettingsData draft, StringBuilder builder)
        {
            if (view.preview != null) view.preview.Configure(draft);
            if (view.zoomPreview != null) view.zoomPreview.Configure(draft);
            if (view.previewDescription != null)
            {
                view.previewDescription.text = builder.Clear()
                    .Append(SettingsSchema.Find("x_style").options[draft.x_style]).Append(" · ")
                    .Append(SettingsSchema.Find("x_color").options[draft.x_color]).Append(" · 长")
                    .Append(draft.x_len).Append(" 隙").Append(draft.x_gap).Append(" 粗").Append(draft.x_thick).ToString();
            }
            if (view.previewMode != null) view.previewMode.text = draft.x_dynamic ? "动态扩散" : "静态准心";
        }

        public static void BindButton(UnityEngine.UI.Button btn, UnityAction callback, bool shouldRegister)
        {
            if (btn == null) return;
            if (shouldRegister) btn.onClick.AddListener(callback);
            else btn.onClick.RemoveListener(callback);
        }

        public static bool IsButtonFocused(UnityEngine.UI.Button[] buttons, GameObject selected)
        {
            if (selected == null || buttons == null) return false;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null && buttons[i].gameObject == selected) return true;
            return false;
        }
    }
}
