using System.IO;
using System.Linq;
using System.Xml.Linq;
using FPS.Resource;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.UnityLinker;
using UnityEngine;

internal sealed class ClientContentLinker : IUnityLinkerProcessor
{
    public int callbackOrder => 200;

    public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
    {
        if (EditorUserBuildSettings.standaloneBuildSubtarget == StandaloneBuildSubtarget.Server) return null;
        var prefabs = FpsPatchAssets.Entries().Where(e => e.Path.EndsWith(".prefab"));
        var types = prefabs.Select(e => AssetDatabase.LoadAssetAtPath<GameObject>(e.Path))
            .SelectMany(p => p.GetComponentsInChildren<MonoBehaviour>(true))
            .Where(script => script != null).Select(script => script.GetType()).Distinct()
            .GroupBy(type => type.Assembly.GetName().Name);
        var linker = new XElement("linker");
        foreach (var group in types)
        {
            var assembly = new XElement("assembly", new XAttribute("fullname", group.Key));
            foreach (var type in group.OrderBy(t => t.FullName))
                assembly.Add(new XElement("type", new XAttribute("fullname", type.FullName), new XAttribute("preserve", "all")));
            linker.Add(assembly);
        }
        string path = Path.GetFullPath("Temp/FpsContent-link.xml");
        linker.Save(path);
        return path;
    }
}
