using System;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内设置左侧深藏青竖轨单项页签按钮视图（View层）：驱动扁平信号黄编号方块与标题态切换。</summary>
    [DisallowMultipleComponent]
    public sealed class InMatchTabButtonView : MonoBehaviour
    {
        [SerializeField] private int _tabIndex;
        [SerializeField] private UnityEngine.UI.Button _button;
        [SerializeField] private SettingsShape _backgroundShape;
        [SerializeField] private SettingsShape _indexBoxShape;
        [SerializeField] private SettingsShape _activeEdgeShape;
        [SerializeField] private UnityEngine.UI.Text _indexText;
        [SerializeField] private UnityEngine.UI.Text _titleText;
        [SerializeField] private UnityEngine.UI.Text _englishText;

        public event Action<int> TabClicked;

        public int TabIndex => _tabIndex;
        public UnityEngine.UI.Button ButtonComponent => _button;

        private void Awake()
        {
            if (_button == null || _titleText == null)
                Debug.LogError("[InMatchSettings] InMatchTabButtonView 缺少必要序列化引用: " + name, this);
        }

        private void OnEnable()
        {
            if (_button != null)
                _button.onClick.AddListener(HandleButtonClicked);
        }

        private void OnDisable()
        {
            if (_button != null)
                _button.onClick.RemoveListener(HandleButtonClicked);
        }

        /// <summary>刷新页签按钮的编号方块底色、行底色与文字颜色，由主视图切换分类时调用。</summary>
        public void SetSelectedState(bool isSelected)
        {
            ApplyShapeColors(isSelected);
            ApplyLabelColors(isSelected);
        }

        private void ApplyShapeColors(bool isSelected)
        {
            if (_backgroundShape != null)
                _backgroundShape.color = isSelected ? InMatchSettingsTabCatalog.SpineRowActive : Color.clear;
            if (_indexBoxShape != null)
                _indexBoxShape.color = isSelected ? InMatchSettingsTabCatalog.SignalYellow : InMatchSettingsTabCatalog.SpineIndexIdle;
            if (_activeEdgeShape != null)
                _activeEdgeShape.color = isSelected ? InMatchSettingsTabCatalog.SignalYellow : Color.clear;
        }

        private void ApplyLabelColors(bool isSelected)
        {
            if (_indexText != null)
                _indexText.color = isSelected ? InMatchSettingsTabCatalog.InkNavy : InMatchSettingsTabCatalog.SpineTextIdle;
            if (_titleText != null)
                _titleText.color = isSelected ? InMatchSettingsTabCatalog.SignalYellow : InMatchSettingsTabCatalog.SpineTextIdle;
            if (_englishText != null)
                _englishText.color = isSelected ? Color.white : InMatchSettingsTabCatalog.SpineTextIdle;
        }

        private void HandleButtonClicked()
        {
            TabClicked?.Invoke(_tabIndex);
        }
    }
}
