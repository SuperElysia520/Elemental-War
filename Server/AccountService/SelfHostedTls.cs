using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text.Json;

namespace Fps.AccountService;

public sealed class PinnedHttpsOptions
{
    public string PublicIp { get; init; } = "";
    public int Port { get; init; }
    public int LoopbackPort { get; init; } = 5080;
    public string CertificatePath { get; init; } = "";
    public string PinManifestPath { get; init; } = "";
}

public sealed record CertificatePinManifest(
    string PublicUrl,
    string PublicIp,
    int HttpsPort,
    string CertificateSha256,
    string ExpiresUtc);

/// <summary>Persistent self-signed TLS endpoint for bare-IP servers without a public CA domain.</summary>
public sealed class SelfHostedTls : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public string PublicHost { get; }
    public int Port { get; }
    public string PublicUrl { get; }
    public string CertificatePath { get; }
    public string CertificateSha256 { get; }
    public X509Certificate2 Certificate { get; }

    public SelfHostedTls(PinnedHttpsOptions options, IConfiguration configuration, IWebHostEnvironment environment, TimeProvider clock)
    {
        string host = options.PublicIp?.Trim() ?? "";
        if (string.IsNullOrEmpty(host) || Uri.CheckHostName(host) == UriHostNameType.Unknown)
            throw new InvalidOperationException("PinnedHttps:PublicIp must be a valid IPv4/IPv6 address or hostname.");
        if (options.Port is < 1 or > 65535 || options.Port == 5080)
            throw new InvalidOperationException("PinnedHttps:Port must be in 1..65535 and separate from loopback port 5080.");

        PublicHost = host;
        Port = options.Port;
        PublicUrl = options.Port == 443 ? $"https://{FormatUriHost(host)}" : $"https://{FormatUriHost(host)}:{options.Port}";

        string accountStore = Path.GetFullPath(configuration["AccountStorePath"] ?? "data/accounts.json", environment.ContentRootPath);
        string stateRoot = Directory.GetParent(Path.GetDirectoryName(accountStore)!)?.FullName ?? Path.GetDirectoryName(accountStore)!;
        string tlsDir = Path.Combine(stateRoot, "tls");
        string certPath = string.IsNullOrWhiteSpace(options.CertificatePath)
            ? Path.Combine(tlsDir, "account-https.pfx")
            : Path.GetFullPath(options.CertificatePath, environment.ContentRootPath);
        string pinPath = string.IsNullOrWhiteSpace(options.PinManifestPath)
            ? Path.Combine(Path.GetDirectoryName(certPath)!, "certificate-pin.json")
            : Path.GetFullPath(options.PinManifestPath, environment.ContentRootPath);

        Directory.CreateDirectory(Path.GetDirectoryName(certPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(pinPath)!);

        CertificatePath = certPath;
        Certificate = LoadOrCreateCertificate(certPath, host, clock.GetUtcNow());
        CertificateSha256 = Certificate.GetCertHashString(HashAlgorithmName.SHA256);

        var manifest = new CertificatePinManifest(
            PublicUrl,
            PublicHost,
            Port,
            CertificateSha256,
            Certificate.NotAfter.ToUniversalTime().ToString("O"));
        WriteAtomic(pinPath, JsonSerializer.SerializeToUtf8Bytes(manifest, Json));
    }

    private static X509KeyStorageFlags GetWindowsSchannelCompatibleFlags()
    {
        if (!OperatingSystem.IsWindows()) return X509KeyStorageFlags.DefaultKeySet;
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        // Under NT AUTHORITY\SYSTEM or non-interactive service tasks, DefaultKeySet (UserKeySet)
        // has no loaded user profile and causes Windows Schannel to fail TLS handshakes with 0x8009030D.
        // MachineKeySet places the CNG key in ProgramData\Microsoft\Crypto\Keys where LSASS/Schannel can use it.
        return identity.IsSystem || principal.IsInRole(WindowsBuiltInRole.Administrator)
            ? X509KeyStorageFlags.MachineKeySet
            : X509KeyStorageFlags.UserKeySet;
    }

    private static X509Certificate2 LoadPkcs12ForServer(byte[] pfxBytes)
    {
        X509KeyStorageFlags primaryFlags = GetWindowsSchannelCompatibleFlags();
        try
        {
            return X509CertificateLoader.LoadPkcs12(pfxBytes, null, primaryFlags);
        }
        catch (CryptographicException) when (primaryFlags != X509KeyStorageFlags.DefaultKeySet)
        {
            return X509CertificateLoader.LoadPkcs12(pfxBytes, null, X509KeyStorageFlags.DefaultKeySet);
        }
    }

    private static X509Certificate2 LoadOrCreateCertificate(string certPath, string host, DateTimeOffset now)
    {
        if (File.Exists(certPath))
        {
            var existing = LoadPkcs12ForServer(File.ReadAllBytes(certPath));
            if (existing.NotAfter.ToUniversalTime() > now.UtcDateTime.AddDays(30) && MatchesSubjectAltName(existing, host))
                return existing;
            existing.Dispose();
        }

        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=FPS Account Service", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        if (IPAddress.TryParse(host, out var ip)) names.AddIpAddress(ip);
        else names.AddDnsName(host);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));

        using var signed = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(5));
        byte[] pfxBytes = signed.Export(X509ContentType.Pfx);
        WriteAtomic(certPath, pfxBytes);
        return LoadPkcs12ForServer(pfxBytes);
    }

    private static bool MatchesSubjectAltName(X509Certificate2 cert, string host)
    {
        foreach (var ext in cert.Extensions.OfType<X509SubjectAlternativeNameExtension>())
        {
            if (IPAddress.TryParse(host, out var targetIp))
            {
                if (ext.EnumerateIPAddresses().Any(ip => ip.Equals(targetIp))) return true;
            }
            else if (ext.EnumerateDnsNames().Any(dns => string.Equals(dns, host, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }
        return false;
    }

    private static string FormatUriHost(string host) =>
        IPAddress.TryParse(host, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? $"[{host}]" : host;

    private static void WriteAtomic(string path, byte[] bytes)
    {
        string pending = path + ".pending";
        using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }
        File.Move(pending, path, overwrite: true);
    }

    public void Dispose() => Certificate.Dispose();
}
