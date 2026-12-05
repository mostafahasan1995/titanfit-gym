using System.Windows;
using System.Windows.Controls;

namespace Gym.UI.Controls;

/// <summary>
/// A list panel whose items move into place (luxe motion): <c>&lt;ItemsPanelTemplate&gt;&lt;controls:AnimatedPanel Columns="4" /&gt;&lt;/ItemsPanelTemplate&gt;</c>.
/// <list type="bullet">
/// <item>One column (default): a stack, each item as high as it wants. More columns: equal cells like a UniformGrid
/// (cell height = the tallest item).</item>
/// <item>When items are added or removed, the ones that stay slide from their old place to the new one (480 ms),
/// a single new item pops in (fade, grow from 90 % with a small overshoot) and a batch of new items (the first load)
/// rises in one after the other (40 ms apart).</item>
/// <item>Only the items' transforms and opacity are animated, never the layout. A resize just lays out again.</item>
/// </list>
/// With reduced motion everything is in place at once.
/// </summary>
public sealed class AnimatedPanel : Panel
{
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(int), typeof(AnimatedPanel),
        new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.AffectsMeasure), v => v is int i && i >= 1);

    /// <summary>Delay before a single new item pops in (the others make room first), ms.</summary>
    public static readonly DependencyProperty EnterDelayProperty = DependencyProperty.Register(
        nameof(EnterDelay), typeof(double), typeof(AnimatedPanel), new FrameworkPropertyMetadata(140d));

    private readonly Dictionary<UIElement, Point> positions = [];
    private readonly List<UIElement> added = [];
    private bool changed;

    /// <summary>1 = a stack; more = a grid of equal cells.</summary>
    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public double EnterDelay
    {
        get => (double)GetValue(EnterDelayProperty);
        set => SetValue(EnterDelayProperty, value);
    }

    protected override void OnVisualChildrenChanged(DependencyObject visualAdded, DependencyObject visualRemoved)
    {
        base.OnVisualChildrenChanged(visualAdded, visualRemoved);
        if (visualAdded is UIElement element)
        {
            added.Add(element);
        }

        if (visualRemoved is UIElement removed)
        {
            positions.Remove(removed);
            added.Remove(removed);
        }

        changed = true;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var columns = Math.Max(1, Columns);
        var children = InternalChildren;
        if (columns == 1)
        {
            var width = 0d;
            var height = 0d;
            foreach (UIElement child in children)
            {
                child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
                width = Math.Max(width, child.DesiredSize.Width);
                height += child.DesiredSize.Height;
            }

            return new Size(width, height);
        }

        var cellWidth = double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : availableSize.Width / columns;
        var cellHeight = 0d;
        var widest = 0d;
        foreach (UIElement child in children)
        {
            child.Measure(new Size(cellWidth, double.PositiveInfinity));
            cellHeight = Math.Max(cellHeight, child.DesiredSize.Height);
            widest = Math.Max(widest, child.DesiredSize.Width);
        }

        var rows = (children.Count + columns - 1) / columns;
        var totalWidth = double.IsInfinity(cellWidth) ? widest * columns : availableSize.Width;
        return new Size(totalWidth, rows * cellHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = Math.Max(1, Columns);
        var children = InternalChildren;
        var animate = changed && !Motion.IsReduced && IsLoaded;
        var cellWidth = finalSize.Width / columns;
        var cellHeight = 0d;
        if (columns > 1)
        {
            foreach (UIElement child in children)
            {
                cellHeight = Math.Max(cellHeight, child.DesiredSize.Height);
            }
        }

        var y = 0d;
        var batch = added.Count > 1;
        var entered = 0;
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            Rect rect;
            if (columns == 1)
            {
                rect = new Rect(0, y, finalSize.Width, child.DesiredSize.Height);
                y += child.DesiredSize.Height;
            }
            else
            {
                rect = new Rect((i % columns) * cellWidth, (i / columns) * cellHeight, cellWidth, cellHeight);
            }

            child.Arrange(rect);
            if (animate)
            {
                if (added.Contains(child))
                {
                    if (batch)
                    {
                        Motion.Rise(child, 40 * entered++);
                    }
                    else
                    {
                        Motion.Enter(child, positions.Count == 0 ? 0 : EnterDelay);
                    }
                }
                else if (positions.TryGetValue(child, out var old) && old != rect.TopLeft)
                {
                    Motion.Shift(child, old - rect.TopLeft);
                }
            }

            positions[child] = rect.TopLeft;
        }

        added.Clear();
        changed = false;
        return finalSize;
    }
}
