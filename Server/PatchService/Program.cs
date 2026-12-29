using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateSlimBuilder(args);
var settings = builder.Configuration;
string root = Path.GetFullPath(settings["PatchRoot"] ?? throw new ArgumentException("Missing --PatchRoot"));
if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
bool local = settings.GetValue<bool>("LocalTest");
int port = settings.GetValue("PatchPort", local ? 18761 : 9443);
if (port is < 1024 or > 65535 or 5080 or 8443)
    throw new ArgumentException("Choose a dedicated HTTPS port for patches.");
int maxConnections = settings.GetValue("MaxConnections", 8);
int rate = settings.GetValue("KiBPerSecond", 128);
if (maxConnections is < 1 or > 64 || rate is < 32 or > 65536)
    throw new ArgumentOutOfRangeException(nameof(settings), "Invalid connection or bandwidth limit.");
using var bandwidth = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
{
    TokenLimit = 1,
    TokensPerPeriod = 1,
    ReplenishmentPeriod = TimeSpan.FromSeconds(PatchFileStream.BlockSize / (1024d * rate)),
    QueueLimit = maxConnections,
    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
});
builder.WebHost.ConfigureKestrel(server =>
{
    server.AddServerHeader = false;
    server.Limits.MaxConcurrentConnections = maxConnections;
    server.Limits.MaxRequestBodySize = 0;
    server.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(15);
    server.ConfigureEndpointDefaults(endpoint => endpoint.Protocols = HttpProtocols.Http1);
    if (local)
    {
        server.Listen(IPAddress.Loopback, port);
        return;
    }

    string? thumbprint = settings["CertificateThumbprint"];
    string? pin = settings["CertificateSha256"];
    if (string.IsNullOrWhiteSpace(thumbprint)) throw new ArgumentException("Missing --CertificateThumbprint");
    using var store = new X509Store(StoreName.My, StoreLocation.LocalMachine);
    store.Open(OpenFlags.ReadOnly);
    var certificate = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: pin == null)
        .OfType<X509Certificate2>().Single(c => c.HasPrivateKey);
    if (DateTime.Now < certificate.NotBefore || DateTime.Now >= certificate.NotAfter ||
        (pin != null && !string.Equals(pin, certificate.GetCertHashString(HashAlgorithmName.SHA256), StringComparison.OrdinalIgnoreCase)))
        throw new InvalidOperationException("The configured TLS certificate is invalid.");
    server.ListenAnyIP(port, endpoint => endpoint.UseHttps(certificate));
});
var app = builder.Build();
var keyFile = settings["TestPublisher"] ?? Path.Combine(AppContext.BaseDirectory, "test-publisher.conf");
var publisher = File.Exists(keyFile) ? new TestPublisher(root, keyFile) : null;
if (publisher != null)
{
    app.MapPut("/_fps/publish/test/{id}", (HttpContext context, string id) => publisher.Receive(context, id));
    app.MapGet("/_fps/publish/test", () => Results.Text("fps-test-push-v1"));
}
string[] methods = [HttpMethods.Get, HttpMethods.Head];
app.MapGet("/health", () => Results.Text("""{"status":"ok"}""", "application/json"));
app.MapMethods("/Windows/{channel}/{id}/{file}", methods, Index);
app.MapMethods("/Windows/{channel}/{id}/{version:int}/{file}", methods, Payload);
if (local)
{
    app.MapMethods("/{id}/{file}", methods, (HttpContext ctx, string id, string file) =>
        Index(ctx, "local", id, file));
    app.MapMethods("/{id}/{version:int}/{file}", methods, (HttpContext ctx, string id, int version, string file) =>
        Payload(ctx, "local", id, version, file));
}
app.Run();

bool Valid(string channel, string id) =>
    (channel is "test" or "production" || (local && channel == "local")) && Guid.TryParseExact(id, "N", out _);

IResult Index(HttpContext ctx, string channel, string id, string file)
{
    ctx.Response.Headers.CacheControl = "no-store";
    if (!Valid(channel, id) || file is not ("version.json" or "version.sig")) return Results.NotFound();
    string folder = channel == "test" && publisher != null ? publisher.CurrentFolder(id) : Path.Combine(root, channel, id);
    // 发布端原子切换 current。每次读取只会看到完整的版本目录。
    string marker = Path.Combine(folder, "current");
    if (!File.Exists(marker) || !int.TryParse(File.ReadAllText(marker), out int version) || version < 1)
        return Results.NotFound();
    return Serve(Path.Combine(folder, version.ToString(), file));
}

IResult Payload(HttpContext ctx, string channel, string id, int version, string file)
{
    if (!Valid(channel, id) || version < 1 ||
        file != "LoginBackground.mp4" && !Regex.IsMatch(file, @"^[a-zA-Z0-9_-][a-zA-Z0-9_.-]*\.(bundle|bytes|json|version|hash|sig)\z"))
        return Results.NotFound();
    string folder = channel == "test" && publisher != null ? publisher.VersionFolder(id, version) :
        Path.Combine(root, channel, id, version.ToString());
    string path = Path.Combine(folder, file);
    if (!File.Exists(path)) return Results.NotFound();
    ctx.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
    return Results.File(new PatchFileStream(path, bandwidth), "application/octet-stream", enableRangeProcessing: true);
}

static IResult Serve(string path) => File.Exists(path)
    ? Results.File(path, "application/octet-stream", enableRangeProcessing: true)
    : Results.NotFound();
