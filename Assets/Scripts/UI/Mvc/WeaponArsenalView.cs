using System;
using FPS.Resource;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>大厅军械库配装页面视图（View 层）：持有序列化控件并协调按钮绑定、子面板与图表渲染。</summary>
    public sealed class WeaponArsenalView : LobbyPageView
    {
        [Serializable]
        public struct ItemCard
        {
            public Button button;
            public RawImage icon;
            public TMP_Text title, badge;
            public Image border, badgeBackground;
        }

        [Serializable]
        public struct StatBar
        {
            public TMP_Text label, value;
            public Image fill;
        }

        public static readonly Color Ink = WardrobeView.Ink;
        public static readonly Color Blue = WardrobeView.Blue;
        public static readonly Color Paper = WardrobeView.Paper;
        public static readonly Color Yellow = WardrobeView.Yellow;

        public TMP_Text headerTitle, sectionHeading, feedback, dragHint;
        public Button[] presetButtons = new Button[3];
        public Button[] railButtons = new Button[6];
        public GameObject weaponSubPanel, attachmentSubPanel, ballisticsSubPanel;
        public ItemCard[] weaponCards = new ItemCard[2];
        public StatBar[] statBars = new StatBar[6];
        public TMP_Text fireModeTag, chamberTag;
        public Button openGunsmithButton, editPrimarySlotButton, editSidearmSlotButton;
        public ItemCard[] attachmentCards = new ItemCard[6];
        public TMP_Text modSummaryTitle, modPillA, modPillB, modPillC;
        public Image modPillBBg;
        public RawImage summaryPrimaryIcon, summarySidearmIcon, recoilGraphImage;
        public TMP_Text summaryPrimaryTitle, summaryPrimaryMods, summarySidearmTitle, summarySidearmMods;
        public TMP_Text hipSpreadStat, adsAccuracyStat, capacityStat, modeStat, velocityStat;
        public Button characterModeButton, benchModeButton, firstPersonModeButton, fpInspectButton, fpAdsButton;
        public GameObject fpSubBar, reticleInset, benchCalloutsRoot;
        public RawImage reticleImage;
        public TMP_Text reticleZoomText;
        public Button calloutOpticButton, calloutMuzzleButton, calloutUnderButton, undoButton, saveButton;
        public TMP_Text calloutOpticLabel, calloutMuzzleLabel, calloutUnderLabel;
        public RectTransform calloutOpticDot, calloutMuzzleDot, calloutUnderDot;
        public WeaponArsenalPreview preview;
        public Texture2D[] weaponThumbs = new Texture2D[3];
        public Texture2D[] sightThumbs = new Texture2D[6];
        public Texture2D[] muzzleThumbs = new Texture2D[2];
        public Texture2D[] underbarrelThumbs = new Texture2D[2];

        private readonly WeaponArsenalChartGenerator _charts = new WeaponArsenalChartGenerator();
        private readonly WeaponArsenalOverlayPainter _overlayPainter = new WeaponArsenalOverlayPainter();
        private readonly WeaponArsenalButtonBinder _buttonBinder = new WeaponArsenalButtonBinder();
        private PvpLoadoutData _current, _saved;
        private CharacterAppearanceData _appearance;
        private bool _editable;

        public WeaponArsenalTab SelectedTab { get; private set; } = WeaponArsenalTab.Primary;
        public byte EditingSlot { get; private set; }
        public event Action<PvpLoadoutData> Changed;
        public event Action UndoRequested;

        protected override void Awake()
        {
            base.Awake();
            _overlayPainter.CacheNodes(railButtons);
            _buttonBinder.Initialize(this);
        }

        private void OnEnable()
        {
            Rules = ClientContentEvents.GetRules();
            LoadImages();
            _buttonBinder.SetSubscribed(this, true);
            SelectedTab = WeaponArsenalTab.Primary;
            EditingSlot = 0;
        }

        internal FPS.Contracts.ILobbyPresentation Rules { get; private set; }
        private PanelAssets _assets;
        private bool _hasDraft;

        private async void LoadImages()
        {
            var assets = _assets = new PanelAssets();
            try
            {
                await LoadGroup("Weapon", weaponThumbs);
                await LoadGroup("Sight", sightThumbs);
                await LoadGroup("Muzzle", muzzleThumbs);
                await LoadGroup("Underbarrel", underbarrelThumbs);
                if (assets.Closed) return;

                async System.Threading.Tasks.Task LoadGroup(string group, Texture2D[] items)
                {
                    for (int i = 0; i < items.Length; i++)
                    {
                        var texture = await assets.LoadAsync<Texture2D>(PanelCatalog.Arsenal(group, i));
                        if (assets.Closed) return;
                        items[i] = texture;
                    }
                }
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
            _buttonBinder.SetSubscribed(this, false);
            _hasDraft = false;
            Array.Clear(weaponThumbs, 0, weaponThumbs.Length);
            Array.Clear(sightThumbs, 0, sightThumbs.Length);
            Array.Clear(muzzleThumbs, 0, muzzleThumbs.Length);
            Array.Clear(underbarrelThumbs, 0, underbarrelThumbs.Length);
            foreach (var card in weaponCards) card.icon.texture = null;
            foreach (var card in attachmentCards) card.icon.texture = null;
            summaryPrimaryIcon.texture = summarySidearmIcon.texture = null;
            _assets.Dispose();
        }

        protected override void OnDestroy()
        {
            _charts.Dispose();
            base.OnDestroy();
        }

        private void LateUpdate()
        {
            if (preview == null || benchCalloutsRoot == null || !benchCalloutsRoot.activeSelf) return;
            if (!preview.TryProjectCallouts(out Vector2 opticUv, out Vector2 muzzleUv, out Vector2 underUv)) return;
            PlaceCalloutDot(calloutOpticDot, opticUv);
            PlaceCalloutDot(calloutMuzzleDot, muzzleUv);
            PlaceCalloutDot(calloutUnderDot, underUv);
        }

        /// <summary>渲染当前配装草稿、档案对比状态与三维站台预览，由 LobbyController 在页面刷新时调用。</summary>
        public void RenderDraft(CustomizationModel draft, PlayerProfileData profile, GameObject station, string message, bool allow, bool blocked)
        {
            _hasDraft = true;
            _current = draft.Loadout;
            _saved = profile != null ? profile.loadout.Sanitized() : PvpLoadoutData.Default;
            _appearance = draft.Appearance;
            _editable = allow && !blocked;
            SetInputEnabled(!blocked);
            if (feedback != null) feedback.text = message;
            if (saveButton != null) saveButton.interactable = _editable && (Rules?.ShowDraftActions(_editable, draft.IsDirty) ?? draft.IsDirty);
            if (undoButton != null) undoButton.interactable = _editable && (Rules?.ShowDraftActions(_editable, draft.IsDirty) ?? draft.IsDirty);
            if (preview != null) preview.Bind(station);
            Paint();
        }

        /// <summary>切换左侧战术导轨页签并联动武器槽与台面预览模式，由导轨按钮或改装入口调用。</summary>
        public void SelectTab(WeaponArsenalTab tab)
        {
            SelectedTab = tab;
            if (tab == WeaponArsenalTab.Primary) EditingSlot = 0;
            else if (tab == WeaponArsenalTab.Secondary) EditingSlot = 1;
            bool isModTab = tab == WeaponArsenalTab.Optic || tab == WeaponArsenalTab.Muzzle || tab == WeaponArsenalTab.Underbarrel;
            if (isModTab && preview != null && preview.Mode == ArsenalPreviewMode.CharacterHold)
                preview.SetMode(ArsenalPreviewMode.GunBench);
            Paint();
        }

        /// <summary>切换持枪角色、枪匠台面或第一人称检视预览模式，由模式切换按钮调用。</summary>
        public void SetPreviewMode(ArsenalPreviewMode mode)
        {
            if (preview != null) preview.SetMode(mode);
            if (mode == ArsenalPreviewMode.FirstPerson) SelectedTab = WeaponArsenalTab.Ballistics;
            Paint();
        }

        /// <summary>选用指定编号的预设配装槽并发出草稿变更事件，由顶部预设按钮调用。</summary>
        public void PickPreset(int presetIndex)
        {
            if (!_editable) return;
            PvpLoadoutData next = WeaponLoadoutRules.SelectPreset(_current, presetIndex);
            if (!next.Equals(_current)) Changed?.Invoke(next);
        }

        internal void HandleOpenGunsmith() { SelectTab(WeaponArsenalTab.Optic); SetPreviewMode(ArsenalPreviewMode.GunBench); }
        internal void HandleEditSlot(byte slot) { EditingSlot = slot; Paint(); }
        internal void HandleFirstPersonAim(bool aiming) { preview.SetFirstPersonAim(aiming); Paint(); }
        internal void HandleUndoClicked() => UndoRequested?.Invoke();

        internal void PickWeaponCard(int cardIndex)
        {
            if (!_editable || SelectedTab == WeaponArsenalTab.Secondary) return;
            byte targetWeapon = cardIndex == 1 ? (byte)2 : (byte)0;
            PvpLoadoutData next = WeaponLoadoutRules.SetPrimaryWeapon(_current, targetWeapon);
            if (!next.Equals(_current)) Changed?.Invoke(next);
        }

        internal void PickAttachmentCard(int cardIndex)
        {
            if (!_editable) return;
            PvpLoadoutData next = ResolveNextAttachmentLoadout(cardIndex);
            if (!next.Equals(_current)) Changed?.Invoke(next);
        }

        private PvpLoadoutData ResolveNextAttachmentLoadout(int cardIndex)
        {
            if (SelectedTab == WeaponArsenalTab.Optic)
            {
                byte[] supported = WeaponLoadoutRules.SupportedSights(WeaponLoadoutRules.WeaponIdForSlot(_current, EditingSlot));
                return cardIndex >= 0 && cardIndex < supported.Length ? WeaponLoadoutRules.SetSight(_current, EditingSlot, supported[cardIndex]) : _current;
            }
            if (cardIndex < 0 || cardIndex > 1) return _current;
            if (SelectedTab == WeaponArsenalTab.Muzzle) return WeaponLoadoutRules.SetMuzzle(_current, EditingSlot, (byte)cardIndex);
            return SelectedTab == WeaponArsenalTab.Underbarrel ? WeaponLoadoutRules.SetUnderbarrel(_current, EditingSlot, (byte)cardIndex) : _current;
        }

        private void Paint() => _overlayPainter.PaintAll(this, _charts, _current, _saved, _appearance, _editable);

        private void PlaceCalloutDot(RectTransform dot, Vector2 uv)
        {
            if (dot == null || preview == null || preview.image == null) return;
            Rect rect = preview.image.rectTransform.rect;
            dot.anchoredPosition = new Vector2(uv.x * rect.width, -(1f - uv.y) * rect.height);
        }
    }

    /// <summary>军械库按钮点击回调缓存与 OnEnable/OnDisable 成对绑定器。</summary>
    internal sealed class WeaponArsenalButtonBinder
    {
        private UnityAction[] _railActions = Array.Empty<UnityAction>();
        private UnityAction[] _presetActions = Array.Empty<UnityAction>();
        private UnityAction[] _weaponActions = Array.Empty<UnityAction>();
        private UnityAction[] _attachmentActions = Array.Empty<UnityAction>();
        private UnityAction _openGunsmith, _editPrimary, _editSidearm;
        private UnityAction _charMode, _benchMode, _fpMode, _fpInspect, _fpAds;
        private UnityAction _calloutOptic, _calloutMuzzle, _calloutUnder, _undo;
        private bool _subscribed;

        public void Initialize(WeaponArsenalView view)
        {
            _railActions = BuildIndexed(view.railButtons.Length, index => view.SelectTab((WeaponArsenalTab)index));
            _presetActions = BuildIndexed(view.presetButtons.Length, view.PickPreset);
            _weaponActions = BuildIndexed(view.weaponCards.Length, view.PickWeaponCard);
            _attachmentActions = BuildIndexed(view.attachmentCards.Length, view.PickAttachmentCard);
            _openGunsmith = view.HandleOpenGunsmith;
            _editPrimary = () => view.HandleEditSlot(0);
            _editSidearm = () => view.HandleEditSlot(1);
            _charMode = () => view.SetPreviewMode(ArsenalPreviewMode.CharacterHold);
            _benchMode = () => view.SetPreviewMode(ArsenalPreviewMode.GunBench);
            _fpMode = () => view.SetPreviewMode(ArsenalPreviewMode.FirstPerson);
            _fpInspect = () => view.HandleFirstPersonAim(false);
            _fpAds = () => view.HandleFirstPersonAim(true);
            _calloutOptic = () => view.SelectTab(WeaponArsenalTab.Optic);
            _calloutMuzzle = () => view.SelectTab(WeaponArsenalTab.Muzzle);
            _calloutUnder = () => view.SelectTab(WeaponArsenalTab.Underbarrel);
            _undo = view.HandleUndoClicked;
        }

        public void SetSubscribed(WeaponArsenalView view, bool subscribe)
        {
            if (_subscribed == subscribe) return;
            _subscribed = subscribe;
            for (int i = 0; i < view.railButtons.Length && i < _railActions.Length; i++) Bind(view.railButtons[i], _railActions[i], subscribe);
            for (int i = 0; i < view.presetButtons.Length && i < _presetActions.Length; i++) Bind(view.presetButtons[i], _presetActions[i], subscribe);
            for (int i = 0; i < view.weaponCards.Length && i < _weaponActions.Length; i++) Bind(view.weaponCards[i].button, _weaponActions[i], subscribe);
            for (int i = 0; i < view.attachmentCards.Length && i < _attachmentActions.Length; i++) Bind(view.attachmentCards[i].button, _attachmentActions[i], subscribe);
            Bind(view.openGunsmithButton, _openGunsmith, subscribe);
            Bind(view.editPrimarySlotButton, _editPrimary, subscribe);
            Bind(view.editSidearmSlotButton, _editSidearm, subscribe);
            Bind(view.characterModeButton, _charMode, subscribe);
            Bind(view.benchModeButton, _benchMode, subscribe);
            Bind(view.firstPersonModeButton, _fpMode, subscribe);
            Bind(view.fpInspectButton, _fpInspect, subscribe);
            Bind(view.fpAdsButton, _fpAds, subscribe);
            Bind(view.calloutOpticButton, _calloutOptic, subscribe);
            Bind(view.calloutMuzzleButton, _calloutMuzzle, subscribe);
            Bind(view.calloutUnderButton, _calloutUnder, subscribe);
            Bind(view.undoButton, _undo, subscribe);
        }

        private static UnityAction[] BuildIndexed(int count, Action<int> callback)
        {
            UnityAction[] actions = new UnityAction[count];
            for (int i = 0; i < count; i++) { int index = i; actions[i] = () => callback(index); }
            return actions;
        }

        private static void Bind(Button button, UnityAction action, bool subscribe)
        {
            if (button == null || action == null) return;
            if (subscribe) button.onClick.AddListener(action);
            else button.onClick.RemoveListener(action);
        }
    }
}
