using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
namespace Meridian.Core;

// One engine per running job. Parts are append-only; disk lengths are recovery checkpoints.
public sealed class DownloadEngine : IDisposable
{
    private readonly HttpClient http;
    public static RateLimiter SharedLimit { get; } = new(0);
    private static readonly SocketsHttpHandler Pool = new()
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.None,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(20),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        MaxConnectionsPerServer = 16
    };
    public DownloadEngine(HttpMessageHandler? handler = null, string proxy = "", bool useWindowsLogin = false)
    {
        if (proxy.Length > 0)
        {
            var endpoint = DownloadRules.ValidateUrl(proxy);
            if (endpoint.AbsolutePath != "/" || endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0 || (useWindowsLogin && endpoint.Scheme != "https"))
                throw new ArgumentException("Invalid proxy endpoint");
            handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                ConnectTimeout = TimeSpan.FromSeconds(20),
                MaxConnectionsPerServer = 16,
                Proxy = new WebProxy(endpoint) { UseDefaultCredentials = useWindowsLogin }
            };
        }
        http = new(handler ?? Pool, handler != null) { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Meridian/0.3");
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
    private async Task<HttpResponseMessage> Probe(Uri uri, CancellationToken ct)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                var r = await Send(uri, 0, 0, null, ct).ConfigureAwait(false);
                if (attempt >= 3 || !Transient(r.StatusCode)) return r;
                var wait = Delay(r, attempt);
                r.Dispose();
                await Task.Delay(wait, ct).ConfigureAwait(false);
            }
            catch (Exception e) when (attempt < 3 && !ct.IsCancellationRequested &&
                e is HttpRequestException or OperationCanceledException)
            { await Task.Delay(1000 << attempt, ct).ConfigureAwait(false); }
        }
    }
    private static bool Transient(HttpStatusCode status) => (int)status is 408 or 429 or 500 or 502 or 503 or 504;
    private static TimeSpan Delay(HttpResponseMessage response, int attempt)
    {
        var retry = response.Headers.RetryAfter;
        var delay = retry?.Delta ?? (retry?.Date - DateTimeOffset.UtcNow) ?? TimeSpan.Zero;
        return delay.TotalSeconds > (1 << attempt) ? delay : TimeSpan.FromSeconds(1 << attempt);
    }
    public async Task RunAsync(DownloadJob job, string cacheRoot, Action checkpoint,
        IProgress<TransferProgress>? progress, CancellationToken ct)
    {
        var uri = DownloadRules.ValidateUrl(job.Url);
        var dir = Path.Combine(cacheRoot, job.Id.ToString("N"));
        Directory.CreateDirectory(dir);
        if (File.Exists(job.Destination))
        {
            if (job.ActualHash != null && (string.IsNullOrEmpty(job.ExpectedHash) ||
                job.ExpectedHash.Equals(job.ActualHash, StringComparison.OrdinalIgnoreCase)))
            {
                await using var existing = File.OpenRead(job.Destination);
                var hash = await System.Security.Cryptography.SHA256.HashDataAsync(existing, ct).ConfigureAwait(false);
                if (Convert.ToHexString(hash) == job.ActualHash) return;
            }
            throw new IOException("Destination already exists.");
        }
        job.ActualHash = null;
        using var probe = await Probe(uri, ct).ConfigureAwait(false);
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
            job.Parts = ranged ? DownloadRules.Split(total!.Value, total >= 32L * 1024 * 1024 ? 16 : total >= 1024 * 1024 ? job.Segments : 1) : [new(0, total.HasValue ? total - 1 : null)];
        }
        job.Total = total; job.ETag = tag; job.Ranged = ranged;
        checkpoint(); // Persist layout and validator BEFORE any part bytes are written.
        probe.Dispose();
        var lengths = job.Parts.Select((p, i) => File.Exists(PartPath(dir, i)) ? new FileInfo(PartPath(dir, i)).Length : 0).ToArray();
        if (total is long size && !job.Destination.StartsWith(@"\\") && !dir.StartsWith(@"\\"))
        {
            var dest = Path.GetPathRoot(job.Destination)!;
            var cache = Path.GetPathRoot(dir)!;
            var need = Math.Max(0, size - lengths.Sum());
            var same = StringComparer.OrdinalIgnoreCase.Equals(dest, cache);
            if (new DriveInfo(dest).AvailableFreeSpace - size < (same ? need : 0)
                || (!same && new DriveInfo(cache).AvailableFreeSpace < need))
                throw new InsufficientSpaceException();
        }
        var limiter = new RateLimiter(job.LimitBytesPerSecond);
        using var siblings = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var workers = Math.Clamp(job.Segments, 1, 16);
        int nextPart = -1;
        var tasks = Enumerable.Range(0, Math.Min(workers, job.Parts.Count)).Select(async worker =>
        {
            try
            {
                while (worker < Volatile.Read(ref workers))
                {
                    int i = Interlocked.Increment(ref nextPart);
                    if (i >= job.Parts.Count) break;
                    await DownloadPart(job.Parts[i], i, siblings.Token).ConfigureAwait(false);
                }
            }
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
            await using (var stream = File.OpenRead(assembling))
            {
                job.ActualHash = Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));
                if (job.ExpectedHash is { Length: > 0 } hash && !hash.Equals(job.ActualHash, StringComparison.OrdinalIgnoreCase))
                {
                    job.Ranged = false; // Retry must fetch clean bytes.
                    throw new ChecksumException();
                }
            }
            // Preserve Windows internet-zone handling; never execute downloaded files.
            if (OperatingSystem.IsWindows()) await File.WriteAllTextAsync(assembling + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n", ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            checkpoint(); // A retry can reconcile a crash between rename and the final database update.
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
                    if (attempt < 3 && Transient(response.StatusCode))
                    {
                        Interlocked.Exchange(ref workers, 1);
                        var delay = Delay(response, attempt);
                        response.Dispose();
                        await Task.Delay(delay, token).ConfigureAwait(false);
                        continue;
                    }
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
                    var budget = limiter.ChunkSize(SharedLimit.ChunkSize(65536));
                    var buffer = new byte[budget];
                    while (true)
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                        timeout.CancelAfter(TimeSpan.FromSeconds(30));
                        int n = await input.ReadAsync(buffer, timeout.Token).ConfigureAwait(false);
                        if (n == 0) break;
                        if (expected.HasValue && have + n > expected) throw new InvalidDataException("Server sent too many bytes.");
                        await SharedLimit.WaitAsync(n, token).ConfigureAwait(false);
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
                catch (Exception ex) when (attempt < 3 && !token.IsCancellationRequested && ex is not InvalidDataException && ex is IOException or HttpRequestException { StatusCode: null } or OperationCanceledException)
                { await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt)), token).ConfigureAwait(false); }
            }
        }
    }
    private static string PartPath(string dir, int index) => Path.Combine(dir, $"{index}.part");
    public void Dispose() => http.Dispose();
    public sealed class RateLimiter(long initial)
    {
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly object gate = new();
        private double next;
        private long bytesPerSecond = initial;
        public void Set(long value) { lock (gate) { if (value != bytesPerSecond) { bytesPerSecond = value; next = 0; } } }
        public int ChunkSize(int max)
        {
            lock (gate) return bytesPerSecond > 0 ? (int)Math.Clamp(bytesPerSecond / 8, 128, max) : max;
        }
        public Task WaitAsync(int count, CancellationToken ct)
        {

            double until;
            lock (gate)
            {
                if (bytesPerSecond <= 0) return Task.CompletedTask;
                next = Math.Max(next, clock.Elapsed.TotalSeconds) + (double)count / bytesPerSecond; until = next - clock.Elapsed.TotalSeconds;
            }
            return Task.Delay(TimeSpan.FromSeconds(until), ct);
        }
    }
}

public sealed class ChecksumException : IOException;
public sealed class InsufficientSpaceException : IOException;
