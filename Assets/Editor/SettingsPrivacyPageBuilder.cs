using FPS.Settings;
using UnityEngine;

/// <summary>编辑器专用构建器：按蓝金大厅视觉规范构建“隐私与账号”页的账号卡片与附加操作行。</summary>
internal static class SettingsPrivacyPageBuilder
{
    private static readonly Color CardFill = new Color(0.57f, 0.83f, 1f, 0.30f);
    private static readonly Color RowFill = new Color(0.57f, 0.83f, 1f, 0.25f);
    private static readonly Color BorderIce = new Color(0.78f, 0.94f, 1f, 0.65f);
    private static readonly Color SectionCyan = new Color32(80, 242, 243, 255);

    public static SettingsPrivacyAccountView BuildAccountCard(RectTransform content, Font bodyFont, Font headingFont)
    {
        var card = CreateRect("AccountSummaryCard", content, 0f, 0f, 1429f, 112f);
        SetLayoutHeight(card.gameObject, 112f);
        CreateRoundedFill("Background", card, CardFill, 15f);
        CreateRoundedBorder("Border", card, 15f, 1.6f);

        var view = card.gameObject.AddComponent<SettingsPrivacyAccountView>();
        var bindings = new PrivacyAccountViewBindings();
        BuildAvatarWidget(card, headingFont, ref bindings);
        BuildIdentityTexts(card, bodyFont, ref bindings);
        BuildSessionButtons(card, headingFont, ref bindings);
        view.ApplyEditorBindings(bindings);
        return view;
    }

    public static void BuildBottomActionRows(
        RectTransform content, Font bodyFont,
        out UnityEngine.UI.Button openBlockedBtn, out UnityEngine.UI.Button clearCacheBtn)
    {
        openBlockedBtn = BuildRightAnchoredActionRow(
            content, bodyFont, "BlockedListActionRow", "黑名单管理",
            "查看或解除已拉黑的玩家（与大厅社交黑名单实时互通）。", "查看黑名单");
        clearCacheBtn = BuildRightAnchoredActionRow(
            content, bodyFont, "ClearCacheActionRow", "清除本地缓存",
            "清理本地临时缓存文件，不会影响云端账号档案与键位设置。", "清理本地缓存");
    }

    public static RectTransform CreateLobbySectionHeader(RectTransform content, string pair, int index, Font headingFont)
    {
        string title = pair.Split('|')[0];
        var header = CreateRect("Section" + (index + 1), content, 0f, 0f, 1429f, 50f);
        SetLayoutHeight(header.gameObject, 50f);
        CreateShape("Glyph", header, 0f, 12f, 7f, 27f, SectionCyan, 4f);
        var label = CreateText("Chinese", header, title, 22f, 3f, 700f, 44f, 27, headingFont, SettingsPalette.White);
        label.alignment = TextAnchor.MiddleLeft;
        return header;
    }

    private static void BuildAvatarWidget(RectTransform card, Font headingFont, ref PrivacyAccountViewBindings bindings)
    {
        var frame = CreateRect("AvatarFrame", card, 22f, 18f, 76f, 76f);
        var bg = CreateShape("Fill", frame, 0f, 0f, 76f, 76f, SettingsPalette.Control, 14f);
        Stretch(bg.rectTransform, 0f);
        CreateRoundedBorder("Border", frame, 14f, 1.8f);
        bindings.avatarInitialText = CreateText("AvatarInitial", frame, "E", 0f, 0f, 76f, 76f, 36, headingFont, SettingsPalette.White);
        bindings.avatarInitialText.alignment = TextAnchor.MiddleCenter;

        var imgRect = CreateRect("AvatarImage", frame, 4f, 4f, 68f, 68f);
        var img = imgRect.gameObject.AddComponent<UnityEngine.UI.Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.enabled = false;
        bindings.avatarImage = img;
    }

    private static void BuildIdentityTexts(RectTransform card, Font bodyFont, ref PrivacyAccountViewBindings bindings)
    {
        bindings.playerNameText = CreateText("PlayerName", card, "Elysia", 118f, 16f, 120f, 38f, 27, bodyFont, SettingsPalette.White);
        bindings.onlineDot = CreateShape("OnlineDot", card, 224f, 29f, 12f, 12f, SettingsPalette.Secondary, 6f);
        bindings.onlineStateText = CreateText("OnlineState", card, "本地预览", 244f, 18f, 140f, 34f, 19, bodyFont, SettingsPalette.Secondary);

        bindings.uidText = CreateText("UidText", card, "UID: 100****91", 118f, 60f, 235f, 34f, 20, bodyFont, SettingsPalette.Secondary);
        bindings.toggleUidMaskButton = CreateLeftButton("ToggleUidButton", card, "显示", 358f, 60f, 78f, 34f, bodyFont, 18, out bindings.toggleUidMaskLabel);
        bindings.copyUidButton = CreateLeftButton("CopyUidButton", card, "复制", 446f, 60f, 78f, 34f, bodyFont, 18, out _);
    }

