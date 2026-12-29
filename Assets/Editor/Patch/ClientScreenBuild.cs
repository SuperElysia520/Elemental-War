using System.Collections.Generic;
using System.Linq;
using FPS.Resource;
using FPS.Training;
using FPS.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>只替换客户端构建副本中的已知实例。服务器和编辑场景不写回。</summary>
internal sealed class ClientScreenBuild : IProcessSceneWithReport
{
    public int callbackOrder => 110;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || !BuildPipeline.isBuildingPlayer ||
            EditorUserBuildSettings.standaloneBuildSubtarget == StandaloneBuildSubtarget.Server) return;
        if (scene.name != GameFlowScenes.MultiplayerLobby && scene.name != GameFlowScenes.TrainingRange &&
            scene.name != GameFlowScenes.Login) return;
        Process(scene);
    }

    internal static void CheckScreens()
    {
        string token = "ScreenCheck_" + System.Guid.NewGuid().ToString("N");
        string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets", token));
        if (folder != "Assets/" + token) throw new BuildFailedException("创建临时场景目录失败");
        try
        {
            foreach (string name in new[] { GameFlowScenes.Login, GameFlowScenes.MultiplayerLobby, GameFlowScenes.TrainingRange })
            {
                string copy = folder + "/" + name + ".unity";
                if (!AssetDatabase.CopyAsset("Assets/Scenes/" + name + ".unity", copy))
                    throw new BuildFailedException("无法创建检查副本 " + name);
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(copy,
                    UnityEditor.SceneManagement.OpenSceneMode.Additive);
                try { Process(scene); }
                finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
            }
        }
        finally { AssetDatabase.DeleteAsset(folder); }
    }

    private static void Process(Scene scene)
    {
        var nodes = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        var mounts = new List<ScreenMount>();
        foreach (var screen in PanelCatalog.Screens)
        {
            if (screen.Path == PanelCatalog.Crosshair) continue;
            if (scene.name == GameFlowScenes.Login && screen.Path != PanelCatalog.InitialName) continue;
            if ((scene.name == GameFlowScenes.TrainingRange) != (screen.Path == PanelCatalog.TrainingHud)) continue;
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(screen.Path);
            var root = nodes.Where(t => t != null && t.name == screen.Name &&
                (screen.Name == "UID" ? t.GetComponent<LobbyIdentityView>() != null : t.childCount > 0)).ToArray();
            if (root.Length != 1 || template == null)
                throw new BuildFailedException($"{scene.name} 中 {screen.Name} 的唯一绑定失效，数量 {root.Length}");
            if (PrefabUtility.IsPartOfPrefabInstance(root[0]))
                PrefabUtility.UnpackPrefabInstance(root[0].gameObject, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            mounts.Add(Replace(root[0], screen.Path));
        }

        if (scene.name == GameFlowScenes.MultiplayerLobby) Single<LobbyUIRoot>(nodes).SetScreenMounts(mounts.ToArray());
        else if (scene.name == GameFlowScenes.Login) Single<LoginUI>(nodes).SetNameMount(mounts.Single());
        else Single<TrainingRangeBootstrap>(nodes).SetTrainingMount(mounts.Single());
        Debug.Log($"[FPS Patch] {scene.name} screens={mounts.Count}");
    }

    private static T Single<T>(Transform[] nodes) where T : Component =>
        nodes.Where(t => t != null).Select(t => t.GetComponent<T>()).Single(x => x != null);

    private static ScreenMount Replace(Transform source, string path)
    {
        var go = source is RectTransform ? new GameObject(source.name + " Slot", typeof(RectTransform)) :
            new GameObject(source.name + " Slot");
        go.SetActive(false);
        SceneManager.MoveGameObjectToScene(go, source.gameObject.scene);
        var anchor = go.transform;
        anchor.SetParent(source.parent, false);
        anchor.SetSiblingIndex(source.GetSiblingIndex());
        if (source is RectTransform before && anchor is RectTransform rect)
        {
            rect.anchorMin = before.anchorMin;
            rect.anchorMax = before.anchorMax;
            rect.pivot = before.pivot;
            rect.sizeDelta = before.sizeDelta;
            rect.anchoredPosition3D = before.anchoredPosition3D;
        }
        else anchor.localPosition = source.localPosition;
        anchor.localRotation = source.localRotation;
        anchor.localScale = source.localScale;
        var mount = new ScreenMount(source.gameObject, path, anchor);
        Object.DestroyImmediate(source.gameObject);
        return mount;
    }
}
