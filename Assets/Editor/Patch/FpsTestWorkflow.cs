using System;
using System.IO;
using System.Linq;
using System.Text;
using FPS.Update;
using UnityEditor;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

/// <summary>窗口和 Unity 批处理共用的 test 操作。上传仅使用母包中的 HTTPS 地址。</summary>
public static class FpsTestWorkflow
{
    internal const string Trust = "Builds/FpsPatch/Players/test/NeverGiveUp_Data/StreamingAssets/FpsPatch";
    private const string Send = "Tools/Send-FpsTestPatch.ps1 -Mode ";
    private const string Backup = "Tools/Backup-FpsTestBase.ps1";
    private const string KeyEnv = "FPS_PATCH_SIGNING_KEY";
    private const string KeyPreference = "FPS.Patch.Test.SigningKey";
    private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    internal static string Key => Environment.GetEnvironmentVariable(KeyEnv) ??
        EditorPrefs.GetString(KeyPreference, Path.Combine(Local, "FPS/PatchSigning/rainyun-test.xml"));
    internal static string Result { get; private set; }

    internal static void SelectKey()
    {
        string path = EditorUtility.OpenFilePanel("选择项目外的 test 签名密钥", "", "xml");
        if (string.IsNullOrEmpty(path)) return;
        if (Path.GetFullPath(path).StartsWith(Path.GetFullPath(".") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请将私钥存放在项目外。");
        EditorPrefs.SetString(KeyPreference, path);
    }

    public static void Check() => Execute(() =>
    {
        Progress("检查母包接口、AOT、热更 DLL 和资源差异", 0.2f);
        FpsPatchPublisher.PreviewWithSize();
        Report(File.ReadAllText("Logs/FPS-PatchPreview.txt"));
        Progress("核对雨云签名版本", 0.85f);
        Shell(Send + "Status");
    });

    public static void Publish() => Execute(() =>
    {
        RequireOnline();
        Progress("检查兼容性，自动构建变化的资源和代码", 0.35f);
        FpsPatchPublisher.BuildUpdate();
        Upload();
    });

    public static void Rollback() => Execute(() =>
    {
        RequireOnline();
        var config = PatchBootstrap.Read(Trust, PlayerSettings.bundleVersion);
        string root = Path.Combine(FpsPatchPublisher.SERVER, config.BaseId);
        var manifest = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX)),
            File.ReadAllBytes(Path.Combine(root, PatchManifest.SIGNATURE)));
        if (manifest.Release <= 1) throw new InvalidOperationException("没有上一版可回退。");
        Progress("验证上一版文件并签发新的发布号", 0.35f);
        Environment.SetEnvironmentVariable("FPS_PATCH_ROLLBACK", (manifest.Release - 1).ToString());
        FpsPatchPublisher.Rollback();
        Upload();
    });

    internal static void Retry() => Execute(Upload);

    public static void VerifyPlayer() => Execute(() =>
    {
        Progress("核对线上版本，并启动原测试客户端验证登录、资源和 DLL", 0.35f);
        Shell(Send + "Status -RequireSynced");
        var config = PatchBootstrap.Read(Trust, PlayerSettings.bundleVersion);
        string root = Path.Combine(FpsPatchPublisher.SERVER, config.BaseId);
        var manifest = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX)),
            File.ReadAllBytes(Path.Combine(root, PatchManifest.SIGNATURE)));
        Shell("Tools/Test-FpsPatchPlayer.ps1 -ExpectedRelease " + manifest.Release);
    });

    public static void Package() => Execute(() =>
    {
        FpsPatchPublisher.ValidateRelease();
        Progress("备份已有安装包", 0.15f);
        Shell(Backup + " -InstallerOnly");
        BuildSetup(true);
    });

    internal static void NewBase() => Execute(() =>
    {
        RequireOnline();
        FpsPatchPublisher.VerifyBaseBeforeReplacement();
        Progress("备份母包、安装器、AOT 和签名历史", 0.2f);
        Shell(Backup);
        Progress("生成新的 Windows IL2CPP 测试母包", 0.4f);
        PvpDedicatedServerBuilder.BuildWindowsClient();
        BuildSetup(false);
        Upload();
    });

    private static void RequireOnline()
    {
        if (!File.Exists(Key)) throw new FileNotFoundException("请在高级工具中选择 test 签名密钥。");
        Progress("检查雨云 test 地址和线上签名", 0.1f);
        Shell(Send + "Status -RequireSynced");
    }

    private static void Upload()
    {
        Progress("校验文件、上传差异并复核线上签名", 0.85f);
        Shell(Send + "Publish");
    }

    private static void BuildSetup(bool reuse)
    {
        Progress("校验母包并生成 Windows 安装包", 0.7f);
        string compiler = Path.Combine(Local, "Programs/Inno Setup 6/ISCC.exe");
        Shell("Tools/Build-FpsInstaller.ps1 -Channel test" + (reuse ? " -ReuseTestBase" : "") +
              (File.Exists(compiler) ? " -Compiler \"" + compiler + "\"" : ""), true);
        Report("安装包已生成 " + Path.GetFullPath($"Builds/Installer/NeverGiveUp_test_Setup_{PlayerSettings.bundleVersion}.exe"));
    }

    internal static void Execute(Action action, string kind = "auto", int rollback = 0)
    {
        Result = "";
        var config = JsonUtility.FromJson<PatchBootstrap>(File.ReadAllText(Path.Combine(Trust, PatchBootstrap.CONFIG)));
        var address = new Uri(config.Endpoint);
        if (address.Scheme != Uri.UriSchemeHttps || address.AbsolutePath != "/Windows/test" || address.IsLoopback)
            throw new InvalidDataException("仅允许 HTTPS test 母包。");
        string[] names = { "FPS_PATCH_CHANNEL", KeyEnv, "FPS_PATCH_KIND", "FPS_PATCH_ROLLBACK",
            "FPS_PATCH_ENDPOINT", "FPS_PATCH_CERTIFICATE_SHA256", "FPS_PATCH_NEXT_PIN", "FPS_PATCH_UPGRADE_SITE", "FPS_PATCH_CDN" };
        string[] saved = names.Select(name => Environment.GetEnvironmentVariable(name)).ToArray();
        string[] values = { "test", Key, kind, rollback.ToString(), config.Endpoint, config.CertificateSha256,
            config.NextCertificateSha256, "https://" + config.UpgradeAuthority, config.PayloadSite };
        try
        {
            Directory.CreateDirectory("Logs");
            for (int i = 0; i < names.Length; i++) Environment.SetEnvironmentVariable(names[i], values[i]);
            action();
        }
        finally
        {
            for (int i = 0; i < names.Length; i++) Environment.SetEnvironmentVariable(names[i], saved[i]);
            if (!Application.isBatchMode) EditorUtility.ClearProgressBar();
        }
    }

    private static void Progress(string title, float value)
    {
        if (!Application.isBatchMode) EditorUtility.DisplayProgressBar("FPS · test", title, value);
    }

    private static void Report(string text)
    {
        Result += text.Trim() + "\n";
        Debug.Log("[FPS test] " + text.Trim());
    }

    private static string PowerShell()
    {
        string path = Environment.GetEnvironmentVariable("FPS_PWSH_PATH");
        if (File.Exists(path)) return path;
        path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PowerShell/7/pwsh.exe");
        if (File.Exists(path)) return path;
        string settings = Path.Combine(Local, "FPS/PatchSigning/powershell.path");
        if (File.Exists(settings))
        {
            path = File.ReadAllText(settings).Trim();
            if (File.Exists(path)) return path;
        }
        return "pwsh.exe";
    }

    private static void Shell(string arguments, bool installer = false)
    {
        var info = new ProcessStartInfo(PowerShell(), "-NoLogo -NonInteractive -NoProfile -File " + arguments)
        {
            WorkingDirectory = Path.GetFullPath("."),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        using var process = Process.Start(info);
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        string log = output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult();
        string path = installer ? "Logs/FPS-Installer.log" : "Logs/FPS-TestPublish.log";
        File.AppendAllText(path, $"\n[{DateTime.Now:s}] {arguments}\n{log}\n");
        if (process.ExitCode != 0)
            throw new InvalidOperationException("操作失败，详见 " + path + "\n" + log.Substring(Math.Max(0, log.Length - 1500)));
        if (!installer && !string.IsNullOrWhiteSpace(log))
            Report(string.Join("\n", log.Split('\n').Where(line => !line.StartsWith("What if:"))));
    }
}
