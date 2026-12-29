using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FPS.Update;
using ClientIndex = FPS.Resource.ClientIndex;
using PanelCatalog = FPS.Resource.PanelCatalog;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class FpsPatchValidation
{
    [MenuItem("Tools/FPS/Resource/Validate Resources")]
    public static void Run()
    {
        FpsPatchEnvironment.Configure();
        FpsPatchAssets.Analyze();
        ClientScreenBuild.CheckScreens();
        var captionType = Type.GetType(PatchSession.ENTRY + ", FPS.HotUpdate", true);
        var caption = (FPS.Contracts.IRoomCaption)Activator.CreateInstance(captionType);
        var formatter = new FPS.UI.RoomListCardAndInputFormatter();
        formatter.BindCaption(caption);
        var model = formatter.BuildCardModel(new PartyData { maxMembers = 5, hasPassword = true }, true, 20);
        Require(model.SubCaptionText == caption.Format(FPS.UI.RoomListConstants.DEFAULT_MODE_NAME, 5, true), "房间卡片委托");
        Require(!model.CanClickJoin || model.HasPassword, "密码房标记");
        var lobby = (FPS.Contracts.ILobbyPresentation)caption;
        Require(!string.IsNullOrEmpty(lobby.Category(0, "发型")) && !string.IsNullOrEmpty(lobby.ClothingBadge(true, false)), "衣柜展示入口");
        Require(!string.IsNullOrEmpty(lobby.Zoom(5)) && !string.IsNullOrEmpty(lobby.WeaponBadge(true, false)), "军械库展示入口");
        Require(lobby.Matches("FPS", "fps") && !lobby.Visible(true, false, false, false), "搜索与显示筛选");
        var entries = FPS.Resource.PanelCatalog.Entries().ToArray();
        foreach (FPS.Resource.ContentKind kind in Enum.GetValues(typeof(FPS.Resource.ContentKind)))
            Require(entries.Any(e => e.Kind == kind), "缺少资源类型 " + kind);
        Require(entries.Any(e => e.Path == FPS.Resource.PanelCatalog.Stone) &&
            entries.Any(e => e.Path == FPS.Resource.GameResources.MAP_PATH), "必要资源缺失");
        Require(!string.IsNullOrEmpty(lobby.CreateLabels().Reload), "战斗展示入口");
        Require(lobby.ProfileId("42").Contains("42") && lobby.CareerRate(50f, true).EndsWith("%"), "资料");
        Require(lobby.FriendSummary("friend", "online", "消息") == "消息" && !string.IsNullOrEmpty(lobby.FriendState("party")), "好友");
        Require(lobby.InviteTitle(true) != lobby.InviteTitle(false) && lobby.InviteAction(true) != lobby.InviteAction(false), "邀请");
        Require(lobby.TeamAction(true, false, false, true) != lobby.TeamAction(false, false, true, true), "选队");
        Require(lobby.EstimatePrefix().Length + 5 <= FPS.UI.LobbyMatchBannerConstants.TIME_BUFFER_CAPACITY, "匹配时间缓冲");
        Require(lobby.SettingsTitle(99, "fallback") == "fallback" && lobby.PartyExit(true) != lobby.PartyExit(false), "设置与队伍");
        Require(lobby.Notice("原始消息", false) == "原始消息", "弹窗");
        Require(lobby.QuickJoinPriority(3, 5) > lobby.QuickJoinPriority(1, 5), "房间候选优先级");
        Require(lobby.MatchesContact("Alpha", "123", "ALP") && lobby.MatchesContact("乙", "123", "23"), "社交搜索");
        Require(lobby.DisplayControl(0, 0, 0) == 76 && lobby.DisplayMobility(2, 1) == 61, "军械库展示");
        Require(lobby.EstimateWait(400, 60, 180) == 180 && !lobby.ShowMatchNavigation(false, false, true), "匹配栏状态");
        CheckDisplayConfig();
        CheckClientIndex();
        MeasureFormatting(lobby.CreateLabels());
        string root = Path.GetFullPath("Temp/FpsPatchValidation/" + Guid.NewGuid().ToString("N"));
        Task.Run(() => CheckUpdates(root)).GetAwaiter().GetResult();
        Debug.Log($"[FPS Patch] PASS {entries.Length} 项资源、展示接口与文案边界、维护、强制升级、可选升级、恢复、站点限制、房间、衣柜、军械库、206 断点续传、签名、母包隔离、增量下载、重试、中断、损坏、磁盘空间不足、旧断点清理、回退和离线启动。");
    }

    private static void CheckClientIndex()
    {
        var replacement = new ClientIndex.Item
        {
            slot = PanelCatalog.Click, path = "Assets/Resource/Extensions/Click.mp3"
        };
        var catalog = new ClientIndex { schema = 1, items = new[] { replacement } };
        var loaded = ClientIndex.Parse(JsonUtility.ToJson(catalog));
        Require(loaded.Resolve(PanelCatalog.Click) == replacement.path &&
            loaded.Resolve(PanelCatalog.Headshot) == PanelCatalog.Headshot, "替换表解析和未覆盖入口");
        foreach (var invalid in new[]
        {
            new ClientIndex { schema = 2, items = catalog.items },
            new ClientIndex { schema = 1, items = new[] { replacement, replacement } },
            new ClientIndex { schema = 1, items = new[] { new ClientIndex.Item
                { slot = PanelCatalog.Click, path = "Assets/Resource/Extensions/../Other.mp3" } } },
            new ClientIndex { schema = 1, items = new[] { new ClientIndex.Item
                { slot = "Assets/Scenes/Login.unity", path = replacement.path } } }
        })
        {
            try { ClientIndex.Parse(JsonUtility.ToJson(invalid)); }
            catch (InvalidDataException) { continue; }
            throw new BuildFailedException("未拒绝非法扩展资源表");
        }
    }

    private static void CheckDisplayConfig()
    {
        foreach (var (path, json) in new[]
        {
            (PanelCatalog.RoomText, "{\"roomCopied\":\"<b>房间</b>\"}"),
            (PanelCatalog.SettingsText, "{\"capturePrompt\":\"按键\\n\"}"),
            (PanelCatalog.MatchResultText, "{\"headshotTag\":\"1234567890123\"}"),
            (PanelCatalog.CommonDialogText, "{\"confirmAction\":\"1234567890123\"}")
        })
        {
            DisplayConfig.Validate(path, "{}");
            try { DisplayConfig.Validate(path, json); }
            catch (InvalidDataException) { continue; }
            throw new BuildFailedException("未拒绝非法展示文案 " + path);
        }
    }

    // 此接口在当前 Unity IL2CPP 中未实现，分配统计仅运行在编辑器 Mono 端。
    private static void MeasureFormatting(FPS.Contracts.DisplayLabels labels)
    {
        var buffer = new StringBuilder(128);
        void Sample()
        {
            FPS.Training.TrainingHudTextFormatter.FormatShotsSummary(buffer, 10, 20, 5, labels);
            FPS.Training.TrainingHudTextFormatter.FormatSpeedBadge(buffer, 1, labels);
            FPS.Training.TrainingHudTextFormatter.FormatLastDamage(buffer, 50, true, labels);
        }

        Sample();
        var marker = new Unity.Profiling.ProfilerMarker("FPS.TrainingFormatting");
        marker.Begin();
        marker.End();
        long before = GC.GetAllocatedBytesForCurrentThread();
        marker.Begin();
        for (int i = 0; i < 1000; i++) Sample();
        marker.End();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Debug.Log($"[FPS Patch] Editor training format x1000 allocated={allocated} bytes; managed={UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong()}");
        Require(allocated == 0, "训练场展示格式化分配");
    }

    private static async Task CheckUpdates(string root)
    {
        const string endpoint = "http://127.0.0.1:18762/";
        string builtin = Path.Combine(root, "base");
        Directory.CreateDirectory(builtin);
        using var rsa = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false };
        var config = new PatchBootstrap(Guid.NewGuid().ToString("N"), "test", rsa.ToXmlString(false), endpoint);
        var warnings = new List<string>();
        var updater = new PatchInstaller(config, builtin, root, warnings.Add, (value, text) => { });
        using var server = new HttpListener();
        server.Prefixes.Add(endpoint);
        server.Start();
        string content = Path.Combine(root, config.BaseId, "origin");
        Directory.CreateDirectory(content);

        byte[] Stage(int release, string baseId, string mode = null, bool oversized = false)
        {
            File.WriteAllText(Path.Combine(content, "test.bundle"), "unchanged");
            File.WriteAllText(Path.Combine(content, PatchManifest.DLL), "code" + release);
            var entries = new[] { new PatchFile(Path.Combine(content, "test.bundle")), new PatchFile(Path.Combine(content, PatchManifest.DLL)) };
            // 只放大本机测试清单声明的长度，不创建大文件或占满开发机磁盘。
            if (oversized) JsonUtility.FromJsonOverwrite("{\"size\":1152921504606846976}", entries[0]);
            SignedPolicy signed = mode == null ? null : SignedPolicy.Sign(new PatchPolicy
            {
                baseId = baseId, release = release, mode = mode, message = "test",
                upgradeUrl = "https://127.0.0.1:18762/download"
            }, rsa);
            var manifest = new PatchManifest(baseId, release, 1, release, entries, signed);
            var json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(manifest));
            File.WriteAllBytes(Path.Combine(content, PatchManifest.INDEX), json);
            var signature = rsa.SignData(json, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            File.WriteAllBytes(Path.Combine(content, PatchManifest.SIGNATURE), signature);
            return signature;
        }

        Stage(1, config.BaseId);
        foreach (string file in Directory.GetFiles(content)) File.Copy(file, Path.Combine(builtin, Path.GetFileName(file)));
        int requests = 0;
        int bundleDownloads = 0;
        int failures = 0;
        int retryCount = 0;
        int resumed = 0;
        var serving = Task.Run(async () =>
        {
            while (server.IsListening)
            {
                HttpListenerContext context;
                try { context = await server.GetContextAsync(); }
                catch (HttpListenerException) when (!server.IsListening) { return; }
                catch (ObjectDisposedException) when (!server.IsListening) { return; }
                using var response = context.Response;
                string name = Path.GetFileName(context.Request.Url.AbsolutePath);
                if (name == "test.bundle") bundleDownloads++;
                requests++;
                if (failures > 0)
                {
                    failures--;
                    retryCount++;
                    response.StatusCode = 503;
                    continue;
                }
                byte[] bytes = File.ReadAllBytes(Path.Combine(content, name));
                int start = 0;
                if (name == PatchManifest.DLL && context.Request.Headers["Range"] == "bytes=2-")
                {
                    resumed++;
                    start = 2;
                    response.StatusCode = 206;
                    response.AddHeader("Content-Range", $"bytes {start}-{bytes.Length - 1}/{bytes.Length}");
                }
                response.ContentLength64 = bytes.Length - start;
                await response.OutputStream.WriteAsync(bytes, start, bytes.Length - start);
            }
        });

        Task<PatchInstaller.Selection> Fetch() => updater.PrepareAsync(CancellationToken.None);
        try
        {
            Require((await Fetch()).Manifest.Release == 1 && requests == 2, "同版不下载资源");
            Stage(2, Guid.NewGuid().ToString("N"));
            Require((await Fetch()).Manifest.Release == 1 && warnings.Count == 1, "拒绝不同母包");
            byte[] invalid = Stage(2, config.BaseId);
            invalid[0] ^= 1;
            File.WriteAllBytes(Path.Combine(content, PatchManifest.SIGNATURE), invalid);
            Require((await Fetch()).Manifest.Release == 1 && warnings.Count == 2, "拒绝无效签名");
            Stage(2, config.BaseId);
            File.WriteAllText(Path.Combine(content, PatchManifest.DLL), "tainted");
            Require((await Fetch()).Manifest.Release == 1 && warnings.Count == 3, "拒绝损坏 DLL");
            Stage(2, config.BaseId);
            failures = 1;
            var second = await Fetch();
            Require(second.Manifest.Release == 2 && retryCount == 1 && bundleDownloads == 0, "重试并复用相同文件");
            updater.Confirm(second);
            Stage(3, config.BaseId);
            Require((await Fetch()).Manifest.Release == 3, "新版本试运行");
            Require((await Fetch()).Manifest.Release == 2, "上次加载中断，启动恢复");
            string interrupted = Path.Combine(root, config.BaseId, "3");
            string partial = Path.Combine(interrupted, PatchManifest.DLL + ".part");
            string unrelated = Path.Combine(interrupted, "unrelated.txt");
            File.WriteAllText(partial, "co");
            File.WriteAllText(unrelated, "keep");
            Stage(4, config.BaseId);
            string stage = Path.Combine(root, config.BaseId, "4");
            Directory.CreateDirectory(stage);
            File.WriteAllText(Path.Combine(stage, PatchManifest.DLL + ".part"), "co");
            var fourth = await Fetch();
            Require(updater.DownloadBytes == 3, "续传仅统计未收到的 3 字节");
            Require(resumed == 1 && !File.Exists(Path.Combine(stage, PatchManifest.DLL + ".part")), "按字节续传并转正");
            updater.Confirm(fourth);
            Require(fourth.Manifest.Release == 4, "修复版本可越过故障版本");
            Require(!File.Exists(partial) && File.ReadAllText(unrelated) == "keep", "只清理旧版已签名载荷和断点");
            File.WriteAllText(Path.Combine(fourth.Root, PatchManifest.DLL), "corrupt");
            failures = 3;
            Require((await Fetch()).Manifest.Release == 2 && retryCount == 4, "缓存损坏且更新源不可用时回退");
            File.WriteAllText(Path.Combine(second.Root, "test.bundle"), "corrupt");
            failures = 3;
            Require((await Fetch()).Manifest.Release == 1, "两份缓存均失效时回退内置包");
            Stage(5, config.BaseId, PatchPolicy.Maintenance);
            Require((await Fetch()).Manifest.Release == 1 && updater.Policy.Blocking && !updater.Policy.OffersDownload, "维护拦截");
            failures = 3;
            await Fetch();
            Require(updater.Offline && updater.Policy.Blocking, "断网不能绕过已签名维护策略");
            Stage(6, config.BaseId, PatchPolicy.Required);
            Require((await Fetch()).Manifest.Release == 1 && updater.Policy.Blocking && updater.Policy.OffersDownload, "强制升级");
            string policyFile = Path.Combine(Path.GetDirectoryName(second.Root), "delivery-policy.json");
            File.WriteAllText(policyFile, "{}");
            Stage(5, config.BaseId, PatchPolicy.Normal);
            bool refused = false;
            try { await Fetch(); }
            catch (InvalidDataException error) { refused = error.Message.Contains("无法恢复更新策略"); }
            Require(refused, "损坏策略不得回放低版本");
            Stage(6, config.BaseId, PatchPolicy.Required);
            await Fetch();
            Require(updater.Policy.Blocking && File.ReadAllText(policyFile) != "{}", "联网修复损坏的签名策略");
            File.Delete(policyFile);
            await Fetch();
            Require(updater.Policy.Blocking && File.Exists(policyFile), "恢复被删除的策略");
            Stage(7, config.BaseId, PatchPolicy.Optional);
            var optional = await Fetch();
            Require(optional.Manifest.Release == 7 && !updater.Policy.Blocking && updater.Policy.OffersDownload, "可选升级");
            updater.Confirm(optional);
            Stage(8, config.BaseId, PatchPolicy.Normal);
            var normal = await Fetch();
            Require(normal.Manifest.Release == 8 && !updater.Policy.Blocking && !updater.Policy.OffersDownload, "恢复常规更新");
            updater.Confirm(normal);
            int before = requests;
            Stage(9, config.BaseId, PatchPolicy.Normal, oversized: true);
            var retained = await Fetch();
            Require(retained.Manifest.Release == 8 && updater.Offline && updater.Failure.Contains("磁盘剩余空间不足") &&
                requests == before + 2 && !File.Exists(Path.Combine(root, config.BaseId, "trial")),
                "磁盘空间不足时不下载载荷，继续使用已确认版本");
            var foreign = new PatchPolicy { baseId = config.BaseId, release = 9, mode = PatchPolicy.Required,
                message = "test", upgradeUrl = "https://example.org/download" };
            bool rejected = false;
            try { foreign.Validate(config); }
            catch (InvalidDataException) { rejected = true; }
            Require(rejected, "拒绝非授权下载地址");
        }
        finally
        {
            server.Stop();
            await serving;
        }
    }

    private static void Require(bool passed, string check)
    {
        if (!passed) throw new BuildFailedException("[FPS Patch] 验证失败 " + check);
    }
}
