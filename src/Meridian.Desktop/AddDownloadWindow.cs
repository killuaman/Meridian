using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Meridian.Core;
using Meridian.Storage;
namespace Meridian.Desktop;

public sealed class AddDownloadWindow : Window
{
    public DownloadJob? Job { get; private set; }
    public AddDownloadWindow(AppSettings settings, string initial = "")
    {
        Title = "New download · Meridian"; Width = 590; SizeToContent = SizeToContent.Height; MaxHeight = SystemParameters.WorkArea.Height; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        if (!string.IsNullOrEmpty(initial))
        {
            var expiry = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
            expiry.Tick += (_, _) => { expiry.Stop(); DialogResult = false; };
            Loaded += (_, _) => expiry.Start(); Closed += (_, _) => expiry.Stop();
        }
        var panel = new StackPanel { Margin = new Thickness(28) }; Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Surface.Frame(this, panel, "New download", "Review the source and choose where to save the file.", "\uE896");
        panel.Children.Add(new TextBlock { Text = "File URL" });
        var url = new TextBox { Text = initial }; panel.Children.Add(url);
        panel.Children.Add(new TextBlock { Text = "Save folder" });
        var folder = new TextBox { Text = settings.DownloadFolder }; var destination = new DockPanel();
        var browse = new Button { Content = "Browse", Margin = new Thickness(8, 5, 0, 14) };
        browse.Click += (_, _) => { var picker = new Microsoft.Win32.OpenFolderDialog(); if (picker.ShowDialog(this) == true) folder.Text = picker.FolderName; };
        DockPanel.SetDock(browse, Dock.Right); destination.Children.Add(browse); destination.Children.Add(folder); panel.Children.Add(destination);
        var advanced = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        var reveal = new Expander { Header = "Schedule, queue and verification", Content = advanced, Margin = new Thickness(0, 4, 0, 18) };
        reveal.SetResourceReference(ForegroundProperty, "Ink");
        panel.Children.Add(reveal);
        advanced.Children.Add(new TextBlock { Text = "Start at local time (optional, e.g. YYYY-MM-DD 23:00)" });
        var schedule = new TextBox(); advanced.Children.Add(schedule);
        advanced.Children.Add(new TextBlock { Text = "The app must remain open for scheduled downloads.\nBrowser cookies and login headers are never copied.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 22) });
        advanced.Children.Add(new TextBlock { Text = "Queue name" });
        var queue = new TextBox { Text = "Default", MaxLength = 48 }; advanced.Children.Add(queue);
        advanced.Children.Add(new TextBlock { Text = "Expected SHA-256 (optional)" });
        var hash = new TextBox(); advanced.Children.Add(hash);
        var extract = new CheckBox { Content = "Extract ZIP after download (2 GiB maximum)" };
        advanced.Children.Add(extract);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var add = new Button { Content = "Add to queue", IsDefault = true }; var cancel = new Button { Content = "Cancel", IsCancel = true }; add.Style = (Style)FindResource("Primary"); buttons.HorizontalAlignment = HorizontalAlignment.Right;
        buttons.Children.Add(cancel); buttons.Children.Add(add); panel.Children.Add(buttons);
        add.Click += (_, _) =>
        {
            try
            {
                var source = DownloadRules.ValidateUrl(url.Text.Trim());
                var name = DownloadRules.FileName(url.Text.Trim());
                if (!Path.IsPathFullyQualified(folder.Text.Trim())) throw new ArgumentException("Use an absolute folder path.");
                var parent = Path.GetFullPath(folder.Text.Trim());
                if (settings.Categorize) parent = Path.Combine(parent, DownloadRules.Category(name));
                // A random suffix prevents collisions among queued jobs without reserving output files.
                var suffix = Guid.NewGuid().ToString("N")[..8];
                var destination = Path.Combine(parent, Path.GetFileNameWithoutExtension(name) + "-" + suffix + Path.GetExtension(name));
                DateTimeOffset? start = null;
                if (!string.IsNullOrWhiteSpace(schedule.Text))
                {
                    if (!DateTimeOffset.TryParse(schedule.Text, out var parsed)) throw new ArgumentException("Enter a valid local date and time.");
                    start = parsed;
                }
                var digest = hash.Text.Trim();
                if (digest.Length != 0 && (digest.Length != 64 || !digest.All(Uri.IsHexDigit)))
                {
                    MessageBox.Show(this, "SHA-256 must contain 64 hexadecimal characters."); return;
                }
                if (extract.IsChecked == true && !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                { MessageBox.Show(this, "Extraction requires a ZIP URL."); return; }
                Job = new() { ExtractZip = extract.IsChecked == true, CacheRoot = settings.TempFolder.Length == 0 ? null : Path.Combine(settings.TempFolder, "MeridianParts"), Queue = string.IsNullOrWhiteSpace(queue.Text) ? "Default" : queue.Text.Trim(), ExpectedHash = digest, Url = url.Text.Trim(), Destination = destination, Segments = settings.ServerLimits.GetValueOrDefault(source.Host.ToLowerInvariant(), settings.Segments), LimitBytesPerSecond = settings.LimitKiB * 1024, StartAt = start };
                DialogResult = true;
            }
            catch { MessageBox.Show(this, "Check the URL, absolute folder path, and scheduled date.", "Check download"); }
        };
    }
}
