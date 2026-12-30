using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Meridian.Core;
using Forms = System.Windows.Forms;

namespace Meridian.Desktop;

public partial class MainWindow
{
    private string? afterQueue;
    private Forms.NotifyIcon? alert;
    private void Notify(string state)
    {
        try
        {
            alert ??= new Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Information, Visible = true, Text = "Meridian" };
            alert.ShowBalloonTip(3500, "Meridian", "Download " + state.ToLowerInvariant(), Forms.ToolTipIcon.Info);
        }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private void TranslateToolbar()
    {
        var labels = new Dictionary<string, string>
        {
            ["Settings"] = "Ajustes",
            ["Batch…"] = "Lote…",
            ["New download"] = "＋  Nueva descarga",
            ["Pause"] = "Pausar",
            ["Resume / Retry"] = "Reanudar",
            ["Cancel"] = "Cancelar",
            ["Details"] = "Detalles",
            ["Folder"] = "Carpeta"
        };
        foreach (var panel in new[] { Heading, Actions, Preferences })
        {
            foreach (var button in panel.Children.OfType<Button>())
            {
                if (button.Content is not string label) continue;
                button.Uid = string.IsNullOrEmpty(button.Uid) ? label : button.Uid;
                string original = button.Uid;
                button.Content = settings.SpanishToolbar ? labels.GetValueOrDefault(original, original) : original;
            }
            foreach (var text in panel.Children.OfType<TextBlock>())
                if (text.Text is "Search" or "Buscar") text.Text = settings.SpanishToolbar ? "Buscar" : "Search";
        }
    }
    private void SetupView()
    {
        Search.TextChanged += (_, _) => UpdateView();
        Views.SelectionChanged += (_, _) => { if (Views.SelectedItem != null) UpdateView(); };
        Downloads.MouseDoubleClick += Inspect_Click;
        var menu = new ContextMenu();
        foreach (var (name, action) in Commands())
        {
            var item = new MenuItem { Header = name };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        Downloads.ContextMenu = menu;
        AllowDrop = true;
        Drop += (_, e) => { if (e.Data.GetData(DataFormats.Text) is string text) Batch(text); };
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            switch (e.Key)
            {
                case Key.K: Palette(); break;
                case Key.F: Search.Focus(); Search.SelectAll(); break;
                case Key.N: Add_Click(this, e); break;
                case Key.B: Batch_Click(this, e); break;
                default: return;
            }
            e.Handled = true;
        };
        Activated += (_, _) => { if (settings.AutoTheme) ApplyTheme(); };
        UpdateView();
    }
    private Dictionary<string, Action> Commands() => new()
    {
        ["New download"] = () => Add_Click(this, new RoutedEventArgs()),
        ["Batch import"] = () => Batch_Click(this, new RoutedEventArgs()),
        ["Show details"] = () => Inspect_Click(this, new RoutedEventArgs()),
        ["Pause selected"] = () => Pause_Click(this, new RoutedEventArgs()),
        ["Resume or retry selected"] = () => Resume_Click(this, new RoutedEventArgs()),
        ["Show folder"] = () => Folder_Click(this, new RoutedEventArgs()),
        ["Ask to sleep after queue"] = () => { afterQueue = "Sleep"; MessageBox.Show(this, "Sleep confirmation armed for this session."); },
        ["Ask to shut down after queue"] = () => { afterQueue = "Shut down"; MessageBox.Show(this, "Shutdown confirmation armed for this session."); },
        ["Clear power action"] = () => afterQueue = null,
        ["Back up preferences and history"] = () => Snapshot(false),
        ["Restore backup"] = () => Snapshot(true),
        ["Settings"] = () => Settings_Click(this, new RoutedEventArgs())
    };

    private void Snapshot(bool restore)
    {
        const string filter = "Meridian backup|*.meridian";
        try
        {
            if (!restore)
            {
                var save = new Microsoft.Win32.SaveFileDialog { Filter = filter, FileName = "Meridian-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") };
                if (save.ShowDialog(this) == true) repository.Backup(save.FileName);
                return;
            }
            var open = new Microsoft.Win32.OpenFileDialog { Filter = filter };
            if (open.ShowDialog(this) != true || MessageBox.Show(this, "Merge missing records and replace preferences? Existing downloads stay intact. Restore only your own backup.", "Restore", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            if (sessions.Count > 0) { MessageBox.Show(this, "Pause active downloads first."); return; }
            settings = repository.Restore(open.FileName);
            Rows.Clear();
            foreach (var job in repository.Load()) Rows.Add(new(job));
            ApplyTheme(); UpdateView();
        }
        catch { MessageBox.Show(this, "Backup operation failed. Use a new filename and the same Windows account."); }
    }

    private void Palette()
    {
        var dialog = new Window { Title = "Commands", Owner = this, Width = 425, Height = 340, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new DockPanel { Margin = new Thickness(16) };
        var top = new StackPanel(); Surface.Frame(dialog, top, "Commands", "Search actions and press Enter.", "\uE756"); DockPanel.SetDock(top, Dock.Top); panel.Children.Add(top);
        var query = new TextBox { ToolTip = "Search commands" };
        var commands = Commands();
        var list = new ListBox { ItemsSource = commands.Keys, SelectedIndex = 0 };
        DockPanel.SetDock(query, Dock.Top);
        panel.Children.Add(query); panel.Children.Add(list); dialog.Content = panel;
        query.TextChanged += (_, _) =>
        {
            list.ItemsSource = commands.Keys.Where(k => k.Contains(query.Text, StringComparison.OrdinalIgnoreCase));
            list.SelectedIndex = 0;
        };
        dialog.Loaded += (_, _) => query.Focus();
        dialog.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) dialog.Close();
            else if (e.Key == Key.Enter) dialog.DialogResult = true;
            else if (e.Key == Key.Down && query.IsKeyboardFocused) { list.Focus(); e.Handled = true; }
        };
        list.SetResourceReference(BackgroundProperty, "Canvas"); list.SetResourceReference(ForegroundProperty, "Ink");
        list.ItemContainerStyle = (Style)FindResource("TabItemStyle");
        list.MouseDoubleClick += (_, _) => dialog.DialogResult = true;
        if (dialog.ShowDialog() == true && list.SelectedItem is string key) commands[key]();
    }

