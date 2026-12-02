using System.Windows;
using System.Windows.Media;

namespace Hub.App;

/// <summary>Styles and brushes from Theme.xaml, looked up from any element under the window's root.</summary>
static class ThemeLookup
{
    public static Style Style(this FrameworkElement theme, string key) => (Style)theme.FindResource(key);
    public static Brush Brush(this FrameworkElement theme, string key) => (Brush)theme.FindResource(key);
}