    private static void BuildSessionButtons(RectTransform card, Font headingFont, ref PrivacyAccountViewBindings bindings)
    {
        bindings.switchAccountButton = CreateRightSessionButton(
            "SwitchAccountButton", card, "切换账号", -240f, 210f, 60f,
            SettingsPalette.Gold, SettingsPalette.GoldEnd, SettingsPalette.Navy, headingFont);
        bindings.quitGameButton = CreateRightSessionButton(
            "QuitGameButton", card, "退出游戏", -18f, 210f, 60f,
            SettingsPalette.Danger, SettingsPalette.DangerEnd, SettingsPalette.White, headingFont);
    }

    private static UnityEngine.UI.Button BuildRightAnchoredActionRow(
        RectTransform content, Font bodyFont, string rowName, string title, string hint, string buttonText)
    {
        var row = CreateRect(rowName, content, 0f, 0f, 1429f, 92f);
        SetLayoutHeight(row.gameObject, 92f);
        CreateRoundedFill("Background", row, RowFill, 13f);
        CreateText("Label", row, title, 22f, 10f, 740f, 40f, 25, bodyFont, SettingsPalette.White);
        CreateText("Hint", row, hint, 22f, 52f, 740f, 26f, 16, bodyFont, SettingsPalette.Secondary);
        var btn = CreateLeftButton("ActionButton", row, buttonText, 0f, 0f, 340f, 52f, bodyFont, 22, out _);
        AnchorRightCenter((RectTransform)btn.transform, -18f, 340f, 52f);
        return btn;
    }

    private static UnityEngine.UI.Button CreateRightSessionButton(
        string name, Transform parent, string label, float rightOffset, float w, float h,
        Color startColor, Color endColor, Color textColor, Font font)
    {
        var btn = CreateLeftButton(name, parent, label, 0f, 0f, w, h, font, 29, out var text);
        AnchorRightCenter((RectTransform)btn.transform, rightOffset, w, h);
        var fill = (SettingsShape)btn.targetGraphic;
        fill.color = startColor; fill.gradient = true; fill.verticalGradient = true; fill.endColor = endColor; fill.bevel = 14f;
        text.color = textColor;
        return btn;
    }

    private static void AnchorRightCenter(RectTransform rect, float rightOffset, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(rightOffset, 0f);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static UnityEngine.UI.Button CreateLeftButton(
        string name, Transform parent, string label, float x, float y, float w, float h,
        Font font, int fontSize, out UnityEngine.UI.Text labelText)
    {
        var fill = CreateShape(name, parent, x, y, w, h, SettingsPalette.Control, 11f);
        fill.raycastTarget = true;
        CreateRoundedBorder("Border", fill.transform, 11f, 1.6f);
        var btn = fill.gameObject.AddComponent<UnityEngine.UI.Button>();
        btn.targetGraphic = fill;
        ApplyButtonTint(btn);
        labelText = CreateText("Label", fill.transform, label, 4f, 0f, w - 8f, h, fontSize, font, SettingsPalette.White);
        labelText.alignment = TextAnchor.MiddleCenter;
        return btn;
    }

    internal static void ApplyButtonTint(UnityEngine.UI.Button button)
    {
        var colors = button.colors;
        colors.normalColor = Color.white; colors.selectedColor = Color.white; colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.82f, 0.91f, 1f, 1f); colors.disabledColor = new Color(0.92f, 0.96f, 1f, 0.78f);
        colors.fadeDuration = 0.12f; button.colors = colors;
    }

    private static RectTransform CreateRect(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static SettingsShape CreateShape(string name, Transform parent, float x, float y, float w, float h, Color color, float radius)
    {
        var rect = CreateRect(name, parent, x, y, w, h);
        var shape = rect.gameObject.AddComponent<SettingsShape>();
        shape.shape = SettingsShape.ShapeKind.RoundedPanel; shape.bevel = radius; shape.color = color; shape.raycastTarget = false;
        return shape;
    }

    private static void CreateRoundedFill(string name, Transform parent, Color color, float radius)
    {
        var fill = CreateShape(name, parent, 0f, 0f, 100f, 100f, color, radius);
        Stretch(fill.rectTransform, 0f);
    }

    private static void CreateRoundedBorder(string name, Transform parent, float radius, float stroke)
    {
        var border = CreateShape(name, parent, 0f, 0f, 100f, 100f, BorderIce, radius);
        border.outline = true; border.stroke = stroke; Stretch(border.rectTransform, 1f);
    }

    private static UnityEngine.UI.Text CreateText(
        string name, Transform parent, string content, float x, float y, float w, float h, int size, Font font, Color color)
    {
        var rect = CreateRect(name, parent, x, y, w, h);
        var text = rect.gameObject.AddComponent<UnityEngine.UI.Text>();
        text.font = font; text.text = content; text.fontSize = size; text.color = color;
        text.alignment = TextAnchor.MiddleLeft; text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow; text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset); rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static void SetLayoutHeight(GameObject go, float height)
    {
        var element = go.GetComponent<UnityEngine.UI.LayoutElement>() ?? go.AddComponent<UnityEngine.UI.LayoutElement>();
        element.minHeight = element.preferredHeight = height; element.flexibleHeight = 0f;
    }
}
