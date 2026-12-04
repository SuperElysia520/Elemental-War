using System;
using System.Collections.Generic;
using FPS.Settings;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>无损克隆器：仅通过原样克隆现有 kb_scoreboard 标准行，在局外与局内设置预制体中追加 kb_chat 行，严禁修改其余节点属性。</summary>
public static class SettingsChatKeyRowCloner
{
    private const string LOBBY_SETTINGS_PREFAB = "Assets/Resource/UI/Setting/SettingsPanel.prefab";
    private const string IN_MATCH_SETTINGS_PREFAB = "Assets/Resources/UI/PvpInMatchSettingsPanel.prefab";
    private const string SOURCE_ROW_ID = "kb_scoreboard";
    private const string CHAT_ROW_ID = "kb_chat";
    private const string CHAT_CN_LABEL = "打开聊天";
    private const string CHAT_EN_LABEL = "OPEN CHAT";
    private const string CHAT_DEFAULT_KEY = "ENTER";

    /// <summary>在局外与局内设置预制体中无损克隆追加 kb_chat 键位行，由编辑器构建菜单调用，会保存预制体资产。</summary>
    [MenuItem("Tools/FPS/Settings/Clone Chat Key Row (Non-Destructive)")]
    public static void CloneChatKeyRow()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止 Play Mode 再执行键位行克隆。");

