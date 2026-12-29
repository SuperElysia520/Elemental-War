using FPS.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>构建后的深色毛玻璃通用弹窗节点引用快照（Data 值类型传输结构）。</summary>
    public struct DarkGlassDialogBindings
    {
        public Button BackdropButton;
        public Button ConfirmButton;
        public Button CancelButton;
        public TMP_Text TitleText;
        public TMP_Text BodyText;
    }

    /// <summary>深色毛玻璃通用弹窗节点工厂：统一供编辑器预制体升级与运行期兜底样式组装复用。</summary>
    public static class LobbyDialogStyleFactory
    {
        public const string CARD_ROOT_NAME = "DarkGlassModalCard";
        private const float CARD_WIDTH = 592f;
        private const float CARD_HEIGHT = 296f;
        private const float CARD_RADIUS = 16f;
        private const float HEADER_HEIGHT = 56f;
        private const float ACCENT_HEIGHT = 3f;
        private const float BUTTON_WIDTH = 192f;
        private const float SINGLE_BUTTON_WIDTH = 224f;
        private const float BUTTON_HEIGHT = 50f;
        private const float BUTTON_HALF_GAP = 108f;
        private const float FOOTER_BOTTOM_OFFSET = 26f;

        /// <summary>将弹窗根节点归一化为全屏拉伸布局，消除旧场景实例残留的偏移坐标覆盖，由视图初始化或展示时调用。</summary>
        public static void NormalizeRootRect(RectTransform rootRect)
        {
            if (rootRect == null) return;
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.anchoredPosition = Vector2.zero;
            rootRect.sizeDelta = Vector2.zero;
            rootRect.localScale = Vector3.one;
        }

        /// <summary>在指定弹窗根节点下原地重建深色毛玻璃遮罩、卡片、标题与确认取消按钮层级，由构建器或视图兜底初始化调用。</summary>
        public static DarkGlassDialogBindings RebuildHierarchy(RectTransform rootRect, TMP_FontAsset font, bool hasCancelButton)
        {
            NormalizeRootRect(rootRect);
            DisableLegacyRootGraphic(rootRect.gameObject);
            ClearAllChildren(rootRect);

            Button backdropBtn = BuildBackdrop(rootRect);
            BuildCardShadow(rootRect);
            RectTransform card = BuildCardSurface(rootRect);
            TMP_Text titleText = BuildHeader(card, font, hasCancelButton);
            TMP_Text bodyText = BuildBody(card, font);
            BuildFooterButtons(card, font, hasCancelButton, out Button confirmBtn);
            Button cancelBtn = hasCancelButton ? BuildCancelButton(card, font) : null;

            return new DarkGlassDialogBindings
            {
                BackdropButton = backdropBtn,
                ConfirmButton = confirmBtn,
                CancelButton = cancelBtn,
                TitleText = titleText,
                BodyText = bodyText
            };
        }

        private static void DisableLegacyRootGraphic(GameObject rootObject)
        {
            if (rootObject.TryGetComponent(out Graphic legacyGraphic))
                legacyGraphic.enabled = false;
        }

        private static void ClearAllChildren(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                if (Application.isPlaying) Object.Destroy(child);
                else Object.DestroyImmediate(child);
            }
        }

        private static Button BuildBackdrop(RectTransform rootRect)
        {
            RectPlacementSpec stretch = new RectPlacementSpec(Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform rect = DarkGlassRuntimeUiPrimitives.CreateRect("DarkBackdrop", rootRect, in stretch);
            SettingsShape dimmer = DarkGlassRuntimeUiPrimitives.AddShape(
                rect.gameObject, SettingsShape.ShapeKind.Panel, PvpDarkGlassTheme.GlassOverlayDim, new Vector2(0f, 1f));
            Button button = rect.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = dimmer;
            return button;
        }

        private static void BuildCardShadow(RectTransform rootRect)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            RectPlacementSpec shadowSpec = new RectPlacementSpec(
                center, center, new Vector2(0f, -8f), new Vector2(CARD_WIDTH + 12f, CARD_HEIGHT + 12f));
            RectTransform shadow = DarkGlassRuntimeUiPrimitives.CreateRect("CardShadow", rootRect, in shadowSpec);
            DarkGlassRuntimeUiPrimitives.AddShape(
                shadow.gameObject, SettingsShape.ShapeKind.RoundedPanel, new Color32(2, 6, 14, 158), new Vector2(CARD_RADIUS + 2f, 0f));
        }

        private static RectTransform BuildCardSurface(RectTransform rootRect)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            RectPlacementSpec cardSpec = new RectPlacementSpec(center, center, Vector2.zero, new Vector2(CARD_WIDTH, CARD_HEIGHT));
            RectTransform card = DarkGlassRuntimeUiPrimitives.CreateRect(CARD_ROOT_NAME, rootRect, in cardSpec);
            DarkGlassRuntimeUiPrimitives.AddShape(
                card.gameObject, SettingsShape.ShapeKind.RoundedPanel, PvpDarkGlassTheme.GlassDeep, new Vector2(CARD_RADIUS, 1f));
            DarkGlassRuntimeUiPrimitives.AddOutlineBorder(card, PvpDarkGlassTheme.BorderCyan, CARD_RADIUS, 1.6f);
            return card;
        }

        private static TMP_Text BuildHeader(RectTransform card, TMP_FontAsset font, bool hasCancelButton)
        {
            RectPlacementSpec headSpec = new RectPlacementSpec(
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -HEADER_HEIGHT * 0.5f), new Vector2(0f, HEADER_HEIGHT));
            RectTransform header = DarkGlassRuntimeUiPrimitives.CreateRect("Header", card, in headSpec);
            DarkGlassRuntimeUiPrimitives.AddShape(
                header.gameObject, SettingsShape.ShapeKind.RoundedPanel, PvpDarkGlassTheme.GlassHeader, new Vector2(CARD_RADIUS, 0f));

            RectPlacementSpec accSpec = new RectPlacementSpec(
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -ACCENT_HEIGHT * 0.5f), new Vector2(-20f, ACCENT_HEIGHT));
            RectTransform accent = DarkGlassRuntimeUiPrimitives.CreateRect("TopAccent", header, in accSpec);
            DarkGlassRuntimeUiPrimitives.AddShape(accent.gameObject, SettingsShape.ShapeKind.Panel, PvpDarkGlassTheme.AccentCyan, Vector2.zero);

            RectPlacementSpec padSpec = new RectPlacementSpec(Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-56f, 0f));
            RectTransform titleRect = DarkGlassRuntimeUiPrimitives.CreateRect("Title", header, in padSpec);
            string title = hasCancelButton ? ClientContentEvents.Labels.Question : ClientContentEvents.Labels.NoticeTitle;
            TMP_Text titleText = DarkGlassRuntimeUiPrimitives.AddTmpText(
                titleRect.gameObject, font, title, new TmpTextSpec(23f, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineLeft, true));

            RectTransform tagRect = DarkGlassRuntimeUiPrimitives.CreateRect("Tag", header, in padSpec);
            string tag = hasCancelButton ? "CONFIRM" : "NOTICE";
            DarkGlassRuntimeUiPrimitives.AddTmpText(
                tagRect.gameObject, font, tag, new TmpTextSpec(13.5f, PvpDarkGlassTheme.AccentCyan, TextAlignmentOptions.MidlineRight, true));
            return titleText;
        }

        private static TMP_Text BuildBody(RectTransform card, TMP_FontAsset font)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            RectPlacementSpec bodySpec = new RectPlacementSpec(center, center, new Vector2(0f, 12f), new Vector2(CARD_WIDTH - 76f, 126f));
            RectTransform bodyRect = DarkGlassRuntimeUiPrimitives.CreateRect("BodyMessage", card, in bodySpec);
            TMP_Text tmp = DarkGlassRuntimeUiPrimitives.AddTmpText(
                bodyRect.gameObject, font, string.Empty, new TmpTextSpec(23f, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.Center));
            tmp.enableWordWrapping = true;
            tmp.overflowMode = TextOverflowModes.Overflow;
            return tmp;
        }

        private static void BuildFooterButtons(RectTransform card, TMP_FontAsset font, bool hasCancel, out Button confirmBtn)
        {
            Rect box = hasCancel
                ? new Rect(BUTTON_HALF_GAP, FOOTER_BOTTOM_OFFSET, BUTTON_WIDTH, BUTTON_HEIGHT)
                : new Rect(0f, FOOTER_BOTTOM_OFFSET, SINGLE_BUTTON_WIDTH, BUTTON_HEIGHT);
            confirmBtn = DarkGlassRuntimeUiPrimitives.BuildTacticalButton(
                card, font, new TacticalButtonSpec("ConfirmButton", ClientContentEvents.Labels.ConfirmAction, box, true));
        }

        private static Button BuildCancelButton(RectTransform card, TMP_FontAsset font)
        {
            Rect box = new Rect(-BUTTON_HALF_GAP, FOOTER_BOTTOM_OFFSET, BUTTON_WIDTH, BUTTON_HEIGHT);
            return DarkGlassRuntimeUiPrimitives.BuildTacticalButton(
                card, font, new TacticalButtonSpec("CancelButton", ClientContentEvents.Labels.CancelAction, box, false));
        }
    }
}
