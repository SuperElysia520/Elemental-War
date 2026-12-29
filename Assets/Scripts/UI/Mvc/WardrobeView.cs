using System;
using FPS.Resource;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>大厅服装衣柜视图：渲染八大部位穿搭卡片、配色抽屉与全身/第一人称预览切换。</summary>
    public sealed class WardrobeView : LobbyPageView
    {
        [Serializable]
        public struct Card
        {
            public Button button;
            public RawImage icon;
            public TMP_Text name, badge;
            public Image border;
        }

        [Serializable]
        public struct ItemImages { public Texture2D[] items; }

        public static readonly Color Ink = new Color32(21, 46, 88, 255);
        public static readonly Color Blue = new Color32(31, 103, 210, 255);
        public static readonly Color Paper = new Color32(241, 247, 255, 255);
        public static readonly Color Yellow = new Color32(255, 220, 60, 255);

        public Button[] slots, colors;
        public Card[] cards;
        public ItemImages[] thumbnails;
        public Texture2D paletteAtlas;
        public TMP_Text heading, selectedName, inner, outer, detailTitle, feedback, removeText, dragHint;
        public RawImage innerIcon, outerIcon;
        public Button save, undo, detail, closeDetail, remove, fullBody, firstPerson;
        public GameObject details;
        public WardrobePreview preview;

        public ClothingSlot SelectedSlot { get; private set; } = ClothingSlot.Jacket;
        public event Action<CharacterAppearanceData> Changed;
        public event Action UndoRequested;

        private Transform[] _slotMarkers;
        private TMP_Text[] _slotLabels, _colorLabels;
        private RawImage[] _colorSwatches;
        private GameObject[] _cardBadgeRoots;
        private Image[] _cardBadgeBackgrounds;
        private TMP_Text _fullBodyLabel, _firstPersonLabel;
        private UnityAction[] _slotListeners, _cardListeners, _colorListeners;
        private CharacterAppearanceData _current, _saved;
        private bool _editable, _listenersRegistered;

        protected override void Awake()
        {
            base.Awake();
            CacheChildNodes();
            _slotListeners = new UnityAction[slots.Length];
            for (int i = 0; i < slots.Length; i++) { var slot = (ClothingSlot)i; _slotListeners[i] = () => SelectSlot(slot); }
            _cardListeners = new UnityAction[cards.Length];
            for (int i = 0; i < cards.Length; i++) { int index = i; _cardListeners[i] = () => Pick(index + (WardrobeItems.Optional(SelectedSlot) ? 1 : 0)); }
            _colorListeners = new UnityAction[colors.Length];
            for (int i = 0; i < colors.Length; i++) { int index = i; _colorListeners[i] = () => Recolor(index); }
        }

        private void CacheChildNodes()
        {
            _slotMarkers = new Transform[slots.Length];
            _slotLabels = new TMP_Text[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                _slotMarkers[i] = slots[i].transform.Find("Selected");
                _slotLabels[i] = slots[i].GetComponentInChildren<TMP_Text>(true);
            }
            _cardBadgeRoots = new GameObject[cards.Length];
            _cardBadgeBackgrounds = new Image[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i].badge == null || cards[i].badge.transform.parent == null) continue;
                Transform badgeParent = cards[i].badge.transform.parent;
                _cardBadgeRoots[i] = badgeParent.gameObject;
                badgeParent.TryGetComponent(out _cardBadgeBackgrounds[i]);
            }
            _colorLabels = new TMP_Text[colors.Length];
            _colorSwatches = new RawImage[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                if (colors[i] == null) continue;
                _colorLabels[i] = colors[i].GetComponentInChildren<TMP_Text>(true);
                _colorSwatches[i] = colors[i].GetComponentInChildren<RawImage>(true);
            }
            if (fullBody != null) _fullBodyLabel = fullBody.GetComponentInChildren<TMP_Text>(true);
            if (firstPerson != null) _firstPersonLabel = firstPerson.GetComponentInChildren<TMP_Text>(true);
        }

        private void OnEnable()
        {
            _rules = ClientContentEvents.GetRules();
            ColorUtility.TryParseHtmlString(ClientContentEvents.Labels.SelectedColor, out _selectedColor);
            LoadImages();
            RegisterListeners();
            SelectedSlot = ClothingSlot.Jacket;
            if (details != null) details.SetActive(false);
        }

        private FPS.Contracts.ILobbyPresentation _rules;
        private PanelAssets _assets;
        private bool _hasDraft;

        private async void LoadImages()
        {
            var assets = _assets = new PanelAssets();
            try
            {
                for (int slot = 0; slot < thumbnails.Length; slot++)
                {
                    var part = (ClothingSlot)slot;
                    var items = thumbnails[slot].items;
                    for (int i = WardrobeItems.Optional(part) ? 1 : 0; i < items.Length; i++)
                    {
                        var texture = await assets.LoadAsync<Texture2D>(PanelCatalog.Clothing(part.ToString(), i));
                        if (assets.Closed) return;
                        items[i] = texture;
                    }
                }
                var palette = await assets.LoadAsync<Texture2D>(PanelCatalog.PALETTE);
                if (assets.Closed) return;
                paletteAtlas = palette;
                if (_hasDraft) Paint();
            }
            catch (ObjectDisposedException) when (assets.Closed) { return; }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                if (!assets.Closed && feedback != null) feedback.text = ClientContentEvents.Labels.ImageFailure;
            }
        }

        private void OnDisable()
        {
            UnregisterListeners();
            _hasDraft = false;
            foreach (var group in thumbnails) Array.Clear(group.items, 0, group.items.Length);
            foreach (var card in cards) card.icon.texture = null;
            foreach (var swatch in _colorSwatches) if (swatch != null) swatch.texture = null;
            innerIcon.texture = outerIcon.texture = paletteAtlas = null;
            _assets.Dispose();
        }

        private void RegisterListeners()
        {
            if (_listenersRegistered) return;
            _listenersRegistered = true;
            for (int i = 0; i < slots.Length && i < _slotListeners.Length; i++) if (slots[i] != null) slots[i].onClick.AddListener(_slotListeners[i]);
            for (int i = 0; i < cards.Length && i < _cardListeners.Length; i++) if (cards[i].button != null) cards[i].button.onClick.AddListener(_cardListeners[i]);
            for (int i = 0; i < colors.Length && i < _colorListeners.Length; i++) if (colors[i] != null) colors[i].onClick.AddListener(_colorListeners[i]);
            if (detail != null) detail.onClick.AddListener(HandleOpenDetails);
            if (closeDetail != null) closeDetail.onClick.AddListener(HandleCloseDetails);
            if (remove != null) remove.onClick.AddListener(HandleRemoveItem);
            if (undo != null) undo.onClick.AddListener(HandleUndoClicked);
            if (fullBody != null) fullBody.onClick.AddListener(HandleFullBodyMode);
            if (firstPerson != null) firstPerson.onClick.AddListener(HandleFirstPersonMode);
        }

        private void UnregisterListeners()
        {
            if (!_listenersRegistered) return;
            _listenersRegistered = false;
            for (int i = 0; i < slots.Length && i < _slotListeners.Length; i++) if (slots[i] != null) slots[i].onClick.RemoveListener(_slotListeners[i]);
            for (int i = 0; i < cards.Length && i < _cardListeners.Length; i++) if (cards[i].button != null) cards[i].button.onClick.RemoveListener(_cardListeners[i]);
            for (int i = 0; i < colors.Length && i < _colorListeners.Length; i++) if (colors[i] != null) colors[i].onClick.RemoveListener(_colorListeners[i]);
            if (detail != null) detail.onClick.RemoveListener(HandleOpenDetails);
            if (closeDetail != null) closeDetail.onClick.RemoveListener(HandleCloseDetails);
            if (remove != null) remove.onClick.RemoveListener(HandleRemoveItem);
            if (undo != null) undo.onClick.RemoveListener(HandleUndoClicked);
            if (fullBody != null) fullBody.onClick.RemoveListener(HandleFullBodyMode);
            if (firstPerson != null) firstPerson.onClick.RemoveListener(HandleFirstPersonMode);
        }

        private void HandleOpenDetails() { details.SetActive(true); Paint(); }
        private void HandleCloseDetails() => details.SetActive(false);
        private void HandleRemoveItem() => Pick(0);
        private void HandleUndoClicked() => UndoRequested?.Invoke();
        private void HandleFullBodyMode() => Mode(false);
        private void HandleFirstPersonMode() => Mode(true);

        /// <summary>若配色详情抽屉已展开则将其收起，供大厅返回键链优先消费调用。</summary>
        public bool CloseDetails()
        {
            if (!details.activeSelf) return false;
            details.SetActive(false);
            return true;
        }

        /// <summary>绑定角色换装站并将当前编辑草稿渲染至衣柜界面与 3D 预览，由大厅控制器调用。</summary>
        public void RenderDraft(CustomizationModel draft, PlayerProfileData profile, GameObject station, string message, bool allow, bool blocked)
        {
            _hasDraft = true;
            _current = draft.Appearance;
            _saved = profile != null ? profile.appearance : CharacterAppearanceData.Default;
            _editable = allow && !blocked;
            SetInputEnabled(!blocked);
            feedback.text = message;
            save.interactable = _editable && (_rules?.ShowDraftActions(_editable, draft.IsDirty) ?? draft.IsDirty);
            undo.interactable = _editable && (_rules?.ShowDraftActions(_editable, draft.IsDirty) ?? draft.IsDirty);
            preview.Bind(station);
            preview.Apply(_current);
            Paint();
        }

        /// <summary>切换当前选中的服装部位分类并刷新列表，由部位按钮或外部测试调用。</summary>
        public void SelectSlot(ClothingSlot value) { SelectedSlot = value; details.SetActive(false); Paint(); }

        /// <summary>切换全身或第一人称手部预览视角，由视角切换按钮调用。</summary>
        public void Mode(bool first) { preview.SetMode(first); Paint(); }

        /// <summary>在当前部位选择指定单品编号并广播草稿变更，由单品卡片或卸下按钮调用。</summary>
        public void Pick(int item)
        {
            if (!_editable || item == WardrobeItems.Item(_current, SelectedSlot)) return;
            int color = item == WardrobeItems.Item(_saved, SelectedSlot) ? WardrobeItems.ColorId(_saved, SelectedSlot) : 0;
            CharacterAppearanceData updated = WardrobeItems.Select(_current, SelectedSlot, item, color);
            if (!updated.Equals(_current)) Changed?.Invoke(updated);
        }

        private void Recolor(int value)
        {
            if (!_editable) return;
            Changed?.Invoke(WardrobeItems.Select(_current, SelectedSlot, WardrobeItems.Item(_current, SelectedSlot), value));
        }

        private void Paint()
        {
            int slot = (int)SelectedSlot, selected = WardrobeItems.Item(_current, SelectedSlot);
            int equipped = WardrobeItems.Item(_saved, SelectedSlot), color = WardrobeItems.ColorId(_current, SelectedSlot);
            string[] names = WardrobeItems.Names[slot];
            heading.text = Category(slot);
            for (int i = 0; i < slots.Length; i++)
            {
                if (_slotLabels[i] != null) _slotLabels[i].text = Category(i);
                HighlightButton(slots[i], _slotLabels[i], i == slot, Paper, Ink, new Color32(25, 62, 136, 255), Color.white);
                if (_slotMarkers[i] != null) _slotMarkers[i].gameObject.SetActive(i == slot);
            }
            PaintCards(slot, selected, equipped, color, names);
            PaintLayerSummaryAndDetails(slot, selected, color, names);
            HighlightButton(fullBody, _fullBodyLabel, !preview.FirstPerson, Blue, Color.white, Paper, Ink);
            HighlightButton(firstPerson, _firstPersonLabel, preview.FirstPerson, Blue, Color.white, Paper, Ink);
            dragHint.text = preview.FirstPerson ? "拖动查看" : "拖动旋转";
        }

        private void PaintCards(int slot, int selected, int equipped, int color, string[] names)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int id = i + (WardrobeItems.Optional(SelectedSlot) ? 1 : 0);
                Card card = cards[i];
                card.button.gameObject.SetActive(id < names.Length);
                if (id >= names.Length) continue;
                card.name.text = Label(slot, id);
                card.icon.texture = thumbnails[slot].items[id];
                card.icon.uvRect = new Rect(0f, 0f, 1f, 1f);
                if (id == selected && color != 0) UseSample(card.icon, SelectedSlot, id, color);
                card.icon.gameObject.SetActive(card.icon.texture != null);
                card.border.color = id == selected ? Blue : new Color32(195, 213, 238, 255);
                bool trying = id == selected && (id != equipped || color != WardrobeItems.ColorId(_saved, SelectedSlot));
                card.badge.text = _rules?.ClothingBadge(trying, id == equipped) ?? (trying ? "试穿中" : id == equipped ? "已穿戴" : string.Empty);
                if (_cardBadgeRoots[i] != null) _cardBadgeRoots[i].SetActive(card.badge.text.Length > 0);
                if (_cardBadgeBackgrounds[i] != null) _cardBadgeBackgrounds[i].color = trying ? Blue : new Color32(83, 104, 137, 255);
                card.button.interactable = _editable;
            }
        }

        private void PaintLayerSummaryAndDetails(int slot, int selected, int color, string[] names)
        {
            selectedName.text = WardrobeItems.Optional(SelectedSlot) && selected == 0 ? (_rules?.EmptyLayer(false) ?? "未穿戴") : Label(slot, selected);
            innerIcon.texture = thumbnails[(int)ClothingSlot.Top].items[WardrobeItems.Item(_current, ClothingSlot.Top)];
            outerIcon.texture = thumbnails[(int)ClothingSlot.Jacket].items[WardrobeItems.Item(_current, ClothingSlot.Jacket)];
            ShowLayerColor(innerIcon, ClothingSlot.Top);
            ShowLayerColor(outerIcon, ClothingSlot.Jacket);
            outerIcon.gameObject.SetActive(outerIcon.texture != null);
            inner.text = ItemName(ClothingSlot.Top);
            outer.text = WardrobeItems.Item(_current, ClothingSlot.Jacket) == 0 ? (_rules?.EmptyLayer(true) ?? "无外套") : ItemName(ClothingSlot.Jacket);
            bool empty = WardrobeItems.Optional(SelectedSlot) && selected == 0;
            remove.gameObject.SetActive(WardrobeItems.Optional(SelectedSlot) && !empty);
            removeText.text = Label(slot, 0);
            remove.interactable = _editable;
            detail.interactable = !empty;
            if (empty) details.SetActive(false);
            detailTitle.text = _rules?.PaletteTitle(Label(slot, selected)) ?? names[selected] + "  /  配色";
            int palette = slot == 0 ? 4 : 5;
            if (_rules != null) palette = Mathf.Clamp(_rules.PaletteSize(slot), 1, palette);
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i].gameObject.SetActive(i < palette);
                colors[i].interactable = _editable;
                if (empty || !details.activeSelf) continue;
                if (_colorLabels[i] != null) _colorLabels[i].text = _rules?.Dye(i, i == color) ?? (i == color ? "已选择" : "配色 " + (i + 1));
                colors[i].image.color = i == color ? _selectedColor : Paper;
                if (_colorSwatches[i] != null) UseSample(_colorSwatches[i], SelectedSlot, selected, i);
            }
        }

        private void ShowLayerColor(RawImage icon, ClothingSlot slot)
        {
            int dye = WardrobeItems.ColorId(_current, slot);
            icon.uvRect = new Rect(0f, 0f, 1f, 1f);
            if (icon.texture != null && dye != 0) UseSample(icon, slot, WardrobeItems.Item(_current, slot), dye);
        }

        private void UseSample(RawImage image, ClothingSlot slot, int item, int dye)
        {
            int rows = WardrobeItems.PaletteRow(ClothingSlot.Accessory, 1) + 1;
            image.texture = paletteAtlas;
            image.uvRect = new Rect(dye / 5f, (float)WardrobeItems.PaletteRow(slot, item) / rows, 0.2f, 1f / rows);
        }

        private Color _selectedColor = new Color32(188, 213, 255, 255);
        private string Category(int slot) => _rules?.Category(slot, WardrobeItems.Slots[slot]) ?? WardrobeItems.Slots[slot];
        private string Label(int slot, int id) => _rules?.Item(slot, id, WardrobeItems.Names[slot][id]) ?? WardrobeItems.Names[slot][id];
        private string ItemName(ClothingSlot slot) => Label((int)slot, WardrobeItems.Item(_current, slot));

        private static void HighlightButton(Button button, TMP_Text label, bool on, Color active, Color text, Color idle, Color inactiveText)
        {
            if (button != null) button.image.color = on ? active : idle;
            if (label != null) label.color = on ? text : inactiveText;
        }
    }
}
