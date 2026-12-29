using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FPS.Resource;
using FPS.Update;
using HybridCLR;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class FpsPatchPublisher
{
    public static string Channel => Environment.GetEnvironmentVariable("FPS_PATCH_CHANNEL") ?? "local";
    private static string Player => Channel == "local" ? "Builds/RainyunTrial/ClientIL2CPP" :
        "Builds/FpsPatch/Players/" + Channel;
    public static string EXE => Player + "/NeverGiveUp.exe";
    public static string INSTALL => Player + "/NeverGiveUp_Data/StreamingAssets/FpsPatch";
    public static string SERVER => "Builds/FpsPatch/Windows" + (Channel == "local" ? "" : "/" + Channel);
    private const string ARCHIVE = "Builds/FpsPatch/Archive";
    private const string LOCAL_KEY = "Library/FpsPatch/local-test-rsa2048.xml";
    private const string KEY_ENV = "FPS_PATCH_SIGNING_KEY";
    private const string ENDPOINT_ENV = "FPS_PATCH_ENDPOINT";
    private const string CERTIFICATE_ENV = "FPS_PATCH_CERTIFICATE_SHA256";
    private const string LOCAL_ENDPOINT = "http://127.0.0.1:18761";

    internal static void PrepareClient()
    {
        if (Channel != "local" && Channel != "test" && Channel != "production")
            throw new BuildFailedException("无效的更新环境");
        if (Channel == "local" && Endpoint != LOCAL_ENDPOINT) throw new BuildFailedException("本地环境仅使用回环地址。");
        if (Channel != "local" && (!Uri.TryCreate(Endpoint, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback || !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment) || uri.AbsolutePath.TrimEnd('/') != "/Windows/" + Channel))
            throw new BuildFailedException("需要对应环境的 HTTPS 更新地址 /Windows/" + Channel);
        PatchBootstrap.ValidateCertificatePin(Endpoint, Environment.GetEnvironmentVariable(CERTIFICATE_ENV));
        FpsPatchEnvironment.Configure();
        FpsPatchAssets.Analyze();
        using var key = SigningKey(Endpoint, true);
    }

    private static string Endpoint => Environment.GetEnvironmentVariable(ENDPOINT_ENV) ?? LOCAL_ENDPOINT;

    private static RSA SigningKey(string endpoint, bool createLocal)
    {
        string file = Environment.GetEnvironmentVariable(KEY_ENV);
        var key = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false };
        if (string.IsNullOrEmpty(file))
        {
            if (endpoint != LOCAL_ENDPOINT)
                throw new BuildFailedException("正式发布必须配置 FPS_PATCH_SIGNING_KEY，并将私钥保存在项目以外。");
            file = LOCAL_KEY;
            if (createLocal && !File.Exists(file))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, key.ToXmlString(true));
            }
        }
        if (Channel != "local" && Path.GetFullPath(file).StartsWith(Path.GetFullPath(".") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new BuildFailedException("远端环境的签名密钥必须存放在项目外。");
        key.FromXmlString(File.ReadAllText(file));
        if (Channel != "local")
        {
            string other = Channel == "test" ? "production" : "test";
            string otherRoot = $"Builds/FpsPatch/Players/{other}/NeverGiveUp_Data/StreamingAssets/FpsPatch";
            if (File.Exists(Path.Combine(otherRoot, PatchBootstrap.CONFIG)))
            {
                var previous = JsonUtility.FromJson<PatchBootstrap>(File.ReadAllText(Path.Combine(otherRoot, PatchBootstrap.CONFIG)));
                if (previous.PublicKey == key.ToXmlString(false)) throw new BuildFailedException("测试与正式渠道必须使用不同签名密钥。");
            }
        }
        if (key.PublicOnly) throw new BuildFailedException("签名需要私钥。");
        if (key.KeySize < 2048) throw new BuildFailedException("RSA 密钥至少 2048 位。");
        return key;
    }

    internal static void PackageClient(string resources)
    {
        if (!File.Exists(EXE) || !File.Exists(Path.Combine(Path.GetDirectoryName(EXE), "GameAssembly.dll")))
            throw new BuildFailedException("客户端没有生成可运行的 IL2CPP 文件，未发布补丁。");
        using var key = SigningKey(Endpoint, true);
        string id = Guid.NewGuid().ToString("N");
        var config = new PatchBootstrap(id, PlayerSettings.bundleVersion, key.ToXmlString(false), Endpoint,
            Environment.GetEnvironmentVariable(CERTIFICATE_ENV));
        config.ConfigureDelivery(Environment.GetEnvironmentVariable("FPS_PATCH_NEXT_PIN"),
            Environment.GetEnvironmentVariable("FPS_PATCH_UPGRADE_SITE"), Environment.GetEnvironmentVariable("FPS_PATCH_CDN"));
        string archive = Path.Combine(ARCHIVE, id);
        string metadata = Path.Combine(INSTALL, PatchSession.METADATA);
        Directory.CreateDirectory(archive);
        Directory.CreateDirectory(metadata);
        string stripped = SettingsUtil.GetAssembliesPostIl2CppStripDir(FpsPatchEnvironment.TARGET);
        foreach (string file in Directory.GetFiles(stripped, "*.dll"))
            File.Copy(file, Path.Combine(archive, Path.GetFileName(file)));
        // 补充元数据只随母包发布。补丁构建不能替换母包裁剪后的 DLL。
        File.Copy(Path.Combine(archive, "mscorlib.dll"), Path.Combine(metadata, "mscorlib.dll.bytes"), true);
        FpsPatchCompatibility.Check(archive, true);
        File.WriteAllText(Path.Combine(archive, "resources.tsv"), FpsPatchAssets.Fingerprint());
        File.Copy(Path.Combine(archive, "resources.tsv"), Path.Combine(archive, "resources-1.tsv"));
        string release = Publish(config, new Version(1, 1, 1), resources, key);
        string builtin = Path.Combine(INSTALL, PatchBootstrap.BASE);
        // Unity 增量构建保留上次手动复制的 StreamingAssets，避免旧资源随新母包一起分发。
        if (Directory.Exists(builtin))
        {
            string archived = Path.Combine(archive, "prior-builtin");
            Directory.Move(builtin, archived);
        }
        Directory.CreateDirectory(builtin);
        foreach (string file in Directory.GetFiles(release))
            File.Copy(file, Path.Combine(builtin, Path.GetFileName(file)), true);
        File.WriteAllText(Path.Combine(INSTALL, PatchBootstrap.CONFIG), JsonUtility.ToJson(config, true));
        ValidateRelease();
    }

    [MenuItem("Tools/FPS/Publish/Preview Patch Changes")]
    public static void Preview() => PreviewInternal(false);

    /// <summary>在 Library 内试打发生变化的资源，按载荷哈希计算增量，不签发版本。</summary>
    internal static void PreviewWithSize() => PreviewInternal(true);

    private static void PreviewInternal(bool measure)
    {
        ValidateRelease();
        var config = PatchBootstrap.Read(INSTALL, PlayerSettings.bundleVersion);
        FpsPatchEnvironment.Configure();
        FpsPatchAssets.Analyze();
        FpsPatchEnvironment.Compile();
        FpsPatchCompatibility.Check(Path.Combine(ARCHIVE, config.BaseId), false);
        string root = Path.Combine(SERVER, config.BaseId);
        var manifest = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX)),
            File.ReadAllBytes(Path.Combine(root, PatchManifest.SIGNATURE)));
        var before = File.ReadAllLines(Path.Combine(ARCHIVE, config.BaseId, "resources.tsv"));
        var after = FpsPatchAssets.Fingerprint().Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);
        bool dll = !manifest.Files.Single(f => f.Name == PatchManifest.DLL).Matches(FpsPatchEnvironment.HotDll);
        var changes = after.Except(before).Select(line => "+ " + line).Concat(before.Except(after).Select(line => "- " + line));
        string report = $"[{Channel}] {config.BaseId} release={manifest.Release} DLL changed={dll}\n" + string.Join("\n", changes);
        if (measure)
        {
            string scope = changes.Any() ? (dll ? "资源和热更代码" : "仅资源") : (dll ? "仅热更代码" : "没有可热更的变化");
            report = $"检查结果  {scope}\n" + report;
            long bytes = dll ? new FileInfo(FpsPatchEnvironment.HotDll).Length : 0;
            if (changes.Any())
            {
                int next = Directory.GetDirectories(root).Where(d => int.TryParse(Path.GetFileName(d), out _))
                    .Max(d => PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(d, PatchManifest.INDEX)),
                        File.ReadAllBytes(Path.Combine(d, PatchManifest.SIGNATURE))).ResourceVersion) + 1;
                string trial = FpsPatchAssets.Build(next.ToString());
                foreach (string file in Directory.GetFiles(trial))
                    if (!manifest.Files.Any(f => f.Name == Path.GetFileName(file) && f.Matches(file)))
                        bytes += new FileInfo(file).Length;
            }
            report += $"\n预计差异载荷 {bytes:N0} 字节（不含清单和签名）";
        }
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/FPS-PatchPreview.txt", report);
        Debug.Log("[FPS Patch] " + report);
    }

    /// <summary>把验证过的旧版内容重新签发为更大的发布号。保留匹配 YooAsset 清单的资源版本。</summary>
    public static void Rollback()
    {
        ValidateRelease();
        var config = PatchBootstrap.Read(INSTALL, PlayerSettings.bundleVersion);
        using var key = SigningKey(config.Endpoint, false);
        if (key.ToXmlString(false) != config.PublicKey) throw new BuildFailedException("回退密钥与母包不匹配。");
        string root = Path.Combine(SERVER, config.BaseId);
        var current = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX)),
            File.ReadAllBytes(Path.Combine(root, PatchManifest.SIGNATURE)));
        if (!int.TryParse(Environment.GetEnvironmentVariable("FPS_PATCH_ROLLBACK"), out int target) ||
            target < 1 || target >= current.Release)
            throw new BuildFailedException("请选择已归档的旧版发布号。");
        string source = Path.Combine(root, target.ToString());
        var prior = PatchManifest.ReadVerified(config, source);
        if (prior.Release != target) throw new BuildFailedException("目标版本目录错误。");
        string archive = Path.Combine(ARCHIVE, config.BaseId);
        string fingerprint = Path.Combine(archive, $"resources-{target}.tsv");
        if (!File.Exists(fingerprint)) throw new BuildFailedException("缺少版本依赖指纹。");
        Publish(config, new Version(current.Release + 1, prior.ResourceVersion, prior.CodeVersion), source, key, true);
        File.Copy(fingerprint, Path.Combine(archive, "resources.tsv"), true);
        File.Copy(fingerprint, Path.Combine(archive, $"resources-{current.Release + 1}.tsv"));
    }

    [MenuItem("Tools/FPS/HotUpdate/Build Update Package")]
    public static void BuildUpdate()
    {
        ValidateRelease();
        var config = PatchBootstrap.Read(INSTALL, PlayerSettings.bundleVersion);
        using var key = SigningKey(config.Endpoint, false);
        if (key.ToXmlString(false) != config.PublicKey) throw new BuildFailedException("私钥与母包不匹配。");
        string root = Path.Combine(SERVER, config.BaseId);
        var current = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX)),
            File.ReadAllBytes(Path.Combine(root, PatchManifest.SIGNATURE)));
        string source = Path.Combine(root, current.Release.ToString());
        PatchManifest.ReadVerified(config, source);
        FpsPatchEnvironment.Configure();
        FpsPatchAssets.Analyze();
        FpsPatchEnvironment.Compile();
        FpsPatchCompatibility.Check(Path.Combine(ARCHIVE, config.BaseId), false);
        string hashFile = Path.Combine(ARCHIVE, config.BaseId, "resources.tsv");
        bool newResources = File.ReadAllText(hashFile) != FpsPatchAssets.Fingerprint();
        bool newCode = !current.Files.Single(f => f.Name == PatchManifest.DLL).Matches(FpsPatchEnvironment.HotDll);
        string kind = Environment.GetEnvironmentVariable("FPS_PATCH_KIND");
        if ((kind == "code" && newResources) || (kind == "resources" && newCode))
            throw new BuildFailedException("检测到另一类改动。请用混合构建或先隔离改动。");
        if (!newCode && !newResources)
        {
            Debug.Log("[FPS Patch] 无资源或代码变化。");
            return;
        }
        int resource = current.ResourceVersion;
        int code = current.CodeVersion;
        if (newResources || newCode)
        {
            // 回退后重新发布不能复用旧的资源或代码版本号。
            var history = Directory.GetDirectories(root)
                .Where(d => int.TryParse(Path.GetFileName(d), out _))
                .Select(d => PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(d, PatchManifest.INDEX)),
                    File.ReadAllBytes(Path.Combine(d, PatchManifest.SIGNATURE)))).ToArray();
            if (newResources) resource = history.Max(item => item.ResourceVersion) + 1;
            if (newCode) code = history.Max(item => item.CodeVersion) + 1;
        }
        if (newResources) source = FpsPatchAssets.Build(resource.ToString());
        Publish(config, new Version(current.Release + 1, resource, code), source, key);
        File.WriteAllText(hashFile, FpsPatchAssets.Fingerprint());
        File.Copy(hashFile, Path.Combine(ARCHIVE, config.BaseId, $"resources-{current.Release + 1}.tsv"));
    }

    public static void PublishPolicy()
    {
        ValidateRelease();
        var config = PatchBootstrap.Read(INSTALL, PlayerSettings.bundleVersion);
        using var key = SigningKey(config.Endpoint, false);
        if (key.ToXmlString(false) != config.PublicKey) throw new BuildFailedException("策略密钥与母包不符。");
        string root = Path.Combine(SERVER, config.BaseId);
        var prior = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX)),
            File.ReadAllBytes(Path.Combine(root, PatchManifest.SIGNATURE)));
        string source = Path.Combine(root, prior.Release.ToString());
        PatchManifest.ReadVerified(config, source);
        var policy = new PatchPolicy
        {
            baseId = config.BaseId, release = prior.Release + 1,
            mode = Environment.GetEnvironmentVariable("FPS_PATCH_MODE"),
            message = Environment.GetEnvironmentVariable("FPS_PATCH_MESSAGE"),
            upgradeUrl = Environment.GetEnvironmentVariable("FPS_PATCH_UPGRADE_URL")
        };
        policy.Validate(config);
        Publish(config, new Version(policy.release, prior.ResourceVersion, prior.CodeVersion), source, key, true, policy);
        string archive = Path.Combine(ARCHIVE, config.BaseId);
        File.Copy(Path.Combine(archive, "resources.tsv"), Path.Combine(archive, $"resources-{policy.release}.tsv"));
    }

    private static string Publish(PatchBootstrap config, Version versions, string source, RSA key, bool restore = false,
        PatchPolicy policy = null)
    {
        string root = Path.Combine(SERVER, config.BaseId);
        string directory = Path.Combine(root, versions.Major.ToString());
        if (Directory.Exists(root) && Directory.GetDirectories(root)
            .Any(d => int.TryParse(Path.GetFileName(d), out int n) && n >= versions.Major))
            throw new BuildFailedException("已存在同号或更高发布号，请核对签名历史 " + root);
        string staging = directory + ".staging-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(staging);
        foreach (string file in Directory.GetFiles(source))
        {
            string name = Path.GetFileName(file);
            if (name == PatchManifest.DLL || name == PatchManifest.INDEX || name == PatchManifest.SIGNATURE) continue;
            File.Copy(file, Path.Combine(staging, name));
        }
        string dll = restore ? Path.Combine(source, PatchManifest.DLL) : FpsPatchEnvironment.HotDll;
        File.Copy(dll, Path.Combine(staging, PatchManifest.DLL));
        var files = Directory.GetFiles(staging).OrderBy(p => p, StringComparer.Ordinal).Select(p => new PatchFile(p)).ToArray();
        // 普通内容发布和回退沿用当前限制，解除维护或强更须单独签发 normal。
        if (policy == null && versions.Major > 1)
        {
            var prior = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX)),
                File.ReadAllBytes(Path.Combine(root, PatchManifest.SIGNATURE)));
            policy = prior.Policy?.Verify(config);
        }
        policy ??= new PatchPolicy { baseId = config.BaseId, mode = PatchPolicy.Normal };
        policy.release = versions.Major;
        policy.Validate(config);
        var manifest = new PatchManifest(config.BaseId, versions.Major, versions.Minor, versions.Build, files,
            SignedPolicy.Sign(policy, key));
        byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(manifest, true));
        byte[] signature = key.SignData(bytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        File.WriteAllBytes(Path.Combine(staging, PatchManifest.INDEX), bytes);
        File.WriteAllBytes(Path.Combine(staging, PatchManifest.SIGNATURE), signature);
        PatchManifest.ReadVerified(config, staging);
        Directory.Move(staging, directory);
        File.WriteAllBytes(Path.Combine(root, PatchManifest.SIGNATURE), signature);
        File.WriteAllBytes(Path.Combine(root, PatchManifest.INDEX), bytes);
        var previous = versions.Major == 1 ? null : PatchManifest.ReadVerified(config, Path.Combine(root, (versions.Major - 1).ToString()));
        long delta = files.Where(file => previous == null || !previous.Files.Any(old => old.Name == file.Name && old.Hash == file.Hash))
            .Sum(file => file.Size);
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/FPS-Release.txt", $"[{Channel}] {config.BaseId} release={versions.Major} " +
            $"resources={versions.Minor} code={versions.Build} mode={policy.mode} deltaBytes={delta}\n" +
            string.Join("\n", files.Select(file => $"{file.Name}\t{file.Size}\t{file.Hash}")));
        Debug.Log("[FPS Patch] 已发布 " + directory);
        return directory;
    }

    internal static void VerifyBaseBeforeReplacement()
    {
        // 项目版本可以已经升高，旧母包仍需按自身版本和原签名私钥校验。
        var previous = JsonUtility.FromJson<PatchBootstrap>(File.ReadAllText(Path.Combine(INSTALL, PatchBootstrap.CONFIG)));
        var config = PatchBootstrap.Read(INSTALL, previous.PlayerVersion);
        using var key = SigningKey(config.Endpoint, false);
        if (key.ToXmlString(false) != config.PublicKey) throw new BuildFailedException("重建前请先选择原 test 密钥。");
        PatchManifest.ReadVerified(config, Path.Combine(INSTALL, PatchBootstrap.BASE));
    }

    [MenuItem("Tools/FPS/Build/Validate Release")]
    public static void ValidateRelease()
    {
        var config = PatchBootstrap.Read(INSTALL, PlayerSettings.bundleVersion);
        PatchManifest.ReadVerified(config, Path.Combine(INSTALL, PatchBootstrap.BASE));
        if (!File.Exists(Path.Combine(INSTALL, PatchSession.METADATA, "mscorlib.dll.bytes")) ||
            !File.Exists(Path.Combine(Path.GetDirectoryName(EXE), "GameAssembly.dll")))
            throw new BuildFailedException("缺少 IL2CPP 或 AOT 构建产物。");
        Debug.Log("[FPS Patch] 安装包签名与文件校验通过 " + config.BaseId);
    }
}
