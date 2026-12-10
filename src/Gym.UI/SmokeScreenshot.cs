using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Gym.Client.Sample;
using Gym.UI.Shell;

namespace Gym.UI;

/// <summary>
/// <c>--smoke-screenshots &lt;dir&gt; [--lang en|ar] [--theme dark|light] [--screen 1366x768@125]</c>: runs the app on
/// <see cref="SampleGymApi"/> (no server) in the theme given (default dark), renders the login screen, the server settings
/// dialog, every page of the app (and its extra smoke states), the control gallery, a dialog and the first page after a
/// live switch to the other theme offscreen at each test screen (<see cref="SmokeScreen.All"/>, or the one given), saves
/// <c>&lt;dir&gt;/&lt;App&gt;-&lt;page&gt;-&lt;lang&gt;-&lt;screen&gt;.png</c> (Light: <c>...-&lt;screen&gt;-light.png</c>) and a manifest
/// <c>&lt;dir&gt;/&lt;App&gt;-&lt;lang&gt;.json</c> (Light: <c>&lt;App&gt;-&lt;lang&gt;-light.json</c>), and exits. Each screenshot also runs <see cref="LayoutAudit"/>: a control outside the window or cut off fails it.
/// A page that throws, a missing translation, a layout problem or a font that did not load fails the run.
/// Exit code 0 = all fine, 1 = something failed, 2 = bad arguments.
/// CI reads the manifest, so a new page gets its screenshots and its layout check without a workflow change.
/// </summary>
public static class SmokeScreenshot
{
    public const string Flag = "--smoke-screenshots";
    public const string ScreenFlag = "--screen";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static bool IsRequested(IReadOnlyList<string> args) =>
        args.Any(a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));

    /// <summary>The manifest file name for an app, language and theme: <c>Reception-en.json</c>, <c>Reception-en-light.json</c>.</summary>
    public static string ManifestName(AppDefinition definition, AppLanguage language, AppTheme theme = AppTheme.Dark)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return $"{definition.Id}-{language.ToCode()}{ThemeSuffix(theme)}.json";
    }

    /// <summary>
    /// The screenshot file name of a page: <c>Reception-check-in-en-1366x768-125.png</c>, in the Light theme
    /// <c>Reception-check-in-en-1366x768-125-light.png</c>.
    /// </summary>
    public static string FileName(AppDefinition definition, string name, AppLanguage language, SmokeScreen screen, AppTheme theme = AppTheme.Dark)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(screen);
        return $"{definition.Id}-{name}-{language.ToCode()}-{screen.Id}{ThemeSuffix(theme)}.png";
    }

    private static string ThemeSuffix(AppTheme theme) => theme == AppTheme.Dark ? "" : "-" + theme.ToCode();

    public static int Run(Application app, IReadOnlyList<string> args, AppDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(definition);

        string folder;
        AppLanguage language;
        AppTheme theme;
        IReadOnlyList<SmokeScreen> screens;
        try
        {
            folder = ReadOutputFolder(args);
            language = AppLanguages.FromArgs(args) ?? AppLanguage.English;
            theme = AppThemes.FromArgs(args) ?? AppTheme.Dark;
            screens = ReadScreens(args);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"Smoke screenshots: {ex.Message}");
            return 2;
        }

        var unhandled = new List<string>();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        app.DispatcherUnhandledException += (_, e) =>
        {
            Console.Error.WriteLine($"Unhandled UI error: {e.Exception}");
            unhandled.Add(e.Exception.GetType().Name + ": " + e.Exception.Message);
            e.Handled = true;
        };
        app.Startup += async (_, _) =>
        {
            var exitCode = 1;
            try
            {
                exitCode = await RunAsync(definition, folder, language, theme, screens, unhandled).ConfigureAwait(true);
            }
#pragma warning disable CA1031 // Report every failure as a failed run.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Console.Error.WriteLine($"Smoke screenshots failed: {ex}");
            }
            finally
            {
                app.Shutdown(exitCode);
            }
        };
        return app.Run();
    }

    private static async Task<int> RunAsync(
        AppDefinition definition, string folder, AppLanguage language, AppTheme theme, IReadOnlyList<SmokeScreen> screens, List<string> unhandled)
    {
        UiTheme.Current = theme;
        Console.WriteLine($"Theme: {theme.ToCode()}");

        // The screenshots show every screen in its final state (no animation in flight), and the layout check sees no
        // element moved by a transition.
        Motion.ForceReduced = true;
        VerifyEmbeddedFont("Font.Heading", FontWeights.Light);
        VerifyEmbeddedFont("Font.Heading", FontWeights.Bold);
        VerifyEmbeddedFont("Font.Heading", FontWeights.ExtraBold);
        VerifyEmbeddedFont("Font.Body", FontWeights.Normal);
        VerifyEmbeddedFont("Font.Body", FontWeights.SemiBold);
        var dpiAwareness = DpiAwareness.Current();
        Console.WriteLine($"DPI awareness: {dpiAwareness}");

        var assemblies = new[] { Assembly.GetEntryAssembly(), typeof(CommonText).Assembly }.Concat(definition.TextAssemblies).OfType<Assembly>().Distinct();
        var textProblems = assemblies.SelectMany(LocalTextAudit.FindProblems).ToList();
        var texts = assemblies.Sum(a => LocalTextAudit.FindTexts(a).Count);
        Console.WriteLine($"Strings checked: {texts}, problems: {textProblems.Count}");
        textProblems.ForEach(p => Console.Error.WriteLine("  Text: " + p));

        var bindings = new BindingErrorListener();
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(bindings);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;

        Directory.CreateDirectory(folder);
        var shots = new List<SmokeShot>();
        foreach (var screen in screens)
        {
            await RunScreenAsync(definition, folder, language, theme, screen, shots).ConfigureAwait(true);
        }

        PresentationTraceSources.DataBindingSource.Listeners.Remove(bindings);
        var layoutProblems = shots.Sum(s => s.LayoutProblems.Count);
        var failed = shots.Count(s => !s.Ok) + textProblems.Count + unhandled.Count;
        var manifest = new SmokeManifest(
            definition.Id, language.ToCode(), theme.ToCode(), failed == 0, dpiAwareness, screens.Select(s => s.Id).ToList(), shots, textProblems, unhandled, bindings.Messages);
        await File.WriteAllTextAsync(Path.Combine(folder, ManifestName(definition, language, theme)), JsonSerializer.Serialize(manifest, Json)).ConfigureAwait(true);

        Console.WriteLine($"{definition.Id} ({language.ToCode()}, {theme.ToCode()}): {shots.Count} screenshots at {screens.Count} screen sizes, {shots.Count(s => !s.Ok)} failed, " +
                          $"{shots.Sum(s => s.ControlsChecked)} controls checked ({shots.Sum(s => s.PrimaryChecked)} primary), {layoutProblems} layout problems, " +
                          $"{textProblems.Count} text problems, {unhandled.Count} unhandled errors, {bindings.Messages.Count} binding warnings.");
        foreach (var warning in bindings.Messages.Take(20))
        {
            Console.WriteLine("  Binding: " + warning);
        }

        return failed == 0 ? 0 : 1;
    }

    /// <summary>Every screen of the app at one screen size, on fresh sample data.</summary>
    private static async Task RunScreenAsync(
        AppDefinition definition, string folder, AppLanguage language, AppTheme theme, SmokeScreen screen, List<SmokeShot> shots)
    {
        var sample = new SampleGymApi();
        if (definition.SampleSetup is { } setup)
        {
            await setup(sample).ConfigureAwait(true);
        }

        var client = screen.Client;
        var services = StationServices.ForSample(sample, definition);
        var window = new StationWindow(definition, services, language, theme);
        var root = window.ScaledRoot;
        window.Content = null;
        var host = new AdornerDecorator { Width = client.Width, Height = client.Height, Child = root };
        using var source = CreateHiddenSource(host, client);
        Console.WriteLine($"Screen {screen}: window content {client.Width}x{client.Height} logical px, UI {root}");

        async Task CaptureAsync(string name, Exception? error = null)
        {
            await SettleAsync(host, client).ConfigureAwait(true);
            var file = FileName(definition, name, language, screen, theme);
            Save(host, Path.Combine(folder, file), screen);
            var layout = LayoutAudit.Check(host);
            var ok = error is null && layout.Ok;
            shots.Add(new SmokeShot(name, screen.Id, file, ok, error?.ToString(), layout.Checked, layout.Primary, layout.Problems));
            Console.WriteLine(error is not null
                ? $"  FAIL {file}: {error.GetType().Name}: {error.Message}"
                : $"  {(layout.Ok ? "OK  " : "FAIL")} {file}: {layout.Checked} controls in bounds check ({layout.Primary} primary), {layout.Problems.Count} problems");
            foreach (var problem in layout.Problems)
            {
                Console.WriteLine($"       layout: {problem}");
            }

            window.Overlay.CloseAll();
        }

        // Login, server settings and (Admin app) the first-run admin form.
        window.Login?.Prefill(SampleGymApi.UsernameFor(AppRoles.Allowed(definition.App)[0]), "");
        await CaptureAsync("login").ConfigureAwait(true);
        _ = window.OpenServerSettingsAsync(firstRun: true);
        await CaptureAsync("server-settings").ConfigureAwait(true);

        // H2 stage 2, Reception and Cafeteria: the server picker (servers found on the LAN, none found, the address typed by
        // hand) and the login screen when the server was not found on the network (working offline goes on).
        if (definition.OpenLocalFirst is not null)
        {
            SampleNetwork.Servers = SampleNetwork.Default;
            _ = window.OpenServerPickerAsync(firstRun: true);
            await CaptureAsync("server-picker").ConfigureAwait(true);
            SampleNetwork.Servers = [];
            _ = window.OpenServerPickerAsync(firstRun: false);
            await CaptureAsync("server-picker-empty").ConfigureAwait(true);
            _ = window.OpenServerPickerAsync(firstRun: false);
            window.Picker?.ShowManual(true, "192.168.1.10");
            await CaptureAsync("server-picker-manual").ConfigureAwait(true);
            SampleNetwork.Servers = SampleNetwork.Default;
            window.Login?.ShowServerNotFound();
            await CaptureAsync("login-server-missing").ConfigureAwait(true);
            window.ShowLogin(null);
        }
        if (definition.App == GymApp.Admin)
        {
            window.Login?.ShowSetup();
            await CaptureAsync("first-admin").ConfigureAwait(true);
            window.ShowLogin(null);
        }

        // Log in with the app's first allowed role, then every page in the sidebar order.
        var username = SampleGymApi.UsernameFor(AppRoles.Allowed(definition.App)[0]);
        var refused = await window.LogInAsync(username, SampleGymApi.SamplePassword).ConfigureAwait(true);
        if (refused is { } message || window.Shell is not { } shell)
        {
            throw new InvalidOperationException($"The sample login as {username} failed: {refused?.En}");
        }

        foreach (var page in definition.Pages.Where(p => p.InPageScreenshots))
        {
            var error = await shell.ShowPageAsync(page).ConfigureAwait(true);
            await CaptureAsync(page.Id, error).ConfigureAwait(true);
        }

        // Local-first stations (Reception, Cafeteria): working offline with changes waiting (the banner, the status), the
        // shift close blocked while offline, and the changes the server refused (the banner and the list). Then online again.
        if (services.SampleSync is { } sync)
        {
            // H2 stage 2: right after the server stopped answering (a router restart) the calm "Reconnecting…" state.
            sync.SimulateReconnecting(2);
            var reconnectError = await shell.ShowPageAsync(definition.Pages[0]).ConfigureAwait(true);
            await CaptureAsync("reconnecting", reconnectError).ConfigureAwait(true);

            sync.SimulateOffline(3);
            var offlineError = await shell.ShowPageAsync(definition.Pages[0]).ConfigureAwait(true);
            await CaptureAsync("offline", offlineError).ConfigureAwait(true);
            foreach (var page in definition.Pages.Where(p => p.Id == "shift-close"))
            {
                var shiftError = await shell.ShowPageAsync(page).ConfigureAwait(true);
                await CaptureAsync(page.Id + "-offline", shiftError).ConfigureAwait(true);
            }

            sync.SimulateAttention(definition.App == GymApp.Cafeteria);
            var attentionError = await shell.ShowPageAsync(definition.Pages[0]).ConfigureAwait(true);
            await CaptureAsync("needs-attention-banner", attentionError).ConfigureAwait(true);
            _ = shell.ShowAttentionAsync();
            await CaptureAsync("needs-attention", attentionError).ConfigureAwait(true);
            sync.SimulateOnline();
        }

        // Extra states of the pages (AppDefinition.SmokeStates).
        foreach (var state in definition.SmokeStates)
        {
            var page = definition.Pages.FirstOrDefault(p => p.Id == state.PageId);
            var error = page is null
                ? new InvalidOperationException($"The smoke state {state.Id} names no page: {state.PageId}.")
                : await shell.ShowPageAsync(page).ConfigureAwait(true);
            if (error is null && shell.CurrentView is { } view)
            {
                try
                {
                    await SettleAsync(host, client).ConfigureAwait(true);
                    await state.Prepare(view).ConfigureAwait(true);
                }
#pragma warning disable CA1031 // Reported as a failed screenshot.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    error = ex;
                }
            }

            await CaptureAsync(state.Id, error).ConfigureAwait(true);
        }

        // Small windows that are not pages (AppDefinition.SmokeWindows), at the bottom right of an empty desktop.
        foreach (var extra in definition.SmokeWindows)
        {
            Exception? error = null;
            FrameworkElement? content = null;
            try
            {
                content = await extra.Create(sample).ConfigureAwait(true);
            }
#pragma warning disable CA1031 // Reported as a failed screenshot.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                error = ex;
            }

            host.Child = Desktop(content, language);
            await CaptureAsync(extra.Id, error).ConfigureAwait(true);
            host.Child = root;
        }

        // The control gallery and a dialog over the first page.
        var galleryError = await shell.ShowExtraAsync(GalleryText.Title, new ControlsGalleryPage(shell.Context)).ConfigureAwait(true);
        await CaptureAsync("controls", galleryError).ConfigureAwait(true);
        var firstError = await shell.ShowPageAsync(definition.Pages[0]).ConfigureAwait(true);
        _ = window.Overlay.ConfirmAsync(CommonText.LogOut, CommonText.SessionExpired, CommonText.LogOut, danger: true);
        window.Overlay.Toast(CommonText.SettingsSaved);
        await CaptureAsync("dialog", firstError).ConfigureAwait(true);

        // The live theme switch (no restart): the first page in the other theme, then back.
        var other = theme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        var before = BackgroundOf(window.Root);
        window.SetTheme(other);
        await SettleAsync(host, client).ConfigureAwait(true);
        await CaptureAsync("theme-switch", CheckThemeSwitch(window, other, before)).ConfigureAwait(true);
        window.SetTheme(theme);

        host.Child = null;
        window.Close();
    }

    private static Color? BackgroundOf(System.Windows.Controls.Panel root) => (root.Background as SolidColorBrush)?.Color;

    /// <summary>After a live switch the window background is the new theme's background, and it changed.</summary>
    private static InvalidOperationException? CheckThemeSwitch(StationWindow window, AppTheme expected, Color? before)
    {
        var want = Application.Current.TryFindResource("Color.Background") as Color?;
        var got = BackgroundOf(window.Root);
        if (UiTheme.Current != expected || want is null || got != want || got == before)
        {
            return new InvalidOperationException(
                $"The live switch to {expected.ToCode()} did not apply: theme {UiTheme.Current.ToCode()}, background {got} (was {before}, expected {want}).");
        }

        return null;
    }

    /// <summary>A plain desktop with a small window at the bottom right, above the taskbar (like the real one).</summary>
    private static System.Windows.Controls.Grid Desktop(FrameworkElement? window, AppLanguage language)
    {
        var desktop = new System.Windows.Controls.Grid
        {
            UseLayoutRounding = true,
            SnapsToDevicePixels = true,
            Background = new LinearGradientBrush(Color.FromRgb(0x2B, 0x4C, 0x6F), Color.FromRgb(0x0E, 0x1B, 0x2E), 90),
        };
        UiTheme.Attach(desktop); // the window in the theme of the run (Deep Teal or Light)
        if (window is not null)
        {
            // Bottom right of the screen in both languages, like a Windows notification.
            window.FlowDirection = language.ToFlowDirection();
            window.HorizontalAlignment = HorizontalAlignment.Right;
            window.VerticalAlignment = VerticalAlignment.Bottom;
            window.Margin = new Thickness(16);
            desktop.Children.Add(window);
        }

        return desktop;
    }

    private static IReadOnlyList<SmokeScreen> ReadScreens(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count; i++)
        {
            if (string.Equals(args[i], ScreenFlag, StringComparison.OrdinalIgnoreCase))
            {
                return i + 1 < args.Count && SmokeScreen.TryParse(args[i + 1], out var screen)
                    ? [screen]
                    : throw new ArgumentException($"{ScreenFlag} needs a screen like 1366x768@125 (pixels and scaling %).");
            }
        }

        return SmokeScreen.All;
    }

    private static string ReadOutputFolder(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count; i++)
        {
            if (string.Equals(args[i], Flag, StringComparison.OrdinalIgnoreCase))
            {
                var path = i + 1 < args.Count ? args[i + 1] : null;
                if (string.IsNullOrWhiteSpace(path) || path.StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"{Flag} needs an output folder, e.g. {Flag} screenshots");
                }

                return Path.GetFullPath(path);
            }
        }

        throw new ArgumentException($"Missing {Flag} <folder>.");
    }

    /// <summary>A hidden window for the content, so Loaded events, focus and layout work like in the real window.</summary>
    private static HwndSource? CreateHiddenSource(AdornerDecorator host, Size client)
    {
        try
        {
            const int WsPopup = unchecked((int)0x80000000);
            const int WsExToolWindow = 0x00000080;
            var source = new HwndSource(new HwndSourceParameters("TITANFIT smoke")
            {
                Width = (int)client.Width,
                Height = (int)client.Height,
                PositionX = -32000,
                PositionY = -32000,
                WindowStyle = WsPopup,
                ExtendedWindowStyle = WsExToolWindow,
            })
            {
                SizeToContent = SizeToContent.Manual,
                RootVisual = host,
            };
            return source;
        }
#pragma warning disable CA1031 // Without a window the content still renders; only Loaded events are missing.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Console.WriteLine($"No hidden window ({ex.Message}); rendering without one.");
            return null;
        }
    }

    /// <summary>Lets bindings, templates, Loaded handlers and queued work run, then lays out again.</summary>
    private static async Task SettleAsync(FrameworkElement host, Size client)
    {
        for (var i = 0; i < 4; i++)
        {
            host.Measure(client);
            host.Arrange(new Rect(client));
            host.UpdateLayout();
            await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        }
    }

    /// <summary>Saves the screen in physical pixels: 1093 x 534 logical at 125 % is a 1366 x 668 PNG, like on the gym PC.</summary>
    private static void Save(FrameworkElement host, string path, SmokeScreen screen)
    {
        var dpi = 96 * screen.Scale;
        var bitmap = new RenderTargetBitmap(
            (int)Math.Round(host.ActualWidth * screen.Scale), (int)Math.Round(host.ActualHeight * screen.Scale), dpi, dpi, PixelFormats.Pbgra32);
        bitmap.Render(host);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void VerifyEmbeddedFont(string resourceKey, FontWeight weight) =>
        Console.WriteLine($"Font {resourceKey} {weight}: {EmbeddedFontUri(resourceKey, weight)}");

    /// <summary>
    /// The file of an embedded font; throws when it did not load (WPF would silently fall back to a system font).
    /// Also used by <see cref="SelfTest"/>.
    /// </summary>
    internal static string EmbeddedFontUri(string resourceKey, FontWeight weight)
    {
        var family = (FontFamily)Application.Current.FindResource(resourceKey);
        var typeface = new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal);
        if (!typeface.TryGetGlyphTypeface(out var glyphs))
        {
            throw new InvalidOperationException($"Font {resourceKey} ({weight}) could not be loaded.");
        }

        var uri = glyphs.FontUri.ToString();
        if (!uri.Contains("Fonts/", StringComparison.OrdinalIgnoreCase) || uri.Contains("Windows", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Font {resourceKey} ({weight}) fell back to a system font: {uri}");
        }

        return uri;
    }

    private sealed record SmokeShot(
        string Name, string Screen, string File, bool Ok, string? Error, int ControlsChecked, int PrimaryChecked, IReadOnlyList<string> LayoutProblems);

    private sealed record SmokeManifest(
        string App,
        string Language,
        string Theme,
        bool Ok,
        string DpiAwareness,
        IReadOnlyList<string> Screens,
        IReadOnlyList<SmokeShot> Screenshots,
        IReadOnlyList<string> TextProblems,
        IReadOnlyList<string> UnhandledErrors,
        IReadOnlyList<string> BindingWarnings);

    /// <summary>Collects WPF binding errors (printed as warnings; they do not fail the run).</summary>
    private sealed class BindingErrorListener : TraceListener
    {
        private readonly HashSet<string> seen = [];

        public List<string> Messages { get; } = [];

        public override void Write(string? message)
        {
        }

        public override void WriteLine(string? message)
        {
            if (message is { Length: > 0 } && Messages.Count < 200 && seen.Add(message))
            {
                Messages.Add(message);
            }
        }
    }
}

