using System;
using System.IO;
using FPS.Settings;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>方案B深色毛玻璃 5v5 计分板、右上角遥测条就地换肤及 GamePVP 场景装配器（规则 §1 例外：Editor UI 构建与自动化入口）。</summary>
[InitializeOnLoad]
public static class PvpDarkScoreboardAndSceneBuilder
{
    public const string ScoreboardPrefabPath = "Assets/Resources/UI/PvpDarkScoreboard.prefab";
    private const string TelemetryPrefabPath = "Assets/Resources/UI/PvpMatchTelemetryHud.prefab";
    private const string PvpScenePath = "Assets/Scenes/GamePVP.unity";
    private const string TaskDir = "tmp/PvpDarkHud20261203";
    private const string RequestFile = TaskDir + "/request.txt";
    private static double _nextPollTime;

    static PvpDarkScoreboardAndSceneBuilder()
    {
        EditorApplication.update += PollBuildTask;
    }

    private static void PollBuildTask()
    {
        if (EditorApplication.timeSinceStartup < _nextPollTime || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;
        _nextPollTime = EditorApplication.timeSinceStartup + 0.5d;
        if (!File.Exists(RequestFile)) return;

        string cmd = File.ReadAllText(RequestFile).Trim();
        File.Delete(RequestFile);
        try
        {
            if (cmd == "build-all")
                BuildAllPvpDarkHudAndChat();
            else if (cmd == "validate-settings")
                SettingsPanelBuilder.Validate();
            else
                throw new InvalidOperationException("未知构建命令: " + cmd);

            Directory.CreateDirectory(TaskDir);
            File.WriteAllText(TaskDir + "/task-status.json", "{\"success\":true,\"command\":\"" + cmd + "\"}");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            Directory.CreateDirectory(TaskDir);
            string escaped = ex.ToString().Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", "\\n");
            File.WriteAllText(TaskDir + "/task-status.json", "{\"success\":false,\"error\":\"" + escaped + "\"}");
        }
    }

    /// <summary>一键执行聊天键位无损克隆、全套深色毛玻璃 HUD/武器栏/遥测条/计分板预制体生成与 GamePVP 场景装配。</summary>
    [MenuItem("Tools/FPS/PVP/Build Complete Dark Glass HUD & Chat")]
    public static void BuildAllPvpDarkHudAndChat()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止运行模式再执行全套 HUD 构建。");

        SettingsChatKeyRowCloner.CloneChatKeyRow();
        PvpTacticalHudBuilder.Build();
        PvpDarkHudPrefabBuilder.Build();
        BuildScoreboardPrefab();
        RestyleTelemetryPrefabInPlace();
        InstallIntoPvpScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SettingsPanelBuilder.Validate();
        Debug.Log("[PVP Dark HUD] All Dark Glass HUD prefabs, kb_chat bindings, and GamePVP scene updated.");
    }

    private static void BuildScoreboardPrefab()
    {
        PvpDarkHudUiKit.EnsureAssetsReady();
        GameObject root = null;
        try
        {
            root = PvpDarkHudUiKit.CreateOverlayCanvasRoot("PvpDarkScoreboard", 88, false);
            var view = root.AddComponent<PvpDarkScoreboardView>();
            var so = new SerializedObject(view);
            var cg = root.GetComponent<CanvasGroup>();
            cg.alpha = 0f;
            so.FindProperty("_canvasGroup").objectReferenceValue = cg;

            PvpDarkHudUiKit.AddStretchImage("ScreenDim", root.transform, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.GlassOverlayDim);

            var board = PvpDarkHudUiKit.NewRect("BoardCard", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(1120f, 548f));
            PvpDarkHudUiKit.AddDarkGlassCardChrome(board, PvpDarkGlassTheme.GlassDeep, PvpDarkGlassTheme.BorderCyan);

            var topBar = PvpDarkHudUiKit.NewRect("HeaderBar", board, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 58f));
            PvpDarkHudUiKit.AddStretchImage("HeaderBg", topBar, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.GlassHeader);
            var titleRect = PvpDarkHudUiKit.NewRect("Title", topBar, new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), Vector2.zero);
            so.FindProperty("_headerTitleText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Text", titleRect, "战术计分板 · 团队歼灭 (目标 40)", 21f, FontStyles.Bold, PvpDarkGlassTheme.AccentCyan, TextAlignmentOptions.MidlineLeft);
            var rightRect = PvpDarkHudUiKit.NewRect("ClockAndHint", topBar, new Vector2(0.55f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), Vector2.zero);
            so.FindProperty("_headerTimerAndKeyText").objectReferenceValue = PvpDarkHudUiKit.AddTmp("Text", rightRect, "剩余时间 10:00  ·  [TAB] 关闭", 16f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.MidlineRight);

