using System.IO;
using System.Windows;
using System.Windows.Controls;
using Meridian.Storage;
namespace Meridian.Desktop;

public sealed class SettingsWindow : Window
{
    public SettingsWindow(AppSettings settings)
    {
        Title = "Settings · Meridian"; Width = 540; Height = 650; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Width = 650; Height = 580; MinWidth = 500; MinHeight = 450;
        var panel = new StackPanel();
        var shell = new DockPanel { Margin = new Thickness(28) };
        Content = shell;
        var top = new StackPanel(); Surface.Frame(this, top, "Settings", "Choose how Meridian handles your downloads.", "\uE713");
        DockPanel.SetDock(top, Dock.Top); shell.Children.Add(top);
        var tabs = new ListBox { Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 0, 10) };
        tabs.SetResourceReference(ForegroundProperty, "Ink");
        var factory = new FrameworkElementFactory(typeof(StackPanel)); factory.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        tabs.ItemsPanel = new ItemsPanelTemplate(factory);
        tabs.ItemContainerStyle = (Style)FindResource("TabItemStyle");
        DockPanel.SetDock(tabs, Dock.Top); shell.Children.Add(tabs);
        var pages = new List<StackPanel>();
        void Page(string name) { tabs.Items.Add(name); panel = new StackPanel { Margin = new Thickness(0, 8, 14, 0) }; pages.Add(panel); }
        Page("Storage");
        TextBox Field(string label, string value) { panel.Children.Add(new TextBlock { Text = label }); var field = new TextBox { Text = value }; panel.Children.Add(field); return field; }
        var folder = Field("Default download folder", settings.DownloadFolder);
        var cache = Field("Temporary folder for new downloads · blank for default", settings.TempFolder);
        static string FormatMap(Dictionary<string, int> map) => string.Join(Environment.NewLine, map.Select(x => $"{x.Key}={x.Value}"));
        var categorize = Option("Organize new files into category folders", settings.Categorize);
        Page("Transfers");
        var hosts = Field("Connections per site · one host=limit per line", FormatMap(settings.ServerLimits));
        var queues = Field("Concurrent jobs per queue · one name=limit per line", FormatMap(settings.QueueLimits));
        foreach (var box in new[] { hosts, queues }) { box.AcceptsReturn = true; box.MinLines = 2; }
        var segments = Field("Connections per download · 1–16", settings.Segments.ToString());
        var limit = Field("Speed limit in KiB/s · 0 = unlimited", settings.LimitKiB.ToString());
        var parallel = Field("Concurrent downloads · 1–6", settings.Parallel.ToString());
        var global = Field("Combined limit in KiB/s · 0 = unlimited", settings.GlobalKiB.ToString());
        CheckBox Option(string label, bool on)
        {
            var box = new CheckBox { Content = label, IsChecked = on };
            panel.Children.Add(box);
            return box;
        }
        Page("Appearance");
        var compact = Option("Compact rows", settings.Compact);
        var notify = Option("Windows completion and failure alerts", settings.Notify);
        var auto = Option("Follow Windows appearance", settings.AutoTheme);
        var dark = new CheckBox { Content = "Dark appearance", IsChecked = settings.Dark }; panel.Children.Add(dark);
        var spanish = Option("Spanish toolbar / Barra en español", settings.SpanishToolbar);
        Page("Network");
        var browser = new CheckBox { Content = "Accept Chrome download requests", IsChecked = settings.BrowserEnabled }; panel.Children.Add(browser);
        panel.Children.Add(new TextBlock { Text = "Enable automatic interception and edit excluded websites in the Chrome extension options. Connection and speed settings apply to new downloads.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 24) });
        panel.Children.Add(new TextBlock { Text = "Network profile · Custom uses your combined limit" });
        var network = new ComboBox { ItemsSource = new[] { "Custom", "Balanced", "Metered" }, SelectedItem = settings.Network };
        panel.Children.Add(network);
        panel.Children.Add(new TextBlock { Text = "Balanced · 4 MiB/s     Metered · 512 KiB/s and one job" });
        var proxy = Field("Proxy URL · blank for system proxy", settings.Proxy);
        var login = Option("Use Windows login for a trusted HTTPS proxy", settings.ProxyLogin);
        var save = new Button { Content = "Save settings", IsDefault = true }; save.Style = (Style)FindResource("Primary");
        save.HorizontalAlignment = HorizontalAlignment.Right; save.Margin = new Thickness(0, 16, 0, 0);
        DockPanel.SetDock(save, Dock.Bottom); shell.Children.Add(save);
        var viewport = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        shell.Children.Add(viewport);
        tabs.SelectionChanged += (_, _) => { if (tabs.SelectedIndex >= 0) { viewport.Content = pages[tabs.SelectedIndex]; viewport.ScrollToTop(); } };
        tabs.SelectedIndex = 2;
        save.Click += (_, _) =>
        {
            if (!int.TryParse(segments.Text, out var n) || n < 1 || n > 16 || !long.TryParse(limit.Text, out var speed) || speed < 0 || speed > 1048576 || !Path.IsPathFullyQualified(folder.Text)) { MessageBox.Show(this, "Check the folder, connections (1–16), and speed (0–1048576).", "Settings"); return; }
            if (!int.TryParse(parallel.Text, out int count) || count is < 1 or > 6 ||
                !long.TryParse(global.Text, out long cap) || cap is < 0 or > 1048576)
            { MessageBox.Show(this, "Use 1–6 jobs and a combined limit of 0–1048576 KiB/s."); return; }
            static Dictionary<string, int> ParseMap(string text, int max)
            {
                var map = new Dictionary<string, int>();
                foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = line.Split('=', StringSplitOptions.TrimEntries);
                    if (parts.Length != 2 || parts[0].Length == 0 || !int.TryParse(parts[1], out var limit) || limit < 1 || limit > max)
                        throw new FormatException();
                    map[parts[0].ToLowerInvariant()] = limit;
                }
                return map;
            }
            try
            {
                var servers = ParseMap(hosts.Text, 16);
                var limits = ParseMap(queues.Text, 6);
                if (cache.Text.Trim().Length > 0 && !Path.IsPathFullyQualified(cache.Text.Trim())) throw new FormatException();
                settings.ServerLimits = servers; settings.QueueLimits = limits; settings.TempFolder = cache.Text.Trim();
            }
            catch (FormatException) { MessageBox.Show(this, "Check the cache path and limits. Use host=1–16 or queue=1–6."); return; }
            var address = proxy.Text.Trim();
            if (address.Length > 0 && (!Uri.TryCreate(address, UriKind.Absolute, out var endpoint) ||
                endpoint.Scheme is not ("http" or "https") || endpoint.UserInfo.Length > 0 ||
                endpoint.PathAndQuery != "/" || endpoint.Fragment.Length != 0 ||
                (login.IsChecked == true && endpoint.Scheme != "https")))
            { MessageBox.Show(this, "Enter an HTTP(S) proxy origin without credentials. Windows login requires HTTPS."); return; }
            settings.SpanishToolbar = spanish.IsChecked == true;
            settings.Proxy = address;
            settings.ProxyLogin = address.Length > 0 && login.IsChecked == true;
            settings.Network = network.SelectedItem as string ?? "Custom";
            settings.Parallel = count; settings.GlobalKiB = cap;
            settings.Compact = compact.IsChecked == true; settings.Notify = notify.IsChecked == true;
            settings.AutoTheme = auto.IsChecked == true;
            settings.DownloadFolder = folder.Text; settings.Segments = n; settings.LimitKiB = speed;
            settings.Dark = dark.IsChecked == true; settings.Categorize = categorize.IsChecked == true; settings.BrowserEnabled = browser.IsChecked == true; DialogResult = true;
        };
    }
}
