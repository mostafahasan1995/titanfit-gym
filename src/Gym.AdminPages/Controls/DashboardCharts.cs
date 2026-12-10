using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.Admin.Logic;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Controls;

/// <summary>
/// The dashboard's daily revenue chart (luxe design): the last 30 days as a smooth gold line over a fading gold area,
/// with round value lines, the dates under it and today's point with a gold "Today $…" bubble. <see cref="Animate"/>
/// draws it in from the oldest day to today (a clip that opens, 1250 ms), then today's point pops and the bubble
/// appears. Colours are theme tokens (DynamicResource), so the theme switch redraws it. Always left to right (oldest
/// day on the left, as a time axis). Shapes are drawn in <see cref="OnRender"/>; the labels are TextBlocks (Arabic dates
/// keep their order).
/// </summary>
public sealed class RevenueChart : Panel
{
    public static readonly DependencyProperty RevealProperty = DependencyProperty.Register(
        nameof(Reveal), typeof(double), typeof(RevenueChart), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PointScaleProperty = DependencyProperty.Register(
        nameof(PointScale), typeof(double), typeof(RevenueChart), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(RevenueChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PointBrushProperty = DependencyProperty.Register(
        nameof(PointBrush), typeof(Brush), typeof(RevenueChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(RevenueChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double LabelGap = 10;
    private const double BottomLabels = 26;

    private readonly List<TextBlock> valueLabels = [];
    private readonly List<(TextBlock Label, int Index)> dateLabels = [];
    private readonly Border bubble;
    private readonly TextBlock bubbleText;
    private IReadOnlyList<DayRevenue> days = [];
    private decimal top = 100;
    private decimal step = 25;
    private Point[] points = [];
    private Rect plot;

    public RevenueChart()
    {
        FlowDirection = FlowDirection.LeftToRight;
        SnapsToDevicePixels = false;
        SetResourceReference(LineBrushProperty, "Brush.Gold");
        SetResourceReference(PointBrushProperty, "Brush.GoldLight");
        SetResourceReference(GridBrushProperty, "Brush.GlassBorder");
        bubbleText = new TextBlock { FontSize = 13, FontWeight = FontWeights.Bold };
        bubbleText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextOnGold");
        bubble = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(11, 4, 11, 5), Child = bubbleText, Visibility = Visibility.Collapsed };
        bubble.SetResourceReference(Border.BackgroundProperty, "Brush.GoldGradient");
        Children.Add(bubble);
    }

    /// <summary>0 to 1: how much of the line is drawn (the draw-in).</summary>
    public double Reveal
    {
        get => (double)GetValue(RevealProperty);
        set => SetValue(RevealProperty, value);
    }

    /// <summary>0 to 1 (with a small overshoot): today's point.</summary>
    public double PointScale
    {
        get => (double)GetValue(PointScaleProperty);
        set => SetValue(PointScaleProperty, value);
    }

    public Brush? LineBrush
    {
        get => (Brush?)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    public Brush? PointBrush
    {
        get => (Brush?)GetValue(PointBrushProperty);
        set => SetValue(PointBrushProperty, value);
    }

    public Brush? GridBrush
    {
        get => (Brush?)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    /// <summary>The days (oldest first), the currency of the amounts, and the text of today's bubble.</summary>
    public void SetData(IReadOnlyList<DayRevenue> data, Currency currency, AppLanguage language, string todayText)
    {
        ArgumentNullException.ThrowIfNull(data);
        days = data;
        (top, step) = DashboardSeries.NiceAxis(data.Count == 0 ? 0 : data.Max(d => d.Total));
        foreach (var label in valueLabels)
        {
            Children.Remove(label);
        }

        foreach (var (label, _) in dateLabels)
        {
            Children.Remove(label);
        }

        valueLabels.Clear();
        dateLabels.Clear();
        for (var value = 0m; value <= top; value += step)
        {
            var label = Label(DashboardSeries.AxisLabel(value, currency), FlowDirection.LeftToRight);
            valueLabels.Add(label);
            Children.Add(label);
        }

        var indexes = new[] { 0, 7, 14, 21, data.Count - 1 }.Where(i => i >= 0 && i < data.Count).Distinct().ToList();
        if (indexes.Count >= 2 && indexes[^1] - indexes[^2] < 4)
        {
            indexes.RemoveAt(indexes.Count - 2); // the last two would touch
        }

        foreach (var index in indexes)
        {
            var date = data[index].Date;
            var full = index == 0 || index == data.Count - 1;
            var text = full ? DayMonth(date, language) : date.Day.ToString(CultureInfo.InvariantCulture);
            var label = Label(text, full && language == AppLanguage.Arabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight);
            dateLabels.Add((label, index));
            Children.Add(label);
        }

        bubbleText.Text = todayText;
        bubbleText.FlowDirection = language.ToFlowDirection();
        bubble.Visibility = data.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        InvalidateMeasure();
        InvalidateVisual();
    }

    /// <summary>Draws the line in from the oldest day (after <paramref name="delayMs"/>), then pops today's point and bubble.</summary>
    public void Animate(double delayMs = 450)
    {
        if (Motion.IsReduced)
        {
            BeginAnimation(RevealProperty, null);
            BeginAnimation(PointScaleProperty, null);
            return;
        }

        BeginAnimation(RevealProperty, Motion.Tween(0, 1, delayMs, 1250, Motion.InOut));
        BeginAnimation(PointScaleProperty, Motion.Tween(0, 1, delayMs + 1150, 300, Motion.Back));
        Motion.Pop(bubble, delayMs + 1300, 0.85, 8, 320);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        return new Size(
            double.IsInfinity(availableSize.Width) ? 480 : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? 240 : availableSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var labelWidth = valueLabels.Count == 0 ? 0 : valueLabels.Max(l => l.DesiredSize.Width);
        var bubbleHeight = bubble.DesiredSize.Height;
        var left = labelWidth + LabelGap;
        var topEdge = bubbleHeight + 16;
        plot = new Rect(left, topEdge, Math.Max(10, finalSize.Width - left - 14), Math.Max(10, finalSize.Height - topEdge - BottomLabels));

        for (var i = 0; i < valueLabels.Count; i++)
        {
            var label = valueLabels[i];
            var y = Y((decimal)i * step);
            label.Arrange(new Rect(new Point(left - LabelGap - label.DesiredSize.Width, y - (label.DesiredSize.Height / 2)), label.DesiredSize));
        }

        var count = days.Count;
        points = new Point[count];
        for (var i = 0; i < count; i++)
        {
            points[i] = new Point(count == 1 ? plot.Right : plot.Left + (plot.Width * i / (count - 1)), Y(days[i].Total));
        }

        foreach (var (label, index) in dateLabels)
        {
            var size = label.DesiredSize;
            var x = points[index].X;
            var at = index == 0 ? x : index == count - 1 ? x - size.Width : x - (size.Width / 2);
            label.Arrange(new Rect(new Point(Math.Max(0, at), plot.Bottom + 6), size));
        }

        if (count > 0)
        {
            var size = bubble.DesiredSize;
            var point = points[^1];
            var x = Math.Clamp(point.X - (size.Width / 2), plot.Left, Math.Max(plot.Left, finalSize.Width - size.Width));
            bubble.Arrange(new Rect(new Point(x, Math.Max(0, point.Y - 14 - size.Height)), size));
        }
        else
        {
            bubble.Arrange(new Rect(0, 0, 0, 0));
        }

        return finalSize;
    }

    protected override void OnRender(DrawingContext dc)
    {
        ArgumentNullException.ThrowIfNull(dc);
        base.OnRender(dc);
        if (GridBrush is { } grid)
        {
            var pen = new Pen(grid, 1);
            for (var value = 0m; value <= top; value += step)
            {
                var y = Math.Round(Y(value)) + 0.5;
                dc.DrawLine(pen, new Point(plot.Left, y), new Point(plot.Right, y));
            }
        }

        if (points.Length < 2 || LineBrush is not SolidColorBrush line)
        {
            return;
        }

        var curve = Curve(points, close: false);
        var area = Curve(points, close: true);
        var reveal = Math.Clamp(Reveal, 0, 1);
        var clipX = plot.Left + ((plot.Width + 20) * reveal);
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, Math.Max(0, clipX), ActualHeight)));
        var color = line.Color;
        var fill = new LinearGradientBrush(Color.FromArgb(87, color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B), 90);
        dc.DrawGeometry(fill, null, area);
        dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(56, color.R, color.G, color.B)), 9) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, curve);
        dc.DrawGeometry(null, new Pen(line, 3) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, curve);
        dc.Pop();

        var dot = PointBrush ?? line;
        if (reveal is > 0 and < 1)
        {
            // The pen drawing the line.
            var x = Math.Min(clipX, plot.Right);
            var pen = new Point(x, LineY(x));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(90, color.R, color.G, color.B)), null, pen, 11, 11);
            dc.DrawEllipse(dot, null, pen, 5, 5);
        }

        var scale = Math.Max(0, PointScale);
        if (scale > 0.001)
        {
            var today = points[^1];
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, color.R, color.G, color.B)), null, today, 14 * scale, 14 * scale);
            dc.DrawEllipse(dot, new Pen(line, 2), today, 6.5 * scale, 6.5 * scale);
        }
    }

    private double Y(decimal value) => top <= 0 ? plot.Bottom : plot.Bottom - (plot.Height * (double)(value / top));

    /// <summary>The line's height at x (a smooth step between the days, like the curve).</summary>
    private double LineY(double x)
    {
        for (var i = 0; i < points.Length - 1; i++)
        {
            if (x <= points[i + 1].X)
            {
                var u = Math.Clamp((x - points[i].X) / Math.Max(1, points[i + 1].X - points[i].X), 0, 1);
                var e = u * u * (3 - (2 * u));
                return points[i].Y + ((points[i + 1].Y - points[i].Y) * e);
            }
        }

        return points[^1].Y;
    }

    /// <summary>A smooth line through the points (each segment a cubic with flat ends); closed down to the axis for the area.</summary>
    private Geometry Curve(Point[] at, bool close)
    {
        var figure = new PathFigure { StartPoint = at[0], IsClosed = close, IsFilled = close };
        for (var i = 1; i < at.Length; i++)
        {
            var half = (at[i].X - at[i - 1].X) / 2;
            figure.Segments.Add(new BezierSegment(new Point(at[i - 1].X + half, at[i - 1].Y), new Point(at[i].X - half, at[i].Y), at[i], true));
        }

        if (close)
        {
            figure.Segments.Add(new LineSegment(new Point(at[^1].X, plot.Bottom), false));
            figure.Segments.Add(new LineSegment(new Point(at[0].X, plot.Bottom), false));
        }

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    private static TextBlock Label(string text, FlowDirection direction)
    {
        var label = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, FlowDirection = direction, IsHitTestVisible = false };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextSecondary");
        return label;
    }

    /// <summary>"6 Nov" or "6 تشرين الثاني" (the date without the year).</summary>
    private static string DayMonth(DateOnly date, AppLanguage language)
    {
        var text = DateText.ShortDate(date, language);
        var space = text.LastIndexOf(' ');
        return space > 0 ? text[..space] : text;
    }
}

