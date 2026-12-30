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
    private readonly AppSettings settings;
    private readonly CancellationTokenSource lifetime = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private CancellationTokenSource? active;
    private DownloadRow? running;
    private Task? transfer;
    private bool closing, allowClose;
    private bool browserDialogOpen;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private long latestBytes, lastBytes;
    private double lastSample;
    private string Cache => Path.Combine(Repository.DataRoot, "Parts");
    public MainWindow()
    {
        InitializeComponent(); DataContext = this;
        settings = repository.LoadSettings(); ApplyTheme();
        foreach (var job in repository.Load()) Rows.Add(new(job));
        timer.Tick += (_,_) => Tick(); timer.Start();
        Closing += OnClosing;
        _ = ListenAsync(lifetime.Token);
        if (SystemParameters.ClientAreaAnimation) BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
    }
    private void Tick()
    {
        Empty.Visibility = Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Summary.Text = $"{Rows.Count} downloads  ·  {Rows.Count(x => x.Job.State == DownloadState.Completed)} complete  ·  {Rows.Count(x => x.Job.State == DownloadState.Queued)} queued";
        if (running != null)
        {
            var now = clock.Elapsed.TotalSeconds;
            var received = Interlocked.Read(ref latestBytes);
            running.BytesPerSecond = Math.Max(0, received - lastBytes) / Math.Max(.1, now - lastSample);
            running.Job.Received = received; lastBytes = received; lastSample = now;
            running.Refresh();
        }
        if (running == null && !closing)
        {
            var next = Rows.FirstOrDefault(x => x.Job.State == DownloadState.Queued && (x.Job.StartAt == null || x.Job.StartAt <= DateTimeOffset.Now));
            if (next != null) transfer = RunAsync(next);
        }
    }
    private async Task RunAsync(DownloadRow row)
    {
        running = row; active = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        row.Job.State = DownloadState.Downloading; row.Job.Error = null;
        latestBytes = lastBytes = row.Job.Received; lastSample = clock.Elapsed.TotalSeconds; row.Refresh();
        try
        {
            repository.Save(row.Job);
            using var engine = new DownloadEngine();
            // Keep high-frequency transfer reports off WPF's dispatcher queue.
            await engine.RunAsync(row.Job, Cache, () => repository.Save(row.Job), new InlineProgress(p => Interlocked.Exchange(ref latestBytes, p.Received)), active.Token);
            row.Job.State = DownloadState.Completed;
            row.Job.Received = row.Job.Total ?? new FileInfo(row.Job.Destination).Length;
        }
        catch (OperationCanceledException) when (active.IsCancellationRequested)
        { if (row.Job.State != DownloadState.Cancelled) row.Job.State = DownloadState.Paused; }
        catch (Exception ex)
        {
            row.Job.State = DownloadState.Failed;
            row.Job.Error = ex is HttpRequestException { StatusCode: { } status } ? $"HTTP {(int)status}. Check access or retry." : ex is InvalidDataException ? "Server changed or rejected a range. Retry to re-check." : "Transfer failed. Check connection, destination access, and disk space; then retry.";
        }
        finally
        {
            if (row.Job.State != DownloadState.Completed) row.Job.Received = Interlocked.Read(ref latestBytes);
            if (row.Job.State == DownloadState.Cancelled) DeleteParts(row.Job);
            try { repository.Save(row.Job); } catch { MessageBox.Show(this, "Could not save download history. Check disk space.", "Meridian"); }
            row.BytesPerSecond = 0; row.Refresh(); active.Dispose(); active = null; running = null;
        }
    }
    private sealed class InlineProgress(Action<TransferProgress> callback) : IProgress<TransferProgress> { public void Report(TransferProgress value) => callback(value); }
    private void Add_Click(object sender, RoutedEventArgs e) { try { AddDownload(""); } catch { MessageBox.Show(this, "Could not save the new download. Check disk space."); } }
    private bool AddDownload(string url)
    {
        var dialog = new AddDownloadWindow(settings, url) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Job == null) return false;
        repository.Save(dialog.Job); Rows.Add(new(dialog.Job)); return true;
    }
    private DownloadRow? Selected => Downloads.SelectedItem as DownloadRow;
    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;
        if (row == running) { active?.Cancel(); return; }
        if (row.Job.State == DownloadState.Queued) { row.Job.State = DownloadState.Paused; SaveRow(row); }
    }
    private void Resume_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row || row == running || row.Job.State is DownloadState.Completed or DownloadState.Queued) return;
        row.Job.State = DownloadState.Queued; row.Job.Error = null; row.Job.StartAt = null; SaveRow(row);
    }
    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row || row.Job.State == DownloadState.Completed) return;
        row.Job.State = DownloadState.Cancelled;
        if (row == running) active?.Cancel(); else { DeleteParts(row.Job); SaveRow(row); }
    }
    private void DeleteParts(DownloadJob job)
    {
        try { var dir = Path.Combine(Cache, job.Id.ToString("N")); if (Directory.Exists(dir)) Directory.Delete(dir, true); job.Received = 0; job.Parts.Clear(); }
        catch { job.Error = "Cancelled. Some temporary files could not be removed."; }
    }
    private void SaveRow(DownloadRow row) { try { repository.Save(row.Job); } catch { MessageBox.Show(this, "Could not save history."); } row.Refresh(); }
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
        var colors = settings.Dark ? new[] {"#101318","#1B2028","#F0F3F8","#9DA9BB","#303845","#89E0C2"} : new[] {"#F5F7FA","#FFFFFF","#172132","#5D6B7D","#DCE2EA","#83D9BA"};
        var keys = new[] {"Canvas","Panel","Ink","Muted","Line","Accent"};
        for (int i = 0; i < keys.Length; i++) Application.Current.Resources[keys[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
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
        closing = true; timer.Stop(); lifetime.Cancel(); active?.Cancel();
        if (transfer != null) await transfer;
        // A completed transfer can resume synchronously inside Closing.
        // Let WPF finish cancelling this close before requesting another.
        await Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        allowClose = true; Close();
    }
}
