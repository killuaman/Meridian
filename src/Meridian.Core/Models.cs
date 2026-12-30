namespace Meridian.Core;

public enum DownloadState { Queued, Downloading, Paused, Completed, Failed, Cancelled }
public sealed class DownloadJob
{
    public bool ExtractZip { get; set; }
    public string? ExpectedHash { get; set; }
    public string? ActualHash { get; set; }
    public string? CacheRoot { get; set; }
    public string Queue { get; set; } = "Default";
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Url { get; set; } = "";
    public string Destination { get; set; } = "";
    public DownloadState State { get; set; } = DownloadState.Queued;
    public int Segments { get; set; } = 4;
    public long LimitBytesPerSecond { get; set; }
    public DateTimeOffset? StartAt { get; set; }
    public long? Total { get; set; }
    public string? ETag { get; set; }
    public bool Ranged { get; set; }
    public List<Part> Parts { get; set; } = [];
    public long Received { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset Created { get; set; } = DateTimeOffset.UtcNow;
}
public sealed record Part(long Start, long? End);
public sealed record TransferProgress(long Received, long? Total);
public static class DownloadRules
{
    public static Uri ValidateUrl(string value)
    {
        if (value.Length > 8192 || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo))
            throw new ArgumentException("Use an HTTP or HTTPS URL without embedded credentials.");
        return uri;
    }
    public static string FileName(string url)
    {
        var name = Uri.UnescapeDataString(ValidateUrl(url).AbsolutePath.Split('/').LastOrDefault() ?? "");
        foreach (var ch in Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*")) name = name.Replace(ch, '_');
        name = name.Trim().TrimEnd('.');
        if (string.IsNullOrEmpty(name)) name = "download.bin";
        if (new[] { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" }.Contains(name.Split('.')[0].ToUpperInvariant())) name = "_" + name;
        return name.Length > 180 ? name[..160] + Path.GetExtension(name)[..Math.Min(20, Path.GetExtension(name).Length)] : name;
    }
    public static string Category(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".zip" or ".7z" or ".rar" or ".tar" or ".gz" => "Archives",
        ".mp4" or ".mkv" or ".webm" => "Video",
        ".mp3" or ".flac" or ".wav" => "Music",
        ".pdf" or ".docx" or ".xlsx" or ".txt" => "Documents",
        ".exe" or ".msi" => "Programs",
        _ => "Other"
    };
    public static List<Part> Split(long total, int count)
    {
        count = (int)Math.Min(Math.Max(1, total), Math.Clamp(count, 1, 16));
        var result = new List<Part>();
        long Boundary(int i) => total / count * i + total % count * i / count;
        for (var i = 0; i < count; i++) result.Add(new(Boundary(i), Boundary(i + 1) - 1));
        return result;
    }
}
