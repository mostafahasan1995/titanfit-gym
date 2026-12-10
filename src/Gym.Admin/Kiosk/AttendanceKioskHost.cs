using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Gym.Client;
using Gym.UI;
using Gym.UI.Attendance;
using Gym.UI.Controls;
using Gym.UI.Hardware;
using Gym.UI.Station;

namespace Gym.Admin.Kiosk;

/// <summary>
/// <c>Gym.Admin.exe --attendance-kiosk</c> (H1 decision 9): the staff attendance kiosk on the server PC, where the
/// fingerprint reader sits at the admin desk and nobody is signed in. No login: it uses the kiosk endpoints that answer
/// this PC only (<c>KioskPunchAsync</c>, <c>GetKioskTodayAsync</c>, <c>GetKioskFingerprintsAsync</c>; 403
/// <c>local_only</c> from any other PC, shown as a clear message, like a server that does not answer). The Server setup
/// adds the Start menu shortcut "TitanFit Attendance". One per Windows session; the language and the theme are the PC's
/// (station.json; the EN / عربي and theme switches save them). Full screen with the button, Esc leaves it.
/// <para>
/// <c>Gym.Admin.exe --attendance-kiosk --check</c>: no window; asks the kiosk endpoints once and prints the result
/// (exit code 0, or 1 when the server does not answer or refuses), like the rate reminder's check.
/// </para>
/// </summary>
internal static class AttendanceKioskHost
{
    public const string Flag = "--attendance-kiosk";
    public const string CheckFlag = "--check";

    /// <summary>The station name of the punches made here when station.json names none.</summary>
    public const string DefaultStation = "Admin desk";

    /// <summary>
    /// The reader at the admin desk (v0.8: the ZKTeco ZK9500 through ZKTeco's SDK when installed, held while the kiosk is
    /// open; "not connected" without it, and in the smoke screenshots).
    /// </summary>
    public static IFingerprintReader FingerprintReader => FingerprintDevice.Reader;

    public static bool IsRequested(IReadOnlyList<string> args) => args.Any(a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));

    public static int Run(Application app, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(args);
        var store = new StationSettingsStore(StationSettingsStore.DefaultPath);
        var settings = store.Load();
        if (args.Any(a => string.Equals(a, CheckFlag, StringComparison.OrdinalIgnoreCase)))
        {
            return Check(settings);
        }

        using var single = new Mutex(initiallyOwned: true, @"Local\TitanFit.AttendanceKiosk", out var first);
        if (!first)
        {
            return 0; // already open in this Windows session
        }

        UiLanguage.Current = TryRead(() => AppLanguages.FromArgs(args)) ?? settings.Language;
        UiTheme.Current = TryRead(() => AppThemes.FromArgs(args)) ?? settings.Theme;
        var api = new GymApiClient(new HttpClient { BaseAddress = settings.ServerUri, Timeout = TimeSpan.FromSeconds(15) });
        var station = string.IsNullOrWhiteSpace(settings.StationName) ? DefaultStation : settings.StationName.Trim();
        FingerprintDevice.UseInstalledReader(keepOpen: true);
        var view = CreateView(new ServerPcKioskBackend(api), station, isSample: false, store);
        var window = new KioskWindow(view, UiScale.DefaultReference, closesOnLeave: false);
        window.Loaded += async (_, _) => await view.LoadAsync().ConfigureAwait(true);
        app.ShutdownMode = ShutdownMode.OnMainWindowClose;

        // A kiosk must keep waiting: an unexpected error is shown on the card instead of closing the window.
        app.DispatcherUnhandledException += (_, e) =>
        {
            view.ShowProblem(KioskProblem.Failed, e.Exception.Message);
            e.Handled = true;
        };
        return app.Run(window);
    }

    /// <summary>The kiosk with the logo and title, the server problems banner, EN / عربي and the theme in the header.</summary>
    internal static StaffKioskView CreateView(IKioskBackend backend, string station, bool isSample, StationSettingsStore? store)
    {
        var view = new StaffKioskView(backend, FingerprintReader, () => station, isSample)
        {
            ShowsTitle = true,
            ShowsLoadProblems = true,
        };
        view.HeaderExtra = HeaderControls(view, store);
        return view;
    }

    /// <summary>The theme switch and EN / عربي, like the login screen; a change is saved in station.json (not in the smoke screenshots).</summary>
    private static StackPanel HeaderControls(StaffKioskView view, StationSettingsStore? store)
    {
        var group = "KioskLanguage" + Guid.NewGuid().ToString("N");
        var english = new RadioButton { Content = "EN", GroupName = group, IsChecked = UiLanguage.Current == AppLanguage.English };
        var arabic = new RadioButton { Content = "عربي", GroupName = group, IsChecked = UiLanguage.Current == AppLanguage.Arabic, Margin = new Thickness(4, 0, 0, 0) };
        english.SetResourceReference(FrameworkElement.StyleProperty, "Lang.Toggle");
        arabic.SetResourceReference(FrameworkElement.StyleProperty, "Lang.Toggle");
        void SetLanguage(AppLanguage language)
        {
            if (UiLanguage.Current == language)
            {
                return;
            }

            UiLanguage.Current = language;
            view.ApplyLanguage();
            if (store is { Exists: true })
            {
                store.TrySave(store.Load() with { Language = language });
            }
        }

        english.Checked += (_, _) => SetLanguage(AppLanguage.English);
        arabic.Checked += (_, _) => SetLanguage(AppLanguage.Arabic);
        var languages = new StackPanel { Orientation = Orientation.Horizontal };
        languages.Children.Add(english);
        languages.Children.Add(arabic);
        var languageBox = new Border { Padding = new Thickness(4), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Child = languages };
        languageBox.SetResourceReference(Border.BackgroundProperty, "Brush.Panel");
        languageBox.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");

        var theme = new ThemeSwitch { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        theme.ThemeRequested += (_, chosen) =>
        {
            UiTheme.Current = chosen;
            if (store is { Exists: true })
            {
                store.TrySave(store.Load() with { Theme = chosen });
            }
        };

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(theme);
        row.Children.Add(languageBox);
        return row;
    }

    /// <summary>One look at the kiosk endpoints, printed (the install smoke test runs it on the server PC).</summary>
    private static int Check(StationSettings settings)
    {
        Console.WriteLine($"Attendance kiosk check: server {settings.ServerUri}");
        try
        {
            using var http = new HttpClient { BaseAddress = settings.ServerUri, Timeout = TimeSpan.FromSeconds(20) };
            var api = new GymApiClient(http);
            var today = Task.Run(() => api.GetKioskTodayAsync()).GetAwaiter().GetResult();
            Console.WriteLine(FormattableString.Invariant(
                $"PASS  kiosk today: {today.Date:yyyy-MM-dd}, {today.PresentCount} in now, {today.Recent.Count} recent punches"));
            var templates = Task.Run(() => api.GetKioskFingerprintsAsync()).GetAwaiter().GetResult();
            Console.WriteLine(FormattableString.Invariant($"PASS  kiosk fingerprints: {templates.Count} staff templates"));
            return 0;
        }
#pragma warning disable CA1031 // Printed; the exit code says it failed.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            var code = ex is GymApiException { Code: { } c } ? $" ({c})" : "";
            Console.WriteLine($"FAIL  kiosk: {ex.GetType().Name}{code}: {ex.Message}");
            return 1;
        }
    }

    private static T? TryRead<T>(Func<T?> read)
        where T : struct
    {
        try
        {
            return read();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
