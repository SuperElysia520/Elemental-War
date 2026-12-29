using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace FPS.Update
{
    /// <summary>独立签名的母包策略随版本清单分发。发布号递增，回退内容也必须使用新发布号。</summary>
    [Serializable]
    public sealed class PatchPolicy
    {
        public const string Normal = "normal", Optional = "optional", Required = "required", Maintenance = "maintenance";
        public string baseId;
        public int release;
        public string mode;
        public string message;
        public string upgradeUrl;
        public bool Blocking => mode == Required || mode == Maintenance;
        public bool OffersDownload => mode == Optional || mode == Required;

        public void Validate(PatchBootstrap config)
        {
            if (baseId != config.BaseId || release <= 0 ||
                (mode != Normal && mode != Optional && mode != Required && mode != Maintenance))
                throw new InvalidDataException("母包升级策略不兼容");
            if (mode != Normal && (string.IsNullOrWhiteSpace(message) || message.Length > 120 ||
                message.Contains("<") || message.Contains(">")))
                throw new InvalidDataException("维护或升级说明无效");
            if (OffersDownload && (!Uri.TryCreate(upgradeUrl, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) ||
                !string.Equals(uri.Authority, config.UpgradeAuthority, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("升级地址必须使用母包允许的 HTTPS 站点");
        }
    }

    [Serializable]
    public sealed class SignedPolicy
    {
        [SerializeField] private string json;
        [SerializeField] private string signature;
        public bool Present => !string.IsNullOrEmpty(json) || !string.IsNullOrEmpty(signature);

#if UNITY_EDITOR
        public static SignedPolicy Sign(PatchPolicy policy, RSA key)
        {
            var text = JsonUtility.ToJson(policy);
            byte[] sig = key.SignData(Encoding.UTF8.GetBytes(text), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return new SignedPolicy { json = text, signature = Convert.ToBase64String(sig) };
        }
#endif

        public PatchPolicy Verify(PatchBootstrap config)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(signature))
                throw new InvalidDataException("缺少升级策略签名");
            using var key = RSA.Create();
            key.FromXmlString(config.PublicKey);
            if (!key.VerifyData(Encoding.UTF8.GetBytes(json), Convert.FromBase64String(signature),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                throw new InvalidDataException("升级策略验签失败");
            var policy = JsonUtility.FromJson<PatchPolicy>(json);
            if (policy == null) throw new InvalidDataException("升级策略无法读取");
            policy.Validate(config);
            return policy;
        }
    }
}
