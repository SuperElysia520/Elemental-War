using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using dnlib.DotNet;
using HybridCLR.HotUpdate;
using UnityEditor.Build;
using UnityEngine;

/// <summary>使用本次母包的实际裁剪程序集，而非当前编辑器程序集判断补丁兼容性。</summary>
internal static class FpsPatchCompatibility
{
    private const string Contracts = "Assets/Scripts/Foundation/Contracts";
    private const string HotAssembly = "FPS.HotUpdate";

    internal static void Check(string archive, bool baseline)
    {
        string dll = FpsPatchEnvironment.HotDll;
        string fingerprint = Path.Combine(archive, "client-contract.sha256");
        string current = ContractHash();
        if (!baseline && (!File.Exists(fingerprint) || File.ReadAllText(fingerprint) != current))
            throw new BuildFailedException("母包接口或资源绑定清单已变化，需要新母包。");
        using (var module = ModuleDefMD.Load(File.ReadAllBytes(dll)))
        {
            foreach (var reference in module.GetAssemblyRefs())
            {
                string name = reference.Name;
                if (name != "FPS.Contracts" && name != "mscorlib" && name != "System" && name != "System.Core")
                    throw new BuildFailedException("热更程序集引用越界 " + name);
            }
            var entry = module.Find(FPS.Update.PatchSession.ENTRY, false);
            if (entry == null || !entry.Interfaces.Any(i => i.Interface.FullName == "FPS.Contracts.ILobbyPresentation"))
                throw new BuildFailedException("热更入口不满足母包约定");
        }
        var checker = new MissingMetadataChecker(archive, new[] { HotAssembly });
        if (!checker.Check(dll)) throw new BuildFailedException("热更 DLL 需要未保留的 AOT 元数据，请检查缺失项");
        if (baseline) File.WriteAllText(fingerprint, current);
        Debug.Log("[FPS Patch] AOT + contracts OK " + current);
    }

    private static string ContractHash()
    {
        var data = new StringBuilder();
        foreach (string file in Directory.GetFiles(Contracts, "*.cs", SearchOption.AllDirectories)
            .Concat(new[] { "Assets/Scripts/Foundation/Resource/PanelCatalog.cs", "Assets/Scripts/Foundation/Resource/ClientCatalog.cs", "Assets/Scripts/HotUpdate/FPS.HotUpdate.asmdef" })
            .OrderBy(p => p, StringComparer.Ordinal))
            data.Append(Path.GetFileName(file)).Append('\n').Append(File.ReadAllText(file).Replace("\r\n", "\n")).Append('\n');
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(data.ToString())));
    }
}
