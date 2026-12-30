using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text.Json;
using Meridian.Protocol;
// stdout belongs exclusively to the Chrome framed protocol. Never log URLs or secrets.
using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
try
{
    var config = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "native-host.json")));
    var origins = config.RootElement.GetProperty("allowed_origins").EnumerateArray().Select(x => x.GetString()).ToArray();
    if (args.Length == 0 || !origins.Contains(args[0])) throw new InvalidDataException();
    var request = await Wire.ReadAsync<BrowserRequest>(Console.OpenStandardInput(), timeout.Token);
    if (request.Type != "download" || request.Url.Length > 8192 || !Uri.TryCreate(request.Url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http") || uri.UserInfo.Length > 0) throw new InvalidDataException();
    var name = "Meridian-" + WindowsIdentity.GetCurrent().User!.Value;
    using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
    try { await pipe.ConnectAsync(500, timeout.Token); }
    catch (TimeoutException)
    {
        Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "Meridian.exe")) { UseShellExecute = false });
        await pipe.ConnectAsync(15000, timeout.Token);
    }
    await Wire.WriteAsync(pipe, request, timeout.Token);
    var reply = await Wire.ReadAsync<BrowserReply>(pipe, timeout.Token);
    await Wire.WriteAsync(Console.OpenStandardOutput(), reply, timeout.Token);
}
catch
{
    try { await Wire.WriteAsync(Console.OpenStandardOutput(), new BrowserReply(false, "unavailable"), CancellationToken.None); } catch { }
    Environment.ExitCode = 1;
}
