using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>军械库武器卡、配件卡与弹道摘要子面板绘制工具。</summary>
    internal static class WeaponArsenalCardPainter
    {
        private static readonly Color BORDER_IDLE = new Color32(195, 213, 238, 255);
        private static readonly Color BADGE_SAVED = new Color32(83, 104, 137, 255);
        private static readonly Color GREEN_FILL = new Color32(210, 242, 224, 255);
        private static readonly Color GREEN_TEXT = new Color32(18, 128, 72, 255);
        private static readonly Color SOFT_PILL = new Color32(217, 231, 250, 255);
        private static readonly byte[] PRIMARY_WEAPON_IDS = { 0, 2 };

        public static void PaintWeaponSubPanel(
            WeaponArsenalView view, PvpLoadoutData current, PvpLoadoutData saved,
            byte weaponId, byte muzzleId, byte underId, bool editable)
        {
            if (view.SelectedTab == WeaponArsenalTab.Primary) PaintPrimaryWeaponCards(view, current, saved, editable);
            else PaintSidearmWeaponCard(view);

            WeaponPanelStatSnapshot stats = WeaponStatCalculator.EvaluateWeaponStats(weaponId, muzzleId, underId, view.Rules);
            SetStatBar(view.statBars, 0, view.Rules?.StatTitle(0, "伤害") ?? "伤害", stats.DamageText, stats.DamageRatio);
            SetStatBar(view.statBars, 1, view.Rules?.StatTitle(1, "射速") ?? "射速", stats.RpmText, stats.RpmRatio);
            SetStatBar(view.statBars, 2, view.Rules?.StatTitle(2, "有效射程") ?? "有效射程", stats.RangeText, stats.RangeRatio);
            SetStatBar(view.statBars, 3, view.Rules?.StatTitle(3, "开镜速度") ?? "开镜速度", stats.AdsText, stats.AdsRatio);
            SetStatBar(view.statBars, 4, view.Rules?.StatTitle(4, "后坐控制") ?? "后坐控制", stats.ControlText, stats.ControlRatio);
            SetStatBar(view.statBars, 5, view.Rules?.StatTitle(5, "机动性") ?? "机动性", stats.MobilityText, stats.MobilityRatio);
            view.fireModeTag.text = stats.FireModeTag;
            view.chamberTag.text = stats.ChamberTag;
        }

        public static void PaintAttachmentSubPanel(
            WeaponArsenalView view, PvpLoadoutData saved,
            byte weaponId, byte sightId, byte muzzleId, byte underId, bool editable)
        {
            HighlightButton(view.editPrimarySlotButton, view.EditingSlot == 0, WeaponArsenalView.Blue, Color.white, Color.white, WeaponArsenalView.Ink);
            HighlightButton(view.editSidearmSlotButton, view.EditingSlot == 1, WeaponArsenalView.Blue, Color.white, Color.white, WeaponArsenalView.Ink);

            AttachmentSummarySnapshot summary;
            if (view.SelectedTab == WeaponArsenalTab.Optic)
            {
                PaintOpticCards(view, weaponId, sightId, WeaponLoadoutRules.SightForSlot(saved, view.EditingSlot), editable);
                summary = WeaponStatCalculator.EvaluateOpticSummary(weaponId, sightId, muzzleId);
            }
            else if (view.SelectedTab == WeaponArsenalTab.Muzzle)
            {
                PaintDualOptionCards(view, WeaponLoadoutRules.MuzzleNames, view.muzzleThumbs, muzzleId, WeaponLoadoutRules.MuzzleForSlot(saved, view.EditingSlot), editable);
                summary = WeaponStatCalculator.EvaluateMuzzleSummary(muzzleId);
            }
            else
            {
                PaintDualOptionCards(view, WeaponLoadoutRules.UnderbarrelNames, view.underbarrelThumbs, underId, WeaponLoadoutRules.UnderbarrelForSlot(saved, view.EditingSlot), editable);
                summary = WeaponStatCalculator.EvaluateUnderbarrelSummary(underId);
            }
            ApplyAttachmentSummary(view, in summary);
        }

        public static void PaintBallisticsSubPanel(
            WeaponArsenalView view, WeaponArsenalChartGenerator charts,
            PvpLoadoutData current, byte weaponId, byte muzzleId, byte underId)
        {
            BallisticsSummarySnapshot summary = WeaponStatCalculator.EvaluateBallistics(current, view.EditingSlot, weaponId, muzzleId, underId);
            view.summaryPrimaryIcon.texture = summary.PrimaryWeaponId < view.weaponThumbs.Length ? view.weaponThumbs[summary.PrimaryWeaponId] : null;
            view.summaryPrimaryTitle.text = summary.PrimaryTitle;
            view.summaryPrimaryMods.text = summary.PrimaryMods;
            view.summarySidearmIcon.texture = view.weaponThumbs.Length > 1 ? view.weaponThumbs[1] : null;
            view.summarySidearmTitle.text = summary.SidearmTitle;
            view.summarySidearmMods.text = summary.SidearmMods;
            view.hipSpreadStat.text = summary.HipSpread;
            view.adsAccuracyStat.text = summary.AdsAccuracy;
            view.capacityStat.text = summary.Capacity;
            view.modeStat.text = summary.FireMode;
            view.velocityStat.text = summary.MuzzleVelocity;
            if (view.recoilGraphImage != null)
                view.recoilGraphImage.texture = charts.GetOrRenderRecoilGraph(weaponId, muzzleId, underId);
        }

        public static void HighlightButton(Button button, bool active, Color activeFill, Color activeText, Color idleFill, Color idleText)
        {
            if (button == null) return;
            button.image.color = active ? activeFill : idleFill;
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            if (label != null) label.color = active ? activeText : idleText;
        }

        private static void PaintPrimaryWeaponCards(WeaponArsenalView view, PvpLoadoutData current, PvpLoadoutData saved, bool editable)
        {
            for (int i = 0; i < view.weaponCards.Length && i < PRIMARY_WEAPON_IDS.Length; i++)
            {
                byte candidateId = PRIMARY_WEAPON_IDS[i];
                WeaponArsenalView.ItemCard card = view.weaponCards[i];
                bool isSelected = current.primaryWeaponId == candidateId;
                bool isSaved = saved.primaryWeaponId == candidateId;
                card.button.gameObject.SetActive(true);
                card.title.text = WeaponLoadoutRules.WeaponName(candidateId);
                card.icon.texture = candidateId < view.weaponThumbs.Length ? view.weaponThumbs[candidateId] : null;
                card.border.color = isSelected ? WeaponArsenalView.Blue : BORDER_IDLE;
                card.badge.text = view.Rules?.WeaponBadge(isSelected, isSaved) ?? WeaponStatCalculator.ResolvePrimaryCardBadge(isSelected, isSaved);
                card.badgeBackground.gameObject.SetActive(true);
                card.badgeBackground.color = isSelected ? WeaponArsenalView.Blue : BADGE_SAVED;
                card.button.interactable = editable;
            }
        }

        private static void PaintSidearmWeaponCard(WeaponArsenalView view)
        {
            WeaponArsenalView.ItemCard card = view.weaponCards[0];
            card.button.gameObject.SetActive(true);
            card.title.text = "制式手枪";
            card.icon.texture = view.weaponThumbs.Length > 1 ? view.weaponThumbs[1] : null;
            card.border.color = WeaponArsenalView.Blue;
            card.badge.text = view.Rules?.WeaponBadge(true, true) ?? "已装备";
            card.badgeBackground.gameObject.SetActive(true);
            card.badgeBackground.color = WeaponArsenalView.Blue;
            card.button.interactable = false;
            if (view.weaponCards.Length > 1) view.weaponCards[1].button.gameObject.SetActive(false);
        }

        private static void PaintOpticCards(WeaponArsenalView view, byte weaponId, byte sightId, byte savedSight, bool editable)
        {
            byte[] supported = WeaponLoadoutRules.SupportedSights(weaponId);
            for (int i = 0; i < view.attachmentCards.Length; i++)
            {
                WeaponArsenalView.ItemCard card = view.attachmentCards[i];
                bool visible = i < supported.Length;
                card.button.gameObject.SetActive(visible);
                if (!visible) continue;
                byte optionId = supported[i];
                card.title.text = WeaponLoadoutRules.SightNames[optionId];
                card.icon.texture = optionId < view.sightThumbs.Length ? view.sightThumbs[optionId] : null;
                PaintAttachmentCardBadge(view.Rules, card, sightId == optionId, savedSight == optionId, optionId == 0, editable);
            }
        }

        private static void PaintDualOptionCards(WeaponArsenalView view, string[] names, Texture2D[] thumbs, byte activeId, byte savedId, bool editable)
        {
            for (int i = 0; i < view.attachmentCards.Length; i++)
            {
                WeaponArsenalView.ItemCard card = view.attachmentCards[i];
                bool visible = i < 2;
                card.button.gameObject.SetActive(visible);
                if (!visible) continue;
                card.title.text = names[i];
                card.icon.texture = i < thumbs.Length ? thumbs[i] : null;
                PaintAttachmentCardBadge(view.Rules, card, activeId == i, savedId == i, i == 0, editable);
            }
        }

        private static void ApplyAttachmentSummary(WeaponArsenalView view, in AttachmentSummarySnapshot summary)
        {
            view.modSummaryTitle.text = summary.Title;
            view.modPillA.text = summary.PillA;
            view.modPillB.text = summary.PillB;
            view.modPillBBg.color = summary.HighlightPositivePill ? GREEN_FILL : SOFT_PILL;
            view.modPillB.color = summary.HighlightPositivePill ? GREEN_TEXT : WeaponArsenalView.Blue;
            view.modPillC.text = summary.PillC;
        }

        private static void PaintAttachmentCardBadge(FPS.Contracts.ILobbyPresentation rules, WeaponArsenalView.ItemCard card, bool selected, bool equipped, bool isDefault, bool editable)
        {
            string badge = rules?.AttachmentBadge(selected, equipped, isDefault) ?? WeaponStatCalculator.ResolveAttachmentBadge(selected, equipped, isDefault);
            card.border.color = selected ? WeaponArsenalView.Blue : BORDER_IDLE;
            card.badge.text = badge;
            card.badgeBackground.gameObject.SetActive(badge.Length > 0);
            card.badgeBackground.color = selected && !equipped ? WeaponArsenalView.Blue : BADGE_SAVED;
            card.button.interactable = editable;
        }

        private static void SetStatBar(WeaponArsenalView.StatBar[] bars, int index, string label, string value, float normalized)
        {
            if (bars == null || index < 0 || index >= bars.Length) return;
            bars[index].label.text = label;
            bars[index].value.text = value;
            bars[index].fill.fillAmount = Mathf.Clamp01(normalized);
        }
    }

    /// <summary>军械库页签导航、三维预览模式切换条与热点标签协调器。</summary>
    internal sealed class WeaponArsenalOverlayPainter
    {
        private static readonly Color PRESET_IDLE = new Color32(34, 86, 178, 255);
        private static readonly Color RAIL_IDLE = new Color32(25, 62, 136, 255);

        private Transform[] _railMarkers = System.Array.Empty<Transform>();
        private RawImage[] _railIcons = System.Array.Empty<RawImage>();

        public void CacheNodes(Button[] railButtons)
        {
            if (railButtons == null) return;
            _railMarkers = new Transform[railButtons.Length];
            _railIcons = new RawImage[railButtons.Length];
            for (int i = 0; i < railButtons.Length; i++)
            {
                if (railButtons[i] == null) continue;
                _railMarkers[i] = railButtons[i].transform.Find("Selected");
                Transform iconNode = railButtons[i].transform.Find("Icon");
                if (iconNode != null) iconNode.TryGetComponent(out _railIcons[i]);
            }
        }

        public void PaintAll(
            WeaponArsenalView view, WeaponArsenalChartGenerator charts,
            PvpLoadoutData current, PvpLoadoutData saved, CharacterAppearanceData appearance, bool editable)
        {
            byte weaponId = WeaponLoadoutRules.WeaponIdForSlot(current, view.EditingSlot);
            byte sightId = WeaponLoadoutRules.SightForSlot(current, view.EditingSlot);
            byte muzzleId = WeaponLoadoutRules.MuzzleForSlot(current, view.EditingSlot);
            byte underId = WeaponLoadoutRules.UnderbarrelForSlot(current, view.EditingSlot);

            bool isAttachment = view.SelectedTab == WeaponArsenalTab.Optic || view.SelectedTab == WeaponArsenalTab.Muzzle || view.SelectedTab == WeaponArsenalTab.Underbarrel;
            bool isBallistics = view.SelectedTab == WeaponArsenalTab.Ballistics;
            bool isWeapon = !isAttachment && !isBallistics;

            view.headerTitle.text = isAttachment ? "配件改装 · " + WeaponLoadoutRules.WeaponName(weaponId) : "武器配装";
            view.sectionHeading.text = isBallistics ? "当前配装" : WeaponLoadoutRules.Tabs[(int)view.SelectedTab];
            PaintPresetsAndRails(view, WeaponLoadoutRules.ActivePreset(current), editable);

            view.weaponSubPanel.SetActive(isWeapon);
            view.attachmentSubPanel.SetActive(isAttachment);
            view.ballisticsSubPanel.SetActive(isBallistics);

            if (isWeapon) WeaponArsenalCardPainter.PaintWeaponSubPanel(view, current, saved, weaponId, muzzleId, underId, editable);
            else if (isAttachment) WeaponArsenalCardPainter.PaintAttachmentSubPanel(view, saved, weaponId, sightId, muzzleId, underId, editable);
            else WeaponArsenalCardPainter.PaintBallisticsSubPanel(view, charts, current, weaponId, muzzleId, underId);

            PaintPreviewOverlay(view, charts, current, appearance, sightId, muzzleId, underId);
        }

        private void PaintPresetsAndRails(WeaponArsenalView view, int activePreset, bool editable)
        {
            for (int i = 0; i < view.presetButtons.Length; i++)
            {
                WeaponArsenalCardPainter.HighlightButton(view.presetButtons[i], i == activePreset, WeaponArsenalView.Yellow, WeaponArsenalView.Ink, PRESET_IDLE, Color.white);
                if (view.presetButtons[i] != null) view.presetButtons[i].interactable = editable;
            }
            for (int i = 0; i < view.railButtons.Length; i++)
            {
                bool active = i == (int)view.SelectedTab;
                WeaponArsenalCardPainter.HighlightButton(view.railButtons[i], active, WeaponArsenalView.Paper, WeaponArsenalView.Ink, RAIL_IDLE, Color.white);
                if (i < _railIcons.Length && _railIcons[i] != null) _railIcons[i].color = active ? WeaponArsenalView.Ink : Color.white;
                if (i < _railMarkers.Length && _railMarkers[i] != null) _railMarkers[i].gameObject.SetActive(active);
            }
        }

        private static void PaintPreviewOverlay(
            WeaponArsenalView view, WeaponArsenalChartGenerator charts,
            PvpLoadoutData current, CharacterAppearanceData appearance, byte sightId, byte muzzleId, byte underId)
        {
            if (view.preview == null) return;
            view.preview.ApplyState(appearance, current, view.EditingSlot);
            WeaponArsenalCardPainter.HighlightButton(view.characterModeButton, view.preview.Mode == ArsenalPreviewMode.CharacterHold, WeaponArsenalView.Blue, Color.white, WeaponArsenalView.Paper, WeaponArsenalView.Ink);
            WeaponArsenalCardPainter.HighlightButton(view.benchModeButton, view.preview.Mode == ArsenalPreviewMode.GunBench, WeaponArsenalView.Yellow, WeaponArsenalView.Ink, WeaponArsenalView.Paper, WeaponArsenalView.Ink);
            WeaponArsenalCardPainter.HighlightButton(view.firstPersonModeButton, view.preview.Mode == ArsenalPreviewMode.FirstPerson, WeaponArsenalView.Blue, Color.white, WeaponArsenalView.Paper, WeaponArsenalView.Ink);

            bool firstPerson = view.preview.Mode == ArsenalPreviewMode.FirstPerson;
            if (view.fpSubBar != null) view.fpSubBar.SetActive(firstPerson);
            if (firstPerson)
            {
                WeaponArsenalCardPainter.HighlightButton(view.fpInspectButton, !view.preview.FirstPersonAim, WeaponArsenalView.Blue, Color.white, WeaponArsenalView.Paper, WeaponArsenalView.Ink);
                WeaponArsenalCardPainter.HighlightButton(view.fpAdsButton, view.preview.FirstPersonAim, WeaponArsenalView.Blue, Color.white, WeaponArsenalView.Paper, WeaponArsenalView.Ink);
            }

            bool showReticle = view.SelectedTab == WeaponArsenalTab.Optic || view.preview.Mode == ArsenalPreviewMode.GunBench;
            if (view.reticleInset != null) view.reticleInset.SetActive(showReticle);
            if (showReticle && view.reticleImage != null)
            {
                if (view.reticleZoomText != null) view.reticleZoomText.text = view.Rules?.Zoom(sightId) ?? WeaponStatCalculator.ResolveReticleZoomTag(sightId);
                view.reticleImage.texture = charts.GetOrRenderReticle(sightId);
            }

            bool showCallouts = view.preview.Mode == ArsenalPreviewMode.GunBench;
            if (view.benchCalloutsRoot != null) view.benchCalloutsRoot.SetActive(showCallouts);
            if (showCallouts)
            {
                view.calloutOpticLabel.text = "光学瞄具：" + WeaponLoadoutRules.SightShortNames[sightId];
                view.calloutMuzzleLabel.text = "枪口：" + WeaponLoadoutRules.MuzzleShortNames[muzzleId];
                view.calloutUnderLabel.text = "下挂：" + WeaponLoadoutRules.UnderbarrelShortNames[underId];
            }
            view.dragHint.text = view.Rules?.Drag(view.preview.Mode == ArsenalPreviewMode.FirstPerson,
                view.preview.Mode == ArsenalPreviewMode.GunBench) ?? WeaponStatCalculator.ResolveDragHint(view.preview.Mode);
        }
    }
}
