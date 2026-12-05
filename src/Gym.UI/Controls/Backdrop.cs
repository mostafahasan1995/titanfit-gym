using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Gym.UI.Controls;

/// <summary>
/// The window's backdrop behind every screen (luxe design): a soft radial light in the middle, an aqua light at the top,
/// a faint gold light at the bottom and a light film grain, all from the theme tokens (<c>Brush.BackdropBase</c>,
/// <c>Brush.BackdropGlow</c>, <c>Brush.BackdropGold</c>, <c>Color.Noise</c>). The glass panels are translucent over it.
/// It is drawn once and cached as a bitmap (<see cref="BitmapCache"/>), never animated, and takes no input.
/// </summary>
public sealed class Backdrop : Grid
{
    private const int GrainSize = 128;

    private readonly Rectangle grain = new();

    public Backdrop()
    {
        IsHitTestVisible = false;
        Focusable = false;
        SnapsToDevicePixels = true;
        CacheMode = new BitmapCache { SnapsToDevicePixels = true };
        Children.Add(Layer("Brush.BackdropBase"));
        Children.Add(Layer("Brush.BackdropGlow"));
        Children.Add(Layer("Brush.BackdropGold"));
        Children.Add(grain);
        Loaded += (_, _) => UpdateGrain();
        UiTheme.Changed += (_, _) => Dispatcher.InvokeAsync(UpdateGrain);
        UpdateGrain();
    }

    private static Rectangle Layer(string brush)
    {
        var layer = new Rectangle();
        layer.SetResourceReference(Shape.FillProperty, brush);
        return layer;
    }

    /// <summary>The grain in the theme's noise colour (white specks on Deep Teal, dark ones on Light).</summary>
    private void UpdateGrain()
    {
        var color = TryFindResource("Color.Noise") is Color noise ? noise : Color.FromArgb(0x0E, 0xFF, 0xFF, 0xFF);
        grain.Fill = Grain(color);
    }

    private static readonly Dictionary<Color, ImageBrush> Grains = [];

    /// <summary>A 128 px tile of random specks: each pixel 0 to the colour's alpha (deterministic).</summary>
    internal static ImageBrush Grain(Color color)
    {
        if (Grains.TryGetValue(color, out var cached))
        {
            return cached;
        }

        var pixels = new byte[GrainSize * GrainSize * 4];
        var random = new Random(1995);
        for (var i = 0; i < GrainSize * GrainSize; i++)
        {
            // A fine, faint grain: 0 to the colour's alpha, mostly around half of it (like the design's fractal noise).
            var alpha = (int)Math.Round((random.NextDouble() + random.NextDouble()) / 2 * color.A);
            // Premultiplied BGRA.
            pixels[(i * 4) + 0] = (byte)(color.B * alpha / 255);
            pixels[(i * 4) + 1] = (byte)(color.G * alpha / 255);
            pixels[(i * 4) + 2] = (byte)(color.R * alpha / 255);
            pixels[(i * 4) + 3] = (byte)alpha;
        }

        var bitmap = BitmapSource.Create(GrainSize, GrainSize, 96, 96, PixelFormats.Pbgra32, null, pixels, GrainSize * 4);
        bitmap.Freeze();
        var brush = new ImageBrush(bitmap)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, GrainSize, GrainSize),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None,
        };
        brush.Freeze();
        Grains[color] = brush;
        return brush;
    }
}
