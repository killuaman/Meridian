using System.Net;
using System.Net.Http.Headers;
using System.Buffers.Binary;
using Meridian.Core;
using Meridian.Protocol;

var tests = new (string, Func<Task>)[] {
    ("ZIP extraction and traversal defense", Archives),
    ("segment coverage", TestRanges), ("URL and filename safety", TestNames),
    ("segmented transfer byte integrity", () => Transfer("range")),
    ("single stream when ranges ignored", () => Transfer("plain")),
    ("single stream without strong validator", () => Transfer("weak")),
    ("unknown length", () => Transfer("unknown")), ("empty file", () => Transfer("empty")),
    ("pause and resume keeps verified parts", Resume),
    ("changed validator discards old parts", Changed),
    ("invalid content range never commits", InvalidRange),
    ("redirect follows safely", () => Transfer("redirect")),
    ("HTTPS downgrade blocked", Downgrade),
    ("destination is never overwritten", Collision),
    ("transient failure retries", () => Transfer("retry")),
    ("interrupted body retries from partial bytes", () => Transfer("interrupt")),
    ("aggregate speed limiter", Limit),
    ("reconcile rename after crash", Recover),
    ("large range boundaries", LargeRanges),
    ("large dynamic part allocation", LargeTransfer),
    ("shared aggregate cap", SharedBudget),
    ("429 probe honors retry-after", Throttle),
    ("forbidden link fails promptly", Forbidden),
    ("hash verified before commit", () => Integrity(false)),
    ("checksum mismatch blocks rename", () => Integrity(true)),
    ("parallel downloads", () => Task.WhenAll(Transfer("plain"), Transfer("range"))),
    ("native protocol framing and size limits", Protocol)
};
int failed = 0;
foreach (var (name, test) in tests)
{
    try { await test(); Console.WriteLine($"PASS {name}"); }
    catch (Exception e) { failed++; Console.WriteLine($"FAIL {name}: {e}"); }
}
if (Environment.GetEnvironmentVariable("MERIDIAN_TEST_URL") is { } realUrl)
{
    try { await RealHttp(realUrl); Console.WriteLine("PASS real HTTP range transfer"); }
    catch (Exception e) { failed++; Console.WriteLine($"FAIL real HTTP: {e}"); }
}
Console.WriteLine($"{tests.Length} standard tests; {failed} failures.");
return failed == 0 ? 0 : 1;

