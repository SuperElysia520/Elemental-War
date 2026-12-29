using System.Collections.Generic;
using FPS.Settings;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>方案 C 房间列表「创建房间参数弹窗」与「密码房验证弹窗」编辑器节点构建器。</summary>
internal static class RoomListModalsBuilder
{
    private const int CAPACITY_COUNT = 4;

    public static RoomCreateModalView BuildCreateModal(Transform stage)
    {
        RectTransform modalRoot = RoomListUiKit.CreateRect(stage, "CreateRoomModal", new Rect(0f, 0f, 1920f, 1080f));
        SettingsShape dimmer = RoomListUiKit.CreateShape(modalRoot, "Backdrop", new Rect(0f, 0f, 1920f, 1080f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.ModalDimmer, IsRaycastTarget = true });
        RoomListUiKit.StretchFull(dimmer.rectTransform);
        UnityEngine.UI.Button backdropBtn = RoomListUiKit.AttachStandardButton(dimmer);

        SettingsShape dialog = RoomListUiKit.CreateShape(modalRoot, "Dialog", new Rect(610f, 174f, 700f, 732f),
            new RoomListUiKit.ShapeSpec
            {
                Kind = SettingsShape.ShapeKind.Panel,
                FillColor = RoomListThemePalette.CardSurface,
                Bevel = 22f,
                HasOutline = true,
                OutlineColor = RoomListThemePalette.CardAccentBorder,
                OutlineStroke = 2f,
                IsRaycastTarget = true
            });

        BuildModalHeader(dialog.transform, 700f, "创建战术房间", false);

        RoomListUiKit.CreateLabel(dialog.transform, "NameCaption", new Rect(40f, 96f, 620f, 30f),
            new RoomListUiKit.LabelSpec { Text = "房间名称", FontSize = 21, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft });
        TMP_InputField nameInput = RoomListUiKit.CreateInputField(dialog.transform, "RoomNameInput", new Rect(40f, 132f, 620f, 54f),
            new RoomListUiKit.InputSpec { Placeholder = "输入房间名称（最多24字）", MaxLength = RoomListConstants.MAX_ROOM_NAME_LENGTH, FontSize = 21, LeftPadding = 16f, RightPadding = 16f });

        RoomListUiKit.CreateLabel(dialog.transform, "MapCaption", new Rect(40f, 206f, 620f, 30f),
            new RoomListUiKit.LabelSpec { Text = "作战地图", FontSize = 21, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft });
        TMP_Dropdown mapDropdown = BuildMapDropdown(dialog.transform, new Rect(40f, 242f, 620f, 54f));

        RoomListUiKit.CreateLabel(dialog.transform, "CapacityCaption", new Rect(40f, 316f, 620f, 30f),
            new RoomListUiKit.LabelSpec { Text = "队伍人数上限", FontSize = 21, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft });

        var capButtons = new UnityEngine.UI.Button[CAPACITY_COUNT];
        var capBgs = new UnityEngine.UI.Graphic[CAPACITY_COUNT];
        var capLabels = new TMP_Text[CAPACITY_COUNT];
        for (int i = 0; i < CAPACITY_COUNT; i++)
        {
            int cap = RoomListConstants.MIN_PARTY_CAPACITY + i;
            bool isDefault = cap == RoomListConstants.MAX_PARTY_CAPACITY;
            UnityEngine.UI.Button btn = RoomListUiKit.CreateButton(dialog.transform, "Cap" + cap, new Rect(40f + i * 159f, 352f, 143f, 52f),
                new RoomListUiKit.ButtonSpec
                {
                    Caption = cap + " 人",
                    FontSize = 22,
                    FillColor = isDefault ? RoomListThemePalette.PrimaryYellow : RoomListThemePalette.InputSurface,
                    TextColor = RoomListThemePalette.NavyInk,
                    BorderColor = RoomListThemePalette.CardBorder,
                    Bevel = 10f
                });
            capButtons[i] = btn;
            capBgs[i] = btn.targetGraphic;
            capLabels[i] = btn.transform.Find("Label").GetComponent<TMP_Text>();
        }

        RoomListUiKit.CreateLabel(dialog.transform, "PasswordCaption", new Rect(40f, 426f, 620f, 30f),
            new RoomListUiKit.LabelSpec { Text = "房间密码（选填，留空为公开房间）", FontSize = 21, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft });
        TMP_InputField pwdInput = RoomListUiKit.CreateInputField(dialog.transform, "PasswordInput", new Rect(40f, 462f, 620f, 54f),
            new RoomListUiKit.InputSpec { Placeholder = "1~16位字母或数字，留空则不设密码", MaxLength = RoomListConstants.MAX_PASSWORD_LENGTH, FontSize = 21, LeftPadding = 16f, RightPadding = 16f });

        TextMeshProUGUI errorText = RoomListUiKit.CreateLabel(dialog.transform, "ErrorText", new Rect(40f, 546f, 620f, 36f),
            new RoomListUiKit.LabelSpec { Text = string.Empty, FontSize = 19, TextColor = RoomListThemePalette.ErrorRed, Alignment = TextAlignmentOptions.Center });
        errorText.gameObject.SetActive(false);

        UnityEngine.UI.Button cancelBtn = RoomListUiKit.CreateButton(dialog.transform, "CancelBtn", new Rect(136f, 626f, 186f, 58f),
            new RoomListUiKit.ButtonSpec { Caption = "取消", FontSize = 23, FillColor = Color.white, TextColor = RoomListThemePalette.NavyInk, BorderColor = RoomListThemePalette.CardAccentBorder, Bevel = 12f });
        UnityEngine.UI.Button confirmBtn = RoomListUiKit.CreateButton(dialog.transform, "ConfirmBtn", new Rect(352f, 626f, 216f, 58f),
            new RoomListUiKit.ButtonSpec { Caption = "确认创建", FontSize = 24, FillColor = RoomListThemePalette.PrimaryYellow, TextColor = RoomListThemePalette.NavyInk, BorderColor = Color.clear, Bevel = 12f });

        // 确保下拉展开模板渲染在后续同级表单控件上方。
        mapDropdown.transform.SetAsLastSibling();

        RoomCreateModalView modalView = modalRoot.gameObject.AddComponent<RoomCreateModalView>();
        var so = new SerializedObject(modalView);
        so.FindProperty("_roomNameInput").objectReferenceValue = nameInput;
        so.FindProperty("_mapDropdown").objectReferenceValue = mapDropdown;
        so.FindProperty("_passwordInput").objectReferenceValue = pwdInput;
        so.FindProperty("_errorText").objectReferenceValue = errorText;
        so.FindProperty("_confirmButton").objectReferenceValue = confirmBtn;
        so.FindProperty("_cancelButton").objectReferenceValue = cancelBtn;
        so.FindProperty("_backdropCloseButton").objectReferenceValue = backdropBtn;
        AssignArray(so.FindProperty("_capacityButtons"), capButtons);
        AssignArray(so.FindProperty("_capacityBackgrounds"), capBgs);
        AssignArray(so.FindProperty("_capacityLabels"), capLabels);
        so.ApplyModifiedPropertiesWithoutUndo();

        modalRoot.gameObject.SetActive(false);
        return modalView;
    }

