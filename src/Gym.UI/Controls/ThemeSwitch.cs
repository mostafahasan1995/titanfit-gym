using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Gym.UI.Controls;

/// <summary>
/// The theme switch next to the EN / عربي switch (shell header and login screen): a moon for Deep Teal and a sun for
/// Light, two toggle buttons like the language switch. It shows <see cref="UiTheme.Current"/>; a tap raises
/// <see cref="ThemeRequested"/> and the window applies the theme and saves it in station.json.
/// </summary>
public sealed class ThemeSwitch : Border
{
    private bool updating;

    public ThemeSwitch()
    {
        var group = "Theme" + Guid.NewGuid().ToString("N");
        DarkButton = NewButton(group, UiIcons.Moon);
        LightButton = NewButton(group, UiIcons.Sun);
        LightButton.Margin = new Thickness(4, 0, 0, 0);
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(DarkButton);
        panel.Children.Add(LightButton);
        Child = panel;
        Padding = new Thickness(4);
        CornerRadius = new CornerRadius(14);
        BorderThickness = new Thickness(1);
        VerticalAlignment = VerticalAlignment.Center;
        SetResourceReference(BackgroundProperty, "Brush.Inset");
        SetResourceReference(BorderBrushProperty, "Brush.GlassBorder");

        PropertyChangedEventManager.AddHandler(UiLanguage.Instance, OnSourceChanged, nameof(UiLanguage.Language));
        PropertyChangedEventManager.AddHandler(UiTheme.Instance, OnSourceChanged, nameof(UiTheme.Theme));
        Update();
    }

    /// <summary>The user picked a theme (not raised for the one already on).</summary>
    public event EventHandler<AppTheme>? ThemeRequested;

    internal RadioButton DarkButton { get; }

    internal RadioButton LightButton { get; }

    private RadioButton NewButton(string group, System.Windows.Media.Geometry icon)
    {
        var button = new RadioButton
        {
            GroupName = group,
            MinWidth = 44,
            Padding = new Thickness(10, 0, 10, 0),
            Content = new Icon { Data = icon, Size = 20, StrokeThickness = 2 },
        };
        button.SetResourceReference(StyleProperty, "Lang.Toggle");
        button.Checked += OnChecked;
        return button;
    }

    private void OnChecked(object sender, RoutedEventArgs e)
    {
        if (updating)
        {
            return;
        }

        var theme = ReferenceEquals(sender, LightButton) ? AppTheme.Light : AppTheme.Dark;
        if (theme != UiTheme.Current)
        {
            ThemeRequested?.Invoke(this, theme);
        }

        // The window may refuse or apply it; either way show the theme that is on.
        Update();
    }

    private void OnSourceChanged(object? sender, PropertyChangedEventArgs e) => Update();

    private void Update()
    {
        var language = UiLanguage.Current;
        updating = true;
        try
        {
            DarkButton.ToolTip = CommonText.ThemeDark.For(language);
            LightButton.ToolTip = CommonText.ThemeLight.For(language);
            AutomationProperties.SetName(DarkButton, CommonText.ThemeDark.For(language));
            AutomationProperties.SetName(LightButton, CommonText.ThemeLight.For(language));
            AutomationProperties.SetName(this, CommonText.Theme.For(language));
            DarkButton.IsChecked = UiTheme.Current == AppTheme.Dark;
            LightButton.IsChecked = UiTheme.Current == AppTheme.Light;
        }
        finally
        {
            updating = false;
        }
    }
}
