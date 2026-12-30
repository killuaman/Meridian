using System.Windows;
using System.Security.Principal;
namespace Meridian.Desktop;
public partial class App : Application
{
    private Mutex? instance;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(true, "Local\\Meridian-" + WindowsIdentity.GetCurrent().User!.Value, out var first);
        if (!first) { Shutdown(); return; }
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => WindowBrand.Apply((Window)sender)));
        try { MainWindow = new MainWindow(); MainWindow.Show(); }
        catch { MessageBox.Show("Meridian could not open its local data. Check available disk space and your Windows account permissions.", "Meridian"); Shutdown(1); }
    }
    protected override void OnExit(ExitEventArgs e) { instance?.Dispose(); base.OnExit(e); }
}