/// <summary>
/// A test screen of the smoke screenshots: pixels and Windows display scaling. The window content is the screen in
/// logical px minus the taskbar (48) and the title bar of a maximized window (32): 1366 x 768 at 125 % is 1093 x 534.
/// </summary>
public sealed record SmokeScreen(int PixelWidth, int PixelHeight, int ScalePercent)
{
    public const double TaskbarHeight = 48;
    public const double TitleBarHeight = 32;

    /// <summary>The sizes the owner's PCs may have: 1366 x 768 at 100 % and 125 %, 1920 x 1080 at 125 % and 100 %.</summary>
    public static IReadOnlyList<SmokeScreen> All { get; } =
    [
        new(1366, 768, 100),
        new(1366, 768, 125),
        new(1920, 1080, 125),
        new(1920, 1080, 100),
    ];

    public double Scale => ScalePercent / 100.0;

    /// <summary>The maximized window's content area in logical px.</summary>
    public Size Client => new(
        Math.Round(PixelWidth / Scale),
        Math.Round(PixelHeight / Scale) - TaskbarHeight - TitleBarHeight);

    /// <summary>"1366x768-125": part of the file names.</summary>
    public string Id => FormattableString.Invariant($"{PixelWidth}x{PixelHeight}-{ScalePercent}");

    public override string ToString() => FormattableString.Invariant($"{PixelWidth}x{PixelHeight} at {ScalePercent} %");

    /// <summary>Reads "1366x768@125" (or "1366x768-125", or "1920x1080" = 100 %).</summary>
    public static bool TryParse(string? text, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out SmokeScreen? screen)
    {
        screen = null;
        var parts = (text ?? "").Trim().Split(['x', 'X', '@', '-'], StringSplitOptions.TrimEntries);
        if (parts.Length is < 2 or > 3
            || !int.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var width)
            || !int.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var height))
        {
            return false;
        }

        var percent = 100;
        if (parts.Length == 3 && !int.TryParse(parts[2].TrimEnd('%'), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out percent))
        {
            return false;
        }

        if (width < 640 || height < 480 || percent is < 100 or > 300)
        {
            return false;
        }

        screen = new SmokeScreen(width, height, percent);
        return true;
    }
}
