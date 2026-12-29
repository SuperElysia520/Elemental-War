using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Features;

// The public download service stays read-only unless the operator installs the test publisher's public key.
internal sealed class TestPublisher
{
    private const int MaxIndex = 1024 * 1024;
    private const long MaxUpload = 1024L * 1024 * 1024;
    private readonly string _root;
    private readonly string _store;
    private readonly string _allowed;
    private readonly byte[] _publicKey;
    private readonly SemaphoreSlim _writer = new(1);

    internal TestPublisher(string root, string keyFile)
    {
        _root = Path.Combine(root, "test");
        _store = Path.Combine(root, ".published-test");
        var config = File.ReadAllLines(keyFile);
        if (config.Length != 2 || !Guid.TryParseExact(config[0], "N", out _))
            throw new InvalidDataException("Invalid test publisher configuration.");
        _allowed = config[0];
        _publicKey = Convert.FromBase64String(config[1]);
        using var key = OpenKey();
        Directory.CreateDirectory(_store);
    }

    private RSA OpenKey()
    {
        var key = RSA.Create();
        key.ImportSubjectPublicKeyInfo(_publicKey, out _);
        if (key.KeySize < 2048) throw new InvalidDataException("Invalid publisher key.");
        return key;
    }

    internal string CurrentFolder(string id)
    {
        var managed = Path.Combine(_store, id);
        return File.Exists(Path.Combine(managed, "current")) ? managed : Path.Combine(_root, id);
    }

    internal string VersionFolder(string id, int release)
    {
        var managed = Path.Combine(_store, id, release.ToString());
        return Directory.Exists(managed) ? managed : Path.Combine(_root, id, release.ToString());
    }

