using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Gym.UI;

/// <summary>
/// Asks Windows 10/11 for a title bar in the theme's colour: dark (#111317) for Deep Teal, light (#F4F8F9, the Light
/// background) for Light; it follows the theme switch. Ignored where unsupported.
/// </summary>
public static class TitleBarColors
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmCaptionColor = 35;
    private const int DarkCaption = 0x00171311; // #111317 as 0x00BBGGRR
    private const int LightCaption = 0x00F9F8F4; // #F4F8F9 as 0x00BBGGRR

    public static void Apply(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(window).Handle;
            void OnThemeChanged(object? sender, EventArgs e) => Set(handle, UiTheme.Current);
            Set(handle, UiTheme.Current);
            UiTheme.Changed += OnThemeChanged;
            window.Closed += (_, _) => UiTheme.Changed -= OnThemeChanged;
        };
    }

    private static void Set(IntPtr handle, AppTheme theme)
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var dark = theme == AppTheme.Dark ? 1 : 0;
        var color = theme == AppTheme.Dark ? DarkCaption : LightCaption;
        _ = DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref dark, sizeof(int));
        _ = DwmSetWindowAttribute(handle, DwmCaptionColor, ref color, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
