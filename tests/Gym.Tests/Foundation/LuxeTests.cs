using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Gym.Tests.Cafeteria;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Station;

namespace Gym.Tests.Foundation;

/// <summary>
/// The luxe design's foundation (docs/PLAN.md, "UI and theme"): the five sounds, the mute and reduced-motion settings
/// in station.json, reduced motion putting everything in its final state, the count-up text and the animated list panel.
/// </summary>
public sealed class LuxeTests
{
    [Fact]
    public void The_five_sounds_are_embedded_short_wav_files()
    {
        Assert.Equal(5, SoundService.All.Count);
        foreach (var sound in SoundService.All)
        {
            var wav = SoundService.Read(sound);
            Assert.True(wav.Length > 10_000, $"{sound}: {wav.Length} bytes");
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
            Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
            var seconds = SoundService.DurationSeconds(wav);
            Assert.InRange(seconds, 0.3, 1.2);
        }

        Assert.Equal("sync-done.wav", SoundService.FileName(UiSound.SyncDone));
        Assert.Equal(0, SoundService.DurationSeconds([1, 2, 3]));
    }

    [Fact]
    public void Sounds_are_silent_when_off_or_muted_and_the_mute_switch_tells_the_header()
    {
        var wasEnabled = SoundService.IsEnabled;
        var wasMuted = SoundService.IsMuted;
        try
        {
            var played = new List<UiSound>();
            var changes = 0;
            void OnPlayed(object? sender, UiSound sound) => played.Add(sound);
            void OnChanged(object? sender, EventArgs e) => changes++;
            SoundService.Played += OnPlayed;
            SoundService.MutedChanged += OnChanged;

            SoundService.IsEnabled = false;
            SoundService.IsMuted = false;
            changes = 0;
            SoundService.Play(UiSound.Granted);
            Assert.Empty(played);

            SoundService.IsEnabled = true;
            SoundService.IsMuted = true;
            SoundService.Play(UiSound.Sale);
            Assert.Empty(played);
            Assert.Equal(1, changes);
            SoundService.IsMuted = true;
            Assert.Equal(1, changes);

            SoundService.Played -= OnPlayed;
            SoundService.MutedChanged -= OnChanged;
        }
        finally
        {
            SoundService.IsEnabled = wasEnabled;
            SoundService.IsMuted = wasMuted;
        }
    }

