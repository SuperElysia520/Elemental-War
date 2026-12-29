using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace FPS.Update
{
    /// <summary>仅从安装包读取，远端无权替换验签密钥和母包标识。</summary>
    [Serializable]
    public sealed class PatchBootstrap
    {
        public const string FOLDER = "FpsPatch";
        public const string CONFIG = "bootstrap.json";
        public const string BASE = "base";
        [SerializeField] private string baseId;
        [SerializeField] private string playerVersion;
        [SerializeField] private string publicKey;
        [SerializeField] private string endpoint;
        [SerializeField] private string certificateSha256;
        public string BaseId => baseId;
        public string PlayerVersion => playerVersion;
        public string PublicKey => publicKey;
        public string Endpoint => endpoint;
        public string CertificateSha256 => certificateSha256;
        [SerializeField] private string nextCertificateSha256;
        [SerializeField] private string upgradeSite;
        [SerializeField] private string payloadSite;
        public string NextCertificateSha256 => nextCertificateSha256;
        public string UpgradeAuthority => new Uri(string.IsNullOrEmpty(upgradeSite) ? endpoint : upgradeSite).Authority;
        public string PayloadSite => payloadSite;

        public void ConfigureDelivery(string nextPin, string upgrade, string payload)
        {
            ValidateCertificatePin(endpoint, nextPin);
            if (!string.IsNullOrEmpty(nextPin) && string.IsNullOrEmpty(certificateSha256))
                throw new InvalidDataException("备用证书需要同时设置当前证书指纹");
            foreach (var site in new[] { upgrade, payload })
            {
                if (string.IsNullOrEmpty(site)) continue;
                if (!Uri.TryCreate(site, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
                    uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                    throw new InvalidDataException("分发地址必须是独立的 HTTPS 地址");
            }
            nextCertificateSha256 = nextPin;
            upgradeSite = upgrade;
            payloadSite = payload;
        }

        public PatchBootstrap(string id, string version, string key, string url, string certificatePin = null)
        {
            baseId = id;
            playerVersion = version;
            publicKey = key;
            endpoint = url;
            certificateSha256 = certificatePin;
            ValidateCertificatePin(url, certificatePin);
        }

        /// <summary>未指定指纹时使用系统信任链。指定时只允许使用 HTTPS 和完整证书的 SHA-256。</summary>
        public static void ValidateCertificatePin(string url, string pin)
        {
            if (string.IsNullOrEmpty(pin)) return;
            if (pin.Length != 64 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException("固定证书需要 HTTPS 地址和 64 位 SHA-256 指纹。");
            foreach (char ch in pin)
                if (!Uri.IsHexDigit(ch)) throw new InvalidDataException("证书指纹必须为十六进制。");
        }

        public static PatchBootstrap Read(string root, string version)
        {
            var config = JsonUtility.FromJson<PatchBootstrap>(File.ReadAllText(Path.Combine(root, CONFIG)));
            if (config == null || config.playerVersion != version || !Guid.TryParseExact(config.baseId, "N", out _))
                throw new InvalidDataException("更新配置与安装包版本不符。");
            if (!string.IsNullOrEmpty(config.endpoint))
            {
                var uri = new Uri(config.endpoint, UriKind.Absolute);
                if (uri.Scheme != Uri.UriSchemeHttps && !(uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp))
                    throw new InvalidDataException("更新源必须使用 HTTPS 或本机回环地址。");
            }
            ValidateCertificatePin(config.endpoint, config.certificateSha256);
            config.ConfigureDelivery(config.nextCertificateSha256, config.upgradeSite, config.payloadSite);
            return config;
        }
    }

    [Serializable]
    public sealed class PatchFile
    {
        [SerializeField] private string name;
        [SerializeField] private string sha256;
        [SerializeField] private long size;
        public string Name => name;
        public long Size => size;
        public string Hash => sha256;

        public PatchFile(string path)
        {
            name = Path.GetFileName(path);
            size = new FileInfo(path).Length;
            sha256 = Digest(path);
        }

        public bool Matches(string path)
        {
            var file = new FileInfo(path);
            return file.Exists && file.Length == size && Digest(path) == sha256;
        }

        private static string Digest(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(stream));
        }
    }

    [Serializable]
    public sealed class PatchManifest
    {
        public const string LoginVideo = "LoginBackground.mp4";
        public const string DLL = "FPS.HotUpdate.dll.bytes";
        public const string INDEX = "version.json";
        public const string SIGNATURE = "version.sig";
        [SerializeField] private string baseId;
        [SerializeField] private int release;
        [SerializeField] private int resourceVersion;
        [SerializeField] private int codeVersion;
        [SerializeField] private PatchFile[] files;
        [SerializeField] private SignedPolicy policy;
        public SignedPolicy Policy => policy != null && policy.Present ? policy : null;
        public int Release => release;
        public int ResourceVersion => resourceVersion;
        public int CodeVersion => codeVersion;
        public IReadOnlyList<PatchFile> Files => files;

        public PatchManifest(string id, int version, int resource, int code, PatchFile[] entries, SignedPolicy signedPolicy = null)
        {
            baseId = id;
            release = version;
            resourceVersion = resource;
            codeVersion = code;
            files = entries;
            policy = signedPolicy;
        }

        /// <summary>对原始字节验签后才解析清单，所有载荷限定在同一目录。</summary>
        public static PatchManifest Verify(PatchBootstrap config, byte[] bytes, byte[] signature)
        {
            using var key = RSA.Create();
            key.FromXmlString(config.PublicKey);
            if (!key.VerifyData(bytes, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                throw new InvalidDataException("补丁签名无效。");
            var result = JsonUtility.FromJson<PatchManifest>(Encoding.UTF8.GetString(bytes));
            if (result == null || result.baseId != config.BaseId || result.release < 1 ||
                result.resourceVersion < 1 || result.codeVersion < 1 || result.files == null)
                throw new InvalidDataException("补丁与母包不兼容。");
            if (result.Policy != null && result.Policy.Verify(config).release != result.release)
                throw new InvalidDataException("策略与发布号不符");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { INDEX, SIGNATURE };
            foreach (var file in result.files)
            {
                if (file == null || string.IsNullOrWhiteSpace(file.Name) || file.Name != Path.GetFileName(file.Name) ||
                    file.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || file.Name.TrimEnd('.', ' ') != file.Name ||
                    file.Size < 0 || !names.Add(file.Name) || Convert.FromBase64String(file.Hash).Length != 32)
                    throw new InvalidDataException("补丁清单包含无效文件。");
            }
            if (!names.Contains(DLL) || result.files.Length < 2) throw new InvalidDataException("补丁缺少代码或资源。");
            return result;
        }

        public static PatchManifest ReadVerified(PatchBootstrap config, string root)
        {
            var manifest = Verify(config, File.ReadAllBytes(Path.Combine(root, INDEX)),
                File.ReadAllBytes(Path.Combine(root, SIGNATURE)));
            foreach (var file in manifest.files)
                if (!file.Matches(Path.Combine(root, file.Name)))
                    throw new InvalidDataException("文件校验失败 " + file.Name);
            return manifest;
        }
    }
}