static Task Archives()
{
    using var f = new Fixture("range");
    foreach (var name in new[] { "../outside", "a/../../escape", "C:/file", "x:ads", "CON.txt", "dir/good.txt" })
    {
        var path = Path.Combine(f.Root, Guid.NewGuid() + ".zip");
        using (var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create))
        {
            using var output = zip.CreateEntry(name).Open();
            output.WriteByte(42);
        }
        try { SafeZip.Extract(path, default); }
        catch (InvalidDataException) when (name != "dir/good.txt") { continue; }
        Check(name == "dir/good.txt" && File.ReadAllBytes(path + ".extracted/dir/good.txt").Single() == 42, "archive validation");
    }
    return Task.CompletedTask;
}
static Task TestRanges()
{
    for (long total = 1; total < 100; total++) for (int n = 1; n <= 16; n++)
    {
        var parts = DownloadRules.Split(total, n); long at = 0;
        foreach (var p in parts) { Check(p.Start == at && p.End >= p.Start, "gap or overlap"); at = p.End!.Value + 1; }
        Check(at == total, "incomplete coverage");
    }
    return Task.CompletedTask;
}
static Task TestNames()
{
    foreach (var bad in new[] { "file:///C:/x", "https://user:pass@x/a", "javascript:alert(1)" })
    {
        try { DownloadRules.ValidateUrl(bad); throw new Exception("unsafe accepted"); } catch (ArgumentException) { }
    }
    Check(!DownloadRules.FileName("https://x/a%2Fb.zip").Contains('/'), "path escape");
    Check(DownloadRules.FileName("https://x/CON.txt") == "_CON.txt", "reserved name"); return Task.CompletedTask;
}
static async Task Transfer(string mode)
{
    using var fixture = new Fixture(mode);
    using var engine = new DownloadEngine(fixture.Handler);
    await engine.RunAsync(fixture.Job, fixture.Root, () => { }, null, CancellationToken.None);
    Check(File.ReadAllBytes(fixture.Job.Destination).SequenceEqual(mode == "empty" ? [] : fixture.Handler.Data), "bytes differ");
    Check(mode is "range" or "redirect" or "retry" or "interrupt" ? fixture.Job.Parts.Count == 4 : fixture.Job.Parts.Count == 1, "wrong segment strategy");
}
static async Task SharedBudget()
{
    var rate = new DownloadEngine.RateLimiter(8192);
    var clock = System.Diagnostics.Stopwatch.StartNew();
    await Task.WhenAll(rate.WaitAsync(4096, default), rate.WaitAsync(4096, default));
    Check(clock.ElapsedMilliseconds >= 940, "shared rate budget exceeded");
}
static async Task LargeTransfer()
{
    using var f = new Fixture("range"); using var engine = new DownloadEngine(f.Handler);
    f.Handler.Data = new byte[33554433];
    new Random(72).NextBytes(f.Handler.Data);
    await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None);
    Check(f.Job.Parts.Count == 16 && File.ReadAllBytes(f.Job.Destination).SequenceEqual(f.Handler.Data), "large transfer mismatch");
}
static Task LargeRanges()
{
    var parts = DownloadRules.Split(long.MaxValue, 16);
    Check(parts.Last().End == long.MaxValue - 1 && parts.All(x => x.End >= x.Start), "overflow");
    return Task.CompletedTask;
}
static async Task Recover()
{
    using var f = new Fixture("range"); using var engine = new DownloadEngine(f.Handler);
    string? persisted = null;
    await engine.RunAsync(f.Job, f.Root, () => persisted = f.Job.ActualHash, null, CancellationToken.None);
    var before = f.Handler.BytesServed;
    f.Job.ActualHash = persisted;
    await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None);
    Check(before == f.Handler.BytesServed, "repeated network transfer");
    File.WriteAllText(f.Job.Destination, "changed");
    try { await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None); }
    catch (IOException) { Check(File.ReadAllText(f.Job.Destination) == "changed", "overwrite"); return; }
    throw new Exception("corrupt output accepted");
}
static async Task Throttle()
{
    using var f = new Fixture("busy"); using var engine = new DownloadEngine(f.Handler);
    var clock = System.Diagnostics.Stopwatch.StartNew();
    await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None);
    Check(clock.ElapsedMilliseconds >= 1900 && File.ReadAllBytes(f.Job.Destination).SequenceEqual(f.Handler.Data), "retry timing or bytes");
}
static async Task Forbidden()
{
    using var f = new Fixture("expired"); using var engine = new DownloadEngine(f.Handler);
    try { await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None); }
    catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.Forbidden)
    { Check(f.Handler.Denials == 1, "authorization failure retried"); return; }
    throw new Exception("expired URL accepted");
}
static async Task Integrity(bool mismatch)
{
    using var f = new Fixture("range");
    using var engine = new DownloadEngine(f.Handler);
    f.Job.ExpectedHash = mismatch ? new string('0', 64) : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f.Handler.Data));
    try { await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None); }
    catch (ChecksumException) when (mismatch) { Check(!File.Exists(f.Job.Destination), "bad file committed"); return; }
    Check(!mismatch && f.Job.ActualHash == f.Job.ExpectedHash, "hash verification");
}
static async Task Resume()
{
    using var f = new Fixture("range"); using var engine = new DownloadEngine(f.Handler);
    using var stop = new CancellationTokenSource();
    try { await engine.RunAsync(f.Job, f.Root, () => { }, new ImmediateProgress(p => { if (p.Received > 100000) stop.Cancel(); }), stop.Token); } catch (OperationCanceledException) { }
    var before = Directory.GetFiles(Path.Combine(f.Root, f.Job.Id.ToString("N")), "*.part").Sum(p => new FileInfo(p).Length);
    Check(before > 0 && before < f.Handler.Data.Length, "no partial checkpoint");
    var sentBefore = f.Handler.BytesServed;
    await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None);
    Check(File.ReadAllBytes(f.Job.Destination).SequenceEqual(f.Handler.Data), "resume bytes differ");
    Check(f.Handler.Requests.Any(x => x.From > 0 && x.From % 524288 != 0), "no resumed offset");
}
static async Task Changed()
{
    using var f = new Fixture("range"); using var engine = new DownloadEngine(f.Handler);
    using var stop = new CancellationTokenSource();
    try { await engine.RunAsync(f.Job, f.Root, () => { }, new ImmediateProgress(_ => stop.Cancel()), stop.Token); } catch (OperationCanceledException) { }
    f.Handler.Tag = "\"v2\""; f.Handler.Data = Enumerable.Repeat((byte)77, f.Handler.Data.Length).ToArray();
    await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None);
    Check(File.ReadAllBytes(f.Job.Destination).SequenceEqual(f.Handler.Data), "mixed versions");
}
static async Task InvalidRange()
{
    using var f = new Fixture("bad-range"); using var engine = new DownloadEngine(f.Handler);
    try { await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None); throw new Exception("bad range accepted"); } catch (InvalidDataException) { }
    Check(!File.Exists(f.Job.Destination), "committed corrupt file");
}
static async Task Downgrade()
{
    using var f = new Fixture("downgrade"); using var engine = new DownloadEngine(f.Handler);
    try { await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None); throw new Exception("downgrade accepted"); } catch (IOException) { }
}
static async Task Collision()
{
    using var f = new Fixture("range"); File.WriteAllText(f.Job.Destination, "original"); using var engine = new DownloadEngine(f.Handler);
    try { await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None); throw new Exception("overwrite accepted"); } catch (IOException) { }
    Check(File.ReadAllText(f.Job.Destination) == "original", "overwritten");
}
static async Task Limit()
{
    using var f = new Fixture("range"); f.Job.LimitBytesPerSecond = 1048576;
    using var engine = new DownloadEngine(f.Handler); var watch = System.Diagnostics.Stopwatch.StartNew();
    await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None);
    Check(watch.Elapsed.TotalSeconds >= 1.9, "rate limit exceeded");
}
static async Task Protocol()
{
    using var stream = new MemoryStream(); await Wire.WriteAsync(stream, new BrowserRequest("download", "https://x/file.zip"), default); stream.Position = 0;
    var message = await Wire.ReadAsync<BrowserRequest>(stream, default); Check(message.Url == "https://x/file.zip", "roundtrip");
    var bad = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(bad, 20000);
    try { await Wire.ReadAsync<BrowserRequest>(new MemoryStream(bad), default); throw new Exception("oversized frame accepted"); } catch (InvalidDataException) { }
    try { await Wire.ReadAsync<BrowserRequest>(new MemoryStream(new byte[] { 1, 0 }), default); throw new Exception("short header accepted"); } catch (EndOfStreamException) { }
}
static async Task RealHttp(string url)
{
    using var f = new Fixture("range"); f.Job.Url = url; using var engine = new DownloadEngine();
    await engine.RunAsync(f.Job, f.Root, () => { }, null, CancellationToken.None);
    using var client = new HttpClient(); var expected = await client.GetByteArrayAsync(url);
    Check(File.ReadAllBytes(f.Job.Destination).SequenceEqual(expected), "real HTTP differs");
}
static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
sealed class ImmediateProgress(Action<TransferProgress> report) : IProgress<TransferProgress> { public void Report(TransferProgress p) => report(p); }
sealed class Fixture : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "MeridianTests", Guid.NewGuid().ToString("N"));
    public FakeServer Handler { get; }
    public DownloadJob Job { get; }
    public Fixture(string mode) { Directory.CreateDirectory(Root); Handler = new(mode); Job = new() { Url = "https://fixture.test/file.zip", Destination = Path.Combine(Root, "out.bin"), Segments = 4 }; }
    public void Dispose() { Directory.Delete(Root, true); }
}
sealed class FakeServer(string mode) : HttpMessageHandler
{
    public byte[] Data { get; set; } = Enumerable.Range(0, 2 * 1024 * 1024).Select(i => (byte)(i % 251)).ToArray();
    public string Tag { get; set; } = "\"v1\"";
    public long BytesServed;
    public System.Collections.Concurrent.ConcurrentBag<(long From, long To)> Requests { get; } = [];
    public int Denials;
    private int failures;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (mode == "downgrade" || mode == "redirect" && request.RequestUri!.Host == "fixture.test")
        {
            var redirect = new HttpResponseMessage(HttpStatusCode.Found); redirect.Headers.Location = new Uri(mode == "downgrade" ? "http://fixture.test/file.zip" : "https://cdn.test/file.zip"); return Task.FromResult(redirect);
        }
        var range = request.Headers.Range?.Ranges.SingleOrDefault();
        var probe = range?.From == 0 && range?.To == 0;
        if (mode == "expired") { Denials++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)); }
        if (mode == "busy" && probe && Interlocked.Increment(ref failures) == 1)
        {
            var busy = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            busy.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(2));
            return Task.FromResult(busy);
        }
        if (mode == "retry" && !probe && Interlocked.Increment(ref failures) == 1) throw new HttpRequestException("transient fixture");
        if (mode == "empty") { var empty = new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable) { Content = new ByteArrayContent([]) }; empty.Content.Headers.ContentRange = new ContentRangeHeaderValue(0); return Task.FromResult(empty); }
        var ranged = range != null && mode is not ("plain" or "unknown");
        var from = ranged ? range!.From!.Value : 0; var to = ranged ? range!.To!.Value : Data.Length - 1;
        Requests.Add((from, to));
        var bytes = Data.AsSpan((int)from, (int)(to - from + 1)).ToArray(); Interlocked.Add(ref BytesServed, bytes.Length);
        var response = new HttpResponseMessage(ranged ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = mode == "unknown" ? new StreamContent(new NonSeekable(bytes)) : new ByteArrayContent(bytes) };
        if (mode == "interrupt" && !probe && Interlocked.Increment(ref failures) == 1) response.Content = new StreamContent(new BrokenStream(bytes));
        if (mode != "weak") response.Headers.ETag = EntityTagHeaderValue.Parse(Tag);
        if (ranged) response.Content.Headers.ContentRange = new ContentRangeHeaderValue(mode == "bad-range" && !probe ? from + 1 : from, to, Data.Length);
        return Task.FromResult(response);
    }
}
sealed class NonSeekable(byte[] bytes) : MemoryStream(bytes) { public override bool CanSeek => false; }

sealed class BrokenStream(byte[] bytes) : MemoryStream(bytes)
{
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
    {
        if (Position >= 65536) throw new IOException("simulated broken connection");
        return base.ReadAsync(buffer[..Math.Min(buffer.Length, 65536)], ct);
    }
}
