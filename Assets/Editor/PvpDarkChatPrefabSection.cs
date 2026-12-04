using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>方案B深色毛玻璃局内聊天区（布局2左中）、5秒重生面板与对局结算面板编辑器构建器（规则 §1 例外：Editor UI 构建类）。</summary>
internal static class PvpDarkChatPrefabSection
{
    public static PvpMatchChatView BuildMidLeftChat(Transform canvasRoot)
    {
        // Layout 2: Mid-Left (x: 32, y: 142 from bottom-left, sitting 18px above Bottom-Left Health Card!)
        var chatRoot = PvpDarkHudUiKit.NewRect("MidLeftChatPanel", canvasRoot, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(32f, 142f), new Vector2(440f, 276f));
        var rootGroup = chatRoot.gameObject.AddComponent<CanvasGroup>();
        var chatView = chatRoot.gameObject.AddComponent<PvpMatchChatView>();

        // 1. Active History Backdrop (visible only when typing)
        var backdropRect = PvpDarkHudUiKit.NewRect("HistoryBackdrop", chatRoot, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, -52f));
        backdropRect.offsetMin = new Vector2(0f, 52f);
        backdropRect.offsetMax = Vector2.zero;
        var backdropGroup = backdropRect.gameObject.AddComponent<CanvasGroup>();
        PvpDarkHudUiKit.AddDarkGlassCardChrome(backdropRect, PvpDarkGlassTheme.GlassDeep, PvpDarkGlassTheme.BorderCyan);