    // Authorization is separate from the downloadable content signature. Bind to the current version and exact request.
    internal async Task<IResult> Receive(HttpContext context, string id)
    {
        var req = context.Request;
        if (!Regex.IsMatch(id, "^[a-f0-9]{32}\\z") || id != _allowed && Directory.Exists(Path.Combine(_root, id)))
            return Results.NotFound();
        if (req.ContentLength is not long length || length is <= 0 or > MaxUpload ||
            !int.TryParse(req.Headers["X-Fps-Previous"], out int previous) || previous < 0 ||
            !int.TryParse(req.Headers["X-Fps-Index-Size"], out int size) || size is <= 0 or > MaxIndex ||
            !long.TryParse(req.Headers["X-Fps-Time"], out long timestamp))
            return Results.BadRequest();
        var digest = req.Headers["X-Fps-Digest"].ToString();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (timestamp < now - 300 || timestamp > now + 300 || !Regex.IsMatch(digest, "^[A-F0-9]{64}\\z"))
            return Results.Unauthorized();
        using var rsa = OpenKey();
        var proof = new byte[rsa.KeySize / 8];
        var statement = FormattableString.Invariant($"fps-test-push-v1\n{id}\n{previous}\n{size}\n{digest}\n{length}\n{timestamp}");
        if (!Convert.TryFromBase64String(req.Headers["X-Fps-Proof"].ToString(), proof, out int bytes) ||
            bytes != proof.Length || !rsa.VerifyData(Encoding.ASCII.GetBytes(statement), proof,
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            return Results.Unauthorized();
        if (!_writer.Wait(0)) return Results.Conflict();

        try
        {
            var marker = Path.Combine(CurrentFolder(id), "current");
            int current = File.Exists(marker) ? int.Parse(File.ReadAllText(marker)) : 0;
            if (previous != current) return Results.Conflict();
            var limit = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (limit != null) limit.MaxRequestBodySize = length;
            var json = new byte[size];
            var sig = new byte[proof.Length];
            await req.Body.ReadExactlyAsync(json, context.RequestAborted);
            await req.Body.ReadExactlyAsync(sig, context.RequestAborted);
            if (Convert.ToHexString(SHA256.HashData(json)) != digest ||
                !rsa.VerifyData(json, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                return Results.BadRequest();
            var manifest = ReadManifest(json, id, rsa);
            if (manifest.Release <= previous) return Results.Conflict();
            var source = VersionFolder(id, previous);
            var files = manifest.Files;
            long required = files.Sum(file => file.Size);
            var drive = new DriveInfo(Path.GetPathRoot(_store)!);
            if (drive.AvailableFreeSpace < required + 2L * 1024 * 1024 * 1024)
                return Results.StatusCode(StatusCodes.Status507InsufficientStorage);

            var folder = Path.Combine(_store, id);
            var dest = Path.Combine(folder, manifest.Release.ToString());
            var stage = Path.Combine(folder, ".stage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                // The wire format is index, detached signature, then changed files in signed manifest order.
                var buffer = new byte[65536];
                long received = json.Length + sig.Length;
                foreach (var file in files)
                {
                    string old = Path.Combine(source, file.Name);
                    string target = Path.Combine(stage, file.Name);
                    if (previous > 0 && File.Exists(old) && await Matches(old, file, context.RequestAborted))
                        File.Copy(old, target);
                    else
                    {
                        received += file.Size;
                        if (received > length) return Results.BadRequest();
                        await WriteFile(req.Body, target, file.Size, buffer, context.RequestAborted);
                    }
                    if (!await Matches(target, file, context.RequestAborted)) return Results.BadRequest();
                }
                if (received != length) return Results.BadRequest();
                File.WriteAllBytes(Path.Combine(stage, "version.json"), json);
                File.WriteAllBytes(Path.Combine(stage, "version.sig"), sig);
                if (!Directory.Exists(dest)) Directory.Move(stage, dest);
                else
                {
                    // Recovery if the process stopped between committing the complete directory and switching current.
                    if (!File.ReadAllBytes(Path.Combine(dest, "version.json")).SequenceEqual(json) ||
                        !File.ReadAllBytes(Path.Combine(dest, "version.sig")).SequenceEqual(sig)) return Results.Conflict();
                    foreach (var file in files)
                        if (!await Matches(Path.Combine(dest, file.Name), file, context.RequestAborted)) return Results.Conflict();
                }
                var next = Path.Combine(folder, "current.new");
                File.WriteAllText(next, manifest.Release.ToString());
                File.Move(next, Path.Combine(folder, "current"), true);
                context.RequestServices.GetRequiredService<ILogger<TestPublisher>>().LogInformation(
                    "Test release {Base} {Old} -> {New} {Digest}", id, previous, manifest.Release, digest);
                return Results.Text(digest);
            }
            finally
            {
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or EndOfStreamException or FormatException)
        {
            context.RequestServices.GetRequiredService<ILogger<TestPublisher>>().LogWarning(ex, "Rejected test upload");
            return Results.BadRequest();
        }
        finally { _writer.Release(); }
    }

    private sealed record Entry(string Name, long Size, byte[] Hash);

    private static (int Release, List<Entry> Files) ReadManifest(byte[] index, string id, RSA rsa)
    {
        using var document = JsonDocument.Parse(index);
        var root = document.RootElement;
        var release = root.GetProperty("release").GetInt32();
        var entries = root.GetProperty("files");
        if (root.GetProperty("baseId").GetString() != id || release < 1 ||
            root.GetProperty("resourceVersion").GetInt32() < 1 || root.GetProperty("codeVersion").GetInt32() < 1 ||
            entries.GetArrayLength() is < 2 or > 4096) throw new InvalidDataException("Invalid release.");
        var signed = root.GetProperty("policy");
        var payload = Encoding.UTF8.GetBytes(signed.GetProperty("json").GetString()!);
        var signature = signed.GetProperty("signature").GetBytesFromBase64();
        using var policy = JsonDocument.Parse(payload);
        if (!rsa.VerifyData(payload, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1) ||
            policy.RootElement.GetProperty("baseId").GetString() != id ||
            policy.RootElement.GetProperty("release").GetInt32() != release)
            throw new InvalidDataException("Policy mismatch.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "version.json", "version.sig" };
        var files = new List<Entry>();
        foreach (var item in entries.EnumerateArray())
        {
            var name = item.GetProperty("name").GetString() ?? "";
            var size = item.GetProperty("size").GetInt64();
            var hash = item.GetProperty("sha256").GetBytesFromBase64();
            if (name.Length > 180 || !names.Add(name) || size is < 0 or > MaxUpload || hash.Length != 32 ||
                name != "LoginBackground.mp4" && !Regex.IsMatch(name, @"^[a-zA-Z0-9_-][a-zA-Z0-9_.-]*\.(bundle|bytes|json|version|hash)\z"))
                throw new InvalidDataException("Invalid file entry.");
            files.Add(new Entry(name, size, hash));
        }
        if (!names.Contains("FPS.HotUpdate.dll.bytes")) throw new InvalidDataException("Missing hot assembly.");
        return (release, files);
    }

    private static async Task<bool> Matches(string path, Entry file, CancellationToken token)
    {
        using var input = File.OpenRead(path);
        return input.Length == file.Size && (await SHA256.HashDataAsync(input, token)).SequenceEqual(file.Hash);
    }

    private static async Task WriteFile(Stream input, string path, long remaining, byte[] buffer, CancellationToken token)
    {
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, buffer.Length, true);
        while (remaining > 0)
        {
            int count = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), token);
            if (count == 0) throw new EndOfStreamException();
            await output.WriteAsync(buffer.AsMemory(0, count), token);
            remaining -= count;
        }
    }
}
