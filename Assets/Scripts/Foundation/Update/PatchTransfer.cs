using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace FPS.Update
{
    /// <summary>单个发布版本顺序下载。临时文件仅在签名清单中的长度和摘要都匹配后转正。</summary>
    internal sealed class PatchTransfer
    {
        private const int STALL_SECONDS = 20;
        private const int MAX_ATTEMPTS = 3;
        private readonly HttpClient _client;
        private long _total;
        private readonly Action<float, string> _progress;
        private readonly byte[] _buffer = new byte[65536];
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _completed;
        private long _transferred;
        private long _lastReport;
        internal long Transferred => _transferred;

        internal PatchTransfer(HttpClient client, long total, Action<float, string> progress)
        {
            _client = client;
            _total = total;
            _progress = progress;
        }

        internal async Task DownloadAsync(string url, PatchFile file, string destination, long expected, CancellationToken token)
        {
            string partial = destination + ".part";
            long start = _transferred;
            long initialTotal = _total;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (!file.Matches(partial)) await ReceiveAsync(url, file, partial, token);
                    if (!file.Matches(partial))
                    {
                        File.Delete(partial);
                        throw new InvalidDataException("下载文件校验失败 " + file.Name);
                    }
                    if (File.Exists(destination)) File.Delete(destination);
                    File.Move(partial, destination);
                    _completed += _transferred - start;
                    _total = initialTotal + _transferred - start - expected;
                    Report(0, true);
                    return;
                }
                catch (Exception error) when (attempt < MAX_ATTEMPTS && !token.IsCancellationRequested &&
                    (error is HttpRequestException || error is IOException || error is OperationCanceledException))
                {
                    await Task.Delay(300 * attempt, token);
                }
            }
        }

        private async Task ReceiveAsync(string url, PatchFile file, string path, CancellationToken token)
        {
            var info = new FileInfo(path);
            long offset = info.Exists && info.Length < file.Size ? info.Length : 0;
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && offset > 0)
            {
                File.Delete(path);
                throw new IOException("无法续传，将重新下载");
            }
            response.EnsureSuccessStatusCode();
            if (response.StatusCode == HttpStatusCode.PartialContent)
            {
                var range = response.Content.Headers.ContentRange;
                if (range?.From != offset || range.Length != file.Size || range.To != file.Size - 1)
                    throw new InvalidDataException("无效的续传区间");
            }
            else offset = 0; // 服务器不支持 Range，使用完整响应覆盖旧片段。
            using var input = await response.Content.ReadAsStreamAsync();
            using var output = new FileStream(path, offset > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write);
            using var stall = CancellationTokenSource.CreateLinkedTokenSource(token);
            using var abort = stall.Token.Register(input.Dispose);
            while (true)
            {
                stall.CancelAfter(TimeSpan.FromSeconds(STALL_SECONDS));
                int length;
                try { length = await input.ReadAsync(_buffer, 0, _buffer.Length, stall.Token); }
                catch (ObjectDisposedException error) when (stall.IsCancellationRequested)
                {
                    throw new IOException("下载停滞 " + file.Name, error);
                }
                if (length == 0) break;
                offset += length;
                if (offset > file.Size) throw new InvalidDataException("文件超过清单大小 " + file.Name);
                output.Write(_buffer, 0, length);
                _transferred += length;
                Report(_transferred - _completed, false);
            }
            if (offset != file.Size) throw new IOException("文件下载中断 " + file.Name);
        }

        private void Report(long current, bool force)
        {
            long elapsed = _clock.ElapsedMilliseconds;
            if (!force && elapsed - _lastReport < 200) return;
            _lastReport = elapsed;
            long bytes = _completed + current;
            _total = Math.Max(_total, bytes);
            float speed = _transferred / 1024f * 1000 / Math.Max(1, elapsed);
            int remaining = speed <= 0 ? 0 : (int)Math.Ceiling((_total - bytes) / 1024d / speed);
            _progress(0.1f + 0.65f * bytes / Math.Max(1L, _total),
                $"{bytes / 1048576f:F2}/{_total / 1048576f:F2} MB  {speed:F0} KB/s  预计 {remaining} 秒");
        }
    }
}
