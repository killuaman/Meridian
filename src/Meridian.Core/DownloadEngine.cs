using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
namespace Meridian.Core;

// One engine per running job. Parts are append-only; disk lengths are recovery checkpoints.
public sealed class DownloadEngine : IDisposable
{
    private readonly HttpClient http;
    public DownloadEngine(HttpMessageHandler? handler = null)
    {
        http = new(handler ?? new SocketsHttpHandler {
            AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.None,
            UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(20), MaxConnectionsPerServer = 16
        }) { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Meridian/0.1");
        http.DefaultRequestHeaders.AcceptEncoding.ParseAdd("identity");
    }
    private async Task<HttpResponseMessage> Send(Uri uri, long? from, long? to, string? tag, CancellationToken ct)
    {
        for (int hop = 0; hop <= 10; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            if (from.HasValue) request.Headers.Range = new RangeHeaderValue(from, to);
            if (tag != null) request.Headers.IfRange = new RangeConditionHeaderValue(EntityTagHeaderValue.Parse(tag));
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                var location = response.Headers.Location;
                response.Dispose();
                if (location == null) throw new IOException("Redirect has no location.");
                var next = DownloadRules.ValidateUrl(new Uri(uri, location).AbsoluteUri);
                if (uri.Scheme == "https" && next.Scheme != "https") throw new IOException("Insecure redirect blocked.");
                uri = next;
                continue;
            }
            return response;
        }
        throw new IOException("Too many redirects.");
    }
    public async Task RunAsync(DownloadJob job, string cacheRoot, Action checkpoint,
        IProgress<TransferProgress>? progress, CancellationToken ct)
    {
        var uri = DownloadRules.ValidateUrl(job.Url);
        var dir = Path.Combine(cacheRoot, job.Id.ToString("N"));
        Directory.CreateDirectory(dir);
        using var probe = await Send(uri, 0, 0, null, ct).ConfigureAwait(false);
        // Empty files can answer the range probe with 416 and Content-Range: bytes */0.
        var empty = probe.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && probe.Content.Headers.ContentRange?.Length == 0;
        if (!empty) probe.EnsureSuccessStatusCode();
        var range = probe.Content.Headers.ContentRange;
        var total = empty ? 0 : probe.StatusCode == HttpStatusCode.PartialContent ? range?.Length : probe.Content.Headers.ContentLength;
        var tag = probe.Headers.ETag is { IsWeak: false } etag ? etag.ToString() : null;
        var ranged = probe.StatusCode == HttpStatusCode.PartialContent && range?.From == 0 && range.To == 0 && total > 0 && tag != null;
        if (probe.Content.Headers.ContentEncoding.Any(x => x != "identity")) throw new IOException("Encoded responses are not supported.");
        if (!ranged || job.ETag != tag || job.Total != total || !job.Ranged || job.Parts.Count == 0)
        {
            foreach (var f in Directory.GetFiles(dir, "*.part")) File.Delete(f);
            job.Parts = ranged ? DownloadRules.Split(total!.Value, total >= 1024 * 1024 ? job.Segments : 1) : [new(0, total.HasValue ? total - 1 : null)];
        }
        job.Total = total; job.ETag = tag; job.Ranged = ranged;
        checkpoint(); // Persist layout and validator BEFORE any part bytes are written.
        probe.Dispose();
        var lengths = job.Parts.Select((p,i) => File.Exists(PartPath(dir,i)) ? new FileInfo(PartPath(dir,i)).Length : 0).ToArray();
        var limiter = new RateLimiter(job.LimitBytesPerSecond);
        using var siblings = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var tasks = job.Parts.Select(async (part, i) =>
        {
            try { await DownloadPart(part, i, siblings.Token).ConfigureAwait(false); }
            catch { siblings.Cancel(); throw; }
        }).ToArray();
        await Task.WhenAll(tasks).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        var parent = Path.GetDirectoryName(job.Destination)!;
        Directory.CreateDirectory(parent);
        var assembling = job.Destination + "." + job.Id.ToString("N") + ".assembling";
        try
        {
            await using (var output = new FileStream(assembling, FileMode.Create, FileAccess.Write, FileShare.None, 65536, true))
            {
                for (int i = 0; i < job.Parts.Count; i++)
                {
                    await using var input = File.OpenRead(PartPath(dir, i));
                    await input.CopyToAsync(output, ct).ConfigureAwait(false);
                }
                await output.FlushAsync(ct).ConfigureAwait(false);
                output.Flush(true);
                if (total.HasValue && output.Length != total) throw new IOException("Final length mismatch.");
            }
            // Preserve Windows internet-zone handling; never execute downloaded files.
            if (OperatingSystem.IsWindows()) await File.WriteAllTextAsync(assembling + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n", ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            File.Move(assembling, job.Destination, false);
        }
        finally { if (File.Exists(assembling)) File.Delete(assembling); }
        // The destination is already committed: cache cleanup must not turn success into failure.
        try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return;

        async Task DownloadPart(Part part, int index, CancellationToken token)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    var path = PartPath(dir, index);
                    long have = job.Ranged && File.Exists(path) ? new FileInfo(path).Length : 0;
                    var expected = part.End.HasValue ? part.End.Value - part.Start + 1 : (long?)null;
                    if (have > expected) { File.Delete(path); have = 0; }
                    Interlocked.Exchange(ref lengths[index], have);
                    if (expected == have && File.Exists(path)) return;
                    if (expected == 0) { await File.WriteAllBytesAsync(path, [], token); return; }
                    using var response = await Send(uri, job.Ranged ? part.Start + have : null, job.Ranged ? part.End : null, job.Ranged ? tag : null, token).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();
                    if (response.Content.Headers.ContentEncoding.Any(x => x != "identity")) throw new InvalidDataException("Encoded response rejected.");
                    if (job.Ranged)
                    {
                        var cr = response.Content.Headers.ContentRange;
                        if (response.StatusCode != HttpStatusCode.PartialContent || cr?.Unit != "bytes" || cr.From != part.Start + have || cr.To != part.End || cr.Length != total || response.Headers.ETag?.ToString() != tag)
                            throw new InvalidDataException("Server changed the file or rejected the range. Retry to re-probe safely.");
                    }
                    else if (response.StatusCode != HttpStatusCode.OK) throw new InvalidDataException("Expected a complete response.");
                    await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                    await using var output = new FileStream(path, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 65536, true);
                    var buffer = new byte[65536];
                    while (true)
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                        timeout.CancelAfter(TimeSpan.FromSeconds(30));
                        int n = await input.ReadAsync(buffer, timeout.Token).ConfigureAwait(false);
                        if (n == 0) break;
                        if (expected.HasValue && have + n > expected) throw new InvalidDataException("Server sent too many bytes.");
                        await limiter.WaitAsync(n, token).ConfigureAwait(false);
                        await output.WriteAsync(buffer.AsMemory(0, n), token).ConfigureAwait(false);
                        have += n; Interlocked.Exchange(ref lengths[index], have);
                        progress?.Report(new(lengths.Sum(x => x), total));
                    }
                    await output.FlushAsync(token).ConfigureAwait(false);
                    output.Flush(true);
                    if (expected.HasValue && have != expected) throw new IOException("Connection ended before the file was complete.");
                    return;
                }
                catch (Exception ex) when (attempt < 3 && !token.IsCancellationRequested && ex is not InvalidDataException && ex is IOException or HttpRequestException or OperationCanceledException)
                { await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), token).ConfigureAwait(false); }
            }
        }
    }
    private static string PartPath(string dir, int index) => Path.Combine(dir, $"{index}.part");
    public void Dispose() => http.Dispose();
    private sealed class RateLimiter(long bytesPerSecond)
    {
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly object gate = new();
        private double next;
        public Task WaitAsync(int count, CancellationToken ct)
        {
            if (bytesPerSecond <= 0) return Task.CompletedTask;
            double until;
            lock (gate) { next = Math.Max(next, clock.Elapsed.TotalSeconds) + (double)count / bytesPerSecond; until = next - clock.Elapsed.TotalSeconds; }
            return Task.Delay(TimeSpan.FromSeconds(until), ct);
        }
    }
}
