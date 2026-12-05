using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Gym.UI;

/// <summary>
/// The motion of the luxe design (docs/PLAN.md, "UI and theme", Motion): short one-shot transitions, 150 to 500 ms,
/// on opacity and transforms only (no layout animation, nothing that runs while the screen is idle).
/// <para>
/// Reduced motion (<see cref="IsReduced"/>) makes every duration 0: the element is put in its final state at once. It is
/// on when station.json says <c>"reducedMotion": true</c> (Server settings, "Reduce motion"), when Windows animations are
/// off (Settings, Accessibility, Animation effects), when WPF draws without the graphics card (render tier 0, a weak PC)
/// and always in the smoke screenshots (so they show the final state).
/// </para>
/// Each helper starts from the effect's first frame and ends on the element's own value: an animation with a delay
/// holds its first frame during the delay (no flash of the final state), and it stops at the end, so styles and
/// triggers keep working on the property afterwards.
/// </summary>
public static class Motion
{
    private static bool fromSettings;
    private static bool? fromSystem;

    /// <summary>Ease out (cubic), the standard entrance.</summary>
    public static IEasingFunction Out { get; } = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });

    /// <summary>A longer, softer ease out (quintic): count-ups and the days ring.</summary>
    public static IEasingFunction OutSoft { get; } = Frozen(new QuinticEase { EasingMode = EasingMode.EaseOut });

    /// <summary>Ease in and out (cubic): items moving to a new place, the chart drawing in.</summary>
    public static IEasingFunction InOut { get; } = Frozen(new CubicEase { EasingMode = EasingMode.EaseInOut });

    /// <summary>A small overshoot (back ease, amplitude 0.3): badges and new items popping in.</summary>
    public static IEasingFunction Back { get; } = Frozen(new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut });

    /// <summary>Ease in (cubic): leaving.</summary>
    public static IEasingFunction In { get; } = Frozen(new CubicEase { EasingMode = EasingMode.EaseIn });

    /// <summary>Raised when <see cref="IsReduced"/> may have changed.</summary>
    public static event EventHandler? Changed;

    /// <summary>Smoke screenshots: always the final state.</summary>
    public static bool ForceReduced { get; set; }

    /// <summary>station.json <c>reducedMotion</c> (this PC).</summary>
    public static bool ReducedBySettings => fromSettings;

    /// <summary>Windows animations are off, or WPF draws in software (render tier 0).</summary>
    public static bool ReducedBySystem => fromSystem ??= ReadSystem();

    /// <summary>No animations: every helper puts the final state at once.</summary>
    public static bool IsReduced => ForceReduced || fromSettings || ReducedBySystem;

    /// <summary>Applies the station setting (at start and after the Server settings were saved).</summary>
    public static void Configure(bool reducedMotion)
    {
        fromSettings = reducedMotion;
        fromSystem = null;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>A duration, or zero with reduced motion.</summary>
    public static Duration Ms(double milliseconds) =>
        new(IsReduced ? TimeSpan.Zero : TimeSpan.FromMilliseconds(Math.Max(0, milliseconds)));

    /// <summary>
    /// A one-shot tween from <paramref name="from"/> to <paramref name="to"/>: holds <paramref name="from"/> during the
    /// delay, then eases. It stops at the end (the property shows its own value again), so set the property to
    /// <paramref name="to"/> or leave it there.
    /// </summary>
    public static AnimationTimeline Tween(double from, double to, double delayMs, double durationMs, IEasingFunction? ease = null)
    {
        var delay = TimeSpan.FromMilliseconds(Math.Max(0, delayMs));
        var end = delay + TimeSpan.FromMilliseconds(Math.Max(1, durationMs));
        var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop, Duration = new Duration(end) };
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        if (delay > TimeSpan.Zero)
        {
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(delay)));
        }

        animation.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(end), ease ?? Out));
        animation.Freeze();
        return animation;
    }

    /// <summary>
    /// Animates <paramref name="property"/> of <paramref name="target"/> from <paramref name="from"/> to its own value
    /// (local, style or default). With reduced motion it only stops a running animation.
    /// </summary>
    public static void Run(IAnimatable target, DependencyProperty property, double from, double delayMs, double durationMs, IEasingFunction? ease = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(property);
        if (IsReduced)
        {
            target.BeginAnimation(property, null);
            return;
        }

        target.BeginAnimation(property, Tween(from, BaseValue(target, property), delayMs, durationMs, ease));
    }

    /// <summary>
    /// Fade and rise into place (the standard entrance of a page, a card or a row): opacity 0 → its own, moved down by
    /// <paramref name="distance"/> px → 0.
    /// </summary>
    public static void Rise(UIElement element, double delayMs = 0, double distance = 14, double durationMs = 380)
    {
        ArgumentNullException.ThrowIfNull(element);
        var move = Parts(element).Move;
        move.Y = 0;
        if (IsReduced)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            move.BeginAnimation(TranslateTransform.YProperty, null);
            return;
        }

        element.BeginAnimation(UIElement.OpacityProperty, Tween(0, OpacityOf(element), delayMs, durationMs));
        move.BeginAnimation(TranslateTransform.YProperty, Tween(distance, 0, delayMs, durationMs));
    }

    /// <summary>Fade in only.</summary>
    public static void FadeIn(UIElement element, double delayMs = 0, double durationMs = 300)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.BeginAnimation(UIElement.OpacityProperty, IsReduced ? null : Tween(0, OpacityOf(element), delayMs, durationMs));
    }

    /// <summary>
    /// The result card's entrance: fade, rise 20 px and grow from 96.5 %, 380 ms. Used for a card that replaces the
    /// previous one in place.
    /// </summary>
    public static void Pop(UIElement element, double delayMs = 0, double fromScale = 0.965, double distance = 20, double durationMs = 380)
    {
        ArgumentNullException.ThrowIfNull(element);
        var (scale, move) = Parts(element);
        scale.ScaleX = scale.ScaleY = 1;
        move.Y = 0;
        if (IsReduced)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            move.BeginAnimation(TranslateTransform.YProperty, null);
            return;
        }

        element.BeginAnimation(UIElement.OpacityProperty, Tween(0, OpacityOf(element), delayMs, durationMs));
        var grow = Tween(fromScale, 1, delayMs, durationMs);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        move.BeginAnimation(TranslateTransform.YProperty, Tween(distance, 0, delayMs, durationMs));
    }

    /// <summary>
    /// A new item pops into a list: fade in and grow from 90 % with a small overshoot (back ease), 420 ms.
    /// </summary>
    public static void Enter(UIElement element, double delayMs = 0, double fromScale = 0.9, double durationMs = 420)
    {
        ArgumentNullException.ThrowIfNull(element);
        var scale = Parts(element).Scale;
        scale.ScaleX = scale.ScaleY = 1;
        if (IsReduced)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            return;
        }

        element.BeginAnimation(UIElement.OpacityProperty, Tween(0, OpacityOf(element), delayMs, Math.Min(durationMs, 380)));
        var grow = Tween(fromScale, 1, delayMs, durationMs, Back);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
    }

    /// <summary>
    /// Slides in sideways (a cart line): from <paramref name="fromX"/> px (flow direction: negative = from the start side,
    /// which is the right in Arabic) to its place, fading in, 360 ms.
    /// </summary>
    public static void SlideIn(UIElement element, double fromX, double delayMs = 0, double durationMs = 360)
    {
        ArgumentNullException.ThrowIfNull(element);
        var move = Parts(element).Move;
        move.X = 0;
        if (IsReduced)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            move.BeginAnimation(TranslateTransform.XProperty, null);
            return;
        }

        element.BeginAnimation(UIElement.OpacityProperty, Tween(0, OpacityOf(element), delayMs, durationMs));
        move.BeginAnimation(TranslateTransform.XProperty, Tween(fromX, 0, delayMs, durationMs));
    }

    /// <summary>
    /// Moves an element that changed place from its old offset to the new one (lists that reorder: FLIP). The offset is
    /// old position minus new position, in the parent's coordinates.
    /// </summary>
    public static void Shift(UIElement element, Vector offset, double delayMs = 60, double durationMs = 480)
    {
        ArgumentNullException.ThrowIfNull(element);
        var move = Parts(element).Move;
        move.X = 0;
        move.Y = 0;
        if (IsReduced)
        {
            move.BeginAnimation(TranslateTransform.XProperty, null);
            move.BeginAnimation(TranslateTransform.YProperty, null);
            return;
        }

        // Starts from where the element is drawn now (also in the middle of a previous move).
        var currentX = move.X;
        var currentY = move.Y;
        move.BeginAnimation(TranslateTransform.XProperty, Tween(offset.X + currentX, 0, delayMs, durationMs, InOut));
        move.BeginAnimation(TranslateTransform.YProperty, Tween(offset.Y + currentY, 0, delayMs, durationMs, InOut));
    }

    /// <summary>
    /// A short decaying shake left and right (denied, an item that cannot be sold): <paramref name="amplitude"/> px,
    /// 2.5 swings in <paramref name="durationMs"/>, after <paramref name="delayMs"/>.
    /// </summary>
    public static void Shake(UIElement element, double delayMs = 180, double amplitude = 9, double durationMs = 440, double swings = 2.5)
    {
        ArgumentNullException.ThrowIfNull(element);
        var move = Parts(element).Move;
        move.X = 0;
        if (IsReduced)
        {
            move.BeginAnimation(TranslateTransform.XProperty, null);
            return;
        }

        var delay = TimeSpan.FromMilliseconds(Math.Max(0, delayMs));
        var animation = new DoubleAnimationUsingKeyFrames
        {
            FillBehavior = FillBehavior.Stop,
            Duration = new Duration(delay + TimeSpan.FromMilliseconds(durationMs)),
        };
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        const int Steps = 24;
        for (var i = 1; i <= Steps; i++)
        {
            var q = (double)i / Steps;
            var x = Math.Sin(q * Math.PI * 2 * swings) * amplitude * (1 - q);
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(i == Steps ? 0 : x, KeyTime.FromTimeSpan(delay + TimeSpan.FromMilliseconds(durationMs * q))));
        }

        animation.Freeze();
        move.BeginAnimation(TranslateTransform.XProperty, animation);
    }

    /// <summary>Press feedback: shrinks to <paramref name="scale"/> in 90 ms and springs back in 260 ms.</summary>
    public static void Press(UIElement element, double scale = 0.96, double downMs = 90, double upMs = 260) =>
        Bump(element, scale, downMs, upMs);

    /// <summary>
    /// Grows to <paramref name="scale"/> and back (a counter or a chip that just changed): 1 → scale in
    /// <paramref name="upMs"/>, back in <paramref name="downMs"/>.
    /// </summary>
    public static void Bump(UIElement element, double scale = 1.06, double upMs = 120, double downMs = 500, double delayMs = 0)
    {
        ArgumentNullException.ThrowIfNull(element);
        var parts = Parts(element).Scale;
        parts.ScaleX = parts.ScaleY = 1;
        if (IsReduced)
        {
            parts.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            parts.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            return;
        }

        var bump = BumpTimeline(1, scale, delayMs, upMs, downMs);
        parts.BeginAnimation(ScaleTransform.ScaleXProperty, bump);
        parts.BeginAnimation(ScaleTransform.ScaleYProperty, bump);
    }

    /// <summary>
    /// A light that blooms and settles: opacity 0 → <paramref name="peak"/> in <paramref name="upMs"/>, then back to the
    /// element's own opacity in <paramref name="downMs"/> (pre-rendered glows, flashes, highlights of a new row).
    /// </summary>
    public static void Flash(UIElement element, double peak = 1, double upMs = 120, double downMs = 900, double delayMs = 0)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (IsReduced)
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            return;
        }

        element.BeginAnimation(UIElement.OpacityProperty, BumpTimeline(OpacityOf(element), peak, delayMs, upMs, downMs, OpacityOf(element)));
    }

    /// <summary>The scale and move transforms Motion uses on an element (made once; another transform is kept first).</summary>
    public static (ScaleTransform Scale, TranslateTransform Move) Parts(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.RenderTransform is TransformGroup group && GetOwned(group)
            && group.Children.Count >= 2 && group.Children[^2] is ScaleTransform s && group.Children[^1] is TranslateTransform t)
        {
            return (s, t);
        }

        var owned = new TransformGroup();
        var existing = element.RenderTransform;
        if (existing is not null && !existing.Value.IsIdentity)
        {
            owned.Children.Add(existing);
        }

        var scale = new ScaleTransform(1, 1);
        var move = new TranslateTransform(0, 0);
        owned.Children.Add(scale);
        owned.Children.Add(move);
        SetOwned(owned, true);
        element.RenderTransform = owned;
        if (element.ReadLocalValue(UIElement.RenderTransformOriginProperty) == DependencyProperty.UnsetValue)
        {
            element.RenderTransformOrigin = new Point(0.5, 0.5);
        }

        return (scale, move);
    }

    // Press feedback for buttons: ui:Motion.PressFeedback="True" (set by the button styles).

    /// <summary>
    /// <c>ui:Motion.PressFeedback="True"</c> on a button: it gives a little when pressed (mouse, touch or pen) and springs
    /// back. The button styles set it; the scale is on the button's template root, so the button's own transform stays free.
    /// </summary>
    public static readonly DependencyProperty PressFeedbackProperty = DependencyProperty.RegisterAttached(
        "PressFeedback", typeof(bool), typeof(Motion), new FrameworkPropertyMetadata(false, OnPressFeedbackChanged));

    /// <summary>How far a pressed button gives (default 0.97; product tiles 0.95).</summary>
    public static readonly DependencyProperty PressScaleProperty = DependencyProperty.RegisterAttached(
        "PressScale", typeof(double), typeof(Motion), new FrameworkPropertyMetadata(0.97));

    public static bool GetPressFeedback(DependencyObject element) => (bool)element.GetValue(PressFeedbackProperty);

    public static void SetPressFeedback(DependencyObject element, bool value) => element.SetValue(PressFeedbackProperty, value);

    public static double GetPressScale(DependencyObject element) => (double)element.GetValue(PressScaleProperty);

    public static void SetPressScale(DependencyObject element, double value) => element.SetValue(PressScaleProperty, value);

    // Entrance on load: ui:Motion.Rise="True" ui:Motion.Delay="120".

    /// <summary>
    /// <c>ui:Motion.Rise="True"</c>: the element fades and rises into place each time it is loaded (shown), after
    /// <see cref="DelayProperty"/> ms. For the cards of a key screen (staggered); not for list rows (they scroll).
    /// </summary>
    public static readonly DependencyProperty RiseProperty = DependencyProperty.RegisterAttached(
        "Rise", typeof(bool), typeof(Motion), new FrameworkPropertyMetadata(false, OnRiseChanged));

    public static readonly DependencyProperty DelayProperty = DependencyProperty.RegisterAttached(
        "Delay", typeof(double), typeof(Motion), new FrameworkPropertyMetadata(0d));

    public static bool GetRise(DependencyObject element) => (bool)element.GetValue(RiseProperty);

    public static void SetRise(DependencyObject element, bool value) => element.SetValue(RiseProperty, value);

    public static double GetDelay(DependencyObject element) => (double)element.GetValue(DelayProperty);

    public static void SetDelay(DependencyObject element, double value) => element.SetValue(DelayProperty, value);

    private static readonly DependencyProperty OwnedProperty = DependencyProperty.RegisterAttached(
        "Owned", typeof(bool), typeof(Motion), new PropertyMetadata(false));

    private static bool GetOwned(DependencyObject element) => (bool)element.GetValue(OwnedProperty);

    private static void SetOwned(DependencyObject element, bool value) => element.SetValue(OwnedProperty, value);

    private static void OnRiseChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.Loaded -= OnRiseLoaded;
        if (e.NewValue is true)
        {
            element.Loaded += OnRiseLoaded;
        }
    }

    private static void OnRiseLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            Rise(element, GetDelay(element));
        }
    }

    private static void OnPressFeedbackChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ButtonBase button)
        {
            return;
        }

        button.PreviewMouseLeftButtonDown -= OnPressMouse;
        button.PreviewStylusDown -= OnPressStylus;
        button.PreviewKeyDown -= OnPressKey;
        if (e.NewValue is true)
        {
            button.PreviewMouseLeftButtonDown += OnPressMouse;
            button.PreviewStylusDown += OnPressStylus;
            button.PreviewKeyDown += OnPressKey;
        }
    }

    private static void OnPressMouse(object sender, MouseButtonEventArgs e)
    {
        // A touch or pen press also raises a mouse event: the stylus handler already gave the feedback.
        if (e.StylusDevice is null && sender is ButtonBase { IsEnabled: true } button)
        {
            PressTemplate(button);
        }
    }

    private static void OnPressStylus(object sender, StylusDownEventArgs e)
    {
        if (sender is ButtonBase { IsEnabled: true } button)
        {
            PressTemplate(button);
        }
    }

    private static void OnPressKey(object sender, KeyEventArgs e)
    {
        if (sender is ButtonBase { IsEnabled: true } button && !e.IsRepeat && e.Key is Key.Space or Key.Enter)
        {
            PressTemplate(button);
        }
    }

    private static void PressTemplate(ButtonBase button)
    {
        // The template's root (the button's own RenderTransform stays free for its parent's animations).
        var target = VisualTreeHelper.GetChildrenCount(button) > 0 && VisualTreeHelper.GetChild(button, 0) is UIElement root ? root : button;
        Press(target, GetPressScale(button));
    }

    private static AnimationTimeline BumpTimeline(double rest, double peak, double delayMs, double upMs, double downMs, double? end = null)
    {
        var delay = TimeSpan.FromMilliseconds(Math.Max(0, delayMs));
        var up = delay + TimeSpan.FromMilliseconds(Math.Max(1, upMs));
        var down = up + TimeSpan.FromMilliseconds(Math.Max(1, downMs));
        var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop, Duration = new Duration(down) };
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(rest, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        if (delay > TimeSpan.Zero)
        {
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(rest, KeyTime.FromTimeSpan(delay)));
        }

        animation.KeyFrames.Add(new EasingDoubleKeyFrame(peak, KeyTime.FromTimeSpan(up), Out));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(end ?? rest, KeyTime.FromTimeSpan(down), Out));
        animation.Freeze();
        return animation;
    }

    /// <summary>The element's own opacity (local, style or default), not a running animation's value.</summary>
    private static double OpacityOf(UIElement element) => (double)element.GetAnimationBaseValue(UIElement.OpacityProperty);

    private static double BaseValue(IAnimatable target, DependencyProperty property) =>
        target.GetAnimationBaseValue(property) is double value ? value : 0d;

    private static bool ReadSystem()
    {
        try
        {
            return !SystemParameters.ClientAreaAnimation || (RenderCapability.Tier >> 16) == 0;
        }
#pragma warning disable CA1031 // Without the system setting, animate.
        catch (Exception)
#pragma warning restore CA1031
        {
            return false;
        }
    }

    private static T Frozen<T>(T easing)
        where T : Freezable
    {
        easing.Freeze();
        return easing;
    }
}
