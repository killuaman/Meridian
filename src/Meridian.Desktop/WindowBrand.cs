using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Meridian.Desktop;

internal static class WindowBrand
{
    private const int ImmersiveDarkMode = 20, BorderColor = 34, CaptionColor = 35, TextColor = 36;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    internal static void Apply(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041)) return;
        void Set(int attribute, int value) => DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int));
        int ColorRef(string key)
        {
            var c = ((SolidColorBrush)window.FindResource(key)).Color;
            return c.R | c.G << 8 | c.B << 16;
        }
        var panel = ((SolidColorBrush)window.FindResource("Panel")).Color;
        var contrast = SystemParameters.HighContrast;
        Set(ImmersiveDarkMode, !contrast && panel.R < 128 ? 1 : 0);
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
        Set(CaptionColor, contrast ? -1 : ColorRef("Panel"));
        Set(TextColor, contrast ? -1 : ColorRef("Ink"));
        Set(BorderColor, contrast ? -1 : ColorRef("Line"));
    }
}
