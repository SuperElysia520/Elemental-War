using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using FPS.Contracts;
using FPS.Resource;
using HybridCLR;
using UnityEngine;

namespace FPS.Update
{
    /// <summary>每个客户端进程仅初始化一次。程序集加载后不允许原地切换版本。</summary>
    public sealed class PatchSession : IDisposable
    {
        public const string ENTRY = "FPS.HotUpdate.RoomCaption";
        public const string METADATA = "AOT";
        public ILobbyPresentation Caption { get; private set; }
        public DisplayLabels Labels { get; private set; } = new DisplayLabels();
        public Action<string, GameObject> ValidateScreen { private get; set; }
        public Func<GameResources, Task> PrepareMedia { private get; set; }
        public Action<string, GameObject> ValidateHud { private get; set; }
        public AudioClip Click { get; private set; }
        public Texture2D Preview { get; private set; }
        public GameResources CreateScope() => _resources.CreateScope();
        public int Release { get; private set; }
        private GameResources _resources;
        public string VideoFile { get; private set; }

        public async Task StartAsync(string install, string cache, Action<float, string> progress, CancellationToken token,
            Func<Task<bool>> retry, Func<PatchPolicy, Task<bool>> policyPrompt)
        {
            if (Caption != null) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var config = PatchBootstrap.Read(install, Application.version);
            // 两个进程同时启动时，只有持锁者可更改下载分片和激活标记。
            string directory = Path.Combine(cache, config.BaseId);
            Directory.CreateDirectory(directory);
            using var lease = AcquireUpdateLease(directory);
            var reports = new Progress<(float Value, string Text)>(p => progress(p.Value, p.Text));
            var installer = new PatchInstaller(config, Path.Combine(install, PatchBootstrap.BASE), cache,
                message => Debug.LogWarning(message), (value, text) =>
                    ((IProgress<(float, string)>)reports).Report((value, text)));
            PatchInstaller.Selection selected;
            while (true)
            {
                progress(0f, $"版本 {Application.version} · 正在检查客户端更新…");
                selected = await Task.Run(() => installer.PrepareAsync(token), token);
                token.ThrowIfCancellationRequested();
                var policy = installer.Policy;
                if (policy != null && policy.mode != PatchPolicy.Normal)
                {
                    progress(0.1f, policy.message);
                    if (await policyPrompt(policy)) continue;
                    if (policy.Blocking) throw new InvalidOperationException(policy.message);
                }
                if (!installer.Offline) break;
                progress(0.1f, $"{installer.Failure}，可使用本地版本 {selected.Manifest.Release}");
                if (!await retry()) break;
            }
            token.ThrowIfCancellationRequested();
            Debug.Log($"[FPS Patch] selected={selected.Manifest.Release} manifestMs={installer.ManifestMs} verifyMs={installer.VerifyMs} transferMs={installer.DownloadMs} bytes={installer.DownloadBytes} offline={installer.Offline}");
            long begin = clock.ElapsedMilliseconds;
            progress(0.8f, $"客户端 {Application.version} · 发布 {selected.Manifest.Release} · 资源 {selected.Manifest.ResourceVersion} · 代码 {selected.Manifest.CodeVersion} 正在加载…");
            foreach (var file in selected.Manifest.Files)
                if (file.Name == PatchManifest.LoginVideo) VideoFile = Path.Combine(selected.Root, file.Name);
            _resources = await GameResources.OpenAsync(selected.Root, selected.Manifest.ResourceVersion.ToString());
            Preview = await _resources.LoadPreviewAsync();
            Click = await _resources.LoadAsync<AudioClip>(PanelCatalog.Click);
            token.ThrowIfCancellationRequested();
            long resourcesReady = clock.ElapsedMilliseconds;
            progress(0.95f, "正在加载客户端模块…");
#if ENABLE_IL2CPP && !UNITY_EDITOR
            foreach (string path in Directory.GetFiles(Path.Combine(install, METADATA), "*.dll.bytes"))
            {
                var result = RuntimeApi.LoadMetadataForAOTAssembly(File.ReadAllBytes(path), HomologousImageMode.SuperSet);
                if (result != LoadImageErrorCode.OK)
                    throw new InvalidDataException("AOT 元数据加载失败 " + Path.GetFileName(path) + " " + result);
            }
#endif
            byte[] code = File.ReadAllBytes(Path.Combine(selected.Root, PatchManifest.DLL));
            Assembly assembly = Assembly.Load(code);
            Caption = (ILobbyPresentation)Activator.CreateInstance(assembly.GetType(ENTRY, true));
            long assemblyReady = clock.ElapsedMilliseconds;
            Labels = Caption.CreateLabels();
            using (var textScope = CreateScope())
            {
                foreach (var entry in PanelCatalog.Entries())
                {
                    if (entry.Kind != ContentKind.Text) continue;
                    var asset = await textScope.LoadAsync<TextAsset>(entry.Path);
                    DisplayConfig.Apply(entry.Path, Labels, asset.text);
                }
            }
            string sample = Caption.Format("团队对抗", 5, false);
            if (string.IsNullOrWhiteSpace(sample) || string.IsNullOrEmpty(Caption.Dye(0, true)) ||
                string.IsNullOrEmpty(Caption.Zoom(0)) || !Caption.Matches("FPS", "FPS"))
                throw new InvalidDataException("房间卡片模块自检失败。");
            if (Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-fpsValidatePanels") >= 0)
                await ValidatePanels();
            if (ValidateHud != null)
            {
                using var scope = CreateScope();
                foreach (var entry in PanelCatalog.Entries())
                {
                    if (entry.Kind == ContentKind.Hud)
                        ValidateHud(entry.Path, await scope.LoadAsync<GameObject>(entry.Path));
                    if (entry.Kind == ContentKind.Prefab)
                    {
                        var effect = await scope.LoadAsync<GameObject>(entry.Path);
                        if (effect.GetComponentInChildren<ParticleSystem>(true) == null)
                            throw new InvalidDataException("命中特效缺少粒子系统 " + entry.Path);
                    }
                }
            }
            token.ThrowIfCancellationRequested();
            if (ValidateScreen != null)
            {
                using var screens = CreateScope();
                foreach (var screen in PanelCatalog.Screens)
                    ValidateScreen(screen.Name, await screens.LoadAsync<GameObject>(screen.Path));
            }
            if (PrepareMedia != null) await PrepareMedia(_resources);
            token.ThrowIfCancellationRequested();
            installer.Confirm(selected);
            Debug.Log($"[FPS Patch] yooMs={resourcesReady - begin} dllMs={assemblyReady - resourcesReady} totalMs={clock.ElapsedMilliseconds}");
            Release = selected.Manifest.Release;
            progress(1f, $"更新完成  资源 {selected.Manifest.ResourceVersion} · 代码 {selected.Manifest.CodeVersion}  {Labels.Announcement}");
            Debug.Log($"[FPS Patch] base={config.BaseId} release={Release} content={selected.Manifest.ResourceVersion} code={selected.Manifest.CodeVersion} preview={Preview.width}x{Preview.height} caption={sample}");
        }

        private static FileStream AcquireUpdateLease(string directory)
        {
            try
            {
                return new FileStream(Path.Combine(directory, "update.lock"), FileMode.OpenOrCreate,
                    FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException error)
            {
                throw new IOException("无法锁定更新目录，请检查是否已有客户端正在更新。", error);
            }
        }

        private async Task ValidatePanels()
        {
            using var scope = CreateScope();
            int count = 0;
            foreach (var entry in PanelCatalog.Entries())
            {
                if (entry.Path == GameResources.MAP_PATH) continue;
                switch (entry.Kind)
                {
                    case ContentKind.Sprite: await scope.LoadAsync<Sprite>(entry.Path); break;
                    case ContentKind.Texture: await scope.LoadAsync<Texture2D>(entry.Path); break;
                    case ContentKind.Audio: await scope.LoadAsync<AudioClip>(entry.Path); break;
                    case ContentKind.Index: ClientIndex.Parse((await scope.LoadAsync<TextAsset>(entry.Path)).text); break;
                    case ContentKind.Text:
                        DisplayConfig.Validate(entry.Path, (await scope.LoadAsync<TextAsset>(entry.Path)).text);
                        break;
                    case ContentKind.Casing:
                    case ContentKind.Page:
                    case ContentKind.Hud: await scope.LoadAsync<GameObject>(entry.Path); break;
                    case ContentKind.Prefab:
                        var fx = await scope.LoadAsync<GameObject>(entry.Path);
                        if (fx.GetComponentInChildren<ParticleSystem>(true) == null)
                            throw new InvalidDataException("无效的特效资源");
                        break;
                    default: throw new InvalidDataException(entry.Path);
                }
                count++;
            }
            Debug.Log($"[FPS Patch] labels={Labels.Reload}|{Labels.EmptyRooms}|{Labels.Moving}|{Labels.Held} assets={count + 1}");
            Debug.Log($"[FPS Patch] profile={Caption.ProfileId("77")} friend={Caption.FriendState("party")} invite={Caption.InviteTitle(true)} " +
                $"room={Caption.RoomHeading()} match={Caption.MatchLabel(false)} settings={Caption.SettingsTitle(0, "")} " +
                $"party={Caption.PartyExit(true)} notice={Caption.Notice("ok", false)}");
            Debug.Log($"[FPS Patch] rules priority={Caption.QuickJoinPriority(3, 5)} control={Caption.DisplayControl(0, 0, 0)} friend={Caption.FriendOrder("offline", "outgoing")} color={Labels.SelectedColor}");
            Debug.Log($"[FPS Patch] panels={count} state={Caption.State(false, true, 5, 5)} clothing={Caption.ClothingBadge(true, false)} zoom={Caption.Zoom(5)}");
        }

        public void Dispose() => _resources?.Dispose();
    }
}
