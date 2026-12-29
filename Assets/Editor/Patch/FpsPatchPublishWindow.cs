using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using FPS.Update;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>发布端只写操作者指定的已挂载目录。签名私钥路径和更新地址仅保留在当前会话。</summary>
public sealed class FpsPatchPublishWindow : EditorWindow
{
    private enum Channel { test, production }
    [NonSerialized] private Channel _channel;
    [NonSerialized] private string _endpoint = "";
    [NonSerialized] private string _certificateSha256 = "";
    [NonSerialized] private string _signingKey = "";
    [NonSerialized] private string _root = "";
    [NonSerialized] private int _rollback = 1;
    [NonSerialized] private string _expectedVersion = "";
    [NonSerialized] private string _publicCertificate = "";
    private Vector2 _scroll;

    [MenuItem("Tools/FPS/Build/Build Test Client")]
    [MenuItem("Tools/FPS/Publish/Publish Test")]
    internal static void OpenTest() => Open(Channel.test);

    [MenuItem("Tools/FPS/Build/Build Production Client")]
    [MenuItem("Tools/FPS/Publish/Publish Production")]
    private static void OpenProduction() => Open(Channel.production);

    [MenuItem("Tools/FPS/Publish/Rollback Release")]
    private static void OpenRollback() => Open(Channel.test);

    [MenuItem("Tools/FPS/Build/Build Dedicated Server")]
    private static void Server() => PvpDedicatedServerBuilder.BuildWindowsServer();

    private static void Open(Channel channel)
    {
        var window = GetWindow<FpsPatchPublishWindow>("热更新发布");
        window._channel = channel;
        window._endpoint = window._certificateSha256 = window._signingKey = window._root = "";
        window._expectedVersion = window._publicCertificate = "";
        window.Show();
    }

