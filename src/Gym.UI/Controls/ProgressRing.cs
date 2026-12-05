using System.Windows;
using System.Windows.Media;

namespace Gym.UI.Controls;

/// <summary>
/// A ring that fills clockwise from the top (the days left on the check-in card): a track circle, the arc in
/// <see cref="Brush"/> with round ends, and a soft pre-rendered glow under the arc (a wider, faint copy, no blur effect).
/// <see cref="Animate"/> fills it from 0 (900 ms, soft ease out, after 140 ms). Always drawn left to right (clockwise
/// in Arabic too). Put the number in the middle with a Grid.
/// </summary>
public sealed class ProgressRing : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(ProgressRing),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(ProgressRing),
        new FrameworkPropertyMetadata(10d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush), typeof(Brush), typeof(ProgressRing),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(ProgressRing),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Opacity of the glow under the arc (0 = none).</summary>
    public static readonly DependencyProperty GlowProperty = DependencyProperty.Register(
        nameof(Glow), typeof(double), typeof(ProgressRing),
        new FrameworkPropertyMetadata(0.22, FrameworkPropertyMetadataOptions.AffectsRender));

    public ProgressRing()
    {
        FlowDirection = FlowDirection.LeftToRight;
        SnapsToDevicePixels = false;
        IsHitTestVisible = false;
    }

    /// <summary>0 to 1.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    public Brush? Brush
    {
        get => (Brush?)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    public Brush? TrackBrush
    {
        get => (Brush?)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public double Glow
    {
        get => (double)GetValue(GlowProperty);
        set => SetValue(GlowProperty, value);
    }

    /// <summary>Fills the ring from 0 to <see cref="Value"/>.</summary>
    public void Animate(double delayMs = 140, double durationMs = 900)
    {
        if (Motion.IsReduced)
        {
            BeginAnimation(ValueProperty, null);
            return;
        }

        BeginAnimation(ValueProperty, Motion.Tween(0, (double)GetAnimationBaseValue(ValueProperty), delayMs, durationMs, Motion.OutSoft));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = Math.Min(
            double.IsInfinity(availableSize.Width) ? 160 : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? 160 : availableSize.Height);
        return new Size(size, size);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var thickness = Math.Max(1, Thickness);
        var size = Math.Min(ActualWidth, ActualHeight);
        var radius = (size - thickness) / 2 - (thickness * 0.6);
        if (radius <= 1)
        {
            return;
        }

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        if (TrackBrush is { } track)
        {
            drawingContext.DrawEllipse(null, new Pen(track, thickness), center, radius, radius);
        }

        var value = Math.Clamp(Value, 0, 1);
        if (value <= 0.0005 || Brush is not { } brush)
        {
            return;
        }

        var arc = Arc(center, radius, value);
        if (Glow > 0)
        {
            drawingContext.PushOpacity(Glow);
            drawingContext.DrawGeometry(null, new Pen(brush, thickness * 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
            drawingContext.Pop();
        }

        drawingContext.DrawGeometry(null, new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
    }

    /// <summary>An arc from 12 o'clock, clockwise, over <paramref name="value"/> of the circle.</summary>
    private static Geometry Arc(Point center, double radius, double value)
    {
        if (value >= 0.9995)
        {
            return new EllipseGeometry(center, radius, radius);
        }

        var angle = value * 2 * Math.PI;
        var start = new Point(center.X, center.Y - radius);
        var end = new Point(center.X + (radius * Math.Sin(angle)), center.Y - (radius * Math.Cos(angle)));
        var figure = new PathFigure { StartPoint = start, IsClosed = false, IsFilled = false };
        figure.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, value > 0.5, SweepDirection.Clockwise, true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }
}
