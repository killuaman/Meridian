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
    private Forms.NotifyIcon? alert;
    private void Notify(string state)
    {
        try
        {
            alert ??= new Forms.NotifyIcon { Icon = System.Drawing.SystemIcons.Information, Visible = true, Text = "Meridian" };
            alert.ShowBalloonTip(3500, "Meridian", "Download " + state.ToLowerInvariant(), Forms.ToolTipIcon.Info);
        }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private void SetupView()
    {
        Search.TextChanged += (_,_) => UpdateView();
        Views.SelectionChanged += (_,_) => { if (Views.SelectedItem != null) UpdateView(); };
        Downloads.MouseDoubleClick += Inspect_Click;
        AllowDrop = true;
        Drop += (_,e) => { if (e.Data.GetData(DataFormats.Text) is string text) Batch(text); };
        PreviewKeyDown += (_,e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            switch(e.Key)
            {
                case Key.F: Search.Focus(); Search.SelectAll(); break;
                case Key.N: Add_Click(this,e); break;
                case Key.B: Batch_Click(this,e); break;
                default: return;
            }
            e.Handled = true;
        };
        Activated += (_,_) => { if (settings.AutoTheme) ApplyTheme(); };
        UpdateView();
    }
    private void UpdateView()
    {
        if (dirty)
        {
            dirty = false;
            var names = new [] {"All downloads","Active","Queued","Paused","Completed","Failed","Cancelled","Scheduled"}
                .Concat(Rows.Select(x=>"Type · "+x.Category).Distinct().Order())
                .Concat(Rows.Select(x=>"Queue · "+x.Queue).Distinct().Order()).ToList();
            if (!Views.Items.Cast<string>().SequenceEqual(names))
            {
                var previous = Views.SelectedItem as string;
                Views.ItemsSource = names;
                Views.SelectedIndex = Math.Max(0,names.IndexOf(previous ?? ""));
            }
        }
        var filter = Views.SelectedItem as string ?? "All downloads";
        var query = Search.Text.Trim();
        var view = CollectionViewSource.GetDefaultView(Rows);
        view.Filter = item =>
        {
            var r = (DownloadRow)item;
            var matches = filter switch {
                "All downloads" => true,
                "Active" => r.Job.State == DownloadState.Downloading,
                "Scheduled" => r.Job.State == DownloadState.Queued && r.Job.StartAt > DateTimeOffset.Now,
                _ => filter == r.State || filter == "Type · "+r.Category || filter == "Queue · "+r.Queue
            };
            return matches && (query.Length == 0 || $"{r.Name} {r.Category} {r.Queue} {new Uri(r.Job.Url).Host}".Contains(query,StringComparison.OrdinalIgnoreCase));
        };
        Empty.Visibility = view.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        Summary.Text = $"{Downloads.Items.Count} shown   /   {Rows.Count} total      ·      {sessions.Count} active      ·      {Rows.Count(r=>r.Job.State == DownloadState.Completed)} complete      ·      Ctrl+F Search    Ctrl+B Batch";
    }
    private bool ConfirmNew(string url) => !Rows.Any(r=>r.Job.Url==url) ||
        MessageBox.Show(this,"This URL is already in your history. Add another copy?","Duplicate download",MessageBoxButton.YesNo)==MessageBoxResult.Yes;

    private void Batch_Click(object sender, RoutedEventArgs e) => Batch("");
    private void Batch(string initial)
    {
        var dialog = new Window { Owner=this, Title="Batch · One URL per line", Width=600, Height=450, WindowStartupLocation=WindowStartupLocation.CenterOwner };
        var panel = new DockPanel { Margin=new Thickness(18) };
        var input = new TextBox { Text=initial, AcceptsReturn=true, VerticalScrollBarVisibility=ScrollBarVisibility.Auto, MaxLength=200000 };
        var tools = new WrapPanel();
        DockPanel.SetDock(tools,Dock.Bottom);
        panel.Children.Add(tools); panel.Children.Add(input); dialog.Content=panel;
        void Action(string label, Action action)
        {
            var button = new Button {Content=label}; tools.Children.Add(button);
            button.Click += (_,_) => {try { action(); } catch { MessageBox.Show(dialog,"Check the input or file permissions."); }};
        }
        Action("Paste",()=>input.Text=Clipboard.GetText());
        Action("Import .txt",()=>{
            var picker=new Microsoft.Win32.OpenFileDialog {Filter="Text files|*.txt"};
            if (picker.ShowDialog(dialog)==true && new FileInfo(picker.FileName).Length <= 200000) input.Text=File.ReadAllText(picker.FileName);
        });
        Action("Review list",()=>{
            var links=input.Text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct().ToArray();
            if (links.Length is 0 or >100) {MessageBox.Show(dialog,"Enter 1–100 URLs.");return;}
            foreach(var link in links) DownloadRules.ValidateUrl(link);
            dialog.Close();
            foreach(var link in links)
            {
                try { if (!AddDownload(link)) break; }
                catch { MessageBox.Show(this,"Unable to save the download.");break; }
            }
        });
        dialog.ShowDialog();
    }

    private void Inspect_Click(object sender,RoutedEventArgs e)
    {
        if (Selected is not {} row) return;
        var job=row.Job;
        var dialog=new Window { Owner=this,Title="Download details",Width=610,Height=515,WindowStartupLocation=WindowStartupLocation.CenterOwner };
        var panel=new StackPanel {Margin=new Thickness(22)};
        dialog.Content=new ScrollViewer {Content=panel};
        var source=new Uri(job.Url);
        var lines=new List<string> {row.Name, $"{row.State}   ·   {row.Progress}   ·   {row.Queue}",source.GetLeftPart(UriPartial.Authority),job.Destination,
            job.Ranged ? "Server accepted validated ranges" : "Resume unconfirmed · may restart", $"Requested connections: {job.Segments}",
            job.Error ?? "", "SHA-256: "+(job.ActualHash ?? "Pending")};
        if (sessions.ContainsKey(row) || job.State==DownloadState.Paused)
        {
            foreach(var (part,i) in job.Parts.Select((p,i)=>(p,i)))
            {
                var f=new FileInfo(Path.Combine(Cache,job.Id.ToString("N"),i+".part"));
                try { lines.Add($"Part {i+1}   ·   {(f.Exists?f.Length:0):N0} / {part.End-part.Start+1:N0} bytes"); }
                catch(IOException) { }
            }
        }
        panel.Children.Add(new TextBox {Text=string.Join(Environment.NewLine,lines),IsReadOnly=true,TextWrapping=TextWrapping.Wrap});
        if (job.State is DownloadState.Failed or DownloadState.Paused && !sessions.ContainsKey(row))
        {
            panel.Children.Add(new TextBlock {Text="New authorized URL · changing site or path restarts the download"});
            var url=new TextBox(); panel.Children.Add(url);
            var replace=new Button {Content="Replace URL and retry"}; panel.Children.Add(replace);
            replace.Click+=(_,_)=>{
                try {
                    var next=DownloadRules.ValidateUrl(url.Text.Trim());
                    if (source.GetLeftPart(UriPartial.Path)!=next.GetLeftPart(UriPartial.Path)) job.Ranged=false;
                    job.Url=url.Text.Trim(); job.Error=null; job.State=DownloadState.Queued;
                    SaveRow(row); dialog.Close();
                } catch {MessageBox.Show(dialog,"Enter a valid HTTP or HTTPS URL.");}
            };
        }
        dialog.ShowDialog();
    }
}
