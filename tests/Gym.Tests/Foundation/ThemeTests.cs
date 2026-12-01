using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Gym.Tests.Cafeteria;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Tests.Foundation;

/// <summary>
/// The two themes (docs/PLAN.md, "UI and theme"): the same tokens in Deep Teal and Light, readable contrast, the live
/// switch, the parts that stay dark, the switch control and the command line and file names of the smoke screenshots.
/// The colour dictionaries are read from src/Gym.UI/Themes, so the test checks the real XAML values.
/// </summary>
public sealed class ThemeTests
{
    /// <summary>WCAG: body text 4.5:1, large text and icons 3:1.</summary>
    private const double Text = 4.5;
    private const double Large = 3.0;

    [Fact]
    public void The_theme_is_read_from_the_command_line()
    {
        Assert.Equal(AppTheme.Light, AppThemes.FromArgs(["--smoke-screenshots", "out", "--theme", "light"]));
        Assert.Equal(AppTheme.Dark, AppThemes.FromArgs(["--THEME", "Dark"]));
        Assert.Null(AppThemes.FromArgs(["--lang", "ar"]));
        Assert.Throws<ArgumentException>(() => AppThemes.FromArgs(["--theme", "blue"]));
        Assert.Throws<ArgumentException>(() => AppThemes.FromArgs(["--theme"]));
        Assert.Equal("light", AppTheme.Light.ToCode());
        Assert.Equal("dark", AppTheme.Dark.ToCode());
    }

    [Fact]
    public void Light_screenshots_and_manifests_carry_the_theme_in_their_names()
    {
        var app = new AppDefinition
        {
            App = GymApp.Reception,
            AppName = new LocalText("Reception", "الاستقبال"),
            NavLabel = new LocalText("Menu", "القائمة"),
            DefaultStationName = "Reception 1",
            Pages = [],
        };
        var screen = new SmokeScreen(1920, 1080, 100);

        Assert.Equal("Reception-check-in-ar-1920x1080-100.png", SmokeScreenshot.FileName(app, "check-in", AppLanguage.Arabic, screen));
        Assert.Equal("Reception-check-in-ar-1920x1080-100-light.png", SmokeScreenshot.FileName(app, "check-in", AppLanguage.Arabic, screen, AppTheme.Light));
        Assert.Equal("Reception-en.json", SmokeScreenshot.ManifestName(app, AppLanguage.English));
        Assert.Equal("Reception-en-light.json", SmokeScreenshot.ManifestName(app, AppLanguage.English, AppTheme.Light));
    }

    [Fact]
    public void Both_themes_have_the_same_tokens() => Sta.Run(() =>
    {
        var dark = LoadTheme("Colors.xaml");
        var light = LoadTheme("Colors.Light.xaml");

        var darkKeys = dark.Keys.Cast<string>().Order(StringComparer.Ordinal).ToList();
        var lightKeys = light.Keys.Cast<string>().Order(StringComparer.Ordinal).ToList();

        Assert.Equal(darkKeys, lightKeys);
        Assert.True(darkKeys.Count > 80, $"{darkKeys.Count} tokens");
        foreach (var key in darkKeys)
        {
            Assert.Equal(dark[key]!.GetType(), light[key]!.GetType());
        }
    });

