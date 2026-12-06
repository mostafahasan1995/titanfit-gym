using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gym.Reception.Views;

/// <summary>
/// The member's signature on the screen (H3, optional): ink on white paper above a line, with the mouse, a pen or a
/// finger. <see cref="ToPng"/> gives the PNG recorded with the acceptance (at most 200 KB, the server's limit).
/// </summary>
internal sealed class SignaturePad : UserControl
{
    private readonly InkCanvas canvas;

    public SignaturePad()
    {
        canvas = new InkCanvas
        {
            Height = 140,
            FlowDirection = FlowDirection.LeftToRight,
            Background = SignatureImage.Paper,
            DefaultDrawingAttributes = SignatureImage.PenAttributes(),
            EditingMode = InkCanvasEditingMode.Ink,
            Cursor = Cursors.Pen,
        };
        canvas.StrokeCollected += (_, _) => Changed?.Invoke(this, EventArgs.Empty);

        // The line to sign on, and a faint cross at its start (like on paper).
        var line = new Border
        {
            Height = 1.5,
            Background = SignatureImage.Line,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(28, 0, 28, 34),
            IsHitTestVisible = false,
        };
        var mark = new TextBlock
        {
            Text = "×",
            FontSize = 18,
            Foreground = SignatureImage.Line,
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(12, 0, 0, 34),
            IsHitTestVisible = false,
        };
        var surface = new Grid { FlowDirection = FlowDirection.LeftToRight };
        surface.Children.Add(canvas);
        surface.Children.Add(line);
        surface.Children.Add(mark);
        var frame = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1.5), ClipToBounds = true, Child = surface, Background = SignatureImage.Paper };
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.GlassBorderStrong");
        Content = frame;
    }

    /// <summary>A stroke was drawn or the pad was cleared.</summary>
    public event EventHandler? Changed;

    public bool HasInk => canvas.Strokes.Count > 0;

    public void Clear()
    {
        canvas.Strokes.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The signature as a PNG (black ink on white), or null when nothing was drawn.</summary>
    public byte[]? ToPng()
    {
        if (!HasInk)
        {
            return null;
        }

        var width = canvas.ActualWidth > 0 ? canvas.ActualWidth : 560;
        var height = canvas.ActualHeight > 0 ? canvas.ActualHeight : canvas.Height;
        return SignatureImage.Png(canvas.Strokes, new Size(width, height));
    }

    /// <summary>Smoke screenshots: a made-up signature.</summary>
    public void DrawSample()
    {
        canvas.Strokes = SignatureImage.SampleStrokes();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>The signature's ink, paper and PNG (H3: a PNG of at most 200 KB, checked again by the server).</summary>
public static class SignatureImage
{
    /// <summary>The server's limit (<c>signature_too_large</c>).</summary>
    public const int MaxBytes = 200 * 1024;

    /// <summary>The paper of the pad and of the image (white in both themes, like printouts).</summary>
    public static SolidColorBrush Paper { get; } = Frozen(Color.FromRgb(0xFF, 0xFF, 0xFF));

    /// <summary>The line to sign on.</summary>
    public static SolidColorBrush Line { get; } = Frozen(Color.FromRgb(0x9A, 0xA8, 0xB0));

    /// <summary>The pen: dark blue-black ink, smooth.</summary>
    public static DrawingAttributes PenAttributes() => new()
    {
        Color = Color.FromRgb(0x14, 0x1F, 0x3A),
        Width = 2.8,
        Height = 2.8,
        FitToCurve = true,
        IgnorePressure = false,
    };

    /// <summary>
    /// The strokes drawn on white at the pad's size; drawn smaller when the PNG would pass <see cref="MaxBytes"/>.
    /// </summary>
    public static byte[] Png(StrokeCollection strokes, Size size)
    {
        ArgumentNullException.ThrowIfNull(strokes);
        byte[] png = [];
        foreach (var scale in new[] { 1.0, 0.5, 0.25 })
        {
            png = Render(strokes, size, scale);
            if (png.Length <= MaxBytes)
            {
                break;
            }
        }

        return png;
    }

    /// <summary>A made-up signature for the smoke screenshots and the tests (an initial, a flowing name, a flourish).</summary>
    public static StrokeCollection SampleStrokes()
    {
        var strokes = new StrokeCollection();
        strokes.Add(MakeStroke(60, t => (40 + 60 * t, 88 - 46 * Math.Sin(Math.PI * t) + 12 * Math.Sin(4 * Math.PI * t))));
        strokes.Add(MakeStroke(120, t => (98 + 230 * t, 84 + 16 * Math.Sin(7 * Math.PI * t) * (1 - 0.45 * t) - 10 * t)));
        strokes.Add(MakeStroke(50, t => (70 + 280 * t, 112 + 6 * Math.Sin(Math.PI * t))));
        return strokes;
    }

    private static Stroke MakeStroke(int count, Func<double, (double X, double Y)> path)
    {
        var points = new StylusPointCollection();
        for (var i = 0; i < count; i++)
        {
            var (x, y) = path(i / (double)(count - 1));
            points.Add(new StylusPoint(x, y));
        }

        return new Stroke(points, PenAttributes());
    }

    private static byte[] Render(StrokeCollection strokes, Size size, double scale)
    {
        var width = Math.Max(1, (int)Math.Ceiling(size.Width * scale));
        var height = Math.Max(1, (int)Math.Ceiling(size.Height * scale));
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(Paper, null, new Rect(0, 0, width, height));
            context.PushTransform(new ScaleTransform(scale, scale));
            strokes.Draw(context);
            context.Pop();
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
