using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Security;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace FPS.Update
{
    /// <summary>启动前在工作线程校验和下载。active 只记录成功完成加载的版本。</summary>
    public sealed class PatchInstaller
    {
        public long ManifestMs { get; private set; }
        public long DownloadMs { get; private set; }
        public long DownloadBytes { get; private set; }
        public long VerifyMs { get; private set; }
        public bool Offline { get; private set; }
        public PatchPolicy Policy { get; private set; }
        public string Failure { get; private set; }
        private const string POLICY_REVISION = "policy-release";
        private const string POLICY = "delivery-policy.json";
        private int _lastVerified;
        private const int ATTEMPTS = 3;
        private const string ACTIVE = "active";
        private const string PREVIOUS = "previous";
        private const string TRIAL = "trial";
        private readonly PatchBootstrap _config;
        private readonly string _builtin;
        private readonly string _cache;
        private readonly Action<string> _warning;
        private readonly Action<float, string> _progress;

        public PatchInstaller(PatchBootstrap config, string builtin, string cache, Action<string> warning,
            Action<float, string> progress)
        {
            _config = config;
            _builtin = builtin;
            _cache = Path.Combine(cache, config.BaseId);
            _warning = warning;
            _progress = progress;
        }

        public readonly struct Selection
        {
            public string Root { get; }
            public PatchManifest Manifest { get; }
            public Selection(string root, PatchManifest manifest) { Root = root; Manifest = manifest; }
        }

        public async Task<Selection> PrepareAsync(CancellationToken token)
        {
            ManifestMs = DownloadMs = DownloadBytes = VerifyMs = 0;
            Offline = false;
            Failure = null;
            Directory.CreateDirectory(_cache);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var current = SelectLocal();
            VerifyMs = watch.ElapsedMilliseconds;
            string saved = Path.Combine(_cache, POLICY);
            Policy = current.Manifest.Policy?.Verify(_config);
            int minimum = ReadMarker(POLICY_REVISION);
            bool needsRepair = minimum > 0;
            if (File.Exists(saved))
            {
                try
                {
                    var cached = JsonUtility.FromJson<SignedPolicy>(File.ReadAllText(saved));
                    if (cached == null) throw new InvalidDataException("缓存策略无效");
                    var verified = cached.Verify(_config);
                    if (Policy == null || Policy.release < verified.release) Policy = verified;
                    needsRepair = verified.release < minimum;
                }
                catch (Exception error) when (error is ArgumentException || error is FormatException ||
                    error is InvalidDataException || error is CryptographicException || error is IOException)
                {
                    needsRepair = true;
                    _warning("缓存策略受损，需要联网验证 " + error.Message);
                }
            }
            _lastVerified = current.Root == _builtin ? 0 : current.Manifest.Release;
            if (string.IsNullOrEmpty(_config.Endpoint))
            {
                if (needsRepair) throw new InvalidDataException("策略受损，缺少修复地址");
                return current;
            }
            try
            {
                using var handler = new HttpClientHandler { AllowAutoRedirect = false };
                if (!string.IsNullOrEmpty(_config.CertificateSha256))
                    handler.ServerCertificateCustomValidationCallback = ValidatePatchCertificate;
                using var client = new HttpClient(handler)
                {
                    BaseAddress = new Uri(_config.Endpoint.TrimEnd('/') + "/" + _config.BaseId + "/"),
                    Timeout = TimeSpan.FromSeconds(12)
                };
                byte[] json = null;
                byte[] sig = null;
                watch.Restart();
                PatchManifest remote;
                for (int attempt = 0; ; attempt++)
                {
                    json = await Fetch(client, PatchManifest.INDEX, token);
                    sig = await Fetch(client, PatchManifest.SIGNATURE, token);
                    try
                    {
                        remote = PatchManifest.Verify(_config, json, sig);
                        break;
                    }
                    catch (InvalidDataException) when (attempt == 0)
                    {
                        // 清单与签名可能刚好在两次请求之间切换。
                        await Task.Delay(350, token);
                    }
                }
                ManifestMs = watch.ElapsedMilliseconds;
                if (Policy != null && (remote.Policy == null || remote.Release < Policy.release))
                    throw new InvalidDataException("服务器策略版本落后");
                if (needsRepair && (remote.Policy == null || remote.Release < Math.Max(minimum, current.Manifest.Release)))
                    throw new InvalidDataException("需要同版或更高版本的有效签名策略");
                if (remote.Policy != null && (needsRepair || Policy == null || remote.Release > Policy.release))
                {
                    Policy = remote.Policy.Verify(_config);
                    needsRepair = true;
                    WriteMarker(POLICY_REVISION, remote.Release);
                    File.WriteAllText(saved + ".new", JsonUtility.ToJson(remote.Policy));
                    if (File.Exists(saved)) File.Replace(saved + ".new", saved, null);
                    else File.Move(saved + ".new", saved);
                    needsRepair = false;
                }
                if (Policy != null && Policy.Blocking) return current;
                if (remote.Release == ReadMarker(TRIAL))
                {
                    _warning($"发布号 {remote.Release} 上次未完成加载，保留已验证版本 {current.Manifest.Release}");
                    return current;
                }
                if (remote.Release <= current.Manifest.Release) return current;
                string root = Path.Combine(_cache, remote.Release.ToString());
                Directory.CreateDirectory(root);
                // 未激活的目录只作为断点记录，尚未通过全部校验前不能写 active。
                File.WriteAllBytes(Path.Combine(root, PatchManifest.INDEX), json);
                File.WriteAllBytes(Path.Combine(root, PatchManifest.SIGNATURE), sig);
                watch.Restart();
                await DownloadAsync(client, current.Root, new Selection(root, remote), token);
                DownloadMs = watch.ElapsedMilliseconds;
                watch.Restart();
                var verified = PatchManifest.ReadVerified(_config, root);
                VerifyMs += watch.ElapsedMilliseconds;
                WriteMarker(TRIAL, remote.Release);
                return new Selection(root, verified);
            }
            catch (Exception error) when (!token.IsCancellationRequested &&
                (error is IOException || error is InvalidDataException || error is HttpRequestException ||
                 error is UnauthorizedAccessException || error is OperationCanceledException ||
                 error is FormatException || error is ArgumentException || error is System.Security.Cryptography.CryptographicException))
            {
                if (needsRepair)
                    throw new InvalidDataException("无法恢复更新策略，请联网后重新启动。", error);
                Offline = true;
                var cause = error.GetBaseException();
                Failure = error is InvalidDataException || error is CryptographicException ? "更新文件校验失败" :
                    cause.Message.IndexOf("TLS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cause is System.Security.Authentication.AuthenticationException ? "HTTPS 证书或握手异常" :
                    error is UnauthorizedAccessException ? "缓存目录不可写" :
                    error.Message.Contains("磁盘") ? error.Message :
                    error is OperationCanceledException ? "下载超时" : "更新源连接或下载失败";
                _warning("更新不可用，继续使用已验证版本 " + current.Manifest.Release + "。 " +
                    cause.GetType().Name + " " + cause.Message);
                return current;
            }
        }

        // 只对该母包的更新请求启用。自签证书必须匹配原始指纹、地址和有效期。
        private bool ValidatePatchCertificate(HttpRequestMessage request, X509Certificate2 certificate,
            X509Chain chain, SslPolicyErrors errors)
        {
            if (certificate == null || (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) != 0) return false;
            // Unity 的 HttpClient 可能将原始相对路径传给 TLS 回调。先解析，再核对协议、主机和端口。
            var endpoint = new Uri(_config.Endpoint);
            if (!Uri.TryCreate(endpoint, request?.RequestUri, out var target) ||
                target.Scheme != Uri.UriSchemeHttps || target.Authority != endpoint.Authority) return false;
            var now = DateTime.UtcNow;
            if (now < certificate.NotBefore.ToUniversalTime() || now >= certificate.NotAfter.ToUniversalTime())
                return false;
            using var sha = SHA256.Create();
            var actual = BitConverter.ToString(sha.ComputeHash(certificate.RawData)).Replace("-", "");
            return string.Equals(_config.CertificateSha256, actual, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(_config.NextCertificateSha256, actual, StringComparison.OrdinalIgnoreCase);
        }

        private Selection SelectLocal()
        {
            foreach (string marker in new[] { ACTIVE, PREVIOUS })
            {
                int release = ReadMarker(marker);
                if (release <= 0 || release == ReadMarker(TRIAL)) continue;
                string root = Path.Combine(_cache, release.ToString());
                try
                {
                    var manifest = PatchManifest.ReadVerified(_config, root);
                    if (manifest.Release == release) return new Selection(root, manifest);
                    _warning("缓存目录与签名版本不一致。");
                }
                catch (Exception error) when (error is IOException || error is InvalidDataException ||
                    error is FormatException || error is ArgumentException || error is System.Security.Cryptography.CryptographicException)
                {
                    _warning("缓存校验失败 " + error.Message);
                }
            }
            return new Selection(_builtin, PatchManifest.ReadVerified(_config, _builtin));
        }

        public static long GetDownloadSize(PatchManifest manifest, string current, string target)
        {
            long size = 0;
            foreach (var file in manifest.Files)
                if (!file.Matches(Path.Combine(target, file.Name)) && !file.Matches(Path.Combine(current, file.Name)))
                    size += RemainingBytes(file, Path.Combine(target, file.Name));
            return size;
        }

        private static long RemainingBytes(PatchFile file, string destination)
        {
            string part = destination + ".part";
            var info = new FileInfo(part);
            if (!info.Exists || info.Length > file.Size) return file.Size;
            if (info.Length == file.Size) return file.Matches(part) ? 0 : file.Size;
            return file.Size - info.Length;
        }

        private async Task DownloadAsync(HttpClient client, string current, Selection next, CancellationToken token)
        {
            long total = GetDownloadSize(next.Manifest, current, next.Root);
            long required = 0;
            foreach (var file in next.Manifest.Files)
            {
                string target = Path.Combine(next.Root, file.Name);
                if (file.Matches(target)) continue;
                required += file.Matches(Path.Combine(current, file.Name)) ? file.Size : RemainingBytes(file, target);
            }
            long available = AvailableBytes(next.Root);
            if (available < required)
                throw new IOException($"磁盘剩余空间不足，需 {required / 1048576d:F2} MiB，可用 {available / 1048576d:F2} MiB");
            // 外部分发源仅接收已签名清单的载荷请求，独立使用系统证书链。
            using var cdn = string.IsNullOrEmpty(_config.PayloadSite) ? null :
                new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
                {
                    BaseAddress = new Uri(_config.PayloadSite.TrimEnd('/') + "/" + _config.BaseId + "/"),
                    Timeout = client.Timeout
                };
            var transfer = new PatchTransfer(cdn ?? client, total, _progress);
            _progress(0.1f, $"资源 {next.Manifest.ResourceVersion} · 代码 {next.Manifest.CodeVersion}   需下载 {total / 1048576f:F2} MB");
            foreach (var file in next.Manifest.Files)
            {
                token.ThrowIfCancellationRequested();
                string destination = Path.Combine(next.Root, file.Name);
                if (file.Matches(destination)) continue;
                string source = Path.Combine(current, file.Name);
                if (file.Matches(source))
                {
                    File.Copy(source, destination, true);
                    continue;
                }
                string url = next.Manifest.Release + "/" + Uri.EscapeDataString(file.Name);
                await transfer.DownloadAsync(url, file, destination, RemainingBytes(file, destination), token);
            }
            DownloadBytes = transfer.Transferred;
        }

#if UNITY_STANDALONE_WIN
        [DllImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern bool GetDiskFreeSpaceEx(string directory, out long available, IntPtr total, IntPtr free);
#endif

        private static long AvailableBytes(string directory)
        {
#if UNITY_STANDALONE_WIN
            // Unity 2022 Windows IL2CPP 未实现 DriveInfo.GetDriveFormat。
            if (GetDiskFreeSpaceEx(directory, out long available, IntPtr.Zero, IntPtr.Zero)) return available;
            throw new IOException("无法读取补丁目录的磁盘空间 " + Marshal.GetLastWin32Error());
#else
            return new DriveInfo(Path.GetPathRoot(directory)).AvailableFreeSpace;
#endif
        }

        private static async Task<byte[]> Fetch(HttpClient client, string path, CancellationToken token)
        {
            for (int i = 1; ; i++)
            {
                try
                {
                    using var response = await client.GetAsync(path, token);
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsByteArrayAsync();
                }
                catch (Exception error) when (i < ATTEMPTS && !token.IsCancellationRequested &&
                    (error is HttpRequestException || error is TaskCanceledException))
                {
                    await Task.Delay(300 * i, token);
                }
            }
        }

        private int ReadMarker(string name)
        {
            string path = Path.Combine(_cache, name);
            return File.Exists(path) && int.TryParse(File.ReadAllText(path), out int value) ? value : 0;
        }

        private void WriteMarker(string name, int release)
        {
            string path = Path.Combine(_cache, name);
            File.WriteAllText(path + ".new", release.ToString());
            if (File.Exists(path)) File.Replace(path + ".new", path, null);
            else File.Move(path + ".new", path);
        }

        /// <summary>资源、程序集和入口全部加载成功后才确认。启动中断的版本下次跳过。</summary>
        public void Confirm(Selection selection)
        {
            if (selection.Root == _builtin || selection.Manifest.Release != ReadMarker(TRIAL)) return;
            int old = _lastVerified;
            if (old > 0 && old != selection.Manifest.Release) WriteMarker(PREVIOUS, old);
            WriteMarker(ACTIVE, selection.Manifest.Release);
            File.Delete(Path.Combine(_cache, TRIAL));
            // 只回收本母包签名可验证的过期目录，保留上一可用版及更新的断点。
            foreach (string directory in Directory.GetDirectories(_cache))
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0 ||
                    !int.TryParse(Path.GetFileName(directory), out int version) ||
                    version >= selection.Manifest.Release || version == ReadMarker(PREVIOUS) ||
                    !File.Exists(Path.Combine(directory, PatchManifest.SIGNATURE))) continue;
                try
                {
                    var oldManifest = PatchManifest.Verify(_config,
                        File.ReadAllBytes(Path.Combine(directory, PatchManifest.INDEX)),
                        File.ReadAllBytes(Path.Combine(directory, PatchManifest.SIGNATURE)));
                    if (oldManifest.Release != version) continue;
                    foreach (var file in oldManifest.Files)
                    {
                        string path = Path.Combine(directory, file.Name);
                        File.Delete(path);
                        File.Delete(path + ".part");
                    }
                    File.Delete(Path.Combine(directory, PatchManifest.INDEX));
                    File.Delete(Path.Combine(directory, PatchManifest.SIGNATURE));
                    if (Directory.GetFileSystemEntries(directory).Length == 0) Directory.Delete(directory);
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                    error is InvalidDataException || error is System.Security.Cryptography.CryptographicException)
                {
                    _warning("清理旧补丁失败 " + error.Message);
                }
            }
        }
    }
}