    [Fact]
    public void Light_text_and_icons_are_readable_on_every_light_surface() => Sta.Run(() =>
    {
        var c = TokenColors(LoadTheme("Colors.Light.xaml"));
        var problems = new List<string>();

        // The surfaces are light, the sidebar stays dark teal.
        Assert.True(Luminance(c["Background"]) > 0.8 && Luminance(c["Panel"]) > 0.8 && Luminance(c["Panel2"]) > 0.7);
        Assert.True(Luminance(c["Sidebar"]) < 0.05);

        string[] surfaces = ["Background", "Panel", "Panel2", "Field"];
        foreach (var surface in surfaces)
        {
            foreach (var text in new[] { "Text", "TextSecondary", "TextTertiary", "Accent", "Gold", "Good", "Warning", "Bad" })
            {
                Check(problems, text, surface, c[text], c[surface], Text);
            }

            // Status, accent and gold text on their own soft fill (pills, chips, banners, selected rows).
            foreach (var (text, soft) in new[] { ("Accent", "AccentSoft"), ("Gold", "GoldSoft"), ("Good", "GoodSoft"), ("Warning", "WarningSoft"), ("Bad", "BadSoft") })
            {
                Check(problems, text, $"{soft} on {surface}", c[text], Over(c[soft], c[surface]), Text);
            }

            // Text on a selected row and on hover.
            foreach (var text in new[] { "Text", "TextSecondary" })
            {
                Check(problems, text, $"AccentSoft on {surface}", c[text], Over(c["AccentSoft"], c[surface]), Text);
                Check(problems, text, $"Hover on {surface}", c[text], Over(c["Hover"], c[surface]), Text);
            }
        }

        // Large shapes in the accent ink and turquoise (chart bars, progress) on a panel.
        Check(problems, "AccentInk", "Panel", c["AccentInk"], c["Panel"], Large);
        Check(problems, "Turquoise", "Panel", c["Turquoise"], c["Panel"], Large);

        // Dark text and icons on the bright fills (buttons, badges), like in Deep Teal.
        foreach (var fill in new[] { "AccentFill", "TurquoiseFill", "GoldFill", "GoldLight", "GoldDark", "GoodFill", "WarningFill", "BadFill" })
        {
            Check(problems, "TextOnAccent", fill, c["TextOnAccent"], c[fill], Text);
        }

        // The wordmark ink on the light background.
        Check(problems, "Wordmark", "Background", c["Wordmark"], c["Background"], Text);

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    });

