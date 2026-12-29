using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>方案B深色毛玻璃主战斗 HUD（比分+10分钟倒计时、5人小队、左下血条、右上击杀播报、左中聊天、重生与结算）构建器（规则 §1 例外：Editor UI 构建类）。</summary>
public static class PvpDarkHudPrefabBuilder
{
    public const string OutputPrefabPath = "Assets/Resource/UI/PvpDarkTacticalHud.prefab";

    /// <summary>生成 PvpDarkTacticalHud.prefab 并保存到 Resource/UI。</summary>
    [MenuItem("Tools/FPS/PVP/Build Dark Tactical Main HUD")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止运行模式再构建主 HUD 预制体。");

        PvpDarkHudUiKit.EnsureAssetsReady();
        GameObject root = null;
        try
        {
            root = PvpDarkHudUiKit.CreateOverlayCanvasRoot("PvpDarkTacticalHud", 84, true);
            var mainView = root.AddComponent<PvpDarkMainHudView>();
            var so = new SerializedObject(mainView);
            so.FindProperty("_combatHudGroup").objectReferenceValue = root.GetComponent<CanvasGroup>();

            BuildTopScoreAndClock(root.transform, so);
            BuildTopLeftSquad(root.transform, so);
            BuildBottomLeftSelfHealth(root.transform, so);

            PvpKillFeedHudView killFeed = BuildTopRightKillFeed(root.transform);
            PvpMatchChatView chatView = PvpDarkChatPrefabSection.BuildMidLeftChat(root.transform);
            PvpRespawnAndSettlementView overlays = PvpDarkChatPrefabSection.BuildRespawnAndSettlement(root.transform);

            so.FindProperty("_killFeedView").objectReferenceValue = killFeed;
            so.FindProperty("_chatView").objectReferenceValue = chatView;
            so.FindProperty("_respawnAndSettlementView").objectReferenceValue = overlays;
            so.ApplyModifiedPropertiesWithoutUndo();

            FpsPatchAssets.BindIcons(root);
            if (!PrefabUtility.SaveAsPrefabAsset(root, OutputPrefabPath))
                throw new IOException("无法保存主 HUD 预制体: " + OutputPrefabPath);

            AssetDatabase.SaveAssets();
            Debug.Log("[PVP Dark HUD] Built " + OutputPrefabPath);
        }
        finally
        {
            if (root != null) Object.DestroyImmediate(root);
        }
    }