        CloneIntoOutOfMatchPrefab();
        CloneIntoInMatchPrefab();
        AssetDatabase.SaveAssets();
        SettingsPanelBuilder.Validate();
    }

    private static void CloneIntoOutOfMatchPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(LOBBY_SETTINGS_PREFAB);
        try
        {
            SettingsPanelView panelView = root.GetComponent<SettingsPanelView>();
            if (panelView == null)
                throw new InvalidOperationException("SettingsPanel.prefab 缺少 SettingsPanelView。");

            Dictionary<string, SettingsRowView> map = CollectLobbyRows(root);
            if (!map.ContainsKey(CHAT_ROW_ID))
            {
                if (!map.TryGetValue(SOURCE_ROW_ID, out SettingsRowView sourceRow) || sourceRow == null)
                    throw new InvalidOperationException("SettingsPanel.prefab 未找到模板行 kb_scoreboard。");

                SettingsRowView cloned = CloneLobbyKeyRow(sourceRow);
                map[CHAT_ROW_ID] = cloned;
            }

            RebuildOrderedRowArray(panelView, map);
            PrefabUtility.SaveAsPrefabAsset(root, LOBBY_SETTINGS_PREFAB);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Dictionary<string, SettingsRowView> CollectLobbyRows(GameObject root)
    {
        SettingsRowView[] found = root.GetComponentsInChildren<SettingsRowView>(true);
        var map = new Dictionary<string, SettingsRowView>(found.Length + 1);
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i] != null && !string.IsNullOrEmpty(found[i].settingId))
                map[found[i].settingId] = found[i];
        }
        return map;
    }

    private static SettingsRowView CloneLobbyKeyRow(SettingsRowView sourceRow)
    {
        Transform parent = sourceRow.transform.parent;
        GameObject cloneGo = Object.Instantiate(sourceRow.gameObject, parent, false);
        cloneGo.name = CHAT_ROW_ID;
        cloneGo.transform.SetSiblingIndex(sourceRow.transform.GetSiblingIndex() + 1);

        SettingsRowView clonedRow = cloneGo.GetComponent<SettingsRowView>();
        clonedRow.settingId = CHAT_ROW_ID;
        Transform labelNode = cloneGo.transform.Find("Label");
        if (labelNode != null && labelNode.TryGetComponent(out UnityEngine.UI.Text labelText))
            labelText.text = CHAT_CN_LABEL;

        Transform englishNode = cloneGo.transform.Find("English");
        if (englishNode != null && englishNode.TryGetComponent(out UnityEngine.UI.Text englishText))
            englishText.text = CHAT_EN_LABEL;

        if (clonedRow.valueText != null)
            clonedRow.valueText.text = CHAT_DEFAULT_KEY;
        return clonedRow;
    }

    private static void RebuildOrderedRowArray(SettingsPanelView panelView, Dictionary<string, SettingsRowView> map)
    {
        var ordered = new List<SettingsRowView>(SettingsSchema.Rows.Length);
        for (int i = 0; i < SettingsSchema.Rows.Length; i++)
        {
            string id = SettingsSchema.Rows[i].id;
            if (!map.TryGetValue(id, out SettingsRowView row) || row == null)
                throw new InvalidOperationException("SettingsPanel.prefab 缺少设置行: " + id);
            ordered.Add(row);
        }
        panelView.rows = ordered.ToArray();
    }

    private static void CloneIntoInMatchPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(IN_MATCH_SETTINGS_PREFAB);
        try
        {
            PvpInMatchSettingsView view = root.GetComponent<PvpInMatchSettingsView>();
            if (view == null)
                throw new InvalidOperationException("PvpInMatchSettingsPanel.prefab 缺少 PvpInMatchSettingsView。");

            InMatchSettingRowView existingChat = FindInMatchRow(root, CHAT_ROW_ID);
            if (existingChat == null)
            {
                InMatchSettingRowView sourceRow = FindInMatchRow(root, SOURCE_ROW_ID);
                if (sourceRow == null)
                    throw new InvalidOperationException("PvpInMatchSettingsPanel.prefab 未找到 kb_scoreboard。");
                CloneInMatchKeyRow(sourceRow);
            }

            SyncInMatchRowArray(view, root);
            PrefabUtility.SaveAsPrefabAsset(root, IN_MATCH_SETTINGS_PREFAB);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static InMatchSettingRowView FindInMatchRow(GameObject root, string targetId)
    {
        InMatchSettingRowView[] rows = root.GetComponentsInChildren<InMatchSettingRowView>(true);
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i] != null && rows[i].SettingId == targetId)
                return rows[i];
        }
        return null;
    }

    private static void CloneInMatchKeyRow(InMatchSettingRowView sourceRow)
    {
        Transform parent = sourceRow.transform.parent;
        GameObject cloneGo = Object.Instantiate(sourceRow.gameObject, parent, false);
        cloneGo.name = CHAT_ROW_ID;
        cloneGo.transform.SetSiblingIndex(sourceRow.transform.GetSiblingIndex() + 1);

        InMatchSettingRowView clonedView = cloneGo.GetComponent<InMatchSettingRowView>();
        var rowSo = new SerializedObject(clonedView);
        rowSo.FindProperty("_settingId").stringValue = CHAT_ROW_ID;
        var valueProp = rowSo.FindProperty("_valueText");
        if (valueProp != null && valueProp.objectReferenceValue is UnityEngine.UI.Text keycapText)
            keycapText.text = CHAT_DEFAULT_KEY;
        rowSo.ApplyModifiedPropertiesWithoutUndo();

        UnityEngine.UI.Text[] texts = cloneGo.GetComponentsInChildren<UnityEngine.UI.Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] != null && texts[i].text == "计分板")
                texts[i].text = CHAT_CN_LABEL;
        }
    }

    private static void SyncInMatchRowArray(PvpInMatchSettingsView view, GameObject root)
    {
        InMatchSettingRowView[] allRows = root.GetComponentsInChildren<InMatchSettingRowView>(true);
        var viewSo = new SerializedObject(view);
        SerializedProperty rowsProp = viewSo.FindProperty("_settingRows");
        rowsProp.arraySize = allRows.Length;
        for (int i = 0; i < allRows.Length; i++)
            rowsProp.GetArrayElementAtIndex(i).objectReferenceValue = allRows[i];
        viewSo.ApplyModifiedPropertiesWithoutUndo();
    }
}