    [Fact]
    public void Deep_teal_text_stays_readable() => Sta.Run(() =>
    {
        var c = TokenColors(LoadTheme("Colors.xaml"));
        var problems = new List<string>();

        foreach (var surface in new[] { "Background", "Panel", "Panel2", "Field" })
        {
            foreach (var text in new[] { "Text", "TextSecondary", "TextTertiary", "Accent", "Gold", "Good", "Warning", "Bad", "Wordmark" })
            {
                Check(problems, text, surface, c[text], c[surface], Text);
            }
        }

        foreach (var fill in new[] { "AccentFill", "TurquoiseFill", "GoldFill", "GoodFill", "WarningFill", "BadFill" })
        {
            Check(problems, "TextOnAccent", fill, c["TextOnAccent"], c[fill], Text);
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    });

    [Fact]
    public void The_light_logo_replaces_the_logo_images() => Sta.Run(() =>
    {
        var logo = LoadTheme("Logo.Light.xaml");

        Assert.IsType<DrawingImage>(logo["Image.Logo"]);
        Assert.IsType<DrawingImage>(logo["Image.LogoMark"]);
        Assert.False(logo.Contains("Image.AppIcon")); // the window icon keeps the dark-background variant
    });

    [Fact]
    public void The_theme_switch_is_live_and_the_dark_parts_stay_dark() => Sta.Run(() =>
    {
        var dark = LoadTheme("Colors.xaml");
        var light = LoadTheme("Colors.Light.xaml");
        var app = new ResourceDictionary();
        app.MergedDictionaries.Add(dark);

        // The window with a panel, and the sidebar with its own Deep Teal resources.
        var panel = new Border();
        var sidebarText = new TextBlock();
        var sidebar = new Border { Resources = LoadTheme("Colors.xaml"), Child = sidebarText };
        var window = new Grid { Resources = app };
        window.Children.Add(panel);
        window.Children.Add(sidebar);
        panel.SetResourceReference(Border.BackgroundProperty, "Brush.Panel");
        sidebarText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        var overlay = new ThemeOverlay(app, () => light);

        Assert.Equal(Hex("#0F2731"), ColorOf(panel.Background));

        overlay.Apply(AppTheme.Light);
        overlay.Apply(AppTheme.Light);
        Assert.True(overlay.IsLight);
        Assert.Equal(2, app.MergedDictionaries.Count);
        Assert.Equal(Hex("#FFFFFF"), ColorOf(panel.Background));
        Assert.Equal(Hex("#EEF7F9"), ColorOf(sidebarText.Foreground));

        overlay.Apply(AppTheme.Dark);
        Assert.False(overlay.IsLight);
        Assert.Single(app.MergedDictionaries);
        Assert.Equal(Hex("#0F2731"), ColorOf(panel.Background));
    });

    [Fact]
    public void The_theme_switch_shows_the_theme_on_and_asks_for_the_other_one() => Sta.Run(() =>
    {
        var previous = UiTheme.Current;
        try
        {
            UiTheme.Current = AppTheme.Dark;
            var toggle = new ThemeSwitch();
            var asked = new List<AppTheme>();
            var accept = true;
            toggle.ThemeRequested += (_, theme) =>
            {
                asked.Add(theme);
                if (accept)
                {
                    UiTheme.Current = theme;
                }
            };

            Assert.True(toggle.DarkButton.IsChecked);
            Assert.False(toggle.LightButton.IsChecked);

            toggle.LightButton.IsChecked = true;
            Assert.Equal(new[] { AppTheme.Light }, asked);
            Assert.Equal(AppTheme.Light, UiTheme.Current);
            Assert.True(toggle.LightButton.IsChecked);
            Assert.False(toggle.DarkButton.IsChecked);

            // A switch elsewhere (the other toggle, the login screen) shows here too.
            UiTheme.Current = AppTheme.Dark;
            Assert.True(toggle.DarkButton.IsChecked);
            Assert.False(toggle.LightButton.IsChecked);

            // When the window does not switch, the toggle goes back to the theme that is on.
            accept = false;
            toggle.LightButton.IsChecked = true;
            Assert.Equal(new[] { AppTheme.Light, AppTheme.Light }, asked);
            Assert.Equal(AppTheme.Dark, UiTheme.Current);
            Assert.True(toggle.DarkButton.IsChecked);
            Assert.False(toggle.LightButton.IsChecked);
        }
        finally
        {
            UiTheme.Current = previous;
        }
    });

    private static void Check(List<string> problems, string text, string surface, Color fore, Color back, double minimum)
    {
        var ratio = Ratio(fore, back);
        if (ratio < minimum)
        {
            problems.Add($"{text} on {surface}: {ratio:0.00}:1, needs {minimum}:1");
        }
    }

    private static ResourceDictionary LoadTheme(string file) =>
        (ResourceDictionary)XamlReader.Parse(File.ReadAllText(RepoFile("src", "Gym.UI", "Themes", file)));

    /// <summary>The Color.* tokens by their short name ("Panel").</summary>
    private static Dictionary<string, Color> TokenColors(ResourceDictionary theme) =>
        theme.Keys.Cast<string>()
            .Where(k => k.StartsWith("Color.", StringComparison.Ordinal))
            .ToDictionary(k => k["Color.".Length..], k => (Color)theme[k]);

    private static string RepoFile(params string[] parts)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "TitanFit.slnx")))
        {
            folder = folder.Parent;
        }

        Assert.NotNull(folder);
        return Path.Combine(new[] { folder.FullName }.Concat(parts).ToArray());
    }

    private static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static Color? ColorOf(Brush? brush) => (brush as SolidColorBrush)?.Color;

    /// <summary>A see-through colour over an opaque one.</summary>
    private static Color Over(Color top, Color under)
    {
        var a = top.A / 255.0;
        byte Mix(byte t, byte u) => (byte)Math.Round(t * a + u * (1 - a));
        return Color.FromRgb(Mix(top.R, under.R), Mix(top.G, under.G), Mix(top.B, under.B));
    }

    private static double Luminance(Color color)
    {
        static double Channel(byte value)
        {
            var v = value / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    private static double Ratio(Color a, Color b)
    {
        var (light, dark) = (Luminance(a), Luminance(b));
        if (light < dark)
        {
            (light, dark) = (dark, light);
        }

        return (light + 0.05) / (dark + 0.05);
    }
}