/// <summary>
/// The dashboard's check-ins by hour (luxe design): rounded aqua bars that grow one after another with a small
/// overshoot (<see cref="Animate"/>), the busiest hour lit with a glow and its number above it, the hours under them.
/// Colours are theme tokens; always left to right (a time axis).
/// </summary>
public sealed class HourBars : Panel
{
    public static readonly DependencyProperty GrowProperty = DependencyProperty.Register(
        nameof(Grow), typeof(double), typeof(HourBars), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(
        nameof(BarBrush), typeof(Brush), typeof(HourBars), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PeakBrushProperty = DependencyProperty.Register(
        nameof(PeakBrush), typeof(Brush), typeof(HourBars), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GlowBrushProperty = DependencyProperty.Register(
        nameof(GlowBrush), typeof(Brush), typeof(HourBars), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BaseBrushProperty = DependencyProperty.Register(
        nameof(BaseBrush), typeof(Brush), typeof(HourBars), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double BarMs = 460;
    private const double StaggerMs = 45;
    private const double HourLabels = 24;

    private readonly List<TextBlock> hourLabels = [];
    private readonly TextBlock peakLabel;
    private HourBarsData data = new([], [], -1);
    private Rect area;
    private double slot;
    private double barWidth;
    private double max = 1;

    public HourBars()
    {
        FlowDirection = FlowDirection.LeftToRight;
        SnapsToDevicePixels = false;
        SetResourceReference(BarBrushProperty, "Brush.AccentInk");
        SetResourceReference(PeakBrushProperty, "Brush.AccentHi");
        SetResourceReference(GlowBrushProperty, "Brush.AccentGlow");
        SetResourceReference(BaseBrushProperty, "Brush.GlassBorderStrong");
        peakLabel = new TextBlock { FontSize = 14, FontWeight = FontWeights.ExtraBold, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        peakLabel.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
        Children.Add(peakLabel);
    }

    /// <summary>0 to 1: the run of the staggered bars (each bar eases on its own part).</summary>
    public double Grow
    {
        get => (double)GetValue(GrowProperty);
        set => SetValue(GrowProperty, value);
    }

    public Brush? BarBrush
    {
        get => (Brush?)GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    public Brush? PeakBrush
    {
        get => (Brush?)GetValue(PeakBrushProperty);
        set => SetValue(PeakBrushProperty, value);
    }

    public Brush? GlowBrush
    {
        get => (Brush?)GetValue(GlowBrushProperty);
        set => SetValue(GlowBrushProperty, value);
    }

    public Brush? BaseBrush
    {
        get => (Brush?)GetValue(BaseBrushProperty);
        set => SetValue(BaseBrushProperty, value);
    }

    public void SetData(HourBarsData hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        data = hours;
        foreach (var label in hourLabels)
        {
            Children.Remove(label);
        }

        hourLabels.Clear();
        foreach (var hour in hours.Hours)
        {
            var label = new TextBlock { Text = hour.ToString("00", CultureInfo.InvariantCulture), FontSize = 12, FontWeight = FontWeights.SemiBold, IsHitTestVisible = false };
            label.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextSecondary");
            hourLabels.Add(label);
            Children.Add(label);
        }

        peakLabel.Text = hours.PeakIndex >= 0 ? NumberText.Format(hours.Counts[hours.PeakIndex]) : "";
        peakLabel.Visibility = hours.PeakIndex >= 0 ? Visibility.Visible : Visibility.Collapsed;
        max = Math.Max(1, hours.Counts.Count == 0 ? 1 : hours.Counts.Max()) * 1.1;
        InvalidateMeasure();
        InvalidateVisual();
    }

    /// <summary>The bars grow one after another (45 ms apart, 460 ms each, a small overshoot), the busiest number fades in.</summary>
    public void Animate(double delayMs = 520)
    {
        if (Motion.IsReduced)
        {
            BeginAnimation(GrowProperty, null);
            return;
        }

        var total = BarMs + (StaggerMs * Math.Max(0, data.Counts.Count - 1));
        BeginAnimation(GrowProperty, Motion.Tween(0, 1, delayMs, total, LinearEase.Instance));
        if (data.PeakIndex >= 0)
        {
            Motion.Rise(peakLabel, delayMs + (StaggerMs * data.PeakIndex) + 300, 6, 300);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        return new Size(
            double.IsInfinity(availableSize.Width) ? 480 : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? 200 : availableSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var count = Math.Max(1, data.Counts.Count);
        var topSpace = peakLabel.DesiredSize.Height + 6;
        area = new Rect(0, topSpace, finalSize.Width, Math.Max(10, finalSize.Height - topSpace - HourLabels));
        slot = area.Width / count;
        barWidth = Math.Max(4, Math.Min(30, slot * 0.62));
        for (var i = 0; i < hourLabels.Count; i++)
        {
            var size = hourLabels[i].DesiredSize;
            hourLabels[i].Arrange(new Rect(new Point((slot * i) + ((slot - size.Width) / 2), area.Bottom + 6), size));
        }

        if (data.PeakIndex >= 0)
        {
            var size = peakLabel.DesiredSize;
            var height = area.Height * data.Counts[data.PeakIndex] / max;
            peakLabel.Arrange(new Rect(new Point((slot * data.PeakIndex) + ((slot - size.Width) / 2), Math.Max(0, area.Bottom - height - size.Height - 4)), size));
        }

        return finalSize;
    }

    protected override void OnRender(DrawingContext dc)
    {
        ArgumentNullException.ThrowIfNull(dc);
        base.OnRender(dc);
        if (BaseBrush is { } baseline)
        {
            var y = Math.Round(area.Bottom) + 0.5;
            dc.DrawLine(new Pen(baseline, 1), new Point(0, y), new Point(area.Right, y));
        }

        if (BarBrush is not SolidColorBrush bar || data.Counts.Count == 0)
        {
            return;
        }

        var color = bar.Color;
        var normal = new LinearGradientBrush(color, Color.FromArgb(140, color.R, color.G, color.B), 90);
        var stub = new SolidColorBrush(Color.FromArgb(60, color.R, color.G, color.B));
        var elapsed = Math.Clamp(Grow, 0, 1) * (BarMs + (StaggerMs * Math.Max(0, data.Counts.Count - 1)));
        for (var i = 0; i < data.Counts.Count; i++)
        {
            var p = BackOut(Math.Clamp((elapsed - (StaggerMs * i)) / BarMs, 0, 1));
            var x = (slot * i) + ((slot - barWidth) / 2);
            var count = data.Counts[i];
            if (count == 0)
            {
                dc.DrawRoundedRectangle(stub, null, new Rect(x, area.Bottom - 3, barWidth, 3), 1.5, 1.5);
                continue;
            }

            var height = Math.Max(0, area.Height * count / max * p);
            if (height < 0.5)
            {
                continue;
            }

            var rect = new Rect(x, area.Bottom - height, barWidth, height);
            var radius = Math.Min(barWidth / 3, height / 2);
            if (i == data.PeakIndex)
            {
                if (GlowBrush is { } glow)
                {
                    dc.PushOpacity(Math.Clamp(p, 0, 1));
                    dc.DrawRectangle(glow, null, new Rect(x - barWidth, rect.Top - 14, barWidth * 3, height + 28));
                    dc.Pop();
                }

                var top = (PeakBrush as SolidColorBrush)?.Color ?? color;
                var peak = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(0, 1),
                    GradientStops =
                    {
                        new GradientStop(top, 0),
                        new GradientStop(color, 0.3),
                        new GradientStop(Color.FromArgb(160, color.R, color.G, color.B), 1),
                    },
                };
                dc.DrawRoundedRectangle(peak, null, rect, radius, radius);
            }
            else
            {
                dc.DrawRoundedRectangle(normal, null, rect, radius, radius);
            }
        }
    }

    /// <summary>Back ease out (amplitude 0.3), like <see cref="Motion.Back"/>.</summary>
    private static double BackOut(double p)
    {
        const double C1 = 1.25;
        const double C3 = C1 + 1;
        var q = p - 1;
        return 1 + (C3 * q * q * q) + (C1 * q * q);
    }

    /// <summary>A linear ease (the bars ease on their own).</summary>
    private sealed class LinearEase : System.Windows.Media.Animation.IEasingFunction
    {
        public static LinearEase Instance { get; } = new();

        public double Ease(double normalizedTime) => normalizedTime;
    }
}
