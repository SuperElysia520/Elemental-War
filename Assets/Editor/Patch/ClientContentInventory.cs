using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>逐文件列出显式收集、传递依赖、场景引用和上一次客户端构建日志中实际列出的资源。</summary>
internal static class ClientContentInventory
{
    private const string BuildLog = "Logs/FPS-Client.log";
    private const string ReportPath = "Logs/FPS-ContentInventory.tsv";

    [MenuItem("Tools/FPS/Resource/Export Client Inventory")]
    public static void Export()
    {
        Directory.CreateDirectory("Logs");
        var entries = FpsPatchAssets.Entries().ToDictionary(x => x.Path, StringComparer.Ordinal);
        var hot = Dependencies(entries.Keys.ToArray());
        var scenes = Dependencies(GameFlowBuildScenes.Get(false).ToArray());
        var files = AssetDatabase.GetAllAssetPaths()
            .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) && File.Exists(path))
            .OrderBy(path => path, StringComparer.Ordinal).ToArray();
        var resources = Dependencies(files.Where(path => path.Contains("/Resources/")).ToArray());
        var built = ReadBuiltAssets();
        int count = 0;
        using var writer = new StreamWriter(ReportPath, false, new System.Text.UTF8Encoding(true));
        writer.WriteLine("Path\tGUID\tSourceBytes\tGroup\tKind\tInPackageGraph\tSceneReference\tResourcesReference\tListedInBuildLog\tSourceRole");
        foreach (string path in files)
        {
            bool root = entries.TryGetValue(path, out var entry);
            bool packaged = hot.Contains(path);
            bool listed = built.Contains(path);
            if (listed && packaged && !path.EndsWith(".cs", StringComparison.Ordinal)) count++;
            writer.WriteLine($"{path}\t{AssetDatabase.AssetPathToGUID(path)}\t{new FileInfo(path).Length}\t" +
                $"{entry.Group}\t{(root ? entry.Kind.ToString() : "")}\t{packaged}\t{scenes.Contains(path)}\t" +
                $"{resources.Contains(path)}\t{listed}\t{Role(path)}");
        }
        Debug.Log($"[FPS Inventory] files={files.Length} entries={entries.Count} graph={hot.Count} " +
            $"listed={built.Count} sharedCandidates={count} log={ReportPath}");
    }

    private static HashSet<string> Dependencies(string[] roots) =>
        new HashSet<string>(AssetDatabase.GetDependencies(roots, true), StringComparer.Ordinal);

    private static string Role(string path)
    {
        if (path.Contains("/Editor/")) return "Editor";
        if (path.Contains("/StreamingAssets/")) return "StreamingAssets";
        if (!path.EndsWith(".cs", StringComparison.Ordinal)) return "Asset";
        if (path.StartsWith("Assets/Scripts/HotUpdate/", StringComparison.Ordinal)) return "HotUpdate";
        return "OtherScript";
    }

    // 源场景会在客户端构建副本中拆除页面，不能仅根据源场景依赖判断实际重复打包。
    private static HashSet<string> ReadBuiltAssets()
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (!File.Exists(BuildLog)) return result;
        bool listing = false;
        foreach (string line in File.ReadLines(BuildLog))
        {
            if (line.StartsWith("Used Assets and files from the Resources folder", StringComparison.Ordinal))
            {
                listing = true;
                result.Clear();
                continue;
            }
            if (!listing) continue;
            int index = line.IndexOf("% Assets/", StringComparison.Ordinal);
            if (index >= 0) result.Add(line.Substring(index + 2).TrimEnd());
            else if (line.StartsWith("---", StringComparison.Ordinal)) listing = false;
        }
        return result;
    }
}
