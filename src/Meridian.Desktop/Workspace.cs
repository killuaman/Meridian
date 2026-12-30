using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Meridian.Core;
namespace Meridian.Desktop;

public partial class MainWindow
{
    private readonly Queue<double> speeds = new();
    private void DrawRate()
    {
        if (sessions.Count == 0 && speeds.Count > 0 && speeds.All(n => n == 0)) return;
        var current = sessions.Keys.Sum(x => x.BytesPerSecond);
        Rate.Text = DownloadRow.Format((long)current) + "/s";
        peakRate = Math.Max(peakRate, current);
        Peak.Text = "Peak: " + DownloadRow.Format((long)peakRate) + "/s";
        speeds.Enqueue(current);
        if (speeds.Count > 60) speeds.Dequeue();
        double peak = Math.Max(1, speeds.Max()), width = Graph.ActualWidth;
        var points = new PointCollection();
        int i = 0;
        points.Add(new Point(0, 50));
        foreach (var n in speeds) points.Add(new Point(width * i++ / Math.Max(1, speeds.Count - 1), 50 - 47 * n / peak));
        Trace.Points = points;
        Area.Points = new PointCollection(points) { new Point(width, 52), new Point(0, 52) };
    }
    private void OpenCommands(object sender, RoutedEventArgs e) => Palette();
    private void FitLayout()
    {
        Rail.Width = new GridLength(ActualWidth < 1100 ? 193 : Math.Min(261, ActualWidth * .17));
        VersionLabel.Text = Rail.Width.Value < 222 ? "Version 0.4" : "Download Manager v0.4";
        CommandButton.Content = Rail.Width.Value < 222 ? "Commands" : "Commands   Ctrl+K";
        Insights.Visibility = ActualWidth >= 1240 ? Visibility.Visible : Visibility.Collapsed;
        Insights.Width = Math.Clamp(ActualWidth * .19, 255, 308);
        foreach (var b in Actions.Children.OfType<Button>())
            b.MinWidth = ActualWidth < 1260 && b != Types && (b.Content?.ToString() != "New download" || ActualWidth < 950) ? 39 : 0;
        double available = ActualWidth - Rail.Width.Value - 82 - (Insights.Visibility == Visibility.Visible ? Insights.Width + 20 : 0);
        bool eta = available >= 806, speed = available >= 710;
        Downloads.Columns[4].Visibility = eta ? Visibility.Visible : Visibility.Collapsed;
        Downloads.Columns[3].Visibility = speed ? Visibility.Visible : Visibility.Collapsed;
        double extra = Math.Clamp(available - 818, 0, 150);
        Downloads.Columns[2].Width = 185 + extra * .5;
        Downloads.Columns[1].Width = 120 + extra * .15;
        Downloads.Columns[5].Width = 105 + extra * .15;
        Downloads.Columns[0].Width = Math.Max(180, available - 410 - extra * .8 - (eta ? 88 : 0) - (speed ? 99 : 0));
    }
    private void NavIcon(object sender, RoutedEventArgs e)
    {
        var label = (TextBlock)sender;
        label.Text = label.DataContext?.ToString() switch
        {
            "All downloads" => "\uE896",
            "Active" => "\uE9D9",
            "Queued" => "\uE8FD",
            "Paused" => "\uE769",
            "Completed" => "\uE73E",
            "Failed" => "\uE783",
            "Cancelled" => "\uE711",
            "Scheduled" => "\uE823",
            string text when text.StartsWith("Type") => "\uE8B7",
            _ => "\uE8A5"
        };
    }
}

internal static class Surface
{
    public static void Frame(Window window, StackPanel panel, string title, string subtitle, string icon)
    {
        window.SetResourceReference(Control.BackgroundProperty, "Canvas");
        window.SetResourceReference(Control.ForegroundProperty, "Ink");
        window.FontFamily = new FontFamily("Segoe UI");
        window.FontSize = 14;
        window.MaxHeight = SystemParameters.WorkArea.Height;
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 22) };
        var symbol = new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 21, Text = icon, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        symbol.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        var tile = new Border { Width = 48, Height = 48, Margin = new Thickness(0, 0, 14, 0), CornerRadius = new CornerRadius(12), Child = symbol };
        tile.SetResourceReference(Border.BackgroundProperty, "Tint");
        heading.Children.Add(tile);
        var copy = new StackPanel();
        copy.Children.Add(new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        var hint = new TextBlock { Text = subtitle, FontSize = 13, TextWrapping = TextWrapping.Wrap };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        copy.Children.Add(hint);
        heading.Children.Add(copy);
        panel.Children.Insert(0, heading);
        if (SystemParameters.ClientAreaAnimation)
        {
            var shift = new TranslateTransform();
            panel.RenderTransform = shift;
            window.Loaded += (_, _) => shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(9, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut } });
        }
    }
    public static void Section(StackPanel parent, string text)
    {
        var label = new TextBlock { Text = text, Margin = new Thickness(0, 14, 0, 10), FontWeight = FontWeights.SemiBold };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        parent.Children.Add(label);
    }
}