    private void UpdateView()
    {
        if (dirty)
        {
            dirty = false;
            var names = new[] { "All downloads", "Active", "Queued", "Paused", "Completed", "Failed", "Cancelled", "Scheduled" }
                .Concat(Rows.Select(x => "Type · " + x.Category).Distinct().Order())
                .Concat(Rows.Select(x => "Queue · " + x.Queue).Distinct().Order()).ToList();
            if (!Views.Items.Cast<string>().SequenceEqual(names))
            {
                var previous = Views.SelectedItem as string;
                Views.ItemsSource = names;
                Views.SelectedIndex = Math.Max(0, names.IndexOf(previous ?? ""));
            }
        }
        var filter = Views.SelectedItem as string ?? "All downloads";
        var query = Search.Text.Trim();
        var view = CollectionViewSource.GetDefaultView(Rows);
        view.Filter = item =>
        {
            var r = (DownloadRow)item;
            var matches = filter switch
            {
                "All downloads" => true,
                "Active" => r.Job.State == DownloadState.Downloading,
                "Scheduled" => r.Job.State == DownloadState.Queued && r.Job.StartAt > DateTimeOffset.Now,
                _ => filter == r.State || filter == "Type · " + r.Category || filter == "Queue · " + r.Queue
            };
            return matches && (typeFilter == null || r.Category == typeFilter) && (query.Length == 0 || $"{r.Name} {r.Category} {r.Queue} {new Uri(r.Job.Url).Host}".Contains(query, StringComparison.OrdinalIgnoreCase));
        };
        Empty.Visibility = view.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = Rows.Count == 0 ? "Your downloads start here" : "No matches";
        EmptyHint.Text = Rows.Count == 0 ? "Press Ctrl+N to add a URL, or drop links here." : "Try another view or clear the search.";
        if (TitleLabel.Text != filter)
        {
            TitleLabel.Text = filter;
            if (SystemParameters.ClientAreaAnimation) TitleLabel.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(.3, 1, TimeSpan.FromMilliseconds(160)));
        }
        Dashboard();
        Summary.Text = $"{Downloads.Items.Count} shown   /   {Rows.Count} total      ·      {sessions.Count} active      ·      {Rows.Count(r => r.Job.State == DownloadState.Completed)} complete    ·    {free}    ·    Ctrl+K";
    }
    private bool ConfirmNew(string url) => !Rows.Any(r => r.Job.Url == url || new Uri(r.Job.Url).GetLeftPart(UriPartial.Path) == new Uri(url).GetLeftPart(UriPartial.Path)) ||
        MessageBox.Show(this, "A download with this URL path already exists. Add another copy?", "Duplicate download", MessageBoxButton.YesNo) == MessageBoxResult.Yes;

    private void Batch_Click(object sender, RoutedEventArgs e) => Batch("");
    private void Batch(string initial)
    {
        var dialog = new Window { Owner = this, Title = "Batch · One URL per line", Width = 600, Height = 450, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new DockPanel { Margin = new Thickness(18) };
        var input = new TextBox { Text = initial, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxLength = 200000 };
        var top = new StackPanel(); Surface.Frame(dialog, top, "Batch download", "One direct URL per line, up to 100 files.", "\uE8FD"); DockPanel.SetDock(top, Dock.Top); panel.Children.Add(top);
        var tools = new WrapPanel();
        DockPanel.SetDock(tools, Dock.Bottom);
        panel.Children.Add(tools); panel.Children.Add(input); dialog.Content = panel;
        void Action(string label, Action action)
        {
            var button = new Button { Content = label }; tools.Children.Add(button);
            button.Click += (_, _) => { try { action(); } catch { MessageBox.Show(dialog, "Check the input or file permissions."); } };
        }
        Action("Paste", () => input.Text = Clipboard.GetText());
        Action("Import .txt", () =>
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Filter = "Text files|*.txt" };
            if (picker.ShowDialog(dialog) == true && new FileInfo(picker.FileName).Length <= 200000) input.Text = File.ReadAllText(picker.FileName);
        });
        Action("Review list", () =>
        {
            var links = input.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();
            if (links.Length is 0 or > 100) { MessageBox.Show(dialog, "Enter 1–100 URLs."); return; }
            foreach (var link in links) DownloadRules.ValidateUrl(link);
            dialog.Close();
            foreach (var link in links)
            {
                try { if (!AddDownload(link)) break; }
                catch { MessageBox.Show(this, "Unable to save the download."); break; }
            }
        });
        dialog.ShowDialog();
    }

    private void Inspect_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } row) return;
        var job = row.Job;
        var dialog = new Window { Owner = this, Title = "Download details", Width = 630, Height = 640, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var panel = new StackPanel { Margin = new Thickness(22) };
        dialog.Content = new ScrollViewer { Content = panel };
        var source = new Uri(job.Url);
        Surface.Frame(dialog, panel, row.DisplayName, row.State + "   ·   " + row.Category + "   /   " + row.Queue, row.FileIcon);
        panel.Children.Add(new ProgressBar { Value = row.Percent, Height = 6, Foreground = row.Dot });
        void Field(string label, string value)
        {
            var field = new DockPanel { Margin = new Thickness(0, 5, 0, 5) };
            var key = new TextBlock { Text = label, Width = 144 };
            key.SetResourceReference(ForegroundProperty, "Muted");
            field.Children.Add(key);
            field.Children.Add(new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(field);
        }
        Surface.Section(panel, "Transfer snapshot");
        Field("Progress", row.Progress);
        Field("Source", source.GetLeftPart(UriPartial.Authority));
        Field("Save folder", Path.GetFileName(Path.GetDirectoryName(job.Destination)) ?? "Root");
        Field("Connections", job.Segments + " requested");
        Field("Resume", job.Ranged ? "Validated byte ranges" : "Unconfirmed · may restart");
        if (job.Error != null) Field("Last issue", job.Error);
        if (job.ActualHash != null)
        {
            Surface.Section(panel, string.IsNullOrEmpty(job.ExpectedHash) ? "SHA-256 digest" : job.ExpectedHash.Equals(job.ActualHash, StringComparison.OrdinalIgnoreCase) ? "SHA-256 verified" : "SHA-256 mismatch");
            panel.Children.Add(new TextBox { Text = job.ActualHash, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 12 });
        }
        if (sessions.ContainsKey(row) || job.State == DownloadState.Paused)
        {
            var segments = new StackPanel();
            foreach (var (part, i) in job.Parts.Select((p, i) => (p, i)))
            {
                var f = new FileInfo(Path.Combine(Cache(job), job.Id.ToString("N"), i + ".part"));
                try
                {
                    var bytes = f.Exists ? f.Length : 0;
                    segments.Children.Add(new TextBlock { Text = $"Part {i + 1}   ·   {bytes:N0} / {part.End - part.Start + 1:N0} bytes", Margin = new Thickness(0, 6, 0, 3) });
                    segments.Children.Add(new ProgressBar { Value = 100d * bytes / Math.Max(1, part.End.GetValueOrDefault() - part.Start + 1) });
                }
                catch (IOException) { }
            }
            var exp = new Expander { Header = "Connection progress", Content = segments, Margin = new Thickness(0, 10, 0, 14) };
            exp.SetResourceReference(ForegroundProperty, "Ink");
            panel.Children.Add(exp);
        }
        if (row.Samples.Count >= 2)
        {
            var peak = Math.Max(1, row.Samples.Max());
            Surface.Section(panel, $"Speed history   ·   peak {DownloadRow.Format((long)peak)}/s");
            var graph = new System.Windows.Shapes.Polyline { StrokeThickness = 2, Height = 68, Width = 505, Stretch = System.Windows.Media.Stretch.None };
            graph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent");
            int i = 0;
            foreach (var speed in row.Samples) graph.Points.Add(new Point(2 + 500.0 * i++ / (row.Samples.Count - 1), 65 - 62 * speed / peak));
            panel.Children.Add(graph);
        }
        if (job.State is DownloadState.Failed or DownloadState.Paused && !sessions.ContainsKey(row))
        {
            panel.Children.Add(new TextBlock { Text = "New URL · reuse requires same path, expected SHA-256 and matching validator" });
            var url = new TextBox(); panel.Children.Add(url);
            var replace = new Button { Content = "Replace URL and retry" }; panel.Children.Add(replace);
            replace.Click += (_, _) =>
            {
                try
                {
                    var next = DownloadRules.ValidateUrl(url.Text.Trim());
                    if (source.GetLeftPart(UriPartial.Path) != next.GetLeftPart(UriPartial.Path) || string.IsNullOrEmpty(job.ExpectedHash))
                        job.Ranged = false;
                    job.ActualHash = null;
                    job.Url = url.Text.Trim(); job.Error = null; job.State = DownloadState.Queued;
                    SaveRow(row); dialog.Close();
                }
                catch { MessageBox.Show(dialog, "Enter a valid HTTP or HTTPS URL."); }
            };
        }
        dialog.ShowDialog();
    }
}