    private static void BuildTopScoreAndClock(Transform parent, SerializedObject so)
    {
        var bar = PvpDarkHudUiKit.NewRect("TopCenterScoreTimerBar", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(656f, 66f));

        // Blue Card (Left)
        var blueCard = PvpDarkHudUiKit.NewRect("BlueScoreCard", bar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(236f, 58f));
        PvpDarkHudUiKit.AddDarkGlassCardChrome(blueCard, PvpDarkGlassTheme.GlassPanel, PvpDarkGlassTheme.BorderCyan);
        var blueTop = PvpDarkHudUiKit.NewRect("TopLine", blueCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f));
        PvpDarkHudUiKit.AddStretchImage("Accent", blueTop, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.AccentCyan);
        var blueCaption = PvpDarkHudUiKit.NewRect("Caption", blueCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -9f), new Vector2(142f, 20f));
        PvpDarkHudUiKit.AddTmp("Label", blueCaption, "蓝队 · 己方", 14.5f, FontStyles.Bold, PvpDarkGlassTheme.TextBlueTeam, TextAlignmentOptions.MidlineLeft);
        var blueTrack = PvpDarkHudUiKit.NewRect("ProgressTrack", blueCard, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f, 11f), new Vector2(142f, 8f));
        PvpDarkHudUiKit.AddStretchImage("TrackBg", blueTrack, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.BarTrack);
        so.FindProperty("_blueProgressFill").objectReferenceValue = PvpDarkHudUiKit.AddFilledBar("Fill", blueTrack, PvpDarkGlassTheme.AccentCyan, 0.7f);
        var blueNumRect = PvpDarkHudUiKit.NewRect("KillNumber", blueCard, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(68f, 0f));
        so.FindProperty("_blueKillsText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Val", blueNumRect, "0", 34f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineRight);

        // Center 10m Clock & Target 40 Pill
        var centerPill = PvpDarkHudUiKit.NewRect("CenterClockPill", bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(164f, 64f));
        PvpDarkHudUiKit.AddDarkGlassCardChrome(centerPill, PvpDarkGlassTheme.GlassDeep, PvpDarkGlassTheme.BorderCyan);
        var clockRect = PvpDarkHudUiKit.NewRect("MatchClock", centerPill, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(-12f, 32f));
        so.FindProperty("_matchTimerText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Clock", clockRect, "10:00", 24f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.Center);
        var targetRect = PvpDarkHudUiKit.NewRect("TargetKills", centerPill, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 7f), new Vector2(-12f, 20f));
        so.FindProperty("_killTargetText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Target", targetRect, "目标 40 杀", 13.5f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.Center);

        // Red Card (Right)
        var redCard = PvpDarkHudUiKit.NewRect("RedScoreCard", bar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(236f, 58f));
        PvpDarkHudUiKit.AddDarkGlassCardChrome(redCard, PvpDarkGlassTheme.GlassPanel, PvpDarkGlassTheme.BorderDanger);
        var redTop = PvpDarkHudUiKit.NewRect("TopLine", redCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f));
        PvpDarkHudUiKit.AddStretchImage("Accent", redTop, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.AccentRed);
        var redNumRect = PvpDarkHudUiKit.NewRect("KillNumber", redCard, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(68f, 0f));
        so.FindProperty("_redKillsText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Val", redNumRect, "0", 34f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
        var redCaption = PvpDarkHudUiKit.NewRect("Caption", redCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -9f), new Vector2(142f, 20f));
        PvpDarkHudUiKit.AddTmp("Label", redCaption, "红队 · 敌方", 14.5f, FontStyles.Bold, PvpDarkGlassTheme.TextRedTeam, TextAlignmentOptions.MidlineRight);
        var redTrack = PvpDarkHudUiKit.NewRect("ProgressTrack", redCard, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 11f), new Vector2(142f, 8f));
        PvpDarkHudUiKit.AddStretchImage("TrackBg", redTrack, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.BarTrack);
        so.FindProperty("_redProgressFill").objectReferenceValue = PvpDarkHudUiKit.AddFilledBar("Fill", redTrack, PvpDarkGlassTheme.AccentRed, 0.6f);
    }

    private static void BuildTopLeftSquad(Transform parent, SerializedObject so)
    {
        var panel = PvpDarkHudUiKit.NewRect("TopLeftSquadPanel", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -26f), new Vector2(292f, 250f));
        SerializedProperty rowsProp = so.FindProperty("_squadRows");
        rowsProp.arraySize = LobbyState.PvpTeamCapacity;

        for (int i = 0; i < LobbyState.PvpTeamCapacity; i++)
        {
            var rowRect = PvpDarkHudUiKit.NewRect("SquadMember_" + (i + 1), panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -i * 50f), new Vector2(0f, 44f));
            var bg = PvpDarkHudUiKit.AddStretchImage("CardBg", rowRect, PvpDarkHudUiKit.CardSprite, PvpDarkGlassTheme.GlassSoft, UnityEngine.UI.Image.Type.Sliced);
            PvpDarkHudUiKit.AddStretchImage("Border", rowRect, PvpDarkHudUiKit.CardBorderSprite, PvpDarkGlassTheme.BorderSubtle, UnityEngine.UI.Image.Type.Sliced);

            var leftBar = PvpDarkHudUiKit.NewRect("LeftAccent", rowRect, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 0f));
            var leftImg = PvpDarkHudUiKit.AddStretchImage("Bar", leftBar, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.AccentCyan);

            var badgeRect = PvpDarkHudUiKit.NewRect("SlotBadge", rowRect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -6f), new Vector2(22f, 20f));
            var badgeBg = PvpDarkHudUiKit.AddStretchImage("Bg", badgeRect, PvpDarkHudUiKit.PillSprite, PvpDarkGlassTheme.BorderSubtle, UnityEngine.UI.Image.Type.Sliced);
            var slotTxt = PvpDarkHudUiKit.AddTmp("Num", badgeRect, (i + 1).ToString(), 13.5f, FontStyles.Bold, PvpDarkGlassTheme.TextBlueTeam, TextAlignmentOptions.Center);

            var nameRect = PvpDarkHudUiKit.NewRect("PlayerName", rowRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(40f, -5f), new Vector2(-108f, 22f));
            var nameTxt = PvpDarkHudUiKit.AddTmp("Name", nameRect, "小队干员", 15f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);

            var noteRect = PvpDarkHudUiKit.NewRect("StatusNote", rowRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -5f), new Vector2(62f, 22f));
            var noteTxt = PvpDarkHudUiKit.AddTmp("Note", noteRect, "100", 13.5f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.MidlineRight);

            var hpTrack = PvpDarkHudUiKit.NewRect("HealthTrack", rowRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(2f, 7f), new Vector2(-24f, 5f));
            PvpDarkHudUiKit.AddStretchImage("TrackBg", hpTrack, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.BarTrack);
            var hpFill = PvpDarkHudUiKit.AddFilledBar("Fill", hpTrack, PvpDarkGlassTheme.AccentCyan, 1f);

            SerializedProperty elem = rowsProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("Root").objectReferenceValue = rowRect.gameObject;
            elem.FindPropertyRelative("CardBg").objectReferenceValue = bg;
            elem.FindPropertyRelative("LeftAccent").objectReferenceValue = leftImg;
            elem.FindPropertyRelative("SlotBadgeBg").objectReferenceValue = badgeBg;
            elem.FindPropertyRelative("SlotNumberText").objectReferenceValue = slotTxt;
            elem.FindPropertyRelative("PlayerNameText").objectReferenceValue = nameTxt;
            elem.FindPropertyRelative("StatusNoteText").objectReferenceValue = noteTxt;
            elem.FindPropertyRelative("HealthFill").objectReferenceValue = hpFill;
        }
    }

    private static void BuildBottomLeftSelfHealth(Transform parent, SerializedObject so)
    {
        // Layout 2: Bottom-Left Self Health Card (x: 32, y: 28 from bottom-left, 356x96)
        var card = PvpDarkHudUiKit.NewRect("BottomLeftSelfHealthPanel", parent, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(32f, 28f), new Vector2(356f, 96f));
        PvpDarkHudUiKit.AddDarkGlassCardChrome(card, PvpDarkGlassTheme.GlassPanel, PvpDarkGlassTheme.BorderCyan);

        var leftStrip = PvpDarkHudUiKit.NewRect("LeftAccent", card, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6f, 0f));
        so.FindProperty("_selfHealthAccent").objectReferenceValue = PvpDarkHudUiKit.AddStretchImage("Bar", leftStrip, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.AccentCyan);

        var plusRect = PvpDarkHudUiKit.NewRect("PlusBadge", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -16f), new Vector2(24f, 24f));
        so.FindProperty("_selfPlusBadgeBg").objectReferenceValue = PvpDarkHudUiKit.AddStretchImage("Bg", plusRect, PvpDarkHudUiKit.PillSprite, PvpDarkGlassTheme.AccentCyan, UnityEngine.UI.Image.Type.Sliced);
        PvpDarkHudUiKit.AddTmp("Plus", plusRect, "+", 18f, FontStyles.Bold, PvpDarkGlassTheme.TextDarkInk, TextAlignmentOptions.Center);

        var capRect = PvpDarkHudUiKit.NewRect("Caption", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(50f, -15f), new Vector2(110f, 26f));
        PvpDarkHudUiKit.AddTmp("Label", capRect, "生命值", 16f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.MidlineLeft);

        var valRect = PvpDarkHudUiKit.NewRect("HealthNumber", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-62f, -6f), new Vector2(124f, 52f));
        so.FindProperty("_selfHealthValueText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Val", valRect, "100", 46f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineRight);

        var maxRect = PvpDarkHudUiKit.NewRect("MaxNumber", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -22f), new Vector2(46f, 28f));
        PvpDarkHudUiKit.AddTmp("Max", maxRect, "/100", 16f, FontStyles.Bold, PvpDarkGlassTheme.TextMuted, TextAlignmentOptions.MidlineLeft);

        var barTrack = PvpDarkHudUiKit.NewRect("HealthBarTrack", card, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(2f, 15f), new Vector2(-34f, 12f));
        PvpDarkHudUiKit.AddStretchImage("TrackBg", barTrack, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.BarTrack);
        so.FindProperty("_selfDamageTrailFill").objectReferenceValue = PvpDarkHudUiKit.AddFilledBar("DamageTrail", barTrack, PvpDarkGlassTheme.DamageTrail, 1f);
        so.FindProperty("_selfHealthFill").objectReferenceValue = PvpDarkHudUiKit.AddFilledBar("HealthFill", barTrack, PvpDarkGlassTheme.AccentCyan, 1f);
    }

    private static PvpKillFeedHudView BuildTopRightKillFeed(Transform parent)
    {
        var container = PvpDarkHudUiKit.NewRect("TopRightKillFeed", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -76f), new Vector2(396f, 200f));
        var vlg = container.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.UpperRight;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.spacing = 6f;

        var feedView = container.gameObject.AddComponent<PvpKillFeedHudView>();
        var so = new SerializedObject(feedView);
        SerializedProperty rowsProp = so.FindProperty("_rows");
        rowsProp.arraySize = 5;

        for (int i = 0; i < 5; i++)
        {
            var row = PvpDarkHudUiKit.NewRect("KillFeedRow_" + i, container, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(396f, 34f));
            var group = row.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            PvpDarkHudUiKit.AddDarkGlassCardChrome(row, PvpDarkGlassTheme.GlassSoft, PvpDarkGlassTheme.BorderSubtle);

            var rightBar = PvpDarkHudUiKit.NewRect("RightAccent", row, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(4f, 0f));
            var rightImg = PvpDarkHudUiKit.AddStretchImage("Bar", rightBar, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.AccentGold);

            var hlgHost = PvpDarkHudUiKit.NewRect("ContentRow", row, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            hlgHost.offsetMin = new Vector2(12f, 2f);
            hlgHost.offsetMax = new Vector2(-14f, -2f);
            var hlg = hlgHost.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.spacing = 8f;

            var killerTxt = CreateInlineAutoText("Killer", hlgHost, "干员A", 14.5f, PvpDarkGlassTheme.TextBlueTeam);
            var tagPill = PvpDarkHudUiKit.NewRect("WeaponBadge", hlgHost, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 22f));
            PvpDarkHudUiKit.AddStretchImage("Bg", tagPill, PvpDarkHudUiKit.PillSprite, new Color(1f, 1f, 1f, 0.10f), UnityEngine.UI.Image.Type.Sliced);
            var tagLayout = tagPill.gameObject.AddComponent<HorizontalLayoutGroup>();
            tagLayout.padding = new RectOffset(8, 8, 2, 2);
            tagLayout.childControlWidth = true;
            tagLayout.childControlHeight = true;
            var wpnTxt = CreateInlineAutoText("Weapon", tagPill, "突击步枪", 13f, PvpDarkGlassTheme.AccentGold);
            var victimTxt = CreateInlineAutoText("Victim", hlgHost, "干员B", 14.5f, PvpDarkGlassTheme.TextRedTeam);
            row.gameObject.SetActive(false);

            SerializedProperty elem = rowsProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("Root").objectReferenceValue = row.gameObject;
            elem.FindPropertyRelative("Group").objectReferenceValue = group;
            elem.FindPropertyRelative("RightAccentBar").objectReferenceValue = rightImg;
            elem.FindPropertyRelative("KillerNameText").objectReferenceValue = killerTxt;
            elem.FindPropertyRelative("WeaponTagText").objectReferenceValue = wpnTxt;
            elem.FindPropertyRelative("VictimNameText").objectReferenceValue = victimTxt;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return feedView;
    }

    private static TMP_Text CreateInlineAutoText(string name, Transform parent, string value, float size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = PvpDarkHudUiKit.Font;
        tmp.text = value;
        tmp.fontSize = size;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.raycastTarget = false;
        return tmp;
    }
}
