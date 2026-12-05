using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace Gym.UI.Controls;

/// <summary>
/// A number that counts to its new value (KPIs, days left, totals): <c>&lt;controls:CountUpText Value="{Binding Count}" /&gt;</c>.
/// The first value counts up from 0, later changes count from the number shown; 950 ms, a soft ease out
/// (<see cref="Motion.OutSoft"/>). With reduced motion the value is shown at once. Western digits with group
/// separators ("1,234"); <see cref="Decimals"/> for decimals, or <see cref="Format"/> for any text (money).
/// Only the text changes while it counts (no layout animation).
/// </summary>
public class CountUpText : TextBlock
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(CountUpText), new FrameworkPropertyMetadata(0d, OnValueChanged));

    public static readonly DependencyProperty DecimalsProperty = DependencyProperty.Register(
        nameof(Decimals), typeof(int), typeof(CountUpText), new FrameworkPropertyMetadata(0, OnFormatChanged));

    public static readonly DependencyProperty DurationProperty = DependencyProperty.Register(
        nameof(Duration), typeof(double), typeof(CountUpText), new FrameworkPropertyMetadata(950d));

    /// <summary>The number on screen while it counts (animated).</summary>
    public static readonly DependencyProperty ShownProperty = DependencyProperty.Register(
        nameof(Shown), typeof(double), typeof(CountUpText), new FrameworkPropertyMetadata(0d, OnShownChanged));

    private bool hasValue;
    private Func<double, string>? format;

    public CountUpText()
    {
        FlowDirection = FlowDirection.LeftToRight;
        UpdateText();
    }

    /// <summary>The value to show (it counts there).</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>Decimals of the default format (0).</summary>
    public int Decimals
    {
        get => (int)GetValue(DecimalsProperty);
        set => SetValue(DecimalsProperty, value);
    }

    /// <summary>How long a count takes, in ms (950).</summary>
    public double Duration
    {
        get => (double)GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    public double Shown => (double)GetValue(ShownProperty);

    /// <summary>The first value counts up from 0 (true); false shows it at once.</summary>
    public bool CountFromZero { get; set; } = true;

    /// <summary>Delay before counting, in ms.</summary>
    public double Delay { get; set; }

    /// <summary>Turns the number into text (default: <see cref="Decimals"/> with group separators).</summary>
    public Func<double, string>? Format
    {
        get => format;
        set
        {
            format = value;
            UpdateText();
        }
    }

    /// <summary>The default text of a number: "1,234" or "12.50".</summary>
    public static string FormatNumber(double value, int decimals) =>
        Math.Round(value, Math.Max(0, decimals), MidpointRounding.AwayFromZero).ToString("N" + Math.Max(0, decimals), CultureInfo.InvariantCulture);

    /// <summary>Counts again from 0 to the value (a page shown again).</summary>
    public void Replay()
    {
        CountTo(0, Value);
    }

    /// <summary>Formats the text again (language switch).</summary>
    public void Refresh() => UpdateText();

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var text = (CountUpText)d;
        var to = (double)e.NewValue;
        var from = text.hasValue ? text.Shown : (text.CountFromZero ? 0 : to);
        text.hasValue = true;
        text.CountTo(from, to);
    }

    private void CountTo(double from, double to)
    {
        SetValue(ShownProperty, to);
        if (Motion.IsReduced || from.Equals(to))
        {
            BeginAnimation(ShownProperty, null);
            UpdateText();
            return;
        }

        BeginAnimation(ShownProperty, Motion.Tween(from, to, Delay, Duration, Motion.OutSoft));
    }

    private static void OnShownChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((CountUpText)d).UpdateText();

    private static void OnFormatChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((CountUpText)d).UpdateText();

    private void UpdateText()
    {
        var value = Shown;
        Text = format is { } custom ? custom(value) : FormatNumber(value, Decimals);
    }
}
