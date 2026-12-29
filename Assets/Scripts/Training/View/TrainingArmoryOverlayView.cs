using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Training
{
    /// <summary>训练靶场深色毛玻璃快捷换枪与配件面板视图（View 层）：支持即时试枪与配件组合，不覆盖大厅云端存档。</summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class TrainingArmoryOverlayView : MonoBehaviour
    {
        private const int WEAPON_SLOT_COUNT = 2;

        [SerializeField] private GameObject _panelRoot;
        [SerializeField] private GameObject[] _attachmentRows = Array.Empty<GameObject>();
        [SerializeField] private TrainingArmoryChoiceButtonView[] _choiceButtons = Array.Empty<TrainingArmoryChoiceButtonView>();

        [Header("整备台布局与选中样式")]
        [SerializeField] private Vector2 _referenceSize = new Vector2(1920f, 1080f);
        [SerializeField] private TrainingArmoryStyle _style = new TrainingArmoryStyle();

        public event Action<TrainingArmoryChoice> ChoiceRequested;

        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        private void Awake()
        {
            bool hasRows = _attachmentRows.Length == WEAPON_SLOT_COUNT && _attachmentRows[0] != null && _attachmentRows[1] != null;
            bool hasButtons = _choiceButtons.Length > 0 && !Array.Exists(_choiceButtons, item => item == null);
            if (_panelRoot == null || !hasRows || !hasButtons)
            {
                Debug.LogError($"[{name}] 整备台缺少 _panelRoot、_attachmentRows 或 _choiceButtons 引用。", this);
                enabled = false;
                return;
            }
            _panelRoot.SetActive(false);
        }

        private void OnEnable()
        {
            foreach (var button in _choiceButtons)
                button.ChoiceClicked += HandleChoiceClicked;
        }

        private void OnDisable()
        {
            foreach (var button in _choiceButtons)
                button.ChoiceClicked -= HandleChoiceClicked;
            if (IsOpen) CloseArmory(false);
        }

        private void Update()
        {
            if (!IsOpen || InMatchOverlayRegistry.IsInviteOpen || InMatchOverlayRegistry.IsEscapeConsumedThisFrame) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                InMatchOverlayRegistry.ConsumeEscapeForCurrentFrame();
                CloseArmory(true);
            }
        }

        /// <summary>切换靶场快捷换枪面板展开或收起状态，并同步鼠标锁定与操控阻断状态，由快捷键 [H]/[F1] 调用。</summary>
        public void ToggleArmory(PvpLoadoutData activeLoadout, byte activeSlot)
        {
            if (IsOpen)
            {
                CloseArmory(true);
                return;
            }
            if (InMatchOverlayRegistry.IsOverlayOpen) return;
            OpenArmory(activeLoadout, activeSlot);
        }

        /// <summary>快捷键请求打开整备台时展开面板、解锁鼠标并刷新当前配装。</summary>
        public void OpenArmory(PvpLoadoutData activeLoadout, byte activeSlot)
        {
            OnRectTransformDimensionsChange();
            _panelRoot.SetActive(true);
            InMatchOverlayRegistry.SetChatInputOpen(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            RefreshSelectionState(activeLoadout, activeSlot);
        }

        /// <summary>返回、切换菜单或退出靶场时收起面板，按调用方要求恢复战斗光标。</summary>
        public void CloseArmory(bool restoreCombatCursor)
        {
            if (_panelRoot != null && _panelRoot.activeSelf)
                _panelRoot.SetActive(false);
            InMatchOverlayRegistry.SetChatInputOpen(false);
            if (restoreCombatCursor && !InMatchOverlayRegistry.IsOverlayOpen)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        /// <summary>打开整备台或组合根应用配装后，切换可见配件行并同步选中样式。</summary>
        public void RefreshSelectionState(PvpLoadoutData loadout, byte activeSlot)
        {
            for (int i = 0; i < _attachmentRows.Length; i++)
                _attachmentRows[i].SetActive(i == activeSlot);
            foreach (TrainingArmoryChoiceButtonView item in _choiceButtons)
                item.Refresh(loadout, activeSlot, _style);
        }

        // 只缩放整备台，保留同画布统计卡的尺寸。
        private void OnRectTransformDimensionsChange()
        {
            if (_panelRoot == null) return;
            Vector2 size = ((RectTransform)transform).rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            float scale = Mathf.Min(size.x / _referenceSize.x, size.y / _referenceSize.y);
            RectTransform panel = (RectTransform)_panelRoot.transform;
            panel.localScale = Vector3.one * scale;
            panel.sizeDelta = size / scale - size;
        }

        private void HandleChoiceClicked(TrainingArmoryChoice choice)
        {
            if (choice.Kind == TrainingArmoryActionKind.ClosePanel)
            {
                CloseArmory(true);
                return;
            }
            ChoiceRequested?.Invoke(choice);
        }
    }
}
