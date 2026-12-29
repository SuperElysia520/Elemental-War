using System;
using FPS.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using Button = UnityEngine.UI.Button;

namespace FPS.Training
{
    /// <summary>靶场快捷换枪与配件面板按钮动作分类枚举。</summary>
    public enum TrainingArmoryActionKind : byte
    {
        SelectPrimaryWeapon = 0,
        SelectSight = 1,
        SelectMuzzle = 2,
        SelectUnderbarrel = 3,
        SelectPreset = 4,
        EquipSlot = 5,
        ResetToSaved = 6,
        ClosePanel = 7
    }

    /// <summary>靶场整备面板单次点击意图只读载荷（Data 层值类型）。</summary>
    public readonly struct TrainingArmoryChoice
    {
        public TrainingArmoryActionKind Kind { get; }
        public byte WeaponSlot { get; }
        public byte OptionId { get; }

        /// <summary>按钮在点击时创建只读选择数据，供整备台转发。</summary>
        public TrainingArmoryChoice(TrainingArmoryActionKind kind, byte weaponSlot, byte optionId)
        {
            Kind = kind;
            WeaponSlot = weaponSlot;
            OptionId = optionId;
        }
    }

    /// <summary>整备台预制体共享的选中、未选中与手持样式，控制切换装备时会变化的属性。</summary>
    [Serializable]
    internal sealed class TrainingArmoryStyle
    {
        [SerializeField] private Color _selectedPreset = PvpDarkGlassTheme.TextDarkInk;
        [SerializeField] private Color _normalPreset = Color.white;
        [SerializeField] private Color _selectedAttachment = PvpDarkGlassTheme.AccentCyan;
        [SerializeField] private Color _normalAttachment = new Color32(197, 213, 232, 255);
        [SerializeField] private Color _selectedWeapon = Color.white;
        [SerializeField] private Color _normalWeapon = new Color32(219, 229, 245, 255);
        [SerializeField] private Color _heldState = PvpDarkGlassTheme.AccentCyan;
        [SerializeField] private Color _stowedState = PvpDarkGlassTheme.TextSecondary;
        [SerializeField] private float _selectedSize = 31f;
        [SerializeField] private float _normalSize = 26f;
        [SerializeField] private float _equippedY = -45f;
        [SerializeField] private float _unequippedY = -59f;
        [SerializeField] private string _heldText = "手持中";

        internal Color GetPresetColor(bool isSelected) => isSelected ? _selectedPreset : _normalPreset;
        internal Color GetAttachmentColor(bool isSelected) => isSelected ? _selectedAttachment : _normalAttachment;
        internal Color GetWeaponColor(bool isSelected) => isSelected ? _selectedWeapon : _normalWeapon;
        internal Color GetStateColor(bool isSelected) => isSelected ? _heldState : _stowedState;
        internal float GetWeaponSize(bool isSelected) => isSelected ? _selectedSize : _normalSize;
        internal float GetWeaponY(bool isEquipped) => isEquipped ? _equippedY : _unequippedY;
        internal string HeldText => _heldText;
    }

    [DisallowMultipleComponent]
    public sealed class TrainingArmoryChoiceButtonView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private GameObject _selected;
        [SerializeField] private TMP_Text _weaponState;
        [SerializeField] private TrainingArmoryActionKind _actionKind;
        [SerializeField] private byte _weaponSlot;
        [SerializeField] private byte _optionId;

        private UnityAction _onClick;

        public event Action<TrainingArmoryChoice> ChoiceClicked;
        public TrainingArmoryActionKind ActionKind => _actionKind;
        public byte WeaponSlot => _weaponSlot;
        public byte OptionId => _optionId;

        private string _heldLabel;

        private void Awake()
        {
            _heldLabel = ClientContentEvents.Labels.Held;
            if (_button == null || _label == null)
            {
                Debug.LogError($"[{name}] 整备台选项缺少 _button 或 _label 引用。", this);
                enabled = false;
                return;
            }
            _onClick = HandleButtonClicked;
        }

        private void OnEnable() => _button.onClick.AddListener(_onClick);
        private void OnDisable() => _button.onClick.RemoveListener(_onClick);

        internal void Refresh(PvpLoadoutData data, byte activeSlot, TrainingArmoryStyle style)
        {
            if (_selected == null) return; // 返回与恢复是一次性操作。
            bool isEquipped = _actionKind != TrainingArmoryActionKind.SelectPrimaryWeapon ||
                            WeaponLoadoutRules.WeaponIdForSlot(data, 0) == _optionId;
            bool isSelected = _actionKind switch
            {
                TrainingArmoryActionKind.SelectPreset => WeaponLoadoutRules.ActivePreset(data) == _optionId,
                TrainingArmoryActionKind.SelectSight => WeaponLoadoutRules.SightForSlot(data, _weaponSlot) == _optionId,
                TrainingArmoryActionKind.SelectMuzzle => WeaponLoadoutRules.MuzzleForSlot(data, _weaponSlot) == _optionId,
                TrainingArmoryActionKind.SelectUnderbarrel => WeaponLoadoutRules.UnderbarrelForSlot(data, _weaponSlot) == _optionId,
                _ => isEquipped && activeSlot == _weaponSlot
            };
            _selected.SetActive(isSelected);
            if (_weaponState != null)
                RefreshWeapon(data, style, isSelected, isEquipped);
            else if (_actionKind == TrainingArmoryActionKind.SelectPreset)
                _label.color = style.GetPresetColor(isSelected);
            else if (_actionKind != TrainingArmoryActionKind.EquipSlot)
                _label.color = style.GetAttachmentColor(isSelected);
        }

        private void RefreshWeapon(PvpLoadoutData data, TrainingArmoryStyle style, bool isSelected, bool isEquipped)
        {
            _label.fontSize = style.GetWeaponSize(isSelected);
            _label.color = style.GetWeaponColor(isSelected);
            Vector2 position = _label.rectTransform.anchoredPosition;
            _label.rectTransform.anchoredPosition = new Vector2(position.x, style.GetWeaponY(isEquipped));
            _weaponState.gameObject.SetActive(isEquipped);
            _weaponState.color = style.GetStateColor(isSelected);
            _weaponState.text = isSelected
                ? (style.HeldText == "手持中" ? _heldLabel : style.HeldText)
                : WeaponLoadoutRules.SightShortNames[WeaponLoadoutRules.SightForSlot(data, _weaponSlot)];
        }

        private void HandleButtonClicked()
        {
            GameSettingsService.PlayUiClick();
            ChoiceClicked?.Invoke(new TrainingArmoryChoice(_actionKind, _weaponSlot, _optionId));
        }
    }
}