    public static RoomPasswordModalView BuildPasswordModal(Transform stage)
    {
        RectTransform modalRoot = RoomListUiKit.CreateRect(stage, "PasswordJoinModal", new Rect(0f, 0f, 1920f, 1080f));
        SettingsShape dimmer = RoomListUiKit.CreateShape(modalRoot, "Backdrop", new Rect(0f, 0f, 1920f, 1080f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.ModalDimmer, IsRaycastTarget = true });
        RoomListUiKit.StretchFull(dimmer.rectTransform);
        UnityEngine.UI.Button backdropBtn = RoomListUiKit.AttachStandardButton(dimmer);

        SettingsShape dialog = RoomListUiKit.CreateShape(modalRoot, "Dialog", new Rect(650f, 314f, 620f, 432f),
            new RoomListUiKit.ShapeSpec
            {
                Kind = SettingsShape.ShapeKind.Panel,
                FillColor = RoomListThemePalette.CardSurface,
                Bevel = 22f,
                HasOutline = true,
                OutlineColor = RoomListThemePalette.CardAccentBorder,
                OutlineStroke = 2f,
                IsRaycastTarget = true
            });

        BuildModalHeader(dialog.transform, 620f, "输入房间密码", true);

        TextMeshProUGUI roomTitle = RoomListUiKit.CreateLabel(dialog.transform, "RoomTitle", new Rect(40f, 96f, 540f, 36f),
            new RoomListUiKit.LabelSpec { Text = "加密房间", FontSize = 23, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft });

        TMP_InputField pwdInput = RoomListUiKit.CreateInputField(dialog.transform, "PasswordInput", new Rect(40f, 150f, 540f, 58f),
            new RoomListUiKit.InputSpec { Placeholder = "请输入 1~16 位房间密码...", MaxLength = RoomListConstants.MAX_PASSWORD_LENGTH, FontSize = 22, LeftPadding = 16f, RightPadding = 16f });

        TextMeshProUGUI errorText = RoomListUiKit.CreateLabel(dialog.transform, "ErrorText", new Rect(40f, 228f, 540f, 36f),
            new RoomListUiKit.LabelSpec { Text = string.Empty, FontSize = 19, TextColor = RoomListThemePalette.ErrorRed, Alignment = TextAlignmentOptions.Center });
        errorText.gameObject.SetActive(false);

        UnityEngine.UI.Button cancelBtn = RoomListUiKit.CreateButton(dialog.transform, "CancelBtn", new Rect(104f, 332f, 178f, 56f),
            new RoomListUiKit.ButtonSpec { Caption = "取消", FontSize = 22, FillColor = Color.white, TextColor = RoomListThemePalette.NavyInk, BorderColor = RoomListThemePalette.CardAccentBorder, Bevel = 12f });
        UnityEngine.UI.Button confirmBtn = RoomListUiKit.CreateButton(dialog.transform, "ConfirmBtn", new Rect(308f, 332f, 208f, 56f),
            new RoomListUiKit.ButtonSpec { Caption = "加入房间", FontSize = 23, FillColor = RoomListThemePalette.PrimaryYellow, TextColor = RoomListThemePalette.NavyInk, BorderColor = Color.clear, Bevel = 12f });

        RoomPasswordModalView modalView = modalRoot.gameObject.AddComponent<RoomPasswordModalView>();
        var so = new SerializedObject(modalView);
        so.FindProperty("_roomTitleText").objectReferenceValue = roomTitle;
        so.FindProperty("_passwordInput").objectReferenceValue = pwdInput;
        so.FindProperty("_errorText").objectReferenceValue = errorText;
        so.FindProperty("_confirmButton").objectReferenceValue = confirmBtn;
        so.FindProperty("_cancelButton").objectReferenceValue = cancelBtn;
        so.FindProperty("_backdropCloseButton").objectReferenceValue = backdropBtn;
        so.ApplyModifiedPropertiesWithoutUndo();

        modalRoot.gameObject.SetActive(false);
        return modalView;
    }

