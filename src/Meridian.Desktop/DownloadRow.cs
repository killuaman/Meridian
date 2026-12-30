using System.ComponentModel;
using System.IO;
using Meridian.Core;
namespace Meridian.Desktop;

public sealed class DownloadRow(DownloadJob job) : INotifyPropertyChanged
{
    public DownloadJob Job { get; } = job;
    public double BytesPerSecond { get; set; }
    public Queue<double> Samples { get; } = new();
    public string Name => Path.GetFileName(Job.Destination);
    public string DisplayName => System.Text.RegularExpressions.Regex.Replace(Name, @"-[a-f0-9]{8}(?=\.[^.]+$|$)", "");
    public string Percentage => Job.Total.HasValue || Job.State == DownloadState.Completed ? $"{Percent:0}%" : "…";
    public string ToggleIcon => Job.State switch { DownloadState.Completed => "\uE73E", DownloadState.Downloading or DownloadState.Queued => "\uE769", _ => "\uE768" };
    public string ToggleTip => Job.State switch { DownloadState.Completed => "View result", DownloadState.Downloading or DownloadState.Queued => "Pause transfer", _ => "Resume transfer" };
    public string Caption => Job.Error ?? (Job.StartAt > DateTimeOffset.Now && Job.State == DownloadState.Queued ? Detail : Category + " • " + Queue);
    public string FileIcon => Category switch { "Archives" => "\uE8B7", "Video" => "\uE714", "Music" => "\uE8D6", "Programs" => "\uE71D", _ => "\uE8A5" };
    public System.Windows.Media.Brush Dot => Job.State switch
    {
        DownloadState.Completed => System.Windows.Media.Brushes.DarkSeaGreen,
        DownloadState.Failed => System.Windows.Media.Brushes.Coral,
        DownloadState.Paused => System.Windows.Media.Brushes.Goldenrod,
        DownloadState.Downloading => System.Windows.Media.Brushes.LightSlateGray,
        _ => System.Windows.Media.Brushes.SlateGray
    };
    public string Category => DownloadRules.Category(Name);
    public string Queue => Job.Queue;
    public string Progress => Job.State == DownloadState.Queued && Job.Total == null ? "Waiting to start" : Job.Total != null ? $"{Percent:0}%   {Size}" : Size;
    public string State => Job.State.ToString();
    public string Detail => Job.Error ?? (Job.StartAt > DateTimeOffset.Now && Job.State == DownloadState.Queued ? $"Scheduled: {Job.StartAt.Value.LocalDateTime:g}" : Job.Destination);
    public string Size => $"{Format(Job.Received)} / {(Job.Total.HasValue ? Format(Job.Total.Value) : "unknown")}";
    public double Percent => Job.Total > 0 ? Math.Clamp(100d * Job.Received / Job.Total.Value, 0, 100) : Job.State == DownloadState.Completed ? 100 : 0;
    public string Speed => Job.State == DownloadState.Downloading ? Format((long)BytesPerSecond) + "/s" : string.Empty;
    public string Eta => Job.State == DownloadState.Downloading && BytesPerSecond > 0 && Job.Total.HasValue ? TimeSpan.FromSeconds(Math.Max(0, Job.Total.Value - Job.Received) / BytesPerSecond).ToString(@"hh\:mm\:ss") : Job.State == DownloadState.Downloading ? "…" : string.Empty;
    public static string Format(long bytes) => bytes >= 1073741824 ? $"{bytes / 1073741824d:0.0} GB" : bytes >= 1048576 ? $"{bytes / 1048576d:0.0} MB" : $"{bytes / 1024d:0.0} KB";
    public event PropertyChangedEventHandler? PropertyChanged;
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