    [Fact]
    public void Station_json_keeps_the_mute_and_the_reduced_motion_of_this_pc()
    {
        var folder = Path.Combine(Path.GetTempPath(), "titanfit-luxe-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(folder, "station.json");
        try
        {
            var store = new StationSettingsStore(file);
            Assert.False(store.Load().SoundMuted);
            Assert.False(store.Load().ReducedMotion);

            store.Save(new StationSettings { SoundMuted = true, ReducedMotion = true });
            var json = File.ReadAllText(file);
            Assert.Contains("\"soundMuted\": true", json, StringComparison.Ordinal);
            Assert.Contains("\"reducedMotion\": true", json, StringComparison.Ordinal);
            Assert.True(store.Load().SoundMuted);
            Assert.True(store.Load().ReducedMotion);

            // An older file without the two settings: sound on, animations on.
            File.WriteAllText(file, """{ "serverUrl": "http://192.168.1.10:5080", "theme": "light" }""");
            Assert.False(store.Load().SoundMuted);
            Assert.False(store.Load().ReducedMotion);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void Reduced_motion_puts_everything_in_its_final_state_at_once() => Sta.Run(() =>
    {
        var was = Motion.ForceReduced;
        try
        {
            Motion.ForceReduced = true;
            Assert.True(Motion.IsReduced);
            Assert.Equal(TimeSpan.Zero, Motion.Ms(380).TimeSpan);

            var card = new Border { Opacity = 0.8 };
            Motion.Rise(card, 100);
            Motion.Pop(card);
            Motion.Shake(card);
            Motion.Bump(card);
            var (scale, move) = Motion.Parts(card);
            Assert.Equal(0.8, card.Opacity);
            Assert.Equal(1, scale.ScaleX);
            Assert.Equal(0, move.X);
            Assert.Equal(0, move.Y);
            Assert.Same(scale, Motion.Parts(card).Scale);   // made once

            var count = new CountUpText { Value = 1234 };
            Assert.Equal("1,234", count.Text);
            count.Decimals = 2;
            count.Value = 12.5;
            Assert.Equal("12.50", count.Text);
            count.Format = v => "$" + CountUpText.FormatNumber(v, 2);
            Assert.Equal("$12.50", count.Text);

            Motion.ForceReduced = false;
            Motion.Configure(reducedMotion: true);
            Assert.True(Motion.IsReduced);
            Assert.True(Motion.ReducedBySettings);
        }
        finally
        {
            Motion.Configure(reducedMotion: false);
            Motion.ForceReduced = was;
        }
    });

    [Fact]
    public void Tweens_hold_their_first_frame_during_the_delay_and_end_on_the_target()
    {
        var tween = (System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames)Motion.Tween(14, 0, 200, 380);
        Assert.Equal(System.Windows.Media.Animation.FillBehavior.Stop, tween.FillBehavior);
        Assert.Equal(TimeSpan.FromMilliseconds(580), tween.Duration.TimeSpan);
        Assert.Equal(14, tween.KeyFrames[0].Value);
        Assert.Equal(14, tween.KeyFrames[1].Value);
        Assert.Equal(TimeSpan.FromMilliseconds(200), tween.KeyFrames[1].KeyTime.TimeSpan);
        Assert.Equal(0, tween.KeyFrames[^1].Value);
    }

    [Fact]
    public void The_animated_panel_lays_out_a_stack_or_equal_cells() => Sta.Run(() =>
    {
        var grid = new AnimatedPanel { Columns = 4 };
        for (var i = 0; i < 6; i++)
        {
            grid.Children.Add(new Border { Height = i == 5 ? 60 : 50 });
        }

        grid.Measure(new Size(800, double.PositiveInfinity));
        grid.Arrange(new Rect(0, 0, 800, grid.DesiredSize.Height));
        Assert.Equal(new Size(800, 120), grid.DesiredSize);   // 2 rows of the tallest item
        Assert.Equal(new Point(200, 0), Offset(grid.Children[1]));
        Assert.Equal(new Point(0, 60), Offset(grid.Children[4]));
        Assert.Equal(200, grid.Children[5].RenderSize.Width);

        var stack = new AnimatedPanel();
        stack.Children.Add(new Border { Height = 30 });
        stack.Children.Add(new Border { Height = 44 });
        stack.Measure(new Size(300, double.PositiveInfinity));
        stack.Arrange(new Rect(stack.DesiredSize));
        Assert.Equal(74, stack.DesiredSize.Height);
        Assert.Equal(new Point(0, 30), Offset(stack.Children[1]));
    });

    [Fact]
    public void The_luxe_tokens_exist_in_both_themes()
    {
        string[] keys =
        [
            "Brush.Glass", "Brush.GlassSoft", "Brush.GlassGold", "Brush.GlassEdge", "Brush.GlassBorder", "Brush.Input", "Brush.Chip",
            "Brush.Dialog", "Brush.Hair", "Brush.Tinted", "Brush.AccentButton", "Brush.GoldText", "Brush.TextOnGold",
            "Brush.AccentGlow", "Brush.GoldGlow", "Brush.GoodGlow", "Brush.WarningGlow", "Brush.BadGlow",
            "Brush.GoodTint", "Brush.WarningTint", "Brush.BadTint", "Brush.BackdropBase", "Brush.BackdropGlow", "Brush.BackdropGold",
            "Color.Noise",
        ];
        foreach (var file in new[] { "Colors.xaml", "Colors.Light.xaml" })
        {
            var text = File.ReadAllText(RepoFile("src", "Gym.UI", "Themes", file));
            foreach (var key in keys)
            {
                Assert.Contains($"x:Key=\"{key}\"", text, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>Where the panel put the item (its cell), not where the item drew itself in it.</summary>
    private static Point Offset(UIElement element) => LayoutInformation.GetLayoutSlot((FrameworkElement)element).TopLeft;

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
}
