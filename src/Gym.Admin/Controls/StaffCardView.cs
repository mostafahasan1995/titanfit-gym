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
/// A staff attendance QR card (H1) with Copy image, Save image and Print, like the member QR at reception. The QR tile is
/// black on white in both themes (<c>Brush.Paper</c>); the print-out is black on white.
/// </summary>
internal sealed class StaffCardView : UserControl
{
    private readonly Image qrImage = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock nameText = new() { HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock positionText = new() { HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock codeText = new() { HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
    private readonly IShellUi ui;
    private byte[]? png;
    private int staffId;
    private string staffName = "";
    private string positionName = "";
    private string code = "";

    public StaffCardView(IShellUi ui, double qrSize = 200)
    {
        this.ui = ui;
        var tile = new Border
        {
            Width = qrSize,
            Height = qrSize,
            Padding = new Thickness(6),
            CornerRadius = new CornerRadius(14),
            HorizontalAlignment = HorizontalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight, // a mirrored QR cannot be read
            Child = qrImage,
        };
        tile.SetResourceReference(Border.BackgroundProperty, "Brush.Paper");
        tile.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");
        tile.BorderThickness = new Thickness(1);
        RenderOptions.SetBitmapScalingMode(qrImage, BitmapScalingMode.NearestNeighbor);

        nameText.SetResourceReference(StyleProperty, "Text.Strong");
        nameText.FontSize = 18;
        nameText.Margin = new Thickness(0, 12, 0, 0);
        positionText.SetResourceReference(StyleProperty, "Text.Caption");
        positionText.Margin = new Thickness(0, 2, 0, 0);
        codeText.SetResourceReference(StyleProperty, "Text.Caption");
        codeText.FontSize = 12;
        codeText.Margin = new Thickness(0, 6, 0, 0);

        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(MakeButton(StaffHrText.CopyImage, null, OnCopyClick));
        buttons.Children.Add(MakeButton(StaffHrText.SaveImage, null, OnSaveClick));
        buttons.Children.Add(MakeButton(StaffHrText.Print, UiIcons.Printer, OnPrintClick));

        var panel = new StackPanel();
        panel.Children.Add(tile);
        panel.Children.Add(nameText);
        panel.Children.Add(positionText);
        panel.Children.Add(codeText);
        panel.Children.Add(buttons);
        Content = panel;
    }

    /// <summary>The PNG on screen (black on white, 16 pixels per module).</summary>
    public byte[]? Png => png;

    public void Show(int id, string name, string position, string cardCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardCode);
        staffId = id;
        staffName = name ?? "";
        positionName = position ?? "";
        code = cardCode;
        png = StaffCardQr.CreatePng(cardCode);
        qrImage.Source = Images.FromBytes(png);
        BidiText.SetText(nameText, staffName);
        BidiText.SetText(positionText, positionName);
        codeText.Text = cardCode;
    }

    private static Button MakeButton(LocalText text, Geometry? icon, RoutedEventHandler click)
    {
        var button = new Button { Content = text.Current, Margin = new Thickness(4) };
        button.SetResourceReference(StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(button, icon);
        button.Click += click;
        return button;
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (qrImage.Source is not BitmapSource image)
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
        if (png is null)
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
            File.WriteAllBytes(dialog.FileName, png);
            ui.Toast(StaffHrText.ImageSaved);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ui.Toast(StaffHrText.SaveFailed.Format(UiLanguage.Current, ex.Message), ToastKind.Error);
        }
    }

    private void OnPrintClick(object sender, RoutedEventArgs e)
    {
        if (qrImage.Source is null)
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
            dialog.PrintVisual(page, "TITANFIT " + staffName);
        }
#pragma warning disable CA1031 // Any printer problem is shown to the staff instead of closing the app.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            ui.Toast(StaffHrText.PrintFailed.Format(UiLanguage.Current, ex.Message), ToastKind.Error);
        }
    }

    // Black on white for paper, whatever the screen theme: a card-sized frame with the QR, the name and the position.
    private Border BuildPrintPage(double width, double height)
    {
        var heading = (FontFamily)FindResource("Font.Heading");
        var body = (FontFamily)FindResource("Font.Body");
        var direction = UiLanguage.Instance.FlowDirection;
        TextBlock Line(string text, FontFamily font, double size, FontWeight weight, double top)
        {
            var block = new TextBlock
            {
                FontFamily = font,
                FontSize = size,
                FontWeight = weight,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, top, 0, 0),
                FlowDirection = direction,
            };
            BidiText.SetText(block, text);
            return block;
        }

        var qr = new Image { Source = qrImage.Source, Width = 230, Height = 230, Stretch = Stretch.Uniform, Margin = new Thickness(0, 14, 0, 0) };
        RenderOptions.SetBitmapScalingMode(qr, BitmapScalingMode.NearestNeighbor);
        var card = new StackPanel { Width = 320 };
        card.Children.Add(Line("TITANFIT", heading, 22, FontWeights.Bold, 0));
        card.Children.Add(Line(StaffHrText.CardPrintTitle.Current, body, 14, FontWeights.Normal, 2));
        card.Children.Add(qr);
        card.Children.Add(Line(staffName, body, 20, FontWeights.SemiBold, 10));
        card.Children.Add(Line(positionName, body, 15, FontWeights.Normal, 2));
        var codeLine = Line(code, body, 10, FontWeights.Normal, 8);
        codeLine.FlowDirection = FlowDirection.LeftToRight;
        card.Children.Add(codeLine);
        card.Children.Add(Line(StaffHrText.CardHelp.Current, body, 12, FontWeights.Normal, 10));
        var frame = new Border
        {
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 60, 0, 0),
            Child = card,
        };
        var page = new Border { Width = width, Height = height, Background = Brushes.White, Child = frame };
        page.Measure(new Size(width, height));
        page.Arrange(new Rect(0, 0, width, height));
        page.UpdateLayout();
        return page;
    }
}
