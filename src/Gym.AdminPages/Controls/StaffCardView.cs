using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;
using Microsoft.Win32;

namespace Gym.Admin.Controls;

/// <summary>
/// The staff attendance card (H1; v0.8: the printed card with the photo, the full name and the position, <see cref="StaffCardLayout"/>):
/// the card as it prints (white, in both themes), with Copy image, Save image (the card as a PNG) and Print (the real ID-1
/// size). The QR is never mirrored, also in Arabic.
/// </summary>
internal sealed class StaffCardView : UserControl
{
    /// <summary>The card image's resolution (Copy, Save): 300 dpi, sharp when printed from the file.</summary>
    public const double ImageDpi = 300;

    private readonly Viewbox preview = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly IShellUi ui;
    private StaffCardLayout? layout;
    private ImageSource? photo;
    private byte[]? qrPng;
    private int staffId;

    public StaffCardView(IShellUi ui, double previewWidth = 440)
    {
        this.ui = ui;
        preview.Width = previewWidth;
        var shadow = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Center, Child = preview };
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(MakeButton(StaffHrText.CopyImage, null, OnCopyClick));
        buttons.Children.Add(MakeButton(StaffHrText.SaveImage, null, OnSaveClick));
        buttons.Children.Add(MakeButton(StaffHrText.Print, UiIcons.Printer, OnPrintClick));
        var panel = new StackPanel();
        panel.Children.Add(shadow);
        panel.Children.Add(buttons);
        Content = panel;
    }

    /// <summary>The QR's PNG (black on white, 16 pixels per module).</summary>
    public byte[]? Png => qrPng;

    /// <summary>The card shown (tests, smoke screenshots).</summary>
    public StaffCardLayout? Layout => layout;

    /// <summary>Shows the card of a staff member: his photo (null: his initials), name, position and card code.</summary>
    public void Show(int id, string name, string position, string cardCode, ImageSource? staffPhoto)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardCode);
        staffId = id;
        photo = staffPhoto;
        qrPng = StaffCardQr.CreatePng(cardCode);
        layout = StaffCardLayout.For(name, position, staffPhoto is not null, cardCode, UiLanguage.Current);
        preview.Child = Build(screen: true);
    }

    /// <summary>The card, drawn at its real size (1/96 inch units): for the screen inside a frame, for paper and the image plain.</summary>
    private Border Build(bool screen)
    {
        var card = StaffCardVisual.Build(layout!, photo, Images.FromBytes(qrPng), Font("Font.Heading"), Font("Font.Body"));
        if (!screen)
        {
            return card;
        }

        // On screen a soft shadow around the white card, so it reads as a card in the dark theme too.
        return new Border
        {
            Padding = new Thickness(6),
            Child = card,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.35, Color = Colors.Black },
        };
    }

    // The app's fonts (the view may not be in a window yet: the application's resources then).
    private FontFamily Font(string key) =>
        TryFindResource(key) as FontFamily ?? Application.Current?.TryFindResource(key) as FontFamily ?? new FontFamily("Segoe UI");

    private static Button MakeButton(LocalText text, Geometry? icon, RoutedEventHandler click)
    {
        var button = new Button { Content = text.Current, Margin = new Thickness(4) };
        button.SetResourceReference(StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(button, icon);
        button.Click += click;
        return button;
    }

    /// <summary>The card as a 300 dpi bitmap.</summary>
    private BitmapSource? RenderImage()
    {
        if (layout is null)
        {
            return null;
        }

        var card = Build(screen: false);
        card.Measure(new Size(layout.Width, layout.Height));
        card.Arrange(new Rect(0, 0, layout.Width, layout.Height));
        card.UpdateLayout();
        var scale = ImageDpi / 96;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(layout.Width * scale), (int)Math.Ceiling(layout.Height * scale), ImageDpi, ImageDpi, PixelFormats.Pbgra32);
        bitmap.Render(card);
        bitmap.Freeze();
        return bitmap;
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (RenderImage() is not { } image)
        {
            return;
        }

        try
        {
            Clipboard.SetImage(image);
            ui.Toast(StaffHrText.ImageCopied);
        }
        catch (ExternalException)
        {
            ui.Toast(StaffHrText.CopyFailed, ToastKind.Error);
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (RenderImage() is not { } image)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            FileName = StaffCardQr.FileName(staffId),
            Filter = StaffHrText.PngFilter.Current,
            DefaultExt = ".png",
            AddExtension = true,
        };
        var owner = Window.GetWindow(this);
        var chosen = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        if (chosen != true)
        {
            return;
        }

        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var file = File.Create(dialog.FileName))
            {
                encoder.Save(file);
            }

            ui.Toast(StaffHrText.ImageSaved);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ui.Toast(StaffHrText.SaveFailed.Format(UiLanguage.Current, ex.Message), ToastKind.Error);
        }
    }

    private void OnPrintClick(object sender, RoutedEventArgs e)
    {
        if (layout is null)
        {
            return;
        }

        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var page = BuildPrintPage(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight);
            dialog.PrintVisual(page, "TITANFIT " + layout.Name);
        }
#pragma warning disable CA1031 // Any printer problem is shown to the staff instead of closing the app.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            ui.Toast(StaffHrText.PrintFailed.Format(UiLanguage.Current, ex.Message), ToastKind.Error);
        }
    }

    // The card at its real size (85.6 × 54 mm) near the top of a white page, ready to cut out (or on a card printer).
    private Border BuildPrintPage(double width, double height)
    {
        var card = Build(screen: false);
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Top;
        card.Margin = new Thickness(0, 48, 0, 0);
        var page = new Border { Width = width, Height = height, Background = Brushes.White, Child = card };
        page.Measure(new Size(width, height));
        page.Arrange(new Rect(0, 0, width, height));
        page.UpdateLayout();
        return page;
    }
}

