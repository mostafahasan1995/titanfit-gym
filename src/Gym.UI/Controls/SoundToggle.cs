using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Gym.UI.Controls;

/// <summary>
/// The Sound / Muted button in the header of the Reception and Cafeteria apps (luxe design): a speaker, the word
/// "Sound" ("الصوت") and three small level bars that move when a sound plays; one tap mutes ("Muted", "مكتوم", the
/// speaker crossed out, dimmed). It shows <see cref="SoundService.IsMuted"/>; a tap raises <see cref="MuteRequested"/>
/// and the window applies it and saves it in station.json (<c>soundMuted</c>). On a narrow window only the icon shows.
/// </summary>
public sealed class SoundToggle : Button
{
    private readonly Icon icon = new() { Size = 20, StrokeThickness = 2, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock label = new() { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Bold };
    private readonly StackPanel bars = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Height = 14 };

    public SoundToggle()
    {
        Height = 40;
        MinHeight = 40;
        Padding = new Thickness(12, 0, 14, 0);
        VerticalAlignment = VerticalAlignment.Center;
        foreach (var height in new[] { 6d, 11d, 8d })
        {
            var bar = new Border { Width = 3, Height = height, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(1, 0, 1, 0), VerticalAlignment = VerticalAlignment.Bottom };
            bar.SetResourceReference(Border.BackgroundProperty, "Brush.AccentButton");
            bar.RenderTransformOrigin = new Point(0.5, 1);
            bars.Children.Add(bar);
        }

        Responsive.SetCollapseWhenNarrow(label, true);
        Responsive.SetCollapseWhenNarrow(bars, true);
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(icon);
        content.Children.Add(label);
        content.Children.Add(bars);
        Content = content;
        Click += (_, _) => MuteRequested?.Invoke(this, !SoundService.IsMuted);

        System.ComponentModel.PropertyChangedEventManager.AddHandler(UiLanguage.Instance, (_, _) => Update(), nameof(UiLanguage.Language));
        Loaded += (_, _) =>
        {
            SoundService.Played -= OnPlayed;
            SoundService.Played += OnPlayed;
            SoundService.MutedChanged -= OnMutedChanged;
            SoundService.MutedChanged += OnMutedChanged;
            Update();
        };
        Unloaded += (_, _) =>
        {
            SoundService.Played -= OnPlayed;
            SoundService.MutedChanged -= OnMutedChanged;
        };
        Update();
    }

    /// <summary>The user tapped: true = mute, false = sound on.</summary>
    public event EventHandler<bool>? MuteRequested;

    /// <summary>Shows the current state (after the window applied a tap, or at start).</summary>
    public void Update()
    {
        var muted = SoundService.IsMuted;
        var language = UiLanguage.Current;
        icon.Data = muted ? UiIcons.VolumeOff : UiIcons.Volume;
        label.Text = (muted ? CommonText.SoundMuted : CommonText.SoundOn).For(language);
        ToolTip = (muted ? CommonText.SoundTurnOn : CommonText.SoundMute).For(language);
        AutomationProperties.SetName(this, label.Text);
        SetResourceReference(StyleProperty, muted ? "Button.Secondary" : "Button.Tinted");
        if (muted)
        {
            icon.SetResourceReference(Icon.ForegroundProperty, "Brush.TextSecondary");
        }
        else
        {
            icon.SetResourceReference(Icon.ForegroundProperty, "Brush.Accent");
        }

        bars.Opacity = muted ? 0.35 : 1;
    }

    /// <summary>The bars jump with the sound and settle (900 ms).</summary>
    private void OnPlayed(object? sender, UiSound sound) => Dispatcher.InvokeAsync(() =>
    {
        var peaks = new[] { 2.0, 1.5, 2.3 };
        for (var i = 0; i < bars.Children.Count; i++)
        {
            Motion.Bump((UIElement)bars.Children[i], peaks[i % peaks.Length], 110 + (i * 40), 700 - (i * 60), i * 30);
        }
    });

    private void OnMutedChanged(object? sender, EventArgs e) => Dispatcher.InvokeAsync(Update);
}
