using System.Windows;
using Gym.UI.Shell;

namespace Gym.UI;

/// <summary>
/// Shared startup for the WPF apps. Normal run: station.json, login, then the app's pages.
/// <c>--smoke-screenshots &lt;dir&gt; --lang en|ar [--theme dark|light]</c>: the CI screenshot mode (see <see cref="SmokeScreenshot"/>).
/// <c>--self-test</c>: loads the native and critical libraries, prints one line per check and exits (see <see cref="SelfTest"/>).
/// <c>--lang en|ar</c> and <c>--theme dark|light</c> alone override the language and theme saved in station.json.
/// </summary>
public static class AppHost
{
    public static int Run(Application app, IReadOnlyList<string> args, AppDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(definition);
        ThemeAssist.Initialize();

        if (SelfTest.IsRequested(args))
        {
            return SelfTest.Run(definition);
        }

        if (SmokeScreenshot.IsRequested(args))
        {
            return SmokeScreenshot.Run(app, args, definition);
        }

        AppLanguage? language;
        try
        {
            language = AppLanguages.FromArgs(args);
        }
        catch (ArgumentException)
        {
            language = null;
        }

        AppTheme? theme;
        try
        {
            theme = AppThemes.FromArgs(args);
        }
        catch (ArgumentException)
        {
            theme = null;
        }

        // v0.8: the PC's fingerprint reader (ZKTeco SDK when installed), before the pages that follow it.
        Hardware.FingerprintDevice.UseInstalledReader(definition.FingerprintReader);
        var window = new StationWindow(definition, StationServices.ForServer(app: definition), language, theme);

        // An unexpected error in a screen shows as a red toast instead of closing the app.
        app.DispatcherUnhandledException += (_, e) =>
        {
            window.Overlay.ShowError(e.Exception);
            e.Handled = true;
        };
        return app.Run(window);
    }
}