        var headerBar = PvpDarkHudUiKit.NewRect("HeaderBar", backdropRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 28f));
        PvpDarkHudUiKit.AddStretchImage("HeaderBg", headerBar, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.GlassHeader);
        var headerLeft = PvpDarkHudUiKit.NewRect("HeaderLeft", headerBar, new Vector2(0f, 0f), new Vector2(0.7f, 1f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), Vector2.zero);
        PvpDarkHudUiKit.AddTmp("Title", headerLeft, "消息记录 · 滚轮翻阅", 13f, FontStyles.Bold, PvpDarkGlassTheme.TextBlueTeam, TextAlignmentOptions.MidlineLeft);
        var headerRight = PvpDarkHudUiKit.NewRect("HeaderRight", headerBar, new Vector2(0.7f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), Vector2.zero);
        PvpDarkHudUiKit.AddTmp("EscHint", headerRight, "[ESC] 收起", 12.5f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.MidlineRight);

        // 2. ScrollView per ugui-scrollview-setup.md (ScrollRect -> Viewport[Image+RectMask2D] -> Content[VLG+CSF])
        var scrollRoot = PvpDarkHudUiKit.NewRect("HistoryScrollView", chatRoot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        scrollRoot.offsetMin = new Vector2(8f, 56f);
        scrollRoot.offsetMax = new Vector2(-8f, -32f);
        var textGroup = scrollRoot.gameObject.AddComponent<CanvasGroup>();
        textGroup.blocksRaycasts = false;
        var scrollRect = scrollRoot.gameObject.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 28f;

        var viewport = PvpDarkHudUiKit.NewRect("Viewport", scrollRoot, Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        var vpImg = viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0.004f);
        vpImg.raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = PvpDarkHudUiKit.NewRect("Content", viewport, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.spacing = 4f;
        vlg.padding = new RectOffset(4, 4, 4, 4);
        var csf = content.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.viewport = viewport;
        scrollRect.content = content;

        var pooledLines = BuildChatLinePool(content, PvpMatchChatLogic.MAX_HISTORY_COUNT);

        // 3. Passive Idle Hint
        var passiveRect = PvpDarkHudUiKit.NewRect("PassiveKeyHint", chatRoot, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(8f, 14f), new Vector2(260f, 24f));
        var passiveTmp = PvpDarkHudUiKit.AddTmp("Label", passiveRect, "[ENTER] 打开聊天", 13.5f, FontStyles.Bold, new Color(0.82f, 0.91f, 1f, 0.42f), TextAlignmentOptions.MidlineLeft);

        // 4. Active Input Composer Bar
        var composerRect = BuildComposerBar(chatRoot, out UnityEngine.UI.Button chanBtn, out UnityEngine.UI.Image chanBg, out TMP_Text chanTxt, out TMP_InputField inputField, out TMP_Text countTxt);

        var so = new SerializedObject(chatView);
        so.FindProperty("_rootCanvasGroup").objectReferenceValue = rootGroup;
        so.FindProperty("_historyBackdropGroup").objectReferenceValue = backdropGroup;
        so.FindProperty("_historyTextGroup").objectReferenceValue = textGroup;
        so.FindProperty("_scrollRect").objectReferenceValue = scrollRect;
        so.FindProperty("_contentRect").objectReferenceValue = content;
        so.FindProperty("_passiveKeyHintText").objectReferenceValue = passiveTmp;
        so.FindProperty("_composerRoot").objectReferenceValue = composerRect.gameObject;
        so.FindProperty("_channelButton").objectReferenceValue = chanBtn;
        so.FindProperty("_channelBadgeBg").objectReferenceValue = chanBg;
        so.FindProperty("_channelBadgeText").objectReferenceValue = chanTxt;
        so.FindProperty("_inputField").objectReferenceValue = inputField;
        so.FindProperty("_charCountText").objectReferenceValue = countTxt;
        SerializedProperty poolProp = so.FindProperty("_pooledLineTexts");
        poolProp.arraySize = pooledLines.Length;
        for (int i = 0; i < pooledLines.Length; i++)
            poolProp.GetArrayElementAtIndex(i).objectReferenceValue = pooledLines[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        backdropGroup.alpha = 0f;
        backdropGroup.blocksRaycasts = false;
        composerRect.gameObject.SetActive(false);
        return chatView;
    }

    private static TMP_Text[] BuildChatLinePool(RectTransform content, int count)
    {
        var list = new TMP_Text[count];
        for (int i = 0; i < count; i++)
        {
            var lineGo = new GameObject("ChatLine_" + i, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Shadow));
            lineGo.transform.SetParent(content, false);
            var tmp = lineGo.GetComponent<TextMeshProUGUI>();
            tmp.font = PvpDarkHudUiKit.Font;
            tmp.fontSize = 15.5f;
            tmp.color = PvpDarkGlassTheme.TextPrimary;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.enableWordWrapping = true;
            tmp.richText = true;
            tmp.raycastTarget = false;
            var shadow = lineGo.GetComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0.03f, 0.08f, 0.92f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);
            lineGo.SetActive(false);
            list[i] = tmp;
        }
        return list;
    }

    private static RectTransform BuildComposerBar(
        Transform chatRoot,
        out UnityEngine.UI.Button chanBtn, out UnityEngine.UI.Image chanBg, out TMP_Text chanTxt,
        out TMP_InputField inputField, out TMP_Text countTxt)
    {
        var bar = PvpDarkHudUiKit.NewRect("ComposerBar", chatRoot, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 44f));
        PvpDarkHudUiKit.AddDarkGlassCardChrome(bar, PvpDarkGlassTheme.GlassHeader, PvpDarkGlassTheme.BorderCyan);

        var chanRect = PvpDarkHudUiKit.NewRect("ChannelButton", bar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(78f, 30f));
        chanBg = PvpDarkHudUiKit.AddStretchImage("BadgeBg", chanRect, PvpDarkHudUiKit.PillSprite, PvpDarkGlassTheme.AccentCyan, UnityEngine.UI.Image.Type.Sliced);
        chanBg.raycastTarget = true;
        chanBtn = chanRect.gameObject.AddComponent<UnityEngine.UI.Button>();
        chanBtn.targetGraphic = chanBg;
        chanTxt = PvpDarkHudUiKit.AddTmp("Label", chanRect, "小队 ⇄", 14f, FontStyles.Bold, PvpDarkGlassTheme.TextDarkInk, TextAlignmentOptions.Center);

        var fieldRect = PvpDarkHudUiKit.NewRect("InputField", bar, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fieldRect.offsetMin = new Vector2(94f, 6f);
        fieldRect.offsetMax = new Vector2(-58f, -6f);
        var hitImg = fieldRect.gameObject.AddComponent<UnityEngine.UI.Image>();
        hitImg.color = new Color(1f, 1f, 1f, 0.02f);
        hitImg.raycastTarget = true;

        var textArea = PvpDarkHudUiKit.NewRect("TextArea", fieldRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        textArea.gameObject.AddComponent<RectMask2D>();
        var placeholder = (TextMeshProUGUI)PvpDarkHudUiKit.AddTmp("Placeholder", textArea, "输入消息，按 TAB 切换全部/小队…", 15f, FontStyles.Normal, PvpDarkGlassTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
        var inputText = (TextMeshProUGUI)PvpDarkHudUiKit.AddTmp("Text", textArea, string.Empty, 15.5f, FontStyles.Normal, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
        inputText.richText = false;

        inputField = fieldRect.gameObject.AddComponent<TMP_InputField>();
        inputField.targetGraphic = hitImg;
        inputField.textViewport = textArea;
        inputField.textComponent = inputText;
        inputField.placeholder = placeholder;
        inputField.characterLimit = PvpMatchChatLogic.MAX_INPUT_CHARS;
        inputField.lineType = TMP_InputField.LineType.SingleLine;

        var countRect = PvpDarkHudUiKit.NewRect("CharCount", bar, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(46f, 0f));
        countTxt = PvpDarkHudUiKit.AddTmp("Count", countRect, "0/60", 13f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.MidlineRight);
        return bar;
    }

    public static PvpRespawnAndSettlementView BuildRespawnAndSettlement(Transform canvasRoot)
    {
        var host = PvpDarkHudUiKit.NewRect("CenterOverlays", canvasRoot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        var view = host.gameObject.AddComponent<PvpRespawnAndSettlementView>();

        // 5.0s Respawn Countdown Card
        var respawn = PvpDarkHudUiKit.NewRect("RespawnCountdownCard", host, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -116f), new Vector2(468f, 138f));
        PvpDarkHudUiKit.AddDarkGlassCardChrome(respawn, PvpDarkGlassTheme.GlassDeep, PvpDarkGlassTheme.BorderDanger);
        var killerRect = PvpDarkHudUiKit.NewRect("KillerInfo", respawn, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-28f, 24f));
        var killerTxt = PvpDarkHudUiKit.AddTmp("Text", killerRect, "已被击败 · 等待部署", 15f, FontStyles.Bold, PvpDarkGlassTheme.TextRedTeam, TextAlignmentOptions.Center);
        var timerRect = PvpDarkHudUiKit.NewRect("RespawnTimer", respawn, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(-28f, 44f));
        var timerTxt = PvpDarkHudUiKit.AddTmp("Text", timerRect, "5.0 <size=20><color=#9CC0E8>秒后重生</color></size>", 34f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.Center);
        timerTxt.richText = true;
        var barTrack = PvpDarkHudUiKit.NewRect("ProgressTrack", respawn, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(396f, 8f));
        PvpDarkHudUiKit.AddStretchImage("TrackBg", barTrack, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.BarTrack);
        var barFill = PvpDarkHudUiKit.AddFilledBar("Fill", barTrack, PvpDarkGlassTheme.AccentGold, 0.4f);
        var subRect = PvpDarkHudUiKit.NewRect("Subtitle", respawn, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-24f, 20f));
        PvpDarkHudUiKit.AddTmp("Sub", subRect, "重生倒计时 5.0 秒 · 阵亡期间可正常使用局内聊天", 13f, FontStyles.Normal, PvpDarkGlassTheme.TextMuted, TextAlignmentOptions.Center);
        respawn.gameObject.SetActive(false);

        // Match Settlement Card
        var settle = PvpDarkHudUiKit.NewRect("MatchSettlementCard", host, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(616f, 228f));
        PvpDarkHudUiKit.AddDarkGlassCardChrome(settle, PvpDarkGlassTheme.GlassDeep, PvpDarkGlassTheme.BorderCyan);
        var topBar = PvpDarkHudUiKit.NewRect("TopAccent", settle, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f));
        var topImg = PvpDarkHudUiKit.AddStretchImage("Bar", topBar, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.AccentCyan);
        var tagRect = PvpDarkHudUiKit.NewRect("Tag", settle, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(-32f, 22f));
        PvpDarkHudUiKit.AddTmp("Label", tagRect, "MATCH COMPLETE · 对局结束", 14f, FontStyles.Bold, PvpDarkGlassTheme.AccentCyan, TextAlignmentOptions.Center);
        var winRect = PvpDarkHudUiKit.NewRect("WinnerTitle", settle, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(-32f, 48f));
        var winTxt = PvpDarkHudUiKit.AddTmp("Winner", winRect, "蓝队获胜", 38f, FontStyles.Bold, PvpDarkGlassTheme.TextBlueTeam, TextAlignmentOptions.Center);

        var scoreRow = PvpDarkHudUiKit.NewRect("FinalScores", settle, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(320f, 54f));
        var bScoreRect = PvpDarkHudUiKit.NewRect("BlueScore", scoreRow, new Vector2(0f, 0f), new Vector2(0.42f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
        var bScoreTxt = PvpDarkHudUiKit.AddTmp("Val", bScoreRect, "40", 40f, FontStyles.Bold, PvpDarkGlassTheme.TextBlueTeam, TextAlignmentOptions.MidlineRight);
        var vsRect = PvpDarkHudUiKit.NewRect("Vs", scoreRow, new Vector2(0.42f, 0f), new Vector2(0.58f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        PvpDarkHudUiKit.AddTmp("Label", vsRect, "VS", 18f, FontStyles.Bold, PvpDarkGlassTheme.TextMuted, TextAlignmentOptions.Center);
        var rScoreRect = PvpDarkHudUiKit.NewRect("RedScore", scoreRow, new Vector2(0.58f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        var rScoreTxt = PvpDarkHudUiKit.AddTmp("Val", rScoreRect, "28", 40f, FontStyles.Bold, PvpDarkGlassTheme.TextRedTeam, TextAlignmentOptions.MidlineLeft);

        var retRect = PvpDarkHudUiKit.NewRect("ReturnCountdown", settle, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(-32f, 28f));
        var retTxt = PvpDarkHudUiKit.AddTmp("Text", retRect, "8 秒后全员返回大厅（保留原房间）", 16f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.Center);
        settle.gameObject.SetActive(false);

        var so = new SerializedObject(view);
        so.FindProperty("_respawnRoot").objectReferenceValue = respawn.gameObject;
        so.FindProperty("_killerInfoText").objectReferenceValue = killerTxt;
        so.FindProperty("_respawnTimerText").objectReferenceValue = timerTxt;
        so.FindProperty("_respawnProgressFill").objectReferenceValue = barFill;
        so.FindProperty("_settlementRoot").objectReferenceValue = settle.gameObject;
        so.FindProperty("_settlementTopBorder").objectReferenceValue = topImg;
        so.FindProperty("_settlementWinnerText").objectReferenceValue = winTxt;
        so.FindProperty("_settlementBlueScoreText").objectReferenceValue = bScoreTxt;
        so.FindProperty("_settlementRedScoreText").objectReferenceValue = rScoreTxt;
        so.FindProperty("_settlementReturnText").objectReferenceValue = retTxt;
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }
}
