using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FPS.UI
{
    public sealed class WeaponArsenalView : LobbyPageView
    {
        [Serializable]
        public struct ItemCard
        {
            public Button button;
            public RawImage icon;
            public TMP_Text title;
            public TMP_Text badge;
            public Image border;
            public Image badgeBackground;
        }

        [Serializable]
        public struct StatBar
        {
            public TMP_Text label;
            public TMP_Text value;
            public Image fill;
        }

        public static readonly Color Ink = WardrobeView.Ink;
        public static readonly Color Blue = WardrobeView.Blue;
        public static readonly Color Paper = WardrobeView.Paper;
        public static readonly Color Yellow = WardrobeView.Yellow;
        private static readonly Color BorderIdle = new Color32(195, 213, 238, 255);
        private static readonly Color BadgeSaved = new Color32(83, 104, 137, 255);
        private static readonly Color GreenFill = new Color32(210, 242, 224, 255);
        private static readonly Color GreenText = new Color32(18, 128, 72, 255);
        private static readonly Color SoftPill = new Color32(217, 231, 250, 255);

        public TMP_Text headerTitle, sectionHeading, feedback, dragHint;
        public Button[] presetButtons = new Button[3];
        public Button[] railButtons = new Button[6];
        private Transform[] railMarkers;

        public GameObject weaponSubPanel, attachmentSubPanel, ballisticsSubPanel;
        public ItemCard[] weaponCards = new ItemCard[2];
        public StatBar[] statBars = new StatBar[6];
        public TMP_Text fireModeTag, chamberTag;
        public Button openGunsmithButton;

        public Button editPrimarySlotButton, editSidearmSlotButton;
        public ItemCard[] attachmentCards = new ItemCard[6];
        public TMP_Text modSummaryTitle, modPillA, modPillB, modPillC;
        public Image modPillBBg;

        public RawImage summaryPrimaryIcon, summarySidearmIcon, recoilGraphImage;
        public TMP_Text summaryPrimaryTitle, summaryPrimaryMods, summarySidearmTitle, summarySidearmMods;
        public TMP_Text hipSpreadStat, adsAccuracyStat, capacityStat, modeStat, velocityStat;

        public Button characterModeButton, benchModeButton, firstPersonModeButton;
        public GameObject fpSubBar;
        public Button fpInspectButton, fpAdsButton;
        public GameObject reticleInset;
        public RawImage reticleImage;
        public TMP_Text reticleZoomText;

        public GameObject benchCalloutsRoot;
        public Button calloutOpticButton, calloutMuzzleButton, calloutUnderButton;
        public TMP_Text calloutOpticLabel, calloutMuzzleLabel, calloutUnderLabel;
        public RectTransform calloutOpticDot, calloutMuzzleDot, calloutUnderDot;

        public Button undoButton, saveButton;
        public WeaponArsenalPreview preview;

        public Texture2D[] weaponThumbs = new Texture2D[3];
        public Texture2D[] sightThumbs = new Texture2D[6];
        public Texture2D[] muzzleThumbs = new Texture2D[2];
        public Texture2D[] underbarrelThumbs = new Texture2D[2];

        public WeaponArsenalTab SelectedTab { get; private set; } = WeaponArsenalTab.Primary;
        public byte EditingSlot { get; private set; }

        private PvpLoadoutData current, saved;
        private CharacterAppearanceData appearance;
        private bool editable;
        private Texture2D dynamicReticleTex;
        private Texture2D dynamicRecoilTex;
        private int cachedReticleKey = -1;
        private int cachedRecoilKey = -1;
        private UnityAction[] _railListeners;
        private UnityAction[] _presetListeners;
        private UnityAction[] _weaponCardListeners;
        private UnityAction[] _attachmentCardListeners;
        private bool _listenersRegistered;

        public event Action<PvpLoadoutData> Changed;
        public event Action UndoRequested;

        protected override void Awake()
        {
            base.Awake();
            railMarkers = new Transform[railButtons.Length];
            _railListeners = new UnityAction[railButtons.Length];
            for (int i = 0; i < railButtons.Length; i++)
            {
                if (railButtons[i] != null) railMarkers[i] = railButtons[i].transform.Find("Selected");
                var tab = (WeaponArsenalTab)i;
                _railListeners[i] = () => SelectTab(tab);
            }
            _presetListeners = new UnityAction[presetButtons.Length];
            for (int i = 0; i < presetButtons.Length; i++)
            {
                int preset = i;
                _presetListeners[i] = () => PickPreset(preset);
            }
            _weaponCardListeners = new UnityAction[weaponCards.Length];
            for (int i = 0; i < weaponCards.Length; i++)
            {
                int index = i;
                _weaponCardListeners[i] = () => PickWeaponCard(index);
            }
            _attachmentCardListeners = new UnityAction[attachmentCards.Length];
            for (int i = 0; i < attachmentCards.Length; i++)
            {
                int index = i;
                _attachmentCardListeners[i] = () => PickAttachmentCard(index);
            }
        }

        private void OnEnable()
        {
            RegisterListeners();
            SelectedTab = WeaponArsenalTab.Primary;
            EditingSlot = 0;
        }

        private void OnDisable()
        {
            UnregisterListeners();
        }

        private void RegisterListeners()
        {
            if (_listenersRegistered) return;
            _listenersRegistered = true;
            for (int i = 0; i < railButtons.Length && i < _railListeners.Length; i++)
                if (railButtons[i] != null) railButtons[i].onClick.AddListener(_railListeners[i]);
            for (int i = 0; i < presetButtons.Length && i < _presetListeners.Length; i++)
                if (presetButtons[i] != null) presetButtons[i].onClick.AddListener(_presetListeners[i]);
            for (int i = 0; i < weaponCards.Length && i < _weaponCardListeners.Length; i++)
                if (weaponCards[i].button != null) weaponCards[i].button.onClick.AddListener(_weaponCardListeners[i]);
            for (int i = 0; i < attachmentCards.Length && i < _attachmentCardListeners.Length; i++)
                if (attachmentCards[i].button != null) attachmentCards[i].button.onClick.AddListener(_attachmentCardListeners[i]);

            if (openGunsmithButton != null) openGunsmithButton.onClick.AddListener(HandleOpenGunsmith);
            if (editPrimarySlotButton != null) editPrimarySlotButton.onClick.AddListener(HandleEditPrimarySlot);
            if (editSidearmSlotButton != null) editSidearmSlotButton.onClick.AddListener(HandleEditSidearmSlot);
            if (characterModeButton != null) characterModeButton.onClick.AddListener(HandleCharacterMode);
            if (benchModeButton != null) benchModeButton.onClick.AddListener(HandleBenchMode);
            if (firstPersonModeButton != null) firstPersonModeButton.onClick.AddListener(HandleFirstPersonMode);
            if (fpInspectButton != null) fpInspectButton.onClick.AddListener(HandleFirstPersonInspect);
            if (fpAdsButton != null) fpAdsButton.onClick.AddListener(HandleFirstPersonAds);
            if (calloutOpticButton != null) calloutOpticButton.onClick.AddListener(HandleCalloutOptic);
            if (calloutMuzzleButton != null) calloutMuzzleButton.onClick.AddListener(HandleCalloutMuzzle);
            if (calloutUnderButton != null) calloutUnderButton.onClick.AddListener(HandleCalloutUnderbarrel);
            if (undoButton != null) undoButton.onClick.AddListener(HandleUndoClicked);
        }

        private void UnregisterListeners()
        {
            if (!_listenersRegistered) return;
            _listenersRegistered = false;
            for (int i = 0; i < railButtons.Length && i < _railListeners.Length; i++)
                if (railButtons[i] != null) railButtons[i].onClick.RemoveListener(_railListeners[i]);
            for (int i = 0; i < presetButtons.Length && i < _presetListeners.Length; i++)
                if (presetButtons[i] != null) presetButtons[i].onClick.RemoveListener(_presetListeners[i]);
            for (int i = 0; i < weaponCards.Length && i < _weaponCardListeners.Length; i++)
                if (weaponCards[i].button != null) weaponCards[i].button.onClick.RemoveListener(_weaponCardListeners[i]);
            for (int i = 0; i < attachmentCards.Length && i < _attachmentCardListeners.Length; i++)
                if (attachmentCards[i].button != null) attachmentCards[i].button.onClick.RemoveListener(_attachmentCardListeners[i]);

            if (openGunsmithButton != null) openGunsmithButton.onClick.RemoveListener(HandleOpenGunsmith);
            if (editPrimarySlotButton != null) editPrimarySlotButton.onClick.RemoveListener(HandleEditPrimarySlot);
            if (editSidearmSlotButton != null) editSidearmSlotButton.onClick.RemoveListener(HandleEditSidearmSlot);
            if (characterModeButton != null) characterModeButton.onClick.RemoveListener(HandleCharacterMode);
            if (benchModeButton != null) benchModeButton.onClick.RemoveListener(HandleBenchMode);
            if (firstPersonModeButton != null) firstPersonModeButton.onClick.RemoveListener(HandleFirstPersonMode);
            if (fpInspectButton != null) fpInspectButton.onClick.RemoveListener(HandleFirstPersonInspect);
            if (fpAdsButton != null) fpAdsButton.onClick.RemoveListener(HandleFirstPersonAds);
            if (calloutOpticButton != null) calloutOpticButton.onClick.RemoveListener(HandleCalloutOptic);
            if (calloutMuzzleButton != null) calloutMuzzleButton.onClick.RemoveListener(HandleCalloutMuzzle);
            if (calloutUnderButton != null) calloutUnderButton.onClick.RemoveListener(HandleCalloutUnderbarrel);
            if (undoButton != null) undoButton.onClick.RemoveListener(HandleUndoClicked);
        }

        private void HandleOpenGunsmith() { SelectTab(WeaponArsenalTab.Optic); SetPreviewMode(ArsenalPreviewMode.GunBench); }
        private void HandleEditPrimarySlot() { EditingSlot = 0; Paint(); }
        private void HandleEditSidearmSlot() { EditingSlot = 1; Paint(); }
        private void HandleCharacterMode() => SetPreviewMode(ArsenalPreviewMode.CharacterHold);
        private void HandleBenchMode() => SetPreviewMode(ArsenalPreviewMode.GunBench);
        private void HandleFirstPersonMode() => SetPreviewMode(ArsenalPreviewMode.FirstPerson);
        private void HandleFirstPersonInspect() { preview.SetFirstPersonAim(false); Paint(); }
        private void HandleFirstPersonAds() { preview.SetFirstPersonAim(true); Paint(); }
        private void HandleCalloutOptic() => SelectTab(WeaponArsenalTab.Optic);
        private void HandleCalloutMuzzle() => SelectTab(WeaponArsenalTab.Muzzle);
        private void HandleCalloutUnderbarrel() => SelectTab(WeaponArsenalTab.Underbarrel);
        private void HandleUndoClicked() => UndoRequested?.Invoke();

        protected override void OnDestroy()
        {
            if (dynamicReticleTex != null) Destroy(dynamicReticleTex);
            if (dynamicRecoilTex != null) Destroy(dynamicRecoilTex);
            base.OnDestroy();
        }

        private void LateUpdate()
        {
            if (preview != null && benchCalloutsRoot != null && benchCalloutsRoot.activeSelf &&
                preview.TryProjectCallouts(out Vector2 opticUv, out Vector2 muzzleUv, out Vector2 underUv))
            {
                PlaceDot(calloutOpticDot, opticUv);
                PlaceDot(calloutMuzzleDot, muzzleUv);
                PlaceDot(calloutUnderDot, underUv);
            }
        }

        private void PlaceDot(RectTransform dot, Vector2 uv)
        {
            if (dot == null || preview == null || preview.image == null) return;
            Rect r = preview.image.rectTransform.rect;
            dot.anchoredPosition = new Vector2(uv.x * r.width, -(1f - uv.y) * r.height);
        }

        public void RenderDraft(CustomizationModel draft, PlayerProfileData profile, GameObject station, string message, bool allow, bool blocked)
        {
            current = draft.Loadout;
            saved = profile != null ? profile.loadout.Sanitized() : PvpLoadoutData.Default;
            appearance = draft.Appearance;
            editable = allow && !blocked;
            SetInputEnabled(!blocked);
            if (feedback != null) feedback.text = message;
            if (saveButton != null) saveButton.interactable = editable && draft.IsDirty;
            if (undoButton != null) undoButton.interactable = editable && draft.IsDirty;
            if (preview != null) preview.Bind(station);
            Paint();
        }

        public void SelectTab(WeaponArsenalTab tab)
        {
            SelectedTab = tab;
            if (tab == WeaponArsenalTab.Primary) EditingSlot = 0;
            else if (tab == WeaponArsenalTab.Secondary) EditingSlot = 1;
            if ((tab == WeaponArsenalTab.Optic || tab == WeaponArsenalTab.Muzzle || tab == WeaponArsenalTab.Underbarrel) &&
                preview != null && preview.Mode == ArsenalPreviewMode.CharacterHold)
            {
                preview.SetMode(ArsenalPreviewMode.GunBench);
            }
            Paint();
        }

        public void SetPreviewMode(ArsenalPreviewMode mode)
        {
            if (preview != null) preview.SetMode(mode);
            if (mode == ArsenalPreviewMode.FirstPerson)
                SelectedTab = WeaponArsenalTab.Ballistics;
            Paint();
        }

        public void PickPreset(int presetIndex)
        {
            if (!editable) return;
            var next = WeaponLoadoutRules.SelectPreset(current, presetIndex);
            if (!next.Equals(current)) Changed?.Invoke(next);
        }

        private void PickWeaponCard(int cardIndex)
        {
            if (!editable || SelectedTab == WeaponArsenalTab.Secondary) return;
            byte targetWeapon = cardIndex == 1 ? (byte)2 : (byte)0;
            var next = WeaponLoadoutRules.SetPrimaryWeapon(current, targetWeapon);
            if (!next.Equals(current)) Changed?.Invoke(next);
        }

        private void PickAttachmentCard(int cardIndex)
        {
            if (!editable) return;
            PvpLoadoutData next = current;
            byte weaponId = WeaponLoadoutRules.WeaponIdForSlot(current, EditingSlot);
            if (SelectedTab == WeaponArsenalTab.Optic)
            {
                byte[] supported = WeaponLoadoutRules.SupportedSights(weaponId);
                if (cardIndex < 0 || cardIndex >= supported.Length) return;
                next = WeaponLoadoutRules.SetSight(current, EditingSlot, supported[cardIndex]);
            }
            else if (SelectedTab == WeaponArsenalTab.Muzzle)
            {
                if (cardIndex > 1) return;
                next = WeaponLoadoutRules.SetMuzzle(current, EditingSlot, (byte)cardIndex);
            }
            else if (SelectedTab == WeaponArsenalTab.Underbarrel)
            {
                if (cardIndex > 1) return;
                next = WeaponLoadoutRules.SetUnderbarrel(current, EditingSlot, (byte)cardIndex);
            }
            if (!next.Equals(current)) Changed?.Invoke(next);
        }

        private void Paint()
        {
            byte activeWeaponId = WeaponLoadoutRules.WeaponIdForSlot(current, EditingSlot);
            byte activeSightId = WeaponLoadoutRules.SightForSlot(current, EditingSlot);
            byte activeMuzzleId = WeaponLoadoutRules.MuzzleForSlot(current, EditingSlot);
            byte activeUnderId = WeaponLoadoutRules.UnderbarrelForSlot(current, EditingSlot);
            int activePreset = WeaponLoadoutRules.ActivePreset(current);

            bool isAttachmentTab = SelectedTab == WeaponArsenalTab.Optic || SelectedTab == WeaponArsenalTab.Muzzle || SelectedTab == WeaponArsenalTab.Underbarrel;
            bool isBallisticsTab = SelectedTab == WeaponArsenalTab.Ballistics;
            bool isWeaponTab = !isAttachmentTab && !isBallisticsTab;

            headerTitle.text = isAttachmentTab ? "配件改装 · " + WeaponLoadoutRules.WeaponName(activeWeaponId) : "武器配装";
            sectionHeading.text = isBallisticsTab ? "当前配装" : WeaponLoadoutRules.Tabs[(int)SelectedTab];

            for (int i = 0; i < presetButtons.Length; i++)
            {
                bool on = i == activePreset;
                Highlight(presetButtons[i], on, Yellow, Ink, new Color32(34, 86, 178, 255), Color.white);
                presetButtons[i].interactable = editable;
            }

            for (int i = 0; i < railButtons.Length; i++)
            {
                bool on = i == (int)SelectedTab;
                Highlight(railButtons[i], on, Paper, Ink, new Color32(25, 62, 136, 255), Color.white);
                var icon = railButtons[i].transform.Find("Icon")?.GetComponent<RawImage>();
                if (icon != null) icon.color = on ? Ink : Color.white;
                if (railMarkers[i] != null) railMarkers[i].gameObject.SetActive(on);
            }

            weaponSubPanel.SetActive(isWeaponTab);
            attachmentSubPanel.SetActive(isAttachmentTab);
            ballisticsSubPanel.SetActive(isBallisticsTab);

            if (isWeaponTab) PaintWeaponSubPanel(activeWeaponId, activeMuzzleId, activeUnderId);
            else if (isAttachmentTab) PaintAttachmentSubPanel(activeWeaponId, activeSightId, activeMuzzleId, activeUnderId);
            else PaintBallisticsSubPanel(activeWeaponId, activeMuzzleId, activeUnderId);

            if (preview != null)
            {
                preview.ApplyState(appearance, current, EditingSlot);
                Highlight(characterModeButton, preview.Mode == ArsenalPreviewMode.CharacterHold, Blue, Color.white, Paper, Ink);
                Highlight(benchModeButton, preview.Mode == ArsenalPreviewMode.GunBench, Yellow, Ink, Paper, Ink);
                Highlight(firstPersonModeButton, preview.Mode == ArsenalPreviewMode.FirstPerson, Blue, Color.white, Paper, Ink);

                bool fp = preview.Mode == ArsenalPreviewMode.FirstPerson;
                if (fpSubBar != null) fpSubBar.SetActive(fp);
                if (fp)
                {
                    Highlight(fpInspectButton, !preview.FirstPersonAim, Blue, Color.white, Paper, Ink);
                    Highlight(fpAdsButton, preview.FirstPersonAim, Blue, Color.white, Paper, Ink);
                }

                bool showReticle = SelectedTab == WeaponArsenalTab.Optic || preview.Mode == ArsenalPreviewMode.GunBench;
                if (reticleInset != null) reticleInset.SetActive(showReticle);
                if (showReticle) UpdateReticlePreview(activeSightId);

                bool showCallouts = preview.Mode == ArsenalPreviewMode.GunBench;
                if (benchCalloutsRoot != null) benchCalloutsRoot.SetActive(showCallouts);
                if (showCallouts)
                {
                    calloutOpticLabel.text = "光学瞄具：" + WeaponLoadoutRules.SightShortNames[activeSightId];
                    calloutMuzzleLabel.text = "枪口：" + WeaponLoadoutRules.MuzzleShortNames[activeMuzzleId];
                    calloutUnderLabel.text = "下挂：" + WeaponLoadoutRules.UnderbarrelShortNames[activeUnderId];
                }

                dragHint.text = preview.Mode == ArsenalPreviewMode.FirstPerson ? "拖动查看视角"
                    : preview.Mode == ArsenalPreviewMode.GunBench ? "拖动检视枪械"
                    : "拖动旋转";
            }
        }

        private void PaintWeaponSubPanel(byte activeWeaponId, byte muzzleId, byte underId)
        {
            if (SelectedTab == WeaponArsenalTab.Primary)
            {
                byte[] ids = { 0, 2 };
                for (int i = 0; i < weaponCards.Length; i++)
                {
                    byte id = ids[i];
                    var card = weaponCards[i];
                    card.button.gameObject.SetActive(true);
                    card.title.text = WeaponLoadoutRules.WeaponName(id);
                    card.icon.texture = id < weaponThumbs.Length ? weaponThumbs[id] : null;
                    bool isSelected = current.primaryWeaponId == id;
                    bool isSaved = saved.primaryWeaponId == id;
                    card.border.color = isSelected ? Blue : BorderIdle;
                    string state = isSelected && !isSaved ? "试装中" : isSelected ? "已装备" : "可切换";
                    card.badge.text = state;
                    card.badgeBackground.gameObject.SetActive(true);
                    card.badgeBackground.color = isSelected ? Blue : BadgeSaved;
                    card.button.interactable = editable;
                }
            }
            else
            {
                var card0 = weaponCards[0];
                card0.button.gameObject.SetActive(true);
                card0.title.text = "制式手枪";
                card0.icon.texture = weaponThumbs.Length > 1 ? weaponThumbs[1] : null;
                card0.border.color = Blue;
                card0.badge.text = "已装备";
                card0.badgeBackground.gameObject.SetActive(true);
                card0.badgeBackground.color = Blue;
                card0.button.interactable = false;
                if (weaponCards.Length > 1) weaponCards[1].button.gameObject.SetActive(false);
            }

            var def = PvpWeaponCatalog.Get(activeWeaponId);
            float dmg = def != null ? def.damage : 25f;
            float rpm = def != null ? def.roundsPerMinute : 800f;
            float rng = def != null ? def.range : 300f;
            float adsSec = WeaponLoadoutRules.EffectiveAimDuration(def, muzzleId);
            int controlScore = Mathf.Clamp(Mathf.RoundToInt((activeWeaponId == 2 ? 54 : activeWeaponId == 1 ? 82 : 76) + (muzzleId == 1 ? 8 : 0) + (underId == 1 ? 4 : 0)), 10, 99);
            int mobilityScore = Mathf.Clamp(Mathf.RoundToInt((activeWeaponId == 2 ? 64 : activeWeaponId == 1 ? 94 : 82) - (muzzleId == 1 ? 3 : 0)), 10, 99);

            SetStat(0, "伤害", Mathf.RoundToInt(dmg).ToString(), dmg / 120f);
            SetStat(1, "射速", Mathf.RoundToInt(rpm).ToString(), rpm / 1050f);
            SetStat(2, "有效射程", Mathf.RoundToInt(rng) + "m", rng / 750f);
            SetStat(3, "开镜速度", adsSec.ToString("0.00") + "s", Mathf.Clamp01(1f - (adsSec - 0.14f) / 0.25f));
            SetStat(4, "后坐控制", controlScore.ToString(), controlScore / 100f);
            SetStat(5, "机动性", mobilityScore.ToString(), mobilityScore / 100f);

            fireModeTag.text = activeWeaponId == 0 ? "全自动 / 单发" : activeWeaponId == 2 ? "栓动单发" : "半自动连射";
            int mag = def != null ? def.magazineCapacity : 30;
            chamberTag.text = mag + "+1 膛内留弹";
        }

        private void SetStat(int idx, string label, string val, float normalized)
        {
            if (idx < 0 || idx >= statBars.Length) return;
            statBars[idx].label.text = label;
            statBars[idx].value.text = val;
            statBars[idx].fill.fillAmount = Mathf.Clamp01(normalized);
        }

        private void PaintAttachmentSubPanel(byte weaponId, byte sightId, byte muzzleId, byte underId)
        {
            Highlight(editPrimarySlotButton, EditingSlot == 0, Blue, Color.white, Color.white, Ink);
            Highlight(editSidearmSlotButton, EditingSlot == 1, Blue, Color.white, Color.white, Ink);

            byte savedSight = WeaponLoadoutRules.SightForSlot(saved, EditingSlot);
            byte savedMuzzle = WeaponLoadoutRules.MuzzleForSlot(saved, EditingSlot);
            byte savedUnder = WeaponLoadoutRules.UnderbarrelForSlot(saved, EditingSlot);

            if (SelectedTab == WeaponArsenalTab.Optic)
            {
                byte[] supported = WeaponLoadoutRules.SupportedSights(weaponId);
                for (int i = 0; i < attachmentCards.Length; i++)
                {
                    var card = attachmentCards[i];
                    bool active = i < supported.Length;
                    card.button.gameObject.SetActive(active);
                    if (!active) continue;
                    byte id = supported[i];
                    card.title.text = WeaponLoadoutRules.SightNames[id];
                    card.icon.texture = id < sightThumbs.Length ? sightThumbs[id] : null;
                    bool sel = sightId == id;
                    bool eq = savedSight == id;
                    PaintCardState(card, sel, eq, id == 0);
                }
                string zoom = sightId == 5 ? "8.0x 远距高倍" : sightId == 4 ? "1.25x 宽幅视野" : sightId == 0 ? "1.0x 标准机械基线" : "1.15x 快速反射红点";
                string fov = sightId == 5 ? "15°" : sightId == 4 ? "45°" : sightId == 2 ? "40°" : "55°";
                modSummaryTitle.text = WeaponLoadoutRules.SightNames[sightId] + " · " + zoom;
                modPillA.text = "瞄准视野 " + fov;
                modPillB.text = sightId == 5 ? "远距精度 +35%" : sightId == 0 ? "无遮挡开阔视野" : "目标捕获 +15%";
                modPillBBg.color = sightId == 0 ? SoftPill : GreenFill;
                modPillB.color = sightId == 0 ? Blue : GreenText;
                modPillC.text = "开镜耗时 " + WeaponLoadoutRules.EffectiveAimDuration(PvpWeaponCatalog.Get(weaponId), muzzleId).ToString("0.00") + "s";
            }
            else if (SelectedTab == WeaponArsenalTab.Muzzle)
            {
                for (int i = 0; i < attachmentCards.Length; i++)
                {
                    var card = attachmentCards[i];
                    bool active = i < 2;
                    card.button.gameObject.SetActive(active);
                    if (!active) continue;
                    card.title.text = WeaponLoadoutRules.MuzzleNames[i];
                    card.icon.texture = i < muzzleThumbs.Length ? muzzleThumbs[i] : null;
                    PaintCardState(card, muzzleId == i, savedMuzzle == i, i == 0);
                }
                if (muzzleId == 1)
                {
                    modSummaryTitle.text = "战术消音器 · 隐蔽消焰降噪";
                    modPillA.text = "声音暴露 -45%";
                    modPillB.text = "后坐力 -10% · 初速 +5%";
                    modPillBBg.color = GreenFill;
                    modPillB.color = GreenText;
                    modPillC.text = "开镜耗时 +0.02s";
                }
                else
                {
                    modSummaryTitle.text = "标准制退器 · 均衡原厂制式";
                    modPillA.text = "标准枪口焰";
                    modPillB.text = "开镜响应 0.20s";
                    modPillBBg.color = SoftPill;
                    modPillB.color = Blue;
                    modPillC.text = "机动性 无惩罚";
                }
            }
            else
            {
                for (int i = 0; i < attachmentCards.Length; i++)
                {
                    var card = attachmentCards[i];
                    bool active = i < 2;
                    card.button.gameObject.SetActive(active);
                    if (!active) continue;
                    card.title.text = WeaponLoadoutRules.UnderbarrelNames[i];
                    card.icon.texture = i < underbarrelThumbs.Length ? underbarrelThumbs[i] : null;
                    PaintCardState(card, underId == i, savedUnder == i, i == 0);
                }
                if (underId == 1)
                {
                    modSummaryTitle.text = "激光指示器 · 近战腰射强化";
                    modPillA.text = "局内 [T] 自由开关";
                    modPillB.text = "腰射散布 -25%";
                    modPillBBg.color = GreenFill;
                    modPillB.color = GreenText;
                    modPillC.text = "切枪移速 无惩罚";
                }
                else
                {
                    modSummaryTitle.text = "无下挂 · 极简轻量导轨";
                    modPillA.text = "零可见光束暴露";
                    modPillB.text = "标准腰射散布";
                    modPillBBg.color = SoftPill;
                    modPillB.color = Blue;
                    modPillC.text = "保持最高轻便度";
                }
            }
        }

        private void PaintCardState(ItemCard card, bool selected, bool equipped, bool isDefault)
        {
            card.border.color = selected ? Blue : BorderIdle;
            string badge = selected && !equipped ? "试装中" : equipped ? "已装配" : isDefault ? "默认" : "";
            card.badge.text = badge;
            card.badgeBackground.gameObject.SetActive(badge.Length > 0);
            card.badgeBackground.color = selected && !equipped ? Blue : BadgeSaved;
            card.button.interactable = editable;
        }

        private void PaintBallisticsSubPanel(byte activeWeaponId, byte muzzleId, byte underId)
        {
            byte pWeapon = current.primaryWeaponId == 2 ? (byte)2 : (byte)0;
            summaryPrimaryIcon.texture = pWeapon < weaponThumbs.Length ? weaponThumbs[pWeapon] : null;
            summaryPrimaryTitle.text = "[1] " + WeaponLoadoutRules.WeaponName(pWeapon);
            summaryPrimaryMods.text = WeaponLoadoutRules.SightShortNames[current.primarySightId] + "  ·  " +
                                      WeaponLoadoutRules.MuzzleShortNames[WeaponLoadoutRules.PrimaryMuzzle(current)] + "  ·  " +
                                      WeaponLoadoutRules.UnderbarrelShortNames[WeaponLoadoutRules.PrimaryUnderbarrel(current)];

            summarySidearmIcon.texture = weaponThumbs.Length > 1 ? weaponThumbs[1] : null;
            summarySidearmTitle.text = "[2] 制式手枪";
            summarySidearmMods.text = WeaponLoadoutRules.SightShortNames[current.sidearmSightId] + "  ·  " +
                                      WeaponLoadoutRules.MuzzleShortNames[WeaponLoadoutRules.SidearmMuzzle(current)];

            var def = PvpWeaponCatalog.Get(activeWeaponId);
            hipSpreadStat.text = underId == 1 ? "-25%" : "标准";
            adsAccuracyStat.text = WeaponLoadoutRules.SightForSlot(current, EditingSlot) == 5 ? "99.8%" : "99%";
            int mag = def != null ? def.magazineCapacity : 30;
            int res = def != null ? def.reserveAmmo : 200;
            capacityStat.text = mag + "+1 / " + res;
            modeStat.text = activeWeaponId == 0 ? "全自动 / 单发" : activeWeaponId == 2 ? "栓动单发" : "半自动";
            velocityStat.text = Mathf.RoundToInt(WeaponLoadoutRules.EffectiveMuzzleVelocity(def, muzzleId)) + " m/s";

            UpdateRecoilGraph(activeWeaponId, muzzleId, underId);
        }

        private void UpdateReticlePreview(byte sightId)
        {
            if (reticleImage == null) return;
            if (reticleZoomText != null)
                reticleZoomText.text = sightId == 5 ? "8.0X" : sightId == 4 ? "1.25X" : sightId == 0 ? "1.0X" : "1.15X";
            if (cachedReticleKey == sightId && dynamicReticleTex != null) return;
            cachedReticleKey = sightId;
            if (dynamicReticleTex == null)
                dynamicReticleTex = new Texture2D(192, 160, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };

            const int w = 192, h = 160;
            var pixels = new Color32[w * h];
            Color32 sky = new Color32(198, 214, 232, 255);
            Color32 floor = new Color32(168, 185, 206, 255);
            Color32 targetSil = new Color32(82, 96, 116, 255);
            Color32 housing = new Color32(28, 34, 44, 255);
            Color32 red = new Color32(245, 48, 62, 255);

            int cx = w / 2, cy = h / 2;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color32 c = y > h * 0.44f ? sky : floor;
                    int dx = Mathf.Abs(x - cx);
                    if (y > 42 && y < 104 && dx < 18) c = targetSil;
                    if (y >= 104 && y < 122 && dx < 9) c = targetSil;
                    if (x < 10 || x >= w - 10 || y < 10 || y >= h - 10) c = housing;
                    pixels[y * w + x] = c;
                }
            }

            if (sightId == 0)
            {
                FillRect(pixels, w, h, cx - 2, cy - 26, 4, 26, housing);
                FillRect(pixels, w, h, cx - 28, cy - 20, 12, 16, housing);
                FillRect(pixels, w, h, cx + 16, cy - 20, 12, 16, housing);
                DrawDot(pixels, w, h, cx, cy, 2.5f, new Color32(120, 240, 140, 255));
            }
            else if (sightId == 4)
            {
                DrawRing(pixels, w, h, cx, cy, 22f, 2.2f, red);
                DrawDot(pixels, w, h, cx, cy, 2.6f, red);
                FillRect(pixels, w, h, cx - 1, cy + 22, 2, 6, red);
                FillRect(pixels, w, h, cx - 1, cy - 28, 2, 6, red);
                FillRect(pixels, w, h, cx - 28, cy - 1, 6, 2, red);
                FillRect(pixels, w, h, cx + 22, cy - 1, 6, 2, red);
            }
            else if (sightId == 5)
            {
                DrawRing(pixels, w, h, cx, cy, 62f, 8f, housing);
                FillRect(pixels, w, h, 24, cy, w - 48, 1, housing);
                FillRect(pixels, w, h, cx, 20, 1, h - 40, housing);
                for (int m = -3; m <= 3; m++)
                {
                    if (m == 0) continue;
                    FillRect(pixels, w, h, cx + m * 14, cy - 3, 1, 7, housing);
                    FillRect(pixels, w, h, cx - 3, cy + m * 14, 7, 1, housing);
                }
                DrawDot(pixels, w, h, cx, cy, 2.8f, red);
            }
            else
            {
                float r = sightId == 1 ? 3.5f : sightId == 2 ? 4.2f : 2.6f;
                DrawDot(pixels, w, h, cx, cy, r, red);
            }

            dynamicReticleTex.SetPixels32(pixels);
            dynamicReticleTex.Apply();
            reticleImage.texture = dynamicReticleTex;
        }

        private void UpdateRecoilGraph(byte weaponId, byte muzzleId, byte underId)
        {
            if (recoilGraphImage == null) return;
            int key = weaponId | (muzzleId << 4) | (underId << 8);
            if (cachedRecoilKey == key && dynamicRecoilTex != null) return;
            cachedRecoilKey = key;
            if (dynamicRecoilTex == null)
                dynamicRecoilTex = new Texture2D(560, 220, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };

            const int w = 560, h = 220;
            var pixels = new Color32[w * h];
            Color32 bg = new Color32(248, 251, 255, 255);
            Color32 grid = new Color32(224, 234, 248, 255);
            Color32 blueLine = new Color32(31, 108, 214, 255);
            Color32 yellowDot = new Color32(255, 212, 46, 255);
            Color32 navyDot = new Color32(21, 46, 88, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool onGrid = x < 260 && (x % 32 == 20 || y % 32 == 18);
                    pixels[y * w + x] = onGrid ? grid : bg;
                }
            }
            FillRect(pixels, w, h, 272, 16, 1, h - 32, grid);

            float recoilScale = WeaponLoadoutRules.EffectiveRecoilMultiplier(muzzleId);
            float drift = weaponId == 2 ? 12f : weaponId == 1 ? 22f : 44f * recoilScale;
            Vector2 start = new Vector2(118f, 26f);
            Vector2 mid = new Vector2(118f + drift * 0.22f, 108f);
            Vector2 end = new Vector2(118f + drift, 188f * recoilScale + 8f);
            Vector2 prev = start;
            for (int s = 1; s <= 48; s++)
            {
                float t = s / 48f;
                Vector2 p = (1 - t) * (1 - t) * start + 2 * (1 - t) * t * mid + t * t * end;
                DrawSegment(pixels, w, h, prev, p, 2.4f, blueLine);
                prev = p;
            }
            DrawDot(pixels, w, h, Mathf.RoundToInt(start.x), Mathf.RoundToInt(start.y), 5.2f, yellowDot);
            DrawDot(pixels, w, h, Mathf.RoundToInt(mid.x), Mathf.RoundToInt(mid.y), 5.2f, yellowDot);
            DrawDot(pixels, w, h, Mathf.RoundToInt(end.x), Mathf.RoundToInt(end.y), 5.2f, yellowDot);

            float hipRadius = (underId == 1 ? 33f : 44f);
            DrawRing(pixels, w, h, 355, 118, hipRadius, 3.2f, blueLine);
            DrawRing(pixels, w, h, 355, 118, hipRadius + 7f, 1.4f, new Color32(130, 178, 240, 255));

            DrawRing(pixels, w, h, 482, 118, 42f, 1.2f, grid);
            DrawRing(pixels, w, h, 482, 118, 12f, 3.2f, blueLine);
            DrawDot(pixels, w, h, 482, 118, 5.2f, yellowDot);
            DrawDot(pixels, w, h, 482, 118, 1.8f, navyDot);

            dynamicRecoilTex.SetPixels32(pixels);
            dynamicRecoilTex.Apply();
            recoilGraphImage.texture = dynamicRecoilTex;
        }

        private static void FillRect(Color32[] p, int w, int h, int x0, int y0, int rw, int rh, Color32 c)
        {
            int x1 = Mathf.Min(w, x0 + rw), y1 = Mathf.Min(h, y0 + rh);
            for (int y = Mathf.Max(0, y0); y < y1; y++)
                for (int x = Mathf.Max(0, x0); x < x1; x++)
                    p[y * w + x] = c;
        }

        private static void DrawDot(Color32[] p, int w, int h, int cx, int cy, float r, Color32 c)
        {
            int ir = Mathf.CeilToInt(r + 1);
            float r2 = r * r;
            for (int y = Mathf.Max(0, cy - ir); y <= Mathf.Min(h - 1, cy + ir); y++)
                for (int x = Mathf.Max(0, cx - ir); x <= Mathf.Min(w - 1, cx + ir); x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r2) p[y * w + x] = c;
        }

        private static void DrawRing(Color32[] p, int w, int h, int cx, int cy, float r, float thickness, Color32 c)
        {
            int ir = Mathf.CeilToInt(r + thickness + 1);
            float inner = Mathf.Max(0f, r - thickness * 0.5f), outer = r + thickness * 0.5f;
            float in2 = inner * inner, out2 = outer * outer;
            for (int y = Mathf.Max(0, cy - ir); y <= Mathf.Min(h - 1, cy + ir); y++)
                for (int x = Mathf.Max(0, cx - ir); x <= Mathf.Min(w - 1, cx + ir); x++)
                {
                    float d2 = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d2 >= in2 && d2 <= out2) p[y * w + x] = c;
                }
        }

        private static void DrawSegment(Color32[] p, int w, int h, Vector2 a, Vector2 b, float radius, Color32 c)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(a, b) * 1.5f));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 pt = Vector2.Lerp(a, b, (float)i / steps);
                DrawDot(p, w, h, Mathf.RoundToInt(pt.x), Mathf.RoundToInt(pt.y), radius, c);
            }
        }

        private static void Highlight(Button b, bool on, Color active, Color text, Color idle, Color inactiveText)
        {
            if (b == null) return;
            b.image.color = on ? active : idle;
            var label = b.GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = on ? text : inactiveText;
        }
    }
}
