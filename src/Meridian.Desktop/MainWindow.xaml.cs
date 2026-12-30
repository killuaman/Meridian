using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Net.Http;
using System.Security.Principal;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Meridian.Core;
using Meridian.Protocol;
using Meridian.Storage;
namespace Meridian.Desktop;

public partial class MainWindow : Window
{
    public ObservableCollection<DownloadRow> Rows { get; } = [];
    private readonly Repository repository = new();
    private AppSettings settings;
    private readonly CancellationTokenSource lifetime = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private sealed class Session(CancellationToken token)
    {
        public readonly CancellationTokenSource Stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        public long Bytes, Last;
        public double Sample;
        public Task Work = Task.CompletedTask;
    }
    private readonly Dictionary<DownloadRow, Session> sessions = [];
    private int Slots => settings.Network == "Metered" ? 1 : settings.Parallel;
    private bool dirty = true;
    private bool closing, allowClose;
    private bool browserDialogOpen;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private static string Cache(DownloadJob job) => job.CacheRoot ?? Path.Combine(Repository.DataRoot, "Parts");
    public MainWindow()
    {
        InitializeComponent(); DataContext = this;
        settings = repository.LoadSettings(); ApplyTheme();
        foreach (var job in repository.Load()) Rows.Add(new(job));
        SetupView();
        SizeChanged += (_, _) => FitLayout();
        Loaded += (_, _) => { FitLayout(); DrawRate(); };
        timer.Tick += (_, _) => Tick(); timer.Start();
        Closing += OnClosing;
        _ = ListenAsync(lifetime.Token);
        if (SystemParameters.ClientAreaAnimation) BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
    }
    private void Tick()
    {
        foreach (var (row, session) in sessions)
        {
            var now = clock.Elapsed.TotalSeconds;
            var received = Interlocked.Read(ref session.Bytes);
            row.BytesPerSecond = Math.Max(0, received - session.Last) / Math.Max(.1, now - session.Sample);
            row.Samples.Enqueue(row.BytesPerSecond);
            if (row.Samples.Count > 120) row.Samples.Dequeue();
            row.Job.Received = received;
            session.Last = received;
            session.Sample = now;
            row.Refresh();
        }
        if (!closing && sessions.Count < Slots && (reschedule || DateTimeOffset.Now >= wake))
        {
            reschedule = false;
            wake = DateTimeOffset.MaxValue;
            foreach (var row in Rows.Where(r => r.Job.State == DownloadState.Queued).ToArray())
            {
                if (sessions.Count >= Slots) break;
                if (row.Job.StartAt is { } due && due > DateTimeOffset.Now)
                { if (due < wake) wake = due; continue; }
                if (sessions.ContainsKey(row)) continue;
                var limit = settings.QueueLimits.GetValueOrDefault(row.Queue.ToLowerInvariant(), settings.Parallel);
                if (sessions.Keys.Count(x => string.Equals(x.Queue, row.Queue, StringComparison.OrdinalIgnoreCase)) >= limit) continue;
                var session = new Session(lifetime.Token);
                sessions.Add(row, session);
                session.Work = RunAsync(row, session);
            }
        }
        if (dirty) UpdateView();
        DrawRate();
    }
    private bool reschedule = true;
    private DateTimeOffset wake;
    private async Task RunAsync(DownloadRow row, Session session)
    {
        var active = session.Stop;
        dirty = true;
        row.Job.State = DownloadState.Downloading; row.Job.Error = null;
        session.Bytes = session.Last = row.Job.Received; session.Sample = clock.Elapsed.TotalSeconds; row.Refresh();
        try
        {
            repository.Save(row.Job);
            using var engine = new DownloadEngine(proxy: settings.Proxy, useWindowsLogin: settings.ProxyLogin);
            // Keep high-frequency transfer reports off WPF's dispatcher queue.
            await engine.RunAsync(row.Job, Cache(row.Job), () => repository.Save(row.Job), new InlineProgress(p => Interlocked.Exchange(ref session.Bytes, p.Received)), active.Token);
            if (row.Job.ExtractZip)
            {
                try { await Task.Run(() => SafeZip.Extract(row.Job.Destination, active.Token)); }
                catch { row.Job.Error = "ZIP saved. Extraction blocked, cancelled or failed. Check the archive and available space."; }
            }
            row.Job.State = DownloadState.Completed;
            row.Job.Received = row.Job.Total ?? new FileInfo(row.Job.Destination).Length;
        }
        catch (OperationCanceledException) when (active.IsCancellationRequested)
        { if (row.Job.State != DownloadState.Cancelled) row.Job.State = DownloadState.Paused; }
        catch (Exception ex)
        {
            row.Job.State = DownloadState.Failed;
            row.Job.Error = ex is ChecksumException ? "SHA-256 mismatch. Check the source before retrying."
                : ex is InsufficientSpaceException ? "Free space on the cache and destination drives, then retry."
                : ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Gone } ? "Access denied or expired. Replace the URL with an authorized link."
                : ex is HttpRequestException { StatusCode: { } status } ? $"HTTP {(int)status}. Check access or retry." : ex is InvalidDataException ? "Server changed or rejected a range. Retry to re-check." : "Transfer failed. Check connection, destination access, and disk space; then retry.";
        }
        finally
        {
            if (row.Job.State != DownloadState.Completed) row.Job.Received = Interlocked.Read(ref session.Bytes);
            if (row.Job.State == DownloadState.Cancelled) DeleteParts(row.Job);
            try { repository.Save(row.Job); } catch { MessageBox.Show(this, "Could not save download history. Check disk space.", "Meridian"); }
            row.BytesPerSecond = 0; row.Refresh(); active.Dispose(); sessions.Remove(row); reschedule = true; dirty = true;
            if (!closing && settings.Notify && row.Job.State is DownloadState.Completed or DownloadState.Failed)
                Notify(row.State);
            if (!closing && afterQueue != null && sessions.Count == 0 && !Rows.Any(x => x.Job.State == DownloadState.Queued))
            {
                var action = afterQueue; afterQueue = null;
                if (row.Job.State == DownloadState.Completed && MessageBox.Show(this, $"{action} now? Save work in other apps first.", "Queue finished", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes && sessions.Count == 0 && !Rows.Any(x => x.Job.State == DownloadState.Queued))
                {
                    try
                    {
                        if (action == "Sleep") System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend, false, false);
                        else Process.Start(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/s /t 0");
                    }
                    catch { MessageBox.Show(this, "Windows declined the power action."); }
                }
            }
        }
    }
    private sealed class InlineProgress(Action<TransferProgress> callback) : IProgress<TransferProgress> { public void Report(TransferProgress value) => callback(value); }
    private void Add_Click(object sender, RoutedEventArgs e) { try { AddDownload(""); } catch { MessageBox.Show(this, "Could not save the new download. Check disk space."); } }
    private bool AddDownload(string url)
    {
        var dialog = new AddDownloadWindow(settings, url) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Job == null) return false;
        if (!ConfirmNew(dialog.Job.Url)) return false;
        repository.Save(dialog.Job); Rows.Add(new(dialog.Job)); reschedule = true; dirty = true; return true;
    }
    private DownloadRow? Selected => Downloads.SelectedItem as DownloadRow;
    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in Selection())
            if (sessions.TryGetValue(row, out var session)) session.Stop.Cancel();
            else if (row.Job.State == DownloadState.Queued) { row.Job.State = DownloadState.Paused; SaveRow(row); }
    }
    private DownloadRow[] Selection() => Downloads.SelectedItems.Cast<DownloadRow>().ToArray();
    private void Resume_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in Selection())
        {
            if (sessions.ContainsKey(row) || row.Job.State is DownloadState.Completed or DownloadState.Queued) continue;
            row.Job.State = DownloadState.Queued; row.Job.Error = null; row.Job.StartAt = null; SaveRow(row);
        }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in Selection())
        {
            if (row.Job.State == DownloadState.Completed) continue;
            row.Job.State = DownloadState.Cancelled;
            if (sessions.TryGetValue(row, out var session)) session.Stop.Cancel();
            else { DeleteParts(row.Job); SaveRow(row); }
        }
    }
    private void DeleteParts(DownloadJob job)
    {
        try { var dir = Path.Combine(Cache(job), job.Id.ToString("N")); if (Directory.Exists(dir)) Directory.Delete(dir, true); job.Received = 0; job.Parts.Clear(); }
        catch { job.Error = "Cancelled. Some temporary files could not be removed."; }
    }
    private void SaveRow(DownloadRow row) { reschedule = true; dirty = true; try { repository.Save(row.Job); } catch { MessageBox.Show(this, "Could not save history."); } row.Refresh(); }
    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;
        try { var folder = Path.GetDirectoryName(row.Job.Destination)!; Directory.CreateDirectory(folder); Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true }); } catch { MessageBox.Show(this, "Could not open the destination folder."); }
    }
    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (new SettingsWindow(settings) { Owner = this }.ShowDialog() == true) { try { repository.SaveSettings(settings); ApplyTheme(); } catch { MessageBox.Show(this, "Could not save settings."); } }
    }
    private void ApplyTheme()
    {
        reschedule = true;
        dirty = true;
        TranslateToolbar();
        Downloads.RowHeight = settings.Compact ? 54 : 68;
        DownloadEngine.SharedLimit.Set(settings.Network switch
        {
            "Metered" => 512 * 1024,
            "Balanced" => 4096 * 1024,
            _ => settings.GlobalKiB * 1024
        });
        var dark = settings.AutoTheme ? Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0 : settings.Dark;
        var colors = dark ? new[] { "#0C0E13", "#14171F", "#F2F3FA", "#A6ACBE", "#303546", "#B0B6F0", "#2B3042", "#1E2230" } : new[] { "#FFFFFF", "#F5F6FB", "#181D32", "#58627C", "#E0E4EF", "#5743C6", "#EAE7FF", "#E9EBF4" };
        var keys = new[] { "Canvas", "Panel", "Ink", "Muted", "Line", "Accent", "Tint", "Tile" };
        for (int i = 0; i < keys.Length; i++) Application.Current.Resources[keys[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
        foreach (Window window in Application.Current.Windows) WindowBrand.Apply(window);
    }
    private async Task ListenAsync(CancellationToken ct)
    {
        var name = "Meridian-" + WindowsIdentity.GetCurrent().User!.Value;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(ct);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromMinutes(3));
                var request = await Wire.ReadAsync<BrowserRequest>(pipe, timeout.Token);
                var accepted = false;
                if (!closing && !browserDialogOpen && settings.BrowserEnabled && request.Type == "download")
                {
                    DownloadRules.ValidateUrl(request.Url);
                    browserDialogOpen = true;
                    try { Show(); WindowState = WindowState.Normal; Activate(); accepted = AddDownload(request.Url); }
                    finally { browserDialogOpen = false; }
                }
                await Wire.WriteAsync(pipe, new BrowserReply(accepted, accepted ? "queued" : "declined"), timeout.Token);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch { /* Malformed or disconnected clients do not terminate the listener. */ }
        }
    }
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (allowClose) return;
        e.Cancel = true;
        if (closing) return;
        closing = true; timer.Stop(); lifetime.Cancel(); await Task.WhenAll(sessions.Values.Select(s => s.Work).ToArray());
        alert?.Dispose();
        // A completed transfer can resume synchronously inside Closing.
        // Let WPF finish cancelling this close before requesting another.
        await Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        allowClose = true; Close();
    }
}
