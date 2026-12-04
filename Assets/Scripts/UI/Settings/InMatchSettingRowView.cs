using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内设置单条控件行视图（View层）：驱动扁平方块分段键（含开启/关闭二选一）、矩形滑条、下拉框与按键框。</summary>
    [DisallowMultipleComponent]
    public sealed class InMatchSettingRowView : MonoBehaviour
    {
        [SerializeField] private string _settingId;
        [SerializeField] private UnityEngine.UI.Button[] _choiceButtons = Array.Empty<UnityEngine.UI.Button>();
        [SerializeField] private SettingsShape[] _choiceBackgrounds = Array.Empty<SettingsShape>();
        [SerializeField] private UnityEngine.UI.Text[] _choiceLabels = Array.Empty<UnityEngine.UI.Text>();
        [SerializeField] private UnityEngine.UI.Slider _slider;
        [SerializeField] private UnityEngine.UI.Toggle _toggle;
        [SerializeField] private SettingsShape _toggleTrack;
        [SerializeField] private RectTransform _toggleKnob;
        [SerializeField] private SettingsDropdown _dropdown;
        [SerializeField] private UnityEngine.UI.Button _keyButton;
        [SerializeField] private SettingsShape _keyBackground;
        [SerializeField] private UnityEngine.UI.Text _valueText;

        private SettingDefinition _definition;

        public event Action<string, object> ValueEdited;
        public event Action<string> KeyCaptureRequested;

        public string SettingId => _settingId;
        public SettingsDropdown DropdownComponent => _dropdown;

        private void Awake()
        {
            if (string.IsNullOrEmpty(_settingId))
            {
                Debug.LogError("[InMatchSettings] InMatchSettingRowView 缺少 _settingId: " + name, this);
                return;
            }
            _definition = SettingsSchema.Find(_settingId);
            PopulateDropdownOptionsIfNeeded();
        }

        private void OnEnable()
        {
            RegisterChoiceListeners(true);
            if (_slider != null) _slider.onValueChanged.AddListener(HandleSliderValueChanged);
            if (_toggle != null) _toggle.onValueChanged.AddListener(HandleToggleValueChanged);
            if (_dropdown != null) _dropdown.onValueChanged.AddListener(HandleDropdownValueChanged);
            if (_keyButton != null) _keyButton.onClick.AddListener(HandleKeyButtonClicked);
        }

        private void OnDisable()
        {
            RegisterChoiceListeners(false);
            if (_slider != null) _slider.onValueChanged.RemoveListener(HandleSliderValueChanged);
            if (_toggle != null) _toggle.onValueChanged.RemoveListener(HandleToggleValueChanged);
            if (_dropdown != null) _dropdown.onValueChanged.RemoveListener(HandleDropdownValueChanged);
            if (_keyButton != null) _keyButton.onClick.RemoveListener(HandleKeyButtonClicked);
        }

        /// <summary>将当前草稿数据渲染到本行控件状态，由局内设置主视图打开或数据变化时调用。</summary>
        public void RefreshRow(GameSettingsData draft, bool isCapturingThisKey)
        {
            if (_definition == null) _definition = SettingsSchema.Find(_settingId);
            if (_definition == null || draft == null) return;

            if (_choiceButtons != null && _choiceButtons.Length > 0)
            {
                var choiceGroup = new InMatchChoiceVisualGroup(_choiceBackgrounds, _choiceLabels);
                InMatchRowVisualUpdater.RefreshChoices(_settingId, _definition, draft, in choiceGroup);
            }
            if (_slider != null)
                _slider.SetValueWithoutNotify(Convert.ToSingle(_definition.Get(draft)));
            if (_toggle != null)
                InMatchRowVisualUpdater.RefreshToggle((bool)_definition.Get(draft), _toggle, _toggleTrack, _toggleKnob);
            InMatchRowVisualUpdater.RefreshValueLabel(_definition, draft, _valueText, isCapturingThisKey);
            InMatchRowVisualUpdater.RefreshDropdown(_settingId, _definition, draft, _dropdown);
            if (_keyButton != null)
                InMatchRowVisualUpdater.RefreshKeycap(_keyBackground, _valueText, isCapturingThisKey);
        }

        private void PopulateDropdownOptionsIfNeeded()
        {
            if (_dropdown == null || _definition == null) return;
            _dropdown.ClearOptions();
            string[] source = _settingId == InMatchRowVisualUpdater.RESOLUTION_ID
                ? SettingsSchema.Resolutions
                : _definition.options;
            if (source != null)
                _dropdown.AddOptions(new List<string>(source));
        }

        private void RegisterChoiceListeners(bool isSubscribing)
        {
            BindChoiceAt(0, HandleChoice0Clicked, isSubscribing);
            BindChoiceAt(1, HandleChoice1Clicked, isSubscribing);
            BindChoiceAt(2, HandleChoice2Clicked, isSubscribing);
            BindChoiceAt(3, HandleChoice3Clicked, isSubscribing);
            BindChoiceAt(4, HandleChoice4Clicked, isSubscribing);
        }

        private void BindChoiceAt(int index, UnityEngine.Events.UnityAction action, bool isSubscribing)
        {
            if (_choiceButtons == null || index >= _choiceButtons.Length || _choiceButtons[index] == null) return;
            if (isSubscribing) _choiceButtons[index].onClick.AddListener(action);
            else _choiceButtons[index].onClick.RemoveListener(action);
        }

        private void HandleChoice0Clicked() => EmitChoiceIndex(0);
        private void HandleChoice1Clicked() => EmitChoiceIndex(1);
        private void HandleChoice2Clicked() => EmitChoiceIndex(2);
        private void HandleChoice3Clicked() => EmitChoiceIndex(3);
        private void HandleChoice4Clicked() => EmitChoiceIndex(4);

        private void EmitChoiceIndex(int index)
        {
            if (_definition != null && _definition.kind == SettingKind.Toggle)
            {
                ValueEdited?.Invoke(_settingId, index == 0);
                return;
            }
            object resolved = _settingId == InMatchRowVisualUpdater.FPS_CAP_ID
                ? (object)InMatchRowVisualUpdater.FpsCapOptions[index]
                : index;
            ValueEdited?.Invoke(_settingId, resolved);
        }

        private void HandleSliderValueChanged(float rawValue)
        {
            if (_definition == null) return;
            float snapped = Mathf.Round(rawValue / _definition.step) * _definition.step;
            ValueEdited?.Invoke(_settingId, snapped);
        }

        private void HandleToggleValueChanged(bool isOn) => ValueEdited?.Invoke(_settingId, isOn);

        private void HandleDropdownValueChanged(int index)
        {
            if (_dropdown == null || index < 0 || index >= _dropdown.options.Count) return;
            object resolved = _settingId == InMatchRowVisualUpdater.RESOLUTION_ID
                ? (object)_dropdown.options[index].text
                : index;
            ValueEdited?.Invoke(_settingId, resolved);
        }

        private void HandleKeyButtonClicked() => KeyCaptureRequested?.Invoke(_settingId);
    }
}
