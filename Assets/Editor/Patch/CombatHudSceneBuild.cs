using System;
using System.Collections.Generic;
using FPS.Resource;
using FPS.Training;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>只处理打包中的场景副本。编辑场景仍保留可视实例、覆盖属性和训练场引用。</summary>
public sealed class CombatHudSceneBuild : IProcessSceneWithReport
{
    public int callbackOrder => 100;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null || !BuildPipeline.isBuildingPlayer ||
            EditorUserBuildSettings.standaloneBuildSubtarget == StandaloneBuildSubtarget.Server) return;
        if (scene.name != GameFlowScenes.PvpMatch && scene.name != GameFlowScenes.TrainingRange) return;

        var anchors = new Dictionary<string, CombatHudMount>();
        var roots = scene.GetRootGameObjects();
        foreach (var entry in PanelCatalog.Entries())
        {
            if (entry.Kind != ContentKind.Hud) continue;
            if (scene.name == GameFlowScenes.TrainingRange &&
                (entry.Path == PanelCatalog.MainHud || entry.Path == PanelCatalog.Board)) continue;
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(entry.Path);
            var viewType = CombatHudMount.Validate(entry.Path, template).GetType();
            foreach (var root in roots)
            {
                if (root == null) continue;
                foreach (var component in root.GetComponentsInChildren(viewType, true))
                {
                    if (anchors.ContainsKey(entry.Path)) throw new BuildFailedException("重复 HUD " + entry.Path);
                    anchors.Add(entry.Path, Replace(component.gameObject, entry.Path));
                }
            }
            if (!anchors.ContainsKey(entry.Path)) throw new BuildFailedException(scene.name + " 未绑定 " + entry.Path);
        }
        if (scene.name == GameFlowScenes.TrainingRange)
        {
            TrainingRangeBootstrap training = null;
            foreach (var root in roots)
                if (root != null && training == null) training = root.GetComponentInChildren<TrainingRangeBootstrap>(true);
            if (training == null) throw new BuildFailedException("训练场缺少组合根");
            training.BindMounts(anchors[PanelCatalog.WeaponHud], anchors[PanelCatalog.Telemetry], anchors[PanelCatalog.Settings]);
        }
        Debug.Log($"[FPS Patch] {scene.name} mounted={anchors.Count}");
    }

    private static CombatHudMount Replace(GameObject source, string path)
    {
        var before = (RectTransform)source.transform;
        var node = new GameObject(source.name + " Mount", typeof(RectTransform));
        SceneManager.MoveGameObjectToScene(node, source.scene);
        var after = (RectTransform)node.transform;
        after.SetParent(before.parent, false);
        after.SetSiblingIndex(before.GetSiblingIndex());
        after.anchorMin = before.anchorMin;
        after.anchorMax = before.anchorMax;
        after.pivot = before.pivot;
        after.sizeDelta = before.sizeDelta;
        after.anchoredPosition3D = before.anchoredPosition3D;
        after.localRotation = before.localRotation;
        after.localScale = before.localScale;
        var mount = node.AddComponent<CombatHudMount>();
        mount.Configure(path, source);
        Object.DestroyImmediate(source);
        return mount;
    }
}