/// <summary>Draws a <see cref="StaffCardLayout"/>: the same visual on screen, on paper and as the image.</summary>
internal static class StaffCardVisual
{
    private static readonly Brush Ink = Frozen(Color.FromRgb(0x10, 0x1A, 0x20));
    private static readonly Brush Muted = Frozen(Color.FromRgb(0x4A, 0x55, 0x5C));
    private static readonly Brush Band = Frozen(Color.FromRgb(0x0B, 0x2A, 0x33));
    private static readonly Brush Accent = Frozen(Color.FromRgb(0x1F, 0xB5, 0xC9));
    private static readonly Brush PhotoBack = Frozen(Color.FromRgb(0xE6, 0xEC, 0xEE));
    private static readonly Brush Edge = Frozen(Color.FromRgb(0xB8, 0xC2, 0xC6));

    public static Border Build(StaffCardLayout layout, ImageSource? photo, ImageSource? qr, FontFamily heading, FontFamily body)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var direction = layout.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        // The band: TITANFIT and the card's title, with a thin accent line under it.
        var brand = new TextBlock
        {
            Text = layout.Brand,
            FontFamily = heading,
            FontSize = 15,
            FontWeight = FontWeights.ExtraBold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight,
        };
        var title = new TextBlock
        {
            Text = layout.Title,
            FontFamily = body,
            FontSize = 9.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = Accent,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        DockPanel.SetDock(brand, Dock.Left);
        var bandRow = new DockPanel { LastChildFill = true };
        bandRow.Children.Add(brand);
        bandRow.Children.Add(title);
        var band = new Border
        {
            Height = StaffCardLayout.BandHeight,
            Background = Band,
            Padding = new Thickness(StaffCardLayout.Padding, 0, StaffCardLayout.Padding, 0),
            BorderBrush = Accent,
            BorderThickness = new Thickness(0, 0, 0, 2),
            Child = bandRow,
        };

        // The photo, or the initials on a light tile.
        var photoTile = new Border
        {
            Width = StaffCardLayout.PhotoWidth,
            Height = StaffCardLayout.PhotoHeight,
            CornerRadius = new CornerRadius(8),
            BorderBrush = Edge,
            BorderThickness = new Thickness(0.75),
            VerticalAlignment = VerticalAlignment.Center,
            Background = photo is null ? PhotoBack : new ImageBrush(photo) { Stretch = Stretch.UniformToFill },
        };
        if (photo is null)
        {
            photoTile.Child = new TextBlock
            {
                Text = layout.Initials,
                FontFamily = heading,
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = Muted,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        // The name (up to two lines), the position, the footer.
        var name = new TextBlock
        {
            FontFamily = heading,
            FontSize = layout.NameFontSize,
            FontWeight = FontWeights.Bold,
            Foreground = Ink,
            TextWrapping = TextWrapping.Wrap,
            MaxHeight = layout.NameFontSize * 2.7,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            LineHeight = layout.NameFontSize * 1.3,
        };
        BidiText.SetText(name, layout.Name);
        var position = new TextBlock
        {
            FontFamily = body,
            FontSize = layout.PositionFontSize,
            FontWeight = FontWeights.SemiBold,
            Foreground = Muted,
            Margin = new Thickness(0, 3, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            MaxHeight = layout.PositionFontSize * 2.8,
        };
        BidiText.SetText(position, layout.Position);
        var accentLine = new Border { Width = 26, Height = 2, Background = Accent, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(StaffCardLayout.Gap, 0, StaffCardLayout.Gap, 0) };
        text.Children.Add(name);
        text.Children.Add(position);
        text.Children.Add(accentLine);

        // The QR (never mirrored) and its code.
        var qrImage = new Image { Source = qr, Width = StaffCardLayout.QrSide, Height = StaffCardLayout.QrSide, Stretch = Stretch.Uniform, FlowDirection = FlowDirection.LeftToRight };
        RenderOptions.SetBitmapScalingMode(qrImage, BitmapScalingMode.NearestNeighbor);
        var code = new TextBlock
        {
            Text = layout.Code,
            FontFamily = body,
            FontSize = 5.2,
            Foreground = Muted,
            HorizontalAlignment = HorizontalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Thickness(-8, 1, -8, 0), // the whole code under the QR (a little wider than it)
        };
        var qrPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        qrPanel.Children.Add(qrImage);
        qrPanel.Children.Add(code);

        var bodyGrid = new Grid { Margin = new Thickness(StaffCardLayout.Padding, 8, StaffCardLayout.Padding, 4) };
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(text, 1);
        Grid.SetColumn(qrPanel, 2);
        bodyGrid.Children.Add(photoTile);
        bodyGrid.Children.Add(text);
        bodyGrid.Children.Add(qrPanel);

        var footer = new TextBlock
        {
            Text = layout.Footer,
            FontFamily = body,
            FontSize = 6.5,
            Foreground = Muted,
            Margin = new Thickness(StaffCardLayout.Padding, 0, StaffCardLayout.Padding, 6),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var root = new DockPanel { FlowDirection = direction, LastChildFill = true };
        DockPanel.SetDock(band, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(band);
        root.Children.Add(footer);
        root.Children.Add(bodyGrid);
        return new Border
        {
            Width = layout.Width,
            Height = layout.Height,
            CornerRadius = new CornerRadius(11),
            Background = Brushes.White,
            BorderBrush = Edge,
            BorderThickness = new Thickness(0.75),
            ClipToBounds = true,
            Child = new Border { CornerRadius = new CornerRadius(11), ClipToBounds = true, Child = root },
        };
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
