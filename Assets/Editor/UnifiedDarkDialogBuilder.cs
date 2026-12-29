using System;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>大厅全局深色毛玻璃通用弹窗预制体升级器：原地更新 MessageDialog 与 ConfirmDialog 预制体且不改变根引用 GUID/FileID。</summary>
public static class UnifiedDarkDialogBuilder
{
    public const string MESSAGE_DIALOG_PATH = "Assets/Resource/UI/Prefab/Mvc/MessageDialog.prefab";
    public const string CONFIRM_DIALOG_PATH = "Assets/Resource/UI/Prefab/Mvc/ConfirmDialog.prefab";
    private const string FONT_ASSET_PATH = "Assets/Resource/UI/UnifiedLobby/Fonts/UnifiedLobbyBody.asset";
    private const string DIALOG_REQUIRED_CHARS =
        "系统提示操作确认取消我知道了请先离开当前队伍/房间训练靶场尚未就绪保存失败确定退出游戏放弃更改并返回NOTICECONFIRM" +
        "请先登录账号自定义匹配其他玩家可通过列表加入再浏览重新载入会未的是否继续该功能开放尚有返回作战大厅编辑角色与配装正在全员或进入对局稍后" +
        "场景在编辑器中制作并保存然后将勾选连接已断开加入服务器密码错误人数已满网络请求超时，。？！：；·/()[]-0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz ";

    /// <summary>将大厅通用提示弹窗与二次确认弹窗原地升级为深色毛玻璃战术卡片样式，由编辑器菜单或靶场总装脚本调用。</summary>
    [MenuItem("Tools/FPS/UI/Upgrade Dark Glass Lobby Dialogs")]
    public static void UpgradeLobbyDialogs()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出 Play Mode 再升级通用弹窗预制体。");

        TMP_FontAsset font = LoadAndWarmFont(DIALOG_REQUIRED_CHARS);
        UpgradeSingleDialogPrefab(MESSAGE_DIALOG_PATH, font, false);
        UpgradeSingleDialogPrefab(CONFIRM_DIALOG_PATH, font, true);
        AssetDatabase.SaveAssets();
        Debug.Log("[UnifiedDarkDialog] 已将 MessageDialog 与 ConfirmDialog 升级为深色毛玻璃统一弹窗样式。");
    }

    internal static TMP_FontAsset LoadAndWarmFont(string requiredChars)
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_ASSET_PATH);
        if (font == null)
            throw new InvalidOperationException("缺少大厅 TMP 字体资产: " + FONT_ASSET_PATH);
        font.TryAddCharacters(requiredChars, out _);
        PersistFontAtlasSubAssets(font);
        EditorUtility.SetDirty(font);
        return font;
    }

    private static void PersistFontAtlasSubAssets(TMP_FontAsset font)
    {
        if (font.atlasTextures == null) return;
        for (int i = 0; i < font.atlasTextures.Length; i++)
        {
            Texture2D tex = font.atlasTextures[i];
            if (tex == null) continue;
            if (!AssetDatabase.Contains(tex))
                AssetDatabase.AddObjectToAsset(tex, font);
            EditorUtility.SetDirty(tex);
        }
    }

    private static void UpgradeSingleDialogPrefab(string prefabPath, TMP_FontAsset font, bool hasCancelButton)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            if (!contents.TryGetComponent(out RectTransform rootRect) || !contents.TryGetComponent(out LobbyDialogView dialogView))
                throw new InvalidOperationException("弹窗预制体缺少根节点 RectTransform 或 LobbyDialogView: " + prefabPath);

            DarkGlassDialogBindings bindings = LobbyDialogStyleFactory.RebuildHierarchy(rootRect, font, hasCancelButton);
            dialogView.BindAuthoredDarkGlass(in bindings);
            contents.SetActive(false);
            EditorUtility.SetDirty(dialogView);
            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath, out bool succeeded);
            if (!succeeded)
                throw new InvalidOperationException("保存深色毛玻璃弹窗预制体失败: " + prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
