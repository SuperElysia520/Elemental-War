using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>单行扁平分段色块视觉引用包（Data打包结构），收敛方法参数个数。</summary>
    internal readonly struct InMatchChoiceVisualGroup
    {
        public SettingsShape[] Backgrounds { get; }
        public UnityEngine.UI.Text[] Labels { get; }

        public InMatchChoiceVisualGroup(SettingsShape[] backgrounds, UnityEngine.UI.Text[] labels)
        {
            Backgrounds = backgrounds;
            Labels = labels;
        }
    }

    /// <summary>局内设置单行视觉状态同步辅助器（方案二扁平机能冰白风：信号黄直角分段块、白底数值格与键位框）。</summary>
    internal static class InMatchRowVisualUpdater
    {
        public const string FPS_CAP_ID = "fpsCap";
        public const string RESOLUTION_ID = "resolution";
        private const float TOGGLE_KNOB_MARGIN = 4f;
        public static readonly int[] FpsCapOptions = { 60, 120, 144, 240, -1 };

        public static void RefreshChoices(string settingId, SettingDefinition def, GameSettingsData draft,
            in InMatchChoiceVisualGroup visuals)
        {
            if (visuals.Backgrounds == null || visuals.Backgrounds.Length == 0) return;
            int activeIdx = ResolveActiveChoiceIndex(settingId, def, draft);
            for (int i = 0; i < visuals.Backgrounds.Length; i++)
            {
                bool isSelected = i == activeIdx;
                if (visuals.Backgrounds[i] != null)
                {
                    visuals.Backgrounds[i].color = isSelected
                        ? InMatchSettingsTabCatalog.SignalYellow
                        : InMatchSettingsTabCatalog.ControlTrack;
                }
                if (visuals.Labels != null && i < visuals.Labels.Length && visuals.Labels[i] != null)
                {
                    visuals.Labels[i].color = isSelected
                        ? InMatchSettingsTabCatalog.InkNavy
                        : InMatchSettingsTabCatalog.SlateMuted;
                }
            }
        }

        public static void RefreshToggle(bool isOn, UnityEngine.UI.Toggle toggle,
            SettingsShape track, RectTransform knob)
        {
            toggle.SetIsOnWithoutNotify(isOn);
            if (track != null)
                track.color = isOn ? InMatchSettingsTabCatalog.SignalYellow : InMatchSettingsTabCatalog.ControlTrack;
            if (knob != null && track != null)
            {
                float inset = knob.rect.height * 0.5f + TOGGLE_KNOB_MARGIN;
                float targetX = isOn ? track.rectTransform.rect.width - inset : inset;
                knob.anchoredPosition = new Vector2(targetX, -track.rectTransform.rect.height * 0.5f);
            }
        }

        public static void RefreshValueLabel(SettingDefinition def, GameSettingsData draft,
            UnityEngine.UI.Text valueText, bool isCapturing)
        {
            if (valueText == null) return;
            if (def.kind == SettingKind.Key)
            {
                valueText.text = isCapturing ? ClientContentEvents.Labels.CapturePrompt : def.Format(draft);
                return;
            }
            if (def.kind == SettingKind.Slider)
            {
                float val = Convert.ToSingle(def.Get(draft));
                string num = val.ToString(def.step < 1f ? "0.00" : "0", CultureInfo.InvariantCulture);
                valueText.text = def.unit.Length > 0 ? string.Concat(num, def.unit) : num;
                valueText.color = InMatchSettingsTabCatalog.InkNavy;
                return;
            }
            if (def.kind != SettingKind.Toggle)
            {
                valueText.text = def.Format(draft);
                return;
            }
            bool isOn = (bool)def.Get(draft);
            valueText.text = isOn ? ClientContentEvents.Labels.ToggleOn : ClientContentEvents.Labels.ToggleOff;
            valueText.color = InMatchSettingsTabCatalog.InkNavy;
        }

        public static void RefreshDropdown(string settingId, SettingDefinition def, GameSettingsData draft,
            SettingsDropdown dropdown)
        {
            if (dropdown == null) return;
            int foundIndex = settingId == RESOLUTION_ID
                ? FindResolutionIndex(dropdown.options, draft.resolution)
                : Convert.ToInt32(def.Get(draft));
            if (foundIndex < 0 && settingId == RESOLUTION_ID)
            {
                dropdown.options.Add(new UnityEngine.UI.Dropdown.OptionData(draft.resolution));
                foundIndex = dropdown.options.Count - 1;
            }
            dropdown.SetValueWithoutNotify(Mathf.Max(0, foundIndex));
            dropdown.RefreshShownValue();
        }

        public static void RefreshKeycap(SettingsShape keyBackground, UnityEngine.UI.Text valueText, bool isCapturing)
        {
            if (keyBackground != null)
            {
                keyBackground.color = isCapturing
                    ? InMatchSettingsTabCatalog.SignalYellow
                    : InMatchSettingsTabCatalog.ControlBoxWhite;
            }
            if (valueText != null)
                valueText.color = InMatchSettingsTabCatalog.InkNavy;
        }

        private static int ResolveActiveChoiceIndex(string settingId, SettingDefinition def, GameSettingsData draft)
        {
            if (def.kind == SettingKind.Toggle)
                return (bool)def.Get(draft) ? 0 : 1;
            if (settingId == FPS_CAP_ID)
                return Array.IndexOf(FpsCapOptions, draft.fpsCap);
            return Convert.ToInt32(def.Get(draft));
        }

        private static int FindResolutionIndex(List<UnityEngine.UI.Dropdown.OptionData> options, string resText)
        {
            for (int i = 0; i < options.Count; i++)
                if (options[i].text == resText) return i;
            return -1;
        }
    }
}
