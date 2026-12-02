using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Hub.App;

/// <summary>Windows 11 acrylic behind the window; false when the OS can't or the user turned transparency off.</summary>
static class GlassBackdrop
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr window, ref Margins margins);
    [StructLayout(LayoutKind.Sequential)] struct Margins { public int Left, Right, Top, Bottom; }

    const int DarkMode = 20, CornerPreference = 33, SystemBackdropType = 38;
    const int RoundCorners = 2, AcrylicBackdrop = 3;
    const int FirstBuildWithBackdrop = 22621; // Windows 11 22H2

    public static bool TryApply(Window window)
    {
        if (Environment.OSVersion.Version.Build < FirstBuildWithBackdrop || !TransparencyEnabled()) return false;
        var handle = new WindowInteropHelper(window).Handle;
        if (HwndSource.FromHwnd(handle) is not { CompositionTarget: { } target }) return false;
        target.BackgroundColor = Colors.Transparent;
        var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        int on = 1, round = RoundCorners, acrylic = AcrylicBackdrop;
        DwmSetWindowAttribute(handle, DarkMode, ref on, sizeof(int));
        DwmSetWindowAttribute(handle, CornerPreference, ref round, sizeof(int));
        return DwmExtendFrameIntoClientArea(handle, ref margins) == 0 && DwmSetWindowAttribute(handle, SystemBackdropType, ref acrylic, sizeof(int)) == 0;
    }

    static bool TransparencyEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("EnableTransparency") is not int value || value != 0;
    }
}
