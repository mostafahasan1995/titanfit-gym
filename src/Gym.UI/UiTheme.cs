using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace Gym.UI;

/// <summary>The colour theme of a station. Deep Teal (dark) is the default; each PC keeps its own in station.json.</summary>
public enum AppTheme
{
    Dark,
    Light,
}

public static class AppThemes
{
    /// <summary>The command line option: <c>--theme dark|light</c>.</summary>
    public const string Flag = "--theme";

    /// <summary>Parses "dark" (also "deep-teal") or "light".</summary>
    public static AppTheme Parse(string value) => TryParse(value, out var theme)
        ? theme
        : throw new ArgumentException($"Unknown theme '{value}'. Use dark or light.", nameof(value));

    public static bool TryParse(string? value, out AppTheme theme)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "dark" or "deep-teal" or "deepteal":
                theme = AppTheme.Dark;
                return true;
            case "light":
                theme = AppTheme.Light;
                return true;
            default:
                theme = AppTheme.Dark;
                return false;
        }
    }

    /// <summary>"dark" or "light" (station.json, file names of the smoke screenshots).</summary>
    public static string ToCode(this AppTheme theme) => theme == AppTheme.Light ? "light" : "dark";

    /// <summary>Reads <c>--theme dark|light</c> from the command line. Missing means null.</summary>
    public static AppTheme? FromArgs(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        for (var i = 0; i < args.Count; i++)
        {
            if (string.Equals(args[i], Flag, StringComparison.OrdinalIgnoreCase))
            {
                return i + 1 < args.Count
                    ? Parse(args[i + 1])
                    : throw new ArgumentException($"{Flag} needs a value: dark or light.");
            }
        }

        return null;
    }
}

/// <summary>
/// The theme the UI shows now. Every colour is a <c>DynamicResource</c> token (Themes/Colors.xaml), so switching puts
/// the Light dictionary (Themes/Light.xaml) on top of the app resources and of every attached root (the window content,
/// see <see cref="Attach"/>), or takes it off for Deep Teal, and the whole window follows at once (no restart). Code
/// that copied a colour (the dashboard chart) gets <see cref="Shell.IShellPage.OnThemeChanged"/>.
/// </summary>
public sealed class UiTheme : INotifyPropertyChanged
{
    /// <summary>Colours and logo of the Light theme.</summary>
    public const string LightSource = "pack://application:,,,/Gym.UI;component/Themes/Light.xaml";

    private static readonly ConditionalWeakTable<FrameworkElement, ThemeOverlay> RootOverlays = new();
    private static readonly List<WeakReference<FrameworkElement>> Roots = [];
    private static ThemeOverlay? appOverlay;
    private AppTheme theme;

    private UiTheme()
    {
    }

    public static UiTheme Instance { get; } = new();

    /// <summary>Setting it applies the theme to the running app.</summary>
    public static AppTheme Current
    {
        get => Instance.theme;
        set => Instance.Theme = value;
    }

    /// <summary>Raised after the theme changed.</summary>
    public static event EventHandler? Changed;

    public event PropertyChangedEventHandler? PropertyChanged;

    public AppTheme Theme
    {
        get => theme;
        set
        {
            if (theme == value)
            {
                return;
            }

            theme = value;
            ApplyToApplication(value);
            ApplyToRoots(value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Theme)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsLight)));
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsLight => theme == AppTheme.Light;

    /// <summary>
    /// Gives an element tree its own copy of the theme (the Light dictionary in its Resources while Light is on) and
    /// keeps it in step with the switch. The window does this for its content: app resource changes reach only the
    /// trees of Windows, and the content is also rendered on its own (the smoke screenshots host it without a Window).
    /// </summary>
    public static void Attach(FrameworkElement root)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (RootOverlays.TryGetValue(root, out _))
        {
            return;
        }

        var overlay = new ThemeOverlay(root.Resources, CreateLight);
        RootOverlays.Add(root, overlay);
        Roots.RemoveAll(r => !r.TryGetTarget(out _));
        Roots.Add(new WeakReference<FrameworkElement>(root));
        overlay.Apply(Current);
    }

    private static ResourceDictionary CreateLight() => new() { Source = new Uri(LightSource, UriKind.Absolute) };

    private static void ApplyToRoots(AppTheme theme)
    {
        foreach (var reference in Roots)
        {
            if (reference.TryGetTarget(out var root) && RootOverlays.TryGetValue(root, out var overlay))
            {
                overlay.Apply(theme);
            }
        }
    }

    private static void ApplyToApplication(AppTheme theme)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        if (appOverlay is null || !ReferenceEquals(appOverlay.Resources, app.Resources))
        {
            appOverlay = new ThemeOverlay(app.Resources, CreateLight);
        }

        appOverlay.Apply(theme);
    }
}

/// <summary>
/// Puts the Light dictionary on top of a resource dictionary (the last merged dictionary wins) or takes it off again.
/// Everything bound with <c>DynamicResource</c> under it updates at once.
/// </summary>
internal sealed class ThemeOverlay(ResourceDictionary resources, Func<ResourceDictionary> createLight)
{
    private ResourceDictionary? light;

    public ResourceDictionary Resources { get; } = resources;

    public bool IsLight => light is not null && Resources.MergedDictionaries.Contains(light);

    public void Apply(AppTheme theme)
    {
        if (theme == AppTheme.Light && !IsLight)
        {
            light ??= createLight();
            Resources.MergedDictionaries.Add(light);
        }
        else if (theme == AppTheme.Dark && light is not null)
        {
            Resources.MergedDictionaries.Remove(light);
        }
    }
}
