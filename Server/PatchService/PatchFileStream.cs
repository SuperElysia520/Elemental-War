using System.Threading.RateLimiting;

// A single budget for all payload downloads leaves bandwidth for the game server.
// Keep the stream seekable so ASP.NET Core can serve byte ranges for resuming downloads.
internal sealed class PatchFileStream(string path, TokenBucketRateLimiter bandwidth)
    : FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous)
{
    internal const int BlockSize = 16 * 1024;

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (Position == Length || buffer.IsEmpty) return 0;
        using var lease = await bandwidth.AcquireAsync(1, cancellationToken);
        if (!lease.IsAcquired) throw new IOException("Patch download queue is full.");
        return await base.ReadAsync(buffer[..Math.Min(BlockSize, buffer.Length)], cancellationToken);
    }
}
