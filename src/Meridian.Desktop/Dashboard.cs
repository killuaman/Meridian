using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Meridian.Core;
namespace Meridian.Desktop;

public partial class MainWindow
{
    private double peakRate;
    private string free = "Disk unavailable";
    private string? typeFilter;
    private readonly string[] palette = { "#696E99", "#8288AB", "#9B9FB7", "#BFC3D6", "#79899E", "#656C86" };
    private void NavLabel(object sender, RoutedEventArgs e)
    {
        var label = (TextBlock)sender;
        var name = label.DataContext?.ToString() ?? "";
        label.Text = name.Replace("Type · ", "");
        if (name.StartsWith("Type · ") && name == Views.Items.Cast<string>().FirstOrDefault(x => x.StartsWith("Type · ")) && label.FindName("SectionLabel") is TextBlock section)
        { section.Text = "Category"; section.Visibility = Visibility.Visible; }
        if (name is "Active" or "Queued" or "Completed")
            label.Text += $" ({Rows.Count(x => x.State == (name == "Active" ? "Downloading" : name))})";
    }
    private void Dashboard()
    {
        Views.Items.Refresh();
        Stats.Text = $"{Downloads.Items.Count} items • {sessions.Count} active";
        Limit.Text = settings.Network == "Custom" ? "Custom profile" : settings.Network;
        Upcoming.Text = Rows.Where(x => x.Job.StartAt > DateTimeOffset.Now && x.Job.State == DownloadState.Queued)
            .OrderBy(x => x.Job.StartAt).Select(x => $"Next start   •   {x.Job.StartAt:g}").FirstOrDefault() ?? "No scheduled downloads";
        try
        {
            var root = Path.GetPathRoot(settings.DownloadFolder)!;
            if (root.StartsWith(@"\\")) throw new IOException();
            var drive = new DriveInfo(root);
            var total = drive.TotalSize;
            var available = drive.AvailableFreeSpace;
            var fraction = 1 - available / (double)total;
            Usage.Text = $"{fraction:P0} used";
            free = $"{available / 1073741824d:N0} GB free";
            Capacity.Text = free; Capacity.ToolTip = $"{total / 1073741824d:N0} GB total";
            Ring.StrokeDashArray = new DoubleCollection { fraction * 18.22, 19 };
        }
        catch { Usage.Text = "Unavailable"; Capacity.Text = ""; free = "Disk unavailable"; Ring.StrokeDashArray = new DoubleCollection { 0, 19 }; }
        Legend.Children.Clear(); Bands.Children.Clear(); Bands.ColumnDefinitions.Clear();
        int i = 0;
        foreach (var group in Rows.GroupBy(r => r.Category).OrderByDescending(g => g.Count()))
        {
            var color = (Brush)new BrushConverter().ConvertFromString(palette[i % palette.Length])!;
            Bands.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(group.Count(), GridUnitType.Star) });
            var bar = new Border { Background = color, Margin = new Thickness(0, 0, 2, 0), CornerRadius = new CornerRadius(2) };
            Grid.SetColumn(bar, i++); Bands.Children.Add(bar);
            var item = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
            var percent = new TextBlock { Text = $"{group.Count() / (double)Rows.Count:P0}", FontWeight = FontWeights.SemiBold };
            DockPanel.SetDock(percent, Dock.Right); item.Children.Add(percent);
            item.Children.Add(new Border { Background = color, Width = 11, Height = 11, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 9, 0) });
            item.Children.Add(new TextBlock { Text = group.Key }); Legend.Children.Add(item);
        }
        if (i == 0) Legend.Children.Add(new TextBlock { Text = "No downloads yet" });
    }
    private void ChooseType(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = Types, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var name in new[] { "All types", "Archives", "Documents", "Video", "Music", "Programs", "Other" })
        {
            var item = new MenuItem { Header = name, IsChecked = (typeFilter ?? "All types") == name };
            item.Click += (_, _) => { typeFilter = name == "All types" ? null : name; Types.Content = name + "  ⌄"; UpdateView(); };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
    private void OpenCategory(string name)
    {
        try
        {
            var folder = Path.Combine(settings.DownloadFolder, name);
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch { MessageBox.Show(this, "Could not open that folder."); }
    }
    private void VideoFolder(object sender, RoutedEventArgs e) => OpenCategory("Video");
    private void ArchiveFolder(object sender, RoutedEventArgs e) => OpenCategory("Archives");
    private DownloadRow FocusRow(object sender)
    {
        var row = (DownloadRow)((Button)sender).DataContext;
        Downloads.SelectedItem = null; Downloads.SelectedItem = row;
        return row;
    }
    private void ToggleRow(object sender, RoutedEventArgs e)
    {
        var row = FocusRow(sender);
        if (row.Job.State == DownloadState.Completed) Inspect_Click(sender, e);
        else if (row.Job.State is DownloadState.Downloading or DownloadState.Queued) Pause_Click(sender, e);
        else Resume_Click(sender, e);
    }
    private void RowFolder(object sender, RoutedEventArgs e) { FocusRow(sender); Folder_Click(sender, e); }
    private void RowDetails(object sender, RoutedEventArgs e) { FocusRow(sender); Inspect_Click(sender, e); }
}
