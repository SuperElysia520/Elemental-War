using System;
using System.Collections.Generic;
using System.IO;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>大厅顶部匹配状态栏 Logic 层单测与预制体/场景引用完整性校验器。</summary>
public static class LobbyMatchBannerValidation
{
    private const string REPORT_PATH = "Temp/UIReview/match-banner-audit.json";

    [Serializable]
    private sealed class BannerAuditReport
    {
        public bool success;
        public string[] checks;
    }

    /// <summary>执行零 GC 时间格式化单测、时钟漂移同步单测与 GameLobby 场景挂载引用校验。</summary>
    [MenuItem("Tools/FPS/Lobby/Validate Matchmaking Top Banner")]
    public static void Validate()
    {
        List<string> checks = new List<string>();
        RunFormatterAssertions(checks);
        RunQueueStateAssertions(checks);

        LobbyUIRoot uiRoot = Object.FindObjectOfType<LobbyUIRoot>(true);
        Require(uiRoot != null && uiRoot.MatchBanner != null, "GameLobby LobbyUIRoot._matchBanner 已绑定");
        checks.Add("GameLobby LobbyUIRoot._matchBanner 已绑定");

        VerifyBannerHierarchy(uiRoot.MatchBanner, checks);

        Directory.CreateDirectory("Temp/UIReview");
        BannerAuditReport report = new BannerAuditReport
        {
            success = true,
            checks = checks.ToArray()
        };
        File.WriteAllText(REPORT_PATH, JsonUtility.ToJson(report, true));
    }

    private static void RunFormatterAssertions(List<string> checks)
    {
        char[] buffer = new char[LobbyMatchBannerConstants.TIME_BUFFER_CAPACITY];
        int lenZero = LobbyMatchBannerLogic.WriteElapsedLabel(0, buffer);
        Require(new string(buffer, 0, lenZero) == "匹配中: 00:00", "0 秒格式化为 匹配中: 00:00");
        int lenEst = LobbyMatchBannerLogic.WriteEstimatedLabel(45, buffer);
        Require(new string(buffer, 0, lenEst) == "预计匹配时间: 00:45", "45 秒格式化为 预计匹配时间: 00:45");
        int lenClamp = LobbyMatchBannerLogic.WriteElapsedLabel(7200, buffer);
        Require(new string(buffer, 0, lenClamp) == "匹配中: 99:59", "超长秒数安全钳制为 99:59");
        checks.Add("零 GC 字符缓冲时间格式化通过");
    }

    private static void RunQueueStateAssertions(List<string> checks)
    {
        LobbyMatchBannerLogic logic = new LobbyMatchBannerLogic();
        LobbyMatchBannerInput input = new LobbyMatchBannerInput
        {
            PartyId = "party-1",
            PartyState = LobbyMatchBannerConstants.STATE_MATCHING,
            QueuedAtUnixSeconds = 1000,
            ServerUnixSeconds = 1012,
            EstimatedWaitSeconds = 38,
            SyncedUnscaledTime = 50f,
            CurrentUnscaledTime = 53.4f,
            IsOnHomePage = true
        };
        LobbyMatchBannerPresentation homePres = logic.Evaluate(in input);
        Require(homePres.IsVisible && !homePres.CanNavigateHome && homePres.CanCancel, "主页匹配中: 房子静态、红叉可点");
        Require(homePres.ElapsedSeconds == 15 && homePres.EstimatedWaitSeconds == 38, "服务端时间戳与动态预计耗时对齐");
        Require(logic.SampleElapsedSeconds(54.2f) == 16, "帧采样推进整秒无抖动");

        input.IsOnHomePage = false;
        Require(logic.Evaluate(in input).CanNavigateHome, "切换到子页面后房子按钮可点返回主页");
        input.PartyState = LobbyMatchBannerConstants.STATE_MATCHED;
        LobbyMatchBannerPresentation matched = logic.Evaluate(in input);
        Require(matched.IsVisible && matched.IsMatched && !matched.IsCancelVisible, "匹配成功后隐藏红叉");
        checks.Add("Logic 层时钟漂移同步、主页/子页面权限与匹配成功过渡单测通过");
    }

    private static void VerifyBannerHierarchy(LobbyMatchBannerView banner, List<string> checks)
    {
        Canvas canvas = banner.GetComponent<Canvas>();
        Require(canvas != null && canvas.sortingOrder == 220, "顶栏 Canvas sortingOrder=220");
        SerializedObject serialized = new SerializedObject(banner);
        GameObject bannerRoot = (GameObject)serialized.FindProperty("_bannerRoot").objectReferenceValue;
        TMP_Text elapsedText = (TMP_Text)serialized.FindProperty("_elapsedText").objectReferenceValue;
        TMP_Text estimatedText = (TMP_Text)serialized.FindProperty("_estimatedText").objectReferenceValue;
        Button homeButton = (Button)serialized.FindProperty("_homeButton").objectReferenceValue;
        Button cancelButton = (Button)serialized.FindProperty("_cancelButton").objectReferenceValue;

        bool wasActive = bannerRoot.activeSelf;
        bannerRoot.SetActive(true);
        try
        {
            Canvas.ForceUpdateCanvases();
            Rect rootRect = ((RectTransform)bannerRoot.transform).rect;
            Require(rootRect.width >= 435f && rootRect.height >= 81f, "BannerRoot 尺寸有效 (436x82)");
            Require(elapsedText.rectTransform.rect.width > 0f && estimatedText.rectTransform.rect.width > 0f, "文本尺寸大于 0");
            Require(((RectTransform)homeButton.transform).rect.width > 0f && ((RectTransform)cancelButton.transform).rect.width > 0f, "按钮尺寸大于 0");
        }
        finally
        {
            bannerRoot.SetActive(wasActive);
        }
        checks.Add("预制体 RectTransform 布局与序列化字段非空校验通过");
    }

    private static void Require(bool condition, string checkName)
    {
        if (!condition) throw new InvalidOperationException("校验未通过: " + checkName);
    }
}