    private static void BuildModalHeader(Transform dialog, float width, string title, bool showLock)
    {
        SettingsShape bar = RoomListUiKit.CreateShape(dialog, "Header", new Rect(0f, 0f, width, 72f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.HeaderStart, Bevel = 0f });
        bar.gradient = true;
        bar.endColor = RoomListThemePalette.HeaderEnd;

        if (showLock)
        {
            RoomCardVectorIcon lockIcon = RoomListUiKit.CreateVectorIcon(bar.transform, "LockIcon", new Rect(32f, 21f, 28f, 30f), RoomCardVectorIcon.IconKind.Lock);
            lockIcon.color = RoomListThemePalette.PrimaryYellow;
        }
        else
        {
            SettingsShape slash = RoomListUiKit.CreateShape(bar.transform, "Slash", new Rect(36f, 20f, 8f, 32f),
                new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Panel, FillColor = RoomListThemePalette.PrimaryYellow });
            slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
        }

        RoomListUiKit.CreateLabel(bar.transform, "Title", new Rect(70f, 10f, width - 110f, 52f),
            new RoomListUiKit.LabelSpec { Text = title, FontSize = 30, TextColor = Color.white, Alignment = TextAlignmentOptions.MidlineLeft });
    }

    private static TMP_Dropdown BuildMapDropdown(Transform parent, Rect bounds)
    {
        SettingsShape box = RoomListUiKit.CreateShape(parent, "MapDropdown", bounds,
            new RoomListUiKit.ShapeSpec
            {
                Kind = SettingsShape.ShapeKind.RoundedPanel,
                FillColor = Color.white,
                Bevel = 11f,
                HasOutline = true,
                OutlineColor = RoomListThemePalette.CardBorder,
                OutlineStroke = 1.6f,
                IsRaycastTarget = true
            });
        TMP_Dropdown dropdown = box.gameObject.AddComponent<TMP_Dropdown>();
        dropdown.targetGraphic = box;

        TextMeshProUGUI caption = RoomListUiKit.CreateLabel(box.transform, "Label", new Rect(16f, 4f, bounds.width - 68f, bounds.height - 8f),
            new RoomListUiKit.LabelSpec { Text = RoomListConstants.DEFAULT_MAP_NAME, FontSize = 21, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft });

        SettingsShape caret = RoomListUiKit.CreateShape(box.transform, "Caret", new Rect(bounds.width - 42f, 18f, 22f, 18f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.Chevron, FillColor = RoomListThemePalette.PrimaryBlue });
        caret.stroke = 2.8f;

        SettingsShape templateShape = RoomListUiKit.CreateShape(box.transform, "Template", new Rect(0f, bounds.height + 6f, bounds.width, 168f),
            new RoomListUiKit.ShapeSpec
            {
                Kind = SettingsShape.ShapeKind.RoundedPanel,
                FillColor = Color.white,
                Bevel = 11f,
                HasOutline = true,
                OutlineColor = RoomListThemePalette.CardAccentBorder,
                OutlineStroke = 1.8f,
                IsRaycastTarget = true
            });
        UnityEngine.UI.ScrollRect scroll = templateShape.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;

        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.RectMask2D)).GetComponent<RectTransform>();
        viewport.SetParent(templateShape.transform, false);
        RoomListUiKit.StretchFull(viewport, 3f);
        viewport.GetComponent<UnityEngine.UI.Image>().color = Color.clear;

        var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 48f);

        var item = new GameObject("Item", typeof(RectTransform), typeof(UnityEngine.UI.Toggle)).GetComponent<RectTransform>();
        item.SetParent(content, false);
        item.anchorMin = new Vector2(0f, 0.5f);
        item.anchorMax = new Vector2(1f, 0.5f);
        item.sizeDelta = new Vector2(0f, 46f);

        SettingsShape itemBg = RoomListUiKit.CreateShape(item, "ItemBackground", new Rect(0f, 0f, 100f, 46f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = RoomListThemePalette.InputSurface, Bevel = 6f, IsRaycastTarget = true });
        RoomListUiKit.StretchFull(itemBg.rectTransform, 2f);

        SettingsShape itemCheck = RoomListUiKit.CreateShape(item, "ItemCheckmark", new Rect(4f, 6f, 6f, 34f),
            new RoomListUiKit.ShapeSpec { Kind = SettingsShape.ShapeKind.RoundedPanel, FillColor = RoomListThemePalette.PrimaryYellow, Bevel = 3f });

        TextMeshProUGUI itemLabel = RoomListUiKit.CreateLabel(item, "ItemLabel", new Rect(20f, 0f, bounds.width - 36f, 46f),
            new RoomListUiKit.LabelSpec { Text = RoomListConstants.DEFAULT_MAP_NAME, FontSize = 20, TextColor = RoomListThemePalette.NavyInk, Alignment = TextAlignmentOptions.MidlineLeft });
        itemLabel.rectTransform.anchorMin = Vector2.zero;
        itemLabel.rectTransform.anchorMax = Vector2.one;
        itemLabel.rectTransform.offsetMin = new Vector2(20f, 2f);
        itemLabel.rectTransform.offsetMax = new Vector2(-12f, -2f);

        UnityEngine.UI.Toggle toggle = item.GetComponent<UnityEngine.UI.Toggle>();
        toggle.targetGraphic = itemBg;
        toggle.graphic = itemCheck;
        toggle.isOn = true;

        scroll.viewport = viewport;
        scroll.content = content;
        dropdown.template = templateShape.rectTransform;
        dropdown.captionText = caption;
        dropdown.itemText = itemLabel;
        dropdown.options = new List<TMP_Dropdown.OptionData> { new TMP_Dropdown.OptionData(RoomListConstants.DEFAULT_MAP_NAME) };
        templateShape.gameObject.SetActive(false);
        return dropdown;
    }

    private static void AssignArray<T>(SerializedProperty prop, T[] items) where T : Object
    {
        prop.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }
}
