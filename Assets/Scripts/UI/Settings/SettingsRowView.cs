using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace FPS.Settings
{
    /// <summary>单条设置项控件行视图，按配置类型驱动分段按钮、滑条、开关、下拉框或改键按钮。</summary>
    public sealed class SettingsRowView : MonoBehaviour
    {
        private static readonly int[] FpsCapValues = { 60, 120, 144, 240, -1 };
        private static readonly Color Cyan = SettingsPalette.Gold;
        private static readonly Color Muted = SettingsPalette.White;
        private static readonly Color Dark = SettingsPalette.Navy;

        public string settingId;
        public UnityEngine.UI.Button[] choices = new UnityEngine.UI.Button[0];
        public SettingsShape[] choiceBackgrounds = new SettingsShape[0];
        public UnityEngine.UI.Text[] choiceLabels = new UnityEngine.UI.Text[0];
        public UnityEngine.UI.Slider slider;
        public UnityEngine.UI.Toggle toggle;
        public SettingsDropdown dropdown;
        public UnityEngine.UI.Button keyButton;
        public UnityEngine.UI.Text valueText;
        public RectTransform toggleKnob;
        public SettingsShape toggleTrack;

        private SettingsPanelView _owner;
        private SettingDefinition _definition;
        private SettingsShape _toggleKnobShape;
        private UnityAction[] _choiceListeners;
        private bool _listenersRegistered;

        /// <summary>绑定宿主设置面板并初始化一次性选项与回调缓存，由宿主面板在 Awake 时调用。</summary>
        public void Bind(SettingsPanelView panel)
        {
            UnregisterListeners();
            _owner = panel;
            _definition = SettingsSchema.Find(settingId);
            if (toggleKnob != null) toggleKnob.TryGetComponent(out _toggleKnobShape);

            _choiceListeners = new UnityAction[choices.Length];
            for (int i = 0; i < choices.Length; i++)
            {
                int choiceIndex = i;
                _choiceListeners[i] = () => SetChoice(choiceIndex);
            }

            if (dropdown != null && _definition != null)
            {
                dropdown.ClearOptions();
                string[] sourceOptions = settingId == "resolution" ? SettingsSchema.Resolutions : _definition.options;
                if (sourceOptions != null)
                    dropdown.AddOptions(new List<string>(sourceOptions));
            }

            if (isActiveAndEnabled)
                RegisterListeners();
        }

        private void OnEnable()
        {
            RegisterListeners();
        }

        private void OnDisable()
        {
            UnregisterListeners();
        }

        private void RegisterListeners()
        {
            if (_listenersRegistered || _owner == null) return;
            _listenersRegistered = true;
            if (_choiceListeners != null)
            {
                for (int i = 0; i < choices.Length && i < _choiceListeners.Length; i++)
                    if (choices[i] != null) choices[i].onClick.AddListener(_choiceListeners[i]);
            }
            if (slider != null) slider.onValueChanged.AddListener(HandleSliderChanged);
            if (toggle != null) toggle.onValueChanged.AddListener(HandleToggleChanged);
            if (dropdown != null) dropdown.onValueChanged.AddListener(HandleDropdownChanged);
            if (keyButton != null) keyButton.onClick.AddListener(HandleKeyClicked);
        }

        private void UnregisterListeners()
        {
            if (!_listenersRegistered) return;
            _listenersRegistered = false;
            if (_choiceListeners != null)
            {
                for (int i = 0; i < choices.Length && i < _choiceListeners.Length; i++)
                    if (choices[i] != null) choices[i].onClick.RemoveListener(_choiceListeners[i]);
            }
            if (slider != null) slider.onValueChanged.RemoveListener(HandleSliderChanged);
            if (toggle != null) toggle.onValueChanged.RemoveListener(HandleToggleChanged);
            if (dropdown != null) dropdown.onValueChanged.RemoveListener(HandleDropdownChanged);
            if (keyButton != null) keyButton.onClick.RemoveListener(HandleKeyClicked);
        }

        private void SetChoice(int index)
        {
            if (_owner == null) return;
            object value = settingId == "fpsCap" ? (object)FpsCapValues[index] : index;
            _owner.Change(settingId, value);
        }

        private void HandleSliderChanged(float rawValue)
        {
            if (_owner == null || _definition == null) return;
            float step = _definition.step;
            _owner.Change(settingId, Mathf.Round(rawValue / step) * step);
        }

        private void HandleToggleChanged(bool isOn) => _owner?.Change(settingId, isOn);

        private void HandleDropdownChanged(int optionIndex)
        {
            if (_owner == null || dropdown == null) return;
            object value = settingId == "resolution" ? (object)dropdown.options[optionIndex].text : optionIndex;
            _owner.Change(settingId, value);
        }

        private void HandleKeyClicked() => _owner?.StartCapture(settingId);

        /// <summary>按当前编辑草稿刷新本行视觉状态，由设置面板在打开或修改草稿后调用。</summary>
        public void Refresh(GameSettingsData data, bool capturing = false)
        {
            if (_definition == null) _definition = SettingsSchema.Find(settingId);
            if (_definition == null) return;
            RefreshChoices(data);
            if (slider != null) slider.SetValueWithoutNotify(Convert.ToSingle(_definition.Get(data)));
            RefreshToggleOrValueText(data, capturing);
            RefreshDropdown(data);
            if (keyButton != null)
            {
                keyButton.targetGraphic.color = capturing ? Cyan : SettingsPalette.Control;
                if (valueText != null) valueText.color = capturing ? Dark : SettingsPalette.White;
            }
        }

        private void RefreshChoices(GameSettingsData data)
        {
            if (choices.Length == 0) return;
            int selected = settingId == "fpsCap" ? Array.IndexOf(FpsCapValues, data.fpsCap) : Convert.ToInt32(_definition.Get(data));
            for (int i = 0; i < choices.Length; i++)
            {
                bool on = i == selected;
                choiceBackgrounds[i].color = on ? Cyan : new Color(0f, 0f, 0f, 0f);
                choiceLabels[i].color = on ? Dark : Muted;
            }
        }

        private void RefreshToggleOrValueText(GameSettingsData data, bool capturing)
        {
            if (toggle == null)
            {
                if (valueText != null) valueText.text = capturing ? "按下按键…" : _definition.Format(data);
                return;
            }
            bool on = (bool)_definition.Get(data);
            toggle.SetIsOnWithoutNotify(on);
            toggleTrack.color = on ? Cyan : SettingsPalette.Control;
            float inset = toggleKnob.rect.height * 0.5f + 5f;
            float targetX = on ? toggleTrack.rectTransform.rect.width - inset : inset;
            toggleKnob.anchoredPosition = new Vector2(targetX, -toggleTrack.rectTransform.rect.height * 0.5f);
            if (_toggleKnobShape == null && toggleKnob != null) toggleKnob.TryGetComponent(out _toggleKnobShape);
            if (_toggleKnobShape != null) _toggleKnobShape.color = SettingsPalette.White;
            if (valueText != null) { valueText.text = on ? "开启" : "关闭"; valueText.color = Muted; }
        }

        private void RefreshDropdown(GameSettingsData data)
        {
            if (dropdown == null) return;
            int index = settingId == "resolution" ? FindResolutionOptionIndex(data.resolution) : Convert.ToInt32(_definition.Get(data));
            if (index < 0 && settingId == "resolution")
            {
                dropdown.options.Add(new UnityEngine.UI.Dropdown.OptionData(data.resolution));
                index = dropdown.options.Count - 1;
            }
            dropdown.SetValueWithoutNotify(Mathf.Max(0, index));
            dropdown.RefreshShownValue();
        }

        private int FindResolutionOptionIndex(string resolutionText)
        {
            List<UnityEngine.UI.Dropdown.OptionData> options = dropdown.options;
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i].text == resolutionText) return i;
            }
            return -1;
        }
    }
}
