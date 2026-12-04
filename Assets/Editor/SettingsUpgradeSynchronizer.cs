using System;
using System.Collections.Generic;
using System.Linq;
using FPS.Settings;
using FPS.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>编辑器界面构建器分部类（规则 §1 例外：Editor UI 层级构建与样式同步）：升级六页签、移除快速预设并同步新设置行。</summary>
public static partial class SettingsPanelBuilder
{
    [MenuItem("Tools/FPS/Settings/Upgrade Keys And Privacy Page")]
    public static void UpgradeKeysAndPrivacy()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Stop Play Mode before upgrading settings.");
        chinese = SettingsLegacyTextMigration.EnsureBodyFont();
        latin = chinese;
        Require(chinese != null, "Settings body font is missing.");
        lobbyHeading = PrepareLobbyHeading();

        var go = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var view = go.GetComponent<SettingsPanelView>();
            Require(view != null, "SettingsPanelView is missing on prefab.");
            UpgradeLeftNavigation(go.transform, view);
            EnsurePrivacyScrollPage(go.transform, view);
            SyncAllTabsAndPrivacyRows(view);
            view.InitializeEditorPreview();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(go); }

        AssetDatabase.SaveAssets();
        SyncOpenLobbySceneInstance();
        Validate();
        Debug.Log("[Settings] Upgraded SettingsPanel prefab: 6 tabs, Quick Presets removed, 17 keybinds & Privacy page active.");
    }

    private static void UpgradeLeftNavigation(Transform root, SettingsPanelView view)
    {
        var nav = (RectTransform)root.Find("Stage/Navigation");
        Place(nav, 40f, 134f, 292f, 814f);
        for (int i = nav.childCount - 1; i >= 0; i--)
            if (nav.GetChild(i).name.StartsWith("Quick", StringComparison.Ordinal))
                Object.DestroyImmediate(nav.GetChild(i).gameObject);
        view.quickButtons = Array.Empty<UnityEngine.UI.Button>();
        view.quickHighlights = Array.Empty<SettingsShape>();

        int tabCount = SettingsSchema.Titles.Length;
        EnsureSixTabArrays(nav, view, tabCount);
        for (int i = 0; i < tabCount; i++)
        {
            var btn = view.tabButtons[i];
            Place((RectTransform)btn.transform, 0f, 12f + i * 116f, 292f, 96f);
            Round(view.tabHighlights[i], i == 0 ? SettingsPalette.Gold : SettingsPalette.Tab, 20f);
            StyleBorder(btn.transform, 20f);
            Hide(btn.transform, "ActiveEdge", "Index", "English", "Separator", "Label");
            ConfigureTabIcon(btn.transform, i);
            view.tabLabels[i].text = SettingsSchema.Titles[i];
            TextAt(view.tabLabels[i], 106f, 12f, 170f, 72f, 36f, true);
        }
    }

    private static void EnsureSixTabArrays(RectTransform nav, SettingsPanelView view, int count)
    {
        view.tabButtons = new UnityEngine.UI.Button[count];
        view.tabHighlights = new SettingsShape[count];
        view.tabLabels = new UnityEngine.UI.Text[count];
        view.tabEnglish = new UnityEngine.UI.Text[count];
        for (int i = 0; i < count; i++)
        {
            Transform tab = nav.Find("Tab" + (i + 1)) ?? CreateClonedTab(nav, i);
            view.tabButtons[i] = tab.GetComponent<UnityEngine.UI.Button>();
            view.tabHighlights[i] = (SettingsShape)view.tabButtons[i].targetGraphic;
            view.tabLabels[i] = tab.Find("Chinese").GetComponent<UnityEngine.UI.Text>();
            view.tabEnglish[i] = tab.Find("English").GetComponent<UnityEngine.UI.Text>();
            view.tabEnglish[i].text = (i + 1).ToString("00") + " / " + SettingsSchema.English[i];
        }
    }

    private static Transform CreateClonedTab(RectTransform nav, int index)
    {
        var clone = Object.Instantiate(nav.Find("Tab5").gameObject, nav, false);
        clone.name = "Tab" + (index + 1);
        return clone.transform;
    }

    private static void ConfigureTabIcon(Transform tabTransform, int tabIndex)
    {
        Transform iconNode = tabTransform.Find("Icon");
        if (iconNode == null) return;
        Place((RectTransform)iconNode, 30f, 24f, 48f, 48f);
        if (iconNode.TryGetComponent(out UnityEngine.UI.Image iconImg))
        {
            if (tabIndex == SettingsSchema.PRIVACY_TAB_INDEX)
                iconImg.sprite = SettingsPrivacyIconGenerator.EnsurePrivacyShieldSprite();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            return;
        }
        if (!iconNode.TryGetComponent(out SettingsShape iconShape)) return;
        iconShape.outline = false; iconShape.gradient = false; iconShape.stroke = 3.6f;
        iconShape.shape = tabIndex == SettingsSchema.PRIVACY_TAB_INDEX
            ? SettingsShape.ShapeKind.Shield
            : (SettingsShape.ShapeKind)((int)SettingsShape.ShapeKind.Monitor + tabIndex);
        iconShape.SetVerticesDirty();
    }

    private static void EnsurePrivacyScrollPage(Transform root, SettingsPanelView view)
    {
        var main = (RectTransform)root.Find("Stage/ContentPanel");
        int count = SettingsSchema.Titles.Length;
        var pages = new GameObject[count];
        var scrolls = new UnityEngine.UI.ScrollRect[count];
        for (int i = 0; i < Mathf.Min(view.scrollViews.Length, count); i++) { scrolls[i] = view.scrollViews[i]; pages[i] = scrolls[i].gameObject; }
        var privacyNode = main.Find("PRIVACY");
        var privacyScroll = privacyNode != null ? privacyNode.GetComponent<UnityEngine.UI.ScrollRect>() : CreateScroll("PRIVACY", main, 36f, 118f, 1443f, 668f);
        EnsureVerticalContentLayout(privacyScroll.content);
        StyleLobbyPage(privacyScroll, SettingsSchema.PRIVACY_TAB_INDEX);
        privacyScroll.gameObject.SetActive(false);
        scrolls[SettingsSchema.PRIVACY_TAB_INDEX] = privacyScroll;
        pages[SettingsSchema.PRIVACY_TAB_INDEX] = privacyScroll.gameObject;
        view.scrollViews = scrolls; view.tabPages = pages;
    }

    private static void EnsureVerticalContentLayout(RectTransform content)
    {
        var layout = content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>() ?? content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
        layout.spacing = 10f; layout.padding = new RectOffset(0, 0, 0, 12);
        var fitter = content.GetComponent<UnityEngine.UI.ContentSizeFitter>() ?? content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
        fitter.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
    }

    private static void SyncAllTabsAndPrivacyRows(SettingsPanelView view)
    {
        var validIds = new HashSet<string>(SettingsSchema.Rows.Select(r => r.id));
        var existingRows = CollectValidRows(view.gameObject, validIds);
        for (int tab = 0; tab < SettingsSchema.Titles.Length; tab++)
            if (tab != 4) SyncScrollTabContent(view, tab, existingRows);
        view.rows = SettingsSchema.Rows.Select(r => existingRows[r.id]).ToArray();
    }

    private static Dictionary<string, SettingsRowView> CollectValidRows(GameObject root, HashSet<string> validIds)
    {
        var map = new Dictionary<string, SettingsRowView>();
        foreach (var row in root.GetComponentsInChildren<SettingsRowView>(true))
        {
            if (!validIds.Contains(row.settingId) || map.ContainsKey(row.settingId)) { Object.DestroyImmediate(row.gameObject); continue; }
            map[row.settingId] = row;
        }
        return map;
    }

    private static void SyncScrollTabContent(SettingsPanelView view, int tab, Dictionary<string, SettingsRowView> existingRows)
    {
        var content = view.scrollViews[tab].content;
        if (tab == SettingsSchema.PRIVACY_TAB_INDEX)
            foreach (string n in new[] { "AccountSummaryCard", "BlockedListActionRow", "ClearCacheActionRow" })
                if (content.Find(n) != null) Object.DestroyImmediate(content.Find(n).gameObject);

        int sibling = 0;
        SettingsPrivacyAccountView privacyView = null;
        for (int sec = 0; sec < SettingsSchema.Sections[tab].Length; sec++)
        {
            EnsureLobbySection(content, SettingsSchema.Sections[tab][sec], sec).SetSiblingIndex(sibling++);
            if (tab == SettingsSchema.PRIVACY_TAB_INDEX && sec == 0)
            {
                privacyView = SettingsPrivacyPageBuilder.BuildAccountCard(content, chinese, lobbyHeading);
                privacyView.transform.SetSiblingIndex(sibling++);
            }
            foreach (var def in SettingsSchema.Rows.Where(r => r.tab == tab && r.section == sec))
                GetOrCreateLobbyRow(content, def, existingRows).transform.SetSiblingIndex(sibling++);
        }
        FinalizeTabExtras(view, content, tab, sibling, privacyView);
    }

    private static void FinalizeTabExtras(SettingsPanelView view, RectTransform content, int tab, int sibling, SettingsPrivacyAccountView privacyView)
    {
        if (tab == 3 && content.Find("FixedKeysHint") != null)
        {
            var hint = content.Find("FixedKeysHint"); hint.SetSiblingIndex(sibling);
            var txt = hint.GetComponent<UnityEngine.UI.Text>();
            txt.font = chinese; txt.fontSize = 18; txt.color = SettingsPalette.Secondary; txt.text = SettingsSchema.FIXED_KEYS_HINT;
            SetHeight(hint.gameObject, 50f);
        }
        if (tab != SettingsSchema.PRIVACY_TAB_INDEX || privacyView == null) return;
        SettingsPrivacyPageBuilder.BuildBottomActionRows(content, chinese, out var blockedBtn, out var cacheBtn);
        blockedBtn.transform.parent.SetSiblingIndex(sibling++);
        cacheBtn.transform.parent.SetSiblingIndex(sibling);
        var so = new SerializedObject(privacyView);
        so.FindProperty("_openBlockedButton").objectReferenceValue = blockedBtn;
        so.FindProperty("_clearCacheButton").objectReferenceValue = cacheBtn;
        so.ApplyModifiedPropertiesWithoutUndo();
        view.BindPrivacyViewInEditor(privacyView);
    }

    private static RectTransform EnsureLobbySection(RectTransform content, string pair, int secIndex)
    {
        var existing = content.Find("Section" + (secIndex + 1)) as RectTransform;
        if (existing == null) return SettingsPrivacyPageBuilder.CreateLobbySectionHeader(content, pair, secIndex, lobbyHeading);
        SetHeight(existing.gameObject, 50f);
        Hide(existing, "Background", "TopAccent", "English", "Rule", "Number", "Separator");
        var glyph = existing.Find("Glyph").GetComponent<SettingsShape>(); Round(glyph, C("50F2F3"), 4f); Place(glyph.rectTransform, 0f, 12f, 7f, 27f);
        var label = existing.Find("Chinese").GetComponent<UnityEngine.UI.Text>(); label.text = pair.Split('|')[0];
        TextAt(label, 22f, 3f, 700f, 44f, 27f, true);
        return existing;
    }

    private static SettingsRowView GetOrCreateLobbyRow(RectTransform content, SettingDefinition def, Dictionary<string, SettingsRowView> existingRows)
    {
        if (!existingRows.TryGetValue(def.id, out var row) || row == null) { row = BuildRow(content, def, 1443f, 650f); existingRows[def.id] = row; }
        row.transform.SetParent(content, false);
        foreach (var text in row.GetComponentsInChildren<UnityEngine.UI.Text>(true)) { if (text.name == "Caret") text.text = ""; text.font = chinese; text.color = LobbyWhite; }
        foreach (var btn in row.GetComponentsInChildren<UnityEngine.UI.Button>(true)) SettingsPrivacyPageBuilder.ApplyButtonTint(btn);
        StyleLobbyRow(row, 1443f, 650f, 92f);
        return row;
    }

    private static void SyncOpenLobbySceneInstance()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/GameLobby.unity") return;
        var instance = Object.FindObjectOfType<LobbyUIRoot>(true)?.pages.OfType<SettingsPanelView>().FirstOrDefault();
        if (instance == null) return;
        bool wasActive = instance.gameObject.activeSelf;
        PrefabUtility.RevertPrefabInstance(instance.gameObject, InteractionMode.AutomatedAction);
        instance.gameObject.SetActive(wasActive);
        EditorSceneManager.SaveScene(scene);
    }
}