    private void OnGUI()
    {
        using var panel = new EditorGUILayout.ScrollViewScope(_scroll);
        _scroll = panel.scrollPosition;
        EditorGUILayout.LabelField("雨云 Windows 客户端", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("当前环境", _channel.ToString());
        EditorGUILayout.HelpBox("新母包需要完整 HTTPS 地址，末尾为 /Windows/" + _channel +
            "。发布目标为已挂载的 Windows 目录。正式发布会切换该母包的在线版本。", MessageType.Info);
        _endpoint = EditorGUILayout.TextField("更新地址", _endpoint);
        _certificateSha256 = EditorGUILayout.TextField("证书 SHA-256（公信留空）", _certificateSha256);
        _signingKey = EditorGUILayout.TextField("项目外签名私钥路径", _signingKey);
        _root = EditorGUILayout.TextField("发布目录", _root);
        _expectedVersion = EditorGUILayout.TextField("已核对的对战服版本", _expectedVersion).Trim();
        _publicCertificate = EditorGUILayout.TextField("部署公钥证书文件", _publicCertificate);
        if (GUILayout.Button("本地上线检查（不发布）")) CheckReadiness();
        _rollback = Mathf.Max(1, EditorGUILayout.IntField("回退目标发布号", _rollback));
        if (GUILayout.Button("生成新母包") && EditorUtility.DisplayDialog("确认重建", "会生成新的母包标识并替换本渠道的构建输出。", "重建", "取消"))
            Run(PvpDedicatedServerBuilder.BuildWindowsClient);
        if (GUILayout.Button("预览变化")) Run(FpsPatchPublisher.Preview);
        if (GUILayout.Button("仅构建资源补丁")) Run(() => BuildOnly("resources"));
        if (GUILayout.Button("仅构建代码补丁")) Run(() => BuildOnly("code"));
        if (GUILayout.Button("生成增量发布包（含混合更新）")) Run(FpsPatchPublisher.BuildUpdate);
        if (GUILayout.Button("校验母包与签名")) Run(FpsPatchPublisher.ValidateRelease);
        if (File.Exists("Logs/FPS-Release.txt"))
            EditorGUILayout.HelpBox("上次生成记录  " + File.ReadLines("Logs/FPS-Release.txt").First(), MessageType.Info);
        if (GUILayout.Button("将旧版内容签发为新版本")) Run(FpsPatchPublisher.Rollback);
        using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_root)))
        {
            if (GUILayout.Button("模拟发布（只读）")) Run(() => Publish(true));
            if (GUILayout.Button("校验并发布到指定目录")) Run(() => Publish(false));
        }
    }

    private static void BuildOnly(string kind)
    {
        string previous = Environment.GetEnvironmentVariable("FPS_PATCH_KIND");
        try
        {
            Environment.SetEnvironmentVariable("FPS_PATCH_KIND", kind);
            FpsPatchPublisher.BuildUpdate();
        }
        finally { Environment.SetEnvironmentVariable("FPS_PATCH_KIND", previous); }
    }

    private void Run(Action action)
    {
        string[] names = { "FPS_PATCH_CHANNEL", "FPS_PATCH_ENDPOINT", "FPS_PATCH_SIGNING_KEY", "FPS_PATCH_ROLLBACK",
            "FPS_PATCH_CERTIFICATE_SHA256" };
        var prior = Array.ConvertAll<string, string>(names, Environment.GetEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(names[0], _channel.ToString());
            Environment.SetEnvironmentVariable(names[1], _endpoint);
            Environment.SetEnvironmentVariable(names[2], _signingKey);
            Environment.SetEnvironmentVariable(names[3], _rollback.ToString());
            Environment.SetEnvironmentVariable(names[4], _certificateSha256.Trim());
            action();
        }
        finally
        {
            for (int i = 0; i < names.Length; i++) Environment.SetEnvironmentVariable(names[i], prior[i]);
        }
    }

    private string VerificationArguments()
    {
        string arguments = "";
        if (_expectedVersion.Length != 0)
        {
            if (_expectedVersion != PlayerSettings.bundleVersion ||
                _expectedVersion.Any(c => !char.IsLetterOrDigit(c) && ".-_+".IndexOf(c) < 0))
                throw new ArgumentException("请核实对战服版本，必须与当前项目一致。");
            arguments += " -ExpectedServerVersion " + _expectedVersion;
        }
        if (_publicCertificate.Length == 0) return arguments;
        if (_publicCertificate.Contains("\"") || !File.Exists(_publicCertificate))
            throw new ArgumentException("请选择有效的部署公钥证书文件。");
        return arguments + " -PublicCertificate \"" + Path.GetFullPath(_publicCertificate) + "\"";
    }

    private void CheckReadiness()
    {
        string args = "-NoProfile -NonInteractive -File Tools/Test-FpsReleaseReadiness.ps1 -Channel " +
            _channel + VerificationArguments();
        RunTool(args);
    }

    private static void RunTool(string arguments)
    {
        var start = new ProcessStartInfo("pwsh.exe", arguments)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardError = true, RedirectStandardOutput = true
        };
        using var process = Process.Start(start);
        var output = process.StandardOutput.ReadToEndAsync();
        string errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        string log = output.GetAwaiter().GetResult() + errors;
        File.WriteAllText("Logs/FPS-Publish.log", log);
        if (process.ExitCode != 0) throw new InvalidOperationException(log);
        Debug.Log(log);
    }

    private void Publish(bool simulate)
    {
        if (!Path.IsPathRooted(_root) || _root.Contains("\"")) throw new ArgumentException("需要有效的发布绝对路径");
        var config = PatchBootstrap.Read(FpsPatchPublisher.INSTALL, PlayerSettings.bundleVersion);
        string folder = Path.Combine(FpsPatchPublisher.SERVER, config.BaseId);
        var index = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(folder, PatchManifest.INDEX)),
            File.ReadAllBytes(Path.Combine(folder, PatchManifest.SIGNATURE)));
        string summary = $"{_channel}  发布号 {index.Release}\n母包 {config.BaseId}\n{config.Endpoint}\n{_root}";
        if (!simulate && !EditorUtility.DisplayDialog("确认切换更新版本", summary, "发布", "取消")) return;
        string script = Path.GetFullPath("Tools/Publish-FpsPatch.ps1");
        string target = Path.GetFullPath(_root).TrimEnd(Path.DirectorySeparatorChar);
        if (target.Length <= 2) throw new ArgumentException("发布目录不能为盘符根目录");
        if (!simulate && _channel == Channel.production) CheckReadiness();
        RunTool($"-NoProfile -NonInteractive -File \"{script}\" -Channel {_channel} -PatchRoot \"{target}\" " +
            $"-ConfirmRelease {index.Release}" + VerificationArguments() + (simulate ? " -WhatIf" : ""));
        Debug.Log((simulate ? "模拟完成 " : "已完成目录发布 ") + summary);
    }
}
