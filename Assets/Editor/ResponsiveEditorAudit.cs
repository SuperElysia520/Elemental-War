#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.UI.EditorTools
{
    /// <summary>PC 多分辨率 UI 自适应批量审计工具：只读检查所有场景与预制体的 CanvasScaler 与边界，不修改资产。</summary>
    public static class ResponsiveEditorAudit
    {
        private const float OUT_OF_BOUNDS_EPSILON = 2f;
        private const string REPORT_PATH = "Temp/ui_responsive_audit.md";

        private static readonly Vector2Int[] TargetResolutions =
        {
            new Vector2Int(1280, 720), new Vector2Int(1366, 768), new Vector2Int(1600, 900),
            new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3840, 2160),
            new Vector2Int(1280, 800), new Vector2Int(1440, 900), new Vector2Int(1680, 1050),
            new Vector2Int(1920, 1200), new Vector2Int(1024, 768), new Vector2Int(1280, 960),
            new Vector2Int(1280, 1024), new Vector2Int(2560, 1080), new Vector2Int(3440, 1440),
            new Vector2Int(3840, 1080), new Vector2Int(800, 600), new Vector2Int(960, 540),
            new Vector2Int(1500, 900), new Vector2Int(1200, 1000)
        };

        private static readonly string[] UiPrefabs =
        {
            "Assets/Resource/UI/Setting/SettingsPanel.prefab",
            "Assets/Resource/UI/UnifiedLobby/UnifiedHome.prefab",
            "Assets/Resource/UI/UnifiedLobby/LobbyMatchBanner.prefab",
            "Assets/Resource/UI/Prefab/Mvc/CustomRoomPanel.prefab",
            "Assets/Resource/UI/Prefab/Mvc/RoomsPanel.prefab",
            "Assets/Resource/UI/Prefab/Mvc/ProfilePanel.prefab",
            "Assets/Resource/UI/Prefab/Mvc/ConfirmDialog.prefab",
            "Assets/Resource/UI/Prefab/Mvc/MessageDialog.prefab",
            "Assets/Resource/UI/Prefab/Mvc/InitialNamePanel.prefab",
            "Assets/Resource/UI/Prefab/LoadingPanel.prefab",
            "Assets/Resource/UI/Wardrobe.prefab",
            "Assets/Resource/UI/WeaponArsenal.prefab",
            "Assets/Resource/UI/PvpDarkTacticalHud.prefab",
            "Assets/Resource/UI/PvpDarkScoreboard.prefab",
            "Assets/Resource/UI/PvpInMatchSettingsPanel.prefab",
            "Assets/Resource/UI/PvpMatchTelemetryHud.prefab",
            "Assets/Resource/UI/PvpTacticalWeaponHud.prefab"
        };

        /// <summary>执行全量 UI 多分辨率静态与 Canvas 几何审计，将 Markdown 报告写入 Temp/ui_responsive_audit.md。</summary>
        [MenuItem("Tools/UI Responsive/Run Full Resolution Audit")]
        public static void RunAudit()
        {
            var report = new StringBuilder(4096);
            report.AppendLine("# UI Multi-Resolution Audit Report");
            report.AppendLine();
            report.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            report.AppendLine();
            report.AppendLine("| Asset | Canvas | ScaleMode | RefRes | MatchMode | WorstClipIssue |");
            report.AppendLine("| --- | --- | --- | --- | --- | --- |");

            int issueCount = AuditBuildScenes(report);
            issueCount += AuditPrefabs(report);

            Directory.CreateDirectory("Temp");
            File.WriteAllText(REPORT_PATH, report.ToString(), Encoding.UTF8);
            Debug.Log($"[ResponsiveEditorAudit] 审计完成，问题项: {issueCount}，报告已写入: {REPORT_PATH}");
        }

        private static int AuditBuildScenes(StringBuilder report)
        {
            int issues = 0;
            Scene previousActive = SceneManager.GetActiveScene();
            string previousPath = previousActive.path;

            for (int i = 0; i < EditorBuildSettings.scenes.Length; i++)
            {
                EditorBuildSettingsScene entry = EditorBuildSettings.scenes[i];
                if (!entry.enabled) continue;
                Scene scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                GameObject[] roots = scene.GetRootGameObjects();
                for (int r = 0; r < roots.Length; r++)
                {
                    Canvas[] canvases = roots[r].GetComponentsInChildren<Canvas>(true);
                    for (int c = 0; c < canvases.Length; c++)
                        issues += EvaluateCanvas(entry.path, canvases[c], report);
                }
            }

            if (!string.IsNullOrEmpty(previousPath) && File.Exists(previousPath))
                EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
            return issues;
        }

        private static int AuditPrefabs(StringBuilder report)
        {
            int issues = 0;
            for (int i = 0; i < UiPrefabs.Length; i++)
            {
                string path = UiPrefabs[i];
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                Canvas[] canvases = prefab.GetComponentsInChildren<Canvas>(true);
                if (canvases.Length == 0)
                {
                    issues += EvaluateRootRectOnly(path, prefab.transform as RectTransform, report);
                    continue;
                }
                for (int c = 0; c < canvases.Length; c++)
                    issues += EvaluateCanvas(path, canvases[c], report);
            }
            return issues;
        }

        private static int EvaluateCanvas(string assetPath, Canvas canvas, StringBuilder report)
        {
            if (canvas.renderMode == RenderMode.WorldSpace) return 0;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                report.AppendLine($"| `{assetPath}` | `{canvas.name}` | MISSING | - | - | No CanvasScaler |");
                return 1;
            }

            string worstIssue = CheckCanvasAcrossResolutions(canvas, scaler);
            bool hasIssue = worstIssue != "OK";
            report.AppendLine($"| `{assetPath}` | `{canvas.name}` | {scaler.uiScaleMode} | {scaler.referenceResolution.x:0}x{scaler.referenceResolution.y:0} | {scaler.screenMatchMode} ({scaler.matchWidthOrHeight:0.00}) | {worstIssue} |");
            return hasIssue ? 1 : 0;
        }

        private static int EvaluateRootRectOnly(string assetPath, RectTransform root, StringBuilder report)
        {
            string note = root == null ? "No RectTransform" : "Sub-prefab (inherits parent CanvasScaler)";
            report.AppendLine($"| `{assetPath}` | `(root)` | Inherit | 1920x1080 | - | {note} |");
            return root == null ? 1 : 0;
        }

        private static string CheckCanvasAcrossResolutions(Canvas canvas, CanvasScaler scaler)
        {
            if (scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize)
                return $"Non-responsive scale mode: {scaler.uiScaleMode}";

            var rootRect = canvas.transform as RectTransform;
            if (rootRect == null) return "OK";

            for (int i = 0; i < TargetResolutions.Length; i++)
            {
                Vector2Int res = TargetResolutions[i];
                Vector2 logicalSize = ComputeLogicalCanvasSize(res, scaler);
                string childIssue = FindOutOfBoundsDirectChild(rootRect, logicalSize);
                if (!string.IsNullOrEmpty(childIssue))
                    return $"{res.x}x{res.y}: {childIssue}";
            }
            return "OK";
        }

        private static Vector2 ComputeLogicalCanvasSize(Vector2Int screen, CanvasScaler scaler)
        {
            Vector2 refRes = scaler.referenceResolution;
            float scaleX = screen.x / Mathf.Max(1f, refRes.x);
            float scaleY = screen.y / Mathf.Max(1f, refRes.y);
            float scale = scaler.screenMatchMode switch
            {
                CanvasScaler.ScreenMatchMode.Expand => Mathf.Min(scaleX, scaleY),
                CanvasScaler.ScreenMatchMode.Shrink => Mathf.Max(scaleX, scaleY),
                _ => Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(scaleX, 2f), Mathf.Log(scaleY, 2f), scaler.matchWidthOrHeight))
            };
            return new Vector2(screen.x / scale, screen.y / scale);
        }

        private static string FindOutOfBoundsDirectChild(RectTransform parent, Vector2 parentSize)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                if (!parent.GetChild(i).gameObject.activeSelf) continue;
                RectTransform child = parent.GetChild(i) as RectTransform;
                if (child == null) continue;
                if (IsFullStretch(child) || IsScaledStage(child)) continue;

                Rect rect = ComputeAnchoredRect(child, parentSize);
                if (rect.xMin < -OUT_OF_BOUNDS_EPSILON || rect.xMax > parentSize.x + OUT_OF_BOUNDS_EPSILON ||
                    rect.yMin < -OUT_OF_BOUNDS_EPSILON || rect.yMax > parentSize.y + OUT_OF_BOUNDS_EPSILON)
                    return $"`{child.name}` overflows ({rect.xMin:0},{rect.yMin:0})-({rect.xMax:0},{rect.yMax:0}) vs {parentSize.x:0}x{parentSize.y:0}";
            }
            return string.Empty;
        }

        private static bool IsFullStretch(RectTransform rect)
        {
            return rect.anchorMin == Vector2.zero && rect.anchorMax == Vector2.one;
        }

        private static bool IsScaledStage(RectTransform rect)
        {
            return rect.name == "Stage" && rect.GetComponentInParent<UnifiedLobbyLayout>() != null;
        }

        private static Rect ComputeAnchoredRect(RectTransform child, Vector2 parentSize)
        {
            float anchorLeft = child.anchorMin.x * parentSize.x;
            float anchorRight = child.anchorMax.x * parentSize.x;
            float anchorBottom = child.anchorMin.y * parentSize.y;
            float anchorTop = child.anchorMax.y * parentSize.y;
            float width = (anchorRight - anchorLeft) + child.sizeDelta.x;
            float height = (anchorTop - anchorBottom) + child.sizeDelta.y;
            float anchorCenterX = (anchorLeft + anchorRight) * 0.5f;
            float anchorCenterY = (anchorBottom + anchorTop) * 0.5f;
            float pivotX = anchorCenterX + child.anchoredPosition.x;
            float pivotY = anchorCenterY + child.anchoredPosition.y;
            float xMin = pivotX - width * child.pivot.x;
            float yMin = pivotY - height * child.pivot.y;
            return new Rect(xMin, yMin, width, height);
        }
    }
}
#endif
