using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Controls;

/// <summary>
/// An on-screen signature (H3): a white pad to sign on with the mouse, a pen or a finger (<see cref="InkCanvas"/>), the
/// signer's caption and a Clear button. <see cref="ToPng"/> gives the strokes as a PNG with a transparent background,
/// cropped to the drawing (at most 200 KB, <see cref="SignatureImage"/>). White in both themes, like paper.
/// </summary>
internal sealed class SignaturePad : UserControl
{
    private readonly InkCanvas canvas;
    private readonly TextBlock hint;

    public SignaturePad(string caption, string? name = null)
    {
        var title = new TextBlock { Text = caption, TextWrapping = TextWrapping.Wrap };
        title.SetResourceReference(StyleProperty, "Text.Strong");
        var who = new TextBlock { Text = name ?? "", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        who.SetResourceReference(StyleProperty, "Text.Caption");
        if (string.IsNullOrWhiteSpace(name))
        {
            who.Visibility = Visibility.Collapsed;
        }

        var clear = new Button { Content = DocumentsText.ClearSignature.Current, Padding = new Thickness(14, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
        clear.SetResourceReference(StyleProperty, "Button.Ghost");
        clear.Click += (_, _) => Clear();
        DockPanel.SetDock(clear, Dock.Right);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(title);
        titles.Children.Add(who);
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        top.Children.Add(clear);
        top.Children.Add(titles);

        canvas = new InkCanvas
        {
            Background = Brushes.Transparent,
            Height = 150,
            EditingMode = InkCanvasEditingMode.Ink,
            FlowDirection = FlowDirection.LeftToRight,
            Cursor = Cursors.Pen,
        };
        canvas.DefaultDrawingAttributes = new DrawingAttributes
        {
            Color = Color.FromRgb(0x0B, 0x22, 0x28),
            Width = 2.6,
            Height = 2.6,
            FitToCurve = true,
            IgnorePressure = false,
        };
        canvas.StrokeCollected += (_, _) => Changed();
        canvas.StrokeErased += (_, _) => Changed();

        hint = new TextBlock
        {
            Text = DocumentsText.SignHere.Current,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x99, 0x9E)),
            FontSize = 13,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        var line = new Border
        {
            Height = 1,
            Background = new SolidColorBrush(Color.FromRgb(0xC6, 0xD2, 0xD6)),
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(18, 0, 18, 34),
            IsHitTestVisible = false,
        };
        var surface = new Grid();
        surface.Children.Add(hint);
        surface.Children.Add(line);
        surface.Children.Add(canvas);
        var paper = new Border
        {
            Child = surface,
            Background = Brushes.White,
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
        };
        paper.SetResourceReference(Border.BorderBrushProperty, "Brush.GlassBorderStrong");

        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        root.Children.Add(paper);
        Content = root;
    }

    /// <summary>Raised when a stroke is drawn or the pad is cleared.</summary>
    public event EventHandler? SignatureChanged;

    public bool HasSignature => canvas.Strokes.Count > 0;

    public void Clear()
    {
        canvas.Strokes.Clear();
        Changed();
    }

    /// <summary>The drawing as a PNG (transparent, cropped, at most 200 KB), or null when nothing was drawn.</summary>
    public byte[]? ToPng()
    {
        if (canvas.Strokes.Count == 0)
        {
            return null;
        }

        var bounds = canvas.Strokes.GetBounds();
        bounds.Inflate(8, 8);
        foreach (var factor in new[] { 1.0, 0.6, 0.35 })
        {
            var scale = SignatureImage.Scale(bounds.Width, bounds.Height) * factor;
            var png = Encode(bounds, scale);
            if (SignatureImage.Fits(png))
            {
                return png;
            }
        }

        return null;
    }

    /// <summary>Smoke screenshots: a handwritten-looking signature (no mouse in CI).</summary>
    public void DrawSampleForSmoke(int variant)
    {
        canvas.Strokes.Clear();
        var points = new StylusPointCollection();
        var width = 230.0 + (variant * 25);
        for (var i = 0; i <= 140; i++)
        {
            var t = i / 140.0;
            var x = 36 + (t * width);
            var wave = Math.Sin(t * Math.PI * (5 + variant)) * (20 - (10 * t));
            var loop = Math.Cos(t * Math.PI * (11 + (2 * variant))) * 6;
            points.Add(new StylusPoint(x, 78 + wave + loop - (12 * t)));
        }

        canvas.Strokes.Add(new Stroke(points, canvas.DefaultDrawingAttributes.Clone()));
        var underline = new StylusPointCollection
        {
            new StylusPoint(40 + (variant * 10), 112),
            new StylusPoint(140, 109),
            new StylusPoint(250 + (variant * 20), 104),
        };
        canvas.Strokes.Add(new Stroke(underline, canvas.DefaultDrawingAttributes.Clone()));
        Changed();
    }

    private byte[] Encode(Rect bounds, double scale)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(scale, scale));
            context.PushTransform(new TranslateTransform(-bounds.X, -bounds.Y));
            canvas.Strokes.Draw(context);
            context.Pop();
            context.Pop();
        }

        var bitmap = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(bounds.Width * scale)), Math.Max(1, (int)Math.Ceiling(bounds.Height * scale)), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private void Changed()
    {
        hint.Visibility = canvas.Strokes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SignatureChanged?.Invoke(this, EventArgs.Empty);
    }
}