            BuildScoreTeamColumn(board, true, so, "_ownTeamHeaderText", "_ownTeamUnderline", "_ownRows");
            BuildScoreTeamColumn(board, false, so, "_enemyTeamHeaderText", "_enemyTeamUnderline", "_enemyRows");

            var divider = PvpDarkHudUiKit.NewRect("CenterDivider", board, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -29f), new Vector2(1f, -82f));
            PvpDarkHudUiKit.AddStretchImage("Line", divider, PvpDarkHudUiKit.SolidSprite, PvpDarkGlassTheme.BorderSubtle);

            so.ApplyModifiedPropertiesWithoutUndo();
            if (!PrefabUtility.SaveAsPrefabAsset(root, ScoreboardPrefabPath))
                throw new IOException("无法保存计分板预制体: " + ScoreboardPrefabPath);
        }
        finally
        {
            if (root != null) Object.DestroyImmediate(root);
        }
    }

    private static void BuildScoreTeamColumn(
        RectTransform board, bool isLeft, SerializedObject so,
        string headerField, string underlineField, string rowsField)
    {
        Vector2 min = isLeft ? new Vector2(0f, 0f) : new Vector2(0.5f, 0f);
        Vector2 max = isLeft ? new Vector2(0.5f, 1f) : new Vector2(1f, 1f);
        var col = PvpDarkHudUiKit.NewRect(isLeft ? "OwnTeamColumn" : "EnemyTeamColumn", board, min, max, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
        col.offsetMin = new Vector2(22f, 20f);
        col.offsetMax = new Vector2(-22f, -74f);

        Color teamCol = isLeft ? PvpDarkGlassTheme.TextBlueTeam : PvpDarkGlassTheme.TextRedTeam;
        var headRow = PvpDarkHudUiKit.NewRect("TeamHeader", col, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 38f));
        so.FindProperty(headerField).objectReferenceValue = PvpDarkHudUiKit.AddTmp("TeamTitle", headRow, isLeft ? "蓝队 (己方) · 0" : "红队 (敌方) · 0", 19f, FontStyles.Bold, teamCol, TextAlignmentOptions.MidlineLeft);
        var colsHint = PvpDarkHudUiKit.NewRect("ColLabels", headRow, new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
        PvpDarkHudUiKit.AddTmp("Labels", colsHint, "击杀    死亡    爆头率", 13.5f, FontStyles.Bold, PvpDarkGlassTheme.TextMuted, TextAlignmentOptions.MidlineRight);

        var lineRect = PvpDarkHudUiKit.NewRect("Underline", headRow, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2f));
        so.FindProperty(underlineField).objectReferenceValue = PvpDarkHudUiKit.AddStretchImage("Bar", lineRect, PvpDarkHudUiKit.SolidSprite, teamCol);

        SerializedProperty rowsProp = so.FindProperty(rowsField);
        rowsProp.arraySize = LobbyState.PvpTeamCapacity;
        for (int i = 0; i < LobbyState.PvpTeamCapacity; i++)
        {
            var r = PvpDarkHudUiKit.NewRect("MemberRow_" + (i + 1), col, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f - i * 74f), new Vector2(0f, 64f));
            var bg = PvpDarkHudUiKit.AddStretchImage("RowBg", r, PvpDarkHudUiKit.CardSprite, new Color(1f, 1f, 1f, 0.04f), UnityEngine.UI.Image.Type.Sliced);
            var slotR = PvpDarkHudUiKit.NewRect("Slot", r, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(30f, 0f));
            var slotT = PvpDarkHudUiKit.AddTmp("Num", slotR, (i + 1).ToString(), 17f, FontStyles.Bold, teamCol, TextAlignmentOptions.Center);
            var nameR = PvpDarkHudUiKit.NewRect("Name", r, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(-248f, 0f));
            var nameT = PvpDarkHudUiKit.AddTmp("Text", nameR, "干员", 17f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            var killR = PvpDarkHudUiKit.NewRect("Kills", r, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-146f, 0f), new Vector2(52f, 0f));
            var killT = PvpDarkHudUiKit.AddTmp("Val", killR, "0", 18f, FontStyles.Bold, PvpDarkGlassTheme.TextPrimary, TextAlignmentOptions.Center);
            var dieR = PvpDarkHudUiKit.NewRect("Deaths", r, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-84f, 0f), new Vector2(52f, 0f));
            var dieT = PvpDarkHudUiKit.AddTmp("Val", dieR, "0", 18f, FontStyles.Bold, PvpDarkGlassTheme.TextSecondary, TextAlignmentOptions.Center);
            var hsR = PvpDarkHudUiKit.NewRect("Headshot", r, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(62f, 0f));
            var hsT = PvpDarkHudUiKit.AddTmp("Val", hsR, "0%", 16f, FontStyles.Bold, PvpDarkGlassTheme.AccentGold, TextAlignmentOptions.MidlineRight);

            SerializedProperty elem = rowsProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("Root").objectReferenceValue = r.gameObject;
            elem.FindPropertyRelative("RowBg").objectReferenceValue = bg;
            elem.FindPropertyRelative("SlotText").objectReferenceValue = slotT;
            elem.FindPropertyRelative("NameText").objectReferenceValue = nameT;
            elem.FindPropertyRelative("KillsText").objectReferenceValue = killT;
            elem.FindPropertyRelative("DeathsText").objectReferenceValue = dieT;
            elem.FindPropertyRelative("HeadshotText").objectReferenceValue = hsT;
        }
    }

    private static void RestyleTelemetryPrefabInPlace()
    {
        if (!File.Exists(TelemetryPrefabPath)) return;
        GameObject root = PrefabUtility.LoadPrefabContents(TelemetryPrefabPath);
        try
        {
            SettingsShape[] shapes = root.GetComponentsInChildren<SettingsShape>(true);
            for (int i = 0; i < shapes.Length; i++)
            {
                string n = shapes[i].gameObject.name;
                if (n.Contains("Border") || shapes[i].outline)
                    shapes[i].color = PvpDarkGlassTheme.BorderCyan;
                else if (n.Contains("Key") || n.Contains("Esc"))
                    shapes[i].color = PvpDarkGlassTheme.AccentCyan;
                else
                    shapes[i].color = PvpDarkGlassTheme.GlassDeep;
                shapes[i].SetVerticesDirty();
            }
            UnityEngine.UI.Text[] texts = root.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                string n = texts[i].gameObject.name;
                texts[i].color = (n.Contains("Key") || texts[i].text == "ESC")
                    ? PvpDarkGlassTheme.TextDarkInk
                    : PvpDarkGlassTheme.TextPrimary;
            }
            PrefabUtility.SaveAsPrefabAsset(root, TelemetryPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void InstallIntoPvpScene()
    {
        string previousScenePath = SceneManager.GetActiveScene().path;
        Scene pvpScene = EditorSceneManager.OpenScene(PvpScenePath, OpenSceneMode.Single);
        try
        {
            HideLegacyPanelsInScene(pvpScene);
            EnsureScenePrefabInstance<PvpDarkMainHudView>(pvpScene, PvpDarkHudPrefabBuilder.OutputPrefabPath, true);
            EnsureScenePrefabInstance<PvpTacticalWeaponHudView>(pvpScene, "Assets/Resources/UI/PvpTacticalWeaponHud.prefab", false);
            EnsureScenePrefabInstance<PvpDarkScoreboardView>(pvpScene, ScoreboardPrefabPath, true);
            EditorSceneManager.SaveScene(pvpScene);
        }
        finally
        {
            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != PvpScenePath && File.Exists(previousScenePath))
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
        }
    }

    private static void HideLegacyPanelsInScene(Scene scene)
    {
        string[] legacyChildren = { "ScoringPanel", "SelfHealthBarPanel", "TeamLifePanel", "WeaponPanel", "SettlementPanel" };
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "GamePanel")
                {
                    for (int i = 0; i < legacyChildren.Length; i++)
                    {
                        Transform sub = t.Find(legacyChildren[i]);
                        if (sub != null) sub.gameObject.SetActive(false);
                    }
                }
                else if (t.name == "RecordPanel")
                {
                    for (int i = 0; i < t.childCount; i++)
                        t.GetChild(i).gameObject.SetActive(false);
                }
            }
        }
    }

    private static void EnsureScenePrefabInstance<T>(Scene scene, string prefabPath, bool activeByDefault) where T : Component
    {
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            T existing = r.GetComponentInChildren<T>(true);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);
        }
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (asset == null) return;
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
        inst.SetActive(activeByDefault);
    }
}
