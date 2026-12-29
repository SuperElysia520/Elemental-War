using System;
using System.IO;
using System.Linq;
using FPS.Update;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>作品集 test 发布入口。显示母包信息，线上状态通过检查或发布实时核对。</summary>
public sealed class FpsPatchWindow : EditorWindow
{
    private const string Trust = FpsTestWorkflow.Trust;
    private bool _advanced;
    private int _release;
    private int _rollback = 1;
    private string _result = "";
    private string _summary = "";
    private Vector2 _scroll;

    [MenuItem("FPS/热更新管理")]
    public static void Open() => GetWindow<FpsPatchWindow>("热更新管理");

    private void OnEnable()
    {
        minSize = new Vector2(410f, 380f);
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        _release = 0;
        _summary = "test · 尚未构建测试母包";
        if (!File.Exists(Path.Combine(Trust, PatchBootstrap.CONFIG))) return;
        try
        {
            var config = PatchBootstrap.Read(Trust, PlayerSettings.bundleVersion);
            string root = Path.Combine("Builds/FpsPatch/Windows/test", config.BaseId);
            var manifest = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX)),
                File.ReadAllBytes(Path.Combine(root, PatchManifest.SIGNATURE)));
            _release = manifest.Release;
            _summary = $"test · {config.PlayerVersion} · {config.BaseId}\n本机发布 {_release}   资源 {manifest.ResourceVersion}   代码 {manifest.CodeVersion}\n{config.Endpoint}";
        }
        catch (Exception error)
        {
            _summary = "母包校验失败，请检查版本和签名。\n" + error.Message;
        }
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        EditorGUILayout.HelpBox(_summary, MessageType.Info);
        bool ready = File.Exists(FpsTestWorkflow.Key);
        if (!ready) EditorGUILayout.HelpBox("请在高级工具中选择本机的 test 私钥。", MessageType.Warning);
        using (new EditorGUI.DisabledScope(EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer))
        {
            if (GUILayout.Button("检查资源和代码变化", GUILayout.Height(30))) Run(FpsTestWorkflow.Check);
            using (new EditorGUI.DisabledScope(!ready))
                if (GUILayout.Button("构建并发布热更新到雨云 · test", GUILayout.Height(36))) Run(FpsTestWorkflow.Publish);
            if (GUILayout.Button("构建游戏安装包", GUILayout.Height(30))) ChooseSetup();
            using (new EditorGUI.DisabledScope(!ready || _release < 2))
                if (GUILayout.Button("回退到上一版本", GUILayout.Height(30)) &&
                    EditorUtility.DisplayDialog("回退 test 内容",
                        $"将第 {_release - 1} 版内容签发为新版本并上传。不会修改源码或解除现有更新策略。", "回退并发布", "取消"))
                    Run(FpsTestWorkflow.Rollback);
            EditorGUILayout.Space();
            _advanced = EditorGUILayout.Foldout(_advanced, "高级工具与发布历史", true);
            if (_advanced) DrawAdvanced(ready);
        }
        EditorGUILayout.Space();
        EditorGUILayout.SelectableLabel(_result, EditorStyles.wordWrappedLabel,
            GUILayout.MinHeight(Mathf.Max(120, EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(_result), position.width - 30))));
        EditorGUILayout.EndScrollView();
    }

    private void ChooseSetup()
    {
        int choice = EditorUtility.DisplayDialogComplex("构建 test 安装包",
            "使用现有母包可保持兼容，玩家启动后自动热更。重建会备份本机文件、生成新母包标识、打包并发布新分支，玩家需重新安装。",
            "使用现有母包", "取消", "重建并发布新母包");
        if (choice == 0) Run(FpsTestWorkflow.Package);
        if (choice == 2) Run(FpsTestWorkflow.NewBase);
    }

    private void DrawAdvanced(bool ready)
    {
        if (GUILayout.Button("刷新本机版本")) RefreshSummary();
        if (GUILayout.Button("启动测试客户端验证雨云热更新")) Run(FpsTestWorkflow.VerifyPlayer);
        if (GUILayout.Button("查看本机版本历史和差异")) Run(ShowHistory);
        if (GUILayout.Button("定位检查日志")) EditorUtility.RevealInFinder(Path.GetFullPath("Logs"));
        if (GUILayout.Button("资源引用和重复依赖检查")) Run(() => FpsTestWorkflow.Execute(FpsPatchAssets.Report));
        if (GUILayout.Button("本地签名、更新及恢复测试")) Run(() => FpsTestWorkflow.Execute(FpsPatchValidation.Run));
        if (GUILayout.Button("选择项目外的测试签名密钥")) Run(FpsTestWorkflow.SelectKey);
        using (new EditorGUI.DisabledScope(!ready))
        {
            if (GUILayout.Button("重传已签发版本到 test")) Run(FpsTestWorkflow.Retry);
            EditorGUILayout.LabelField("以下操作仅签发本地文件");
            if (GUILayout.Button("纯资源补丁")) Run(() => FpsTestWorkflow.Execute(FpsPatchPublisher.BuildUpdate, "resources"));
            if (GUILayout.Button("纯代码补丁")) Run(() => FpsTestWorkflow.Execute(FpsPatchPublisher.BuildUpdate, "code"));
            if (GUILayout.Button("联合补丁")) Run(() => FpsTestWorkflow.Execute(FpsPatchPublisher.BuildUpdate));
            _rollback = EditorGUILayout.IntField("恢复至发布号", _rollback);
            if (GUILayout.Button("签发指定回退版本")) Run(() => FpsTestWorkflow.Execute(FpsPatchPublisher.Rollback, "auto", _rollback));
        }
        if (GUILayout.Button("导出当前测试发布文件")) Run(() => FpsTestWorkflow.Execute(Export));
        if (GUILayout.Button("打开原有测试发布与预检窗口")) FpsPatchPublishWindow.OpenTest();
    }

    private void Run(Action action)
    {
        try
        {
            _result = "";
            action();
            if (string.IsNullOrEmpty(_result))
                _result = action == (Action)FpsTestWorkflow.SelectKey || string.IsNullOrEmpty(FpsTestWorkflow.Result)
                    ? "本地操作完成。" : FpsTestWorkflow.Result;
        }
        catch (Exception error)
        {
            _result = "未完成。" + error.Message;
            Debug.LogException(error);
        }
        finally { RefreshSummary(); }
    }

    private void ShowHistory()
    {
        var config = PatchBootstrap.Read(Trust, PlayerSettings.bundleVersion);
        string root = Path.Combine("Builds/FpsPatch/Windows/test", config.BaseId);
        var history = new System.Text.StringBuilder();
        PatchManifest previous = null;
        foreach (int n in Directory.GetDirectories(root).Select(Path.GetFileName)
                     .Where(name => int.TryParse(name, out _)).Select(name => int.Parse(name)).OrderBy(x => x))
        {
            string folder = Path.Combine(root, n.ToString());
            var item = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(folder, PatchManifest.INDEX)),
                File.ReadAllBytes(Path.Combine(folder, PatchManifest.SIGNATURE)));
            if (item.Release != n) throw new InvalidDataException("版本目录与签名发布号不符");
            var changed = item.Files.Where(f => previous == null ||
                !previous.Files.Any(p => p.Name == f.Name && p.Hash == f.Hash)).ToArray();
            history.AppendLine($"发布 {n}   资源 {item.ResourceVersion}   代码 {item.CodeVersion}   " +
                $"{item.Policy?.Verify(config).mode}   {changed.Length} 文件   {changed.Sum(f => (long)f.Size):N0} 字节");
            previous = item;
        }
        _result = history.ToString();
    }

    private static void Export()
    {
        var config = PatchBootstrap.Read(Trust, PlayerSettings.bundleVersion);
        string root = FpsPatchPublisher.SERVER + "/" + config.BaseId;
        var m = PatchManifest.Verify(config, File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX)),
            File.ReadAllBytes(Path.Combine(root, PatchManifest.SIGNATURE)));
        string source = Path.Combine(root, m.Release.ToString());
        var signed = PatchManifest.ReadVerified(config, source);
        if (signed.Release != m.Release || !File.ReadAllBytes(Path.Combine(root, PatchManifest.INDEX))
                .SequenceEqual(File.ReadAllBytes(Path.Combine(source, PatchManifest.INDEX))))
            throw new InvalidDataException("版本目录与发布清单不一致");
        string output = $"Builds/FpsPatch/Exports/test/{config.BaseId}/{m.Release}";
        Directory.CreateDirectory(output);
        foreach (string name in m.Files.Select(f => f.Name).Concat(new[] {PatchManifest.INDEX, PatchManifest.SIGNATURE}))
            File.Copy(Path.Combine(source, name), Path.Combine(output, name), true);
        PatchManifest.ReadVerified(config, output);
        EditorUtility.RevealInFinder(Path.GetFullPath(output));
    }
}
