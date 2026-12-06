using System.Globalization;
using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;
using Microsoft.Win32;

namespace Gym.Admin.Pages;

/// <summary>The fonts and the logo of a printed document (taken from the app once per print).</summary>
internal sealed record PaperStyle(FontFamily Body, FontFamily Heading, ImageSource? Logo)
{
    public static PaperStyle From(FrameworkElement owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var body = owner.TryFindResource("Font.Body") as FontFamily ?? new FontFamily("Segoe UI");
        return new PaperStyle(body, owner.TryFindResource("Font.Heading") as FontFamily ?? body, DocumentPaper.PaperLogo());
    }
}

/// <summary>
/// Documents on paper (H3): the print model (<see cref="DocumentPrintDto"/>, the same on the server and the stations) laid
/// out black on white in both themes. Two forms: the on-screen paper (one long sheet that reflows, the live preview) and
/// A4 pages (a <see cref="FlowDocument"/> paginated with the gym's header and the footer with "Page 1 of 3" on every page,
/// the "DRAFT" watermark, numbered sections, bullets and bold runs, the signature boxes kept together), which are
/// printed, saved as PDF through "Microsoft Print to PDF", or shown as page images in the print preview. Right to left
/// in Arabic, left to right in English. Nothing is printed or saved in the smoke screenshots.
/// </summary>
internal static class DocumentPaper
{
    /// <summary>A4 in device-independent pixels (210 x 297 mm).</summary>
    public static readonly Size A4 = new(210 / 25.4 * 96, 297 / 25.4 * 96);

    // The page: margins, the header band at the top and the footer band at the bottom of every page.
    public const double Side = 60;
    public const double Top = 34;
    public const double HeaderHeight = 92;
    public const double HeaderGap = 16;
    public const double FooterHeight = 30;
    public const double Bottom = 30;
    public const double FooterGap = 14;

    private const string LightLogo = "pack://application:,,,/Gym.UI;component/Themes/Logo.Light.xaml";

    private static readonly Brush Ink = Frozen(0x14, 0x1C, 0x20);
    private static readonly Brush Grey = Frozen(0x5A, 0x69, 0x6E);
    private static readonly Brush Accent = Frozen(0x09, 0x6E, 0x7D);
    private static readonly Brush Brand = Frozen(0x0F, 0x27, 0x31);
    private static readonly Brush Rule = Frozen(0xC6, 0xD2, 0xD6);
    private static readonly Brush SignatureArea = Frozen(0xF6, 0xF9, 0xFA);
    private static readonly Brush WatermarkInk = Frozen(0xB0, 0xBC, 0xC0, 0x40);

    /// <summary>The page's content area inside the margins and the header and footer bands.</summary>
    public static Thickness ContentPadding => new(Side, Top + HeaderHeight + HeaderGap, Side, Bottom + FooterHeight + FooterGap);

    // Building blocks shared by the on-screen paper and the A4 pages.

    /// <summary>The letterhead: logo, gym name, legal name, address · phone · registration number; the reference at the end.</summary>
    public static FrameworkElement Header(DocumentPrintDto print, PaperStyle style)
    {
        ArgumentNullException.ThrowIfNull(print);
        ArgumentNullException.ThrowIfNull(style);
        var header = print.Header;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        if (header.ShowLogo && style.Logo is { } logo)
        {
            var image = new Image { Source = logo, Width = 56, Height = 56, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
            grid.Children.Add(image);
        }

        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        var gym = Text(header.GymName, style.Heading, 18, FontWeights.Bold, Brand);
        Direction(gym, header.GymName);
        titles.Children.Add(gym);
        if (!string.IsNullOrWhiteSpace(header.LegalName) && header.LegalName != header.GymName)
        {
            var legal = Text(header.LegalName, style.Body, 12.5, FontWeights.SemiBold, Ink);
            Direction(legal, header.LegalName);
            titles.Children.Add(legal);
        }

        var meta = DocumentPreview.HeaderMeta(header, print.Language);
        if (meta.Length > 0)
        {
            var line = Text(meta, style.Body, 10.5, FontWeights.Normal, Grey);
            line.Margin = new Thickness(0, 2, 0, 0);
            titles.Children.Add(line);
        }

        Grid.SetColumn(titles, 1);
        grid.Children.Add(titles);

        var end = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(14, 2, 0, 0) };
        if (!string.IsNullOrWhiteSpace(header.Reference))
        {
            var reference = Text(DocumentPreview.Ink(header.Reference, print.Language), style.Heading, 12.5, FontWeights.Bold, Accent);
            reference.HorizontalAlignment = HorizontalAlignment.Right;
            reference.TextAlignment = TextAlignment.Right;
            end.Children.Add(reference);
        }

        var day = Text(DocumentPlaceholders.Date(DateOnly.FromDateTime(print.GeneratedAt.ToLocalTime())), style.Body, 10, FontWeights.Normal, Grey);
        day.FlowDirection = FlowDirection.LeftToRight;
        day.HorizontalAlignment = HorizontalAlignment.Right;
        end.Children.Add(day);
        Grid.SetColumn(end, 2);
        grid.Children.Add(end);

        return new Border
        {
            Child = grid,
            BorderBrush = Brand,
            BorderThickness = new Thickness(0, 0, 0, 1.6),
            Padding = new Thickness(0, 0, 0, 8),
            VerticalAlignment = VerticalAlignment.Top,
            FlowDirection = Direction(print),
            Language = XmlLanguage.GetLanguage(print.Language == DocumentLanguage.Ar ? "ar-SY" : "en-US"),
        };
    }

    /// <summary>The signature boxes side by side (label, name, the image drawn or room to sign, the day), or null.</summary>
    public static FrameworkElement? Signatures(DocumentPrintDto print, PaperStyle style)
    {
        ArgumentNullException.ThrowIfNull(print);
        ArgumentNullException.ThrowIfNull(style);
        if (print.Signatures.Count == 0)
        {
            return null;
        }

        var grid = new Grid { FlowDirection = Direction(print) };
        for (var i = 0; i < print.Signatures.Count; i++)
        {
            if (i > 0)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var box = print.Signatures[i];
            var (name, day) = DocumentPreview.SignatureLines(box, print.Language);
            var panel = new StackPanel();
            panel.Children.Add(Text(box.Label, style.Heading, 12.5, FontWeights.Bold, Brand));
            var nameText = Text(name, style.Body, 11.5, FontWeights.Normal, Ink);
            nameText.Margin = new Thickness(0, 4, 0, 0);
            panel.Children.Add(nameText);

            var area = new Border
            {
                Height = 78,
                Margin = new Thickness(0, 8, 0, 8),
                Background = SignatureArea,
                BorderBrush = Rule,
                BorderThickness = new Thickness(0, 0, 0, 1.2),
                CornerRadius = new CornerRadius(4),
            };
            if (Images.FromBytes(box.Image) is { } image)
            {
                area.Child = new Image { Source = image, Stretch = Stretch.Uniform, Margin = new Thickness(8, 4, 8, 4), FlowDirection = FlowDirection.LeftToRight };
            }
            else
            {
                var hint = Text(DocumentRender.Label("signature", print.Language), style.Body, 10, FontWeights.Normal, Grey);
                hint.Margin = new Thickness(8, 4, 8, 0);
                area.Child = hint;
            }

            panel.Children.Add(area);
            panel.Children.Add(Text(day, style.Body, 11, FontWeights.Normal, Ink));
            var frame = new Border
            {
                Child = panel,
                BorderBrush = Rule,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10),
            };
            Grid.SetColumn(frame, i * 2);
            grid.Children.Add(frame);
        }

        return grid;
    }

    /// <summary>
    /// The on-screen paper: the whole document on one white sheet that reflows to the width (the live preview and the
    /// small previews). Readable at any width; the A4 pages come from <see cref="RenderPages"/>.
    /// </summary>
    public static FrameworkElement Paper(DocumentPrintDto print, PaperStyle style)
    {
        ArgumentNullException.ThrowIfNull(print);
        ArgumentNullException.ThrowIfNull(style);
        var panel = new StackPanel();
        panel.Children.Add(Header(print, style));

        var title = Text(DocumentPreview.Ink(print.Title, print.Language), style.Heading, 19, FontWeights.Bold, Brand);
        title.TextAlignment = TextAlignment.Center;
        title.HorizontalAlignment = HorizontalAlignment.Stretch;
        title.Margin = new Thickness(0, 16, 0, 6);
        panel.Children.Add(title);

        foreach (var section in print.Sections)
        {
            var heading = Text(SectionTitle(section, print.Language), style.Heading, 13.5, FontWeights.Bold, Accent);
            heading.Margin = new Thickness(0, 12, 0, 4);
            panel.Children.Add(heading);
            foreach (var block in section.Blocks)
            {
                var text = Runs(block, style, print.Language, 12);
                text.TextAlignment = TextAlignment.Justify;
                text.LineHeight = 20;
                if (block.Kind == PrintBlockKind.Bullet)
                {
                    var dot = Text("•", style.Body, 13, FontWeights.Bold, Accent);
                    dot.Width = 16;
                    DockPanel.SetDock(dot, Dock.Left);
                    var line = new DockPanel { Margin = new Thickness(6, 0, 0, 3) };
                    line.Children.Add(dot);
                    line.Children.Add(text);
                    panel.Children.Add(line);
                }
                else
                {
                    text.Margin = new Thickness(0, 0, 0, 6);
                    panel.Children.Add(text);
                }
            }
        }

        if (Signatures(print, style) is { } signatures)
        {
            signatures.Margin = new Thickness(0, 22, 0, 0);
            panel.Children.Add(signatures);
        }

        var footer = Text(DocumentPreview.Ink(print.Footer.Text, print.Language), style.Body, 9.5, FontWeights.Normal, Grey);
        footer.Margin = new Thickness(0, 22, 0, 0);
        panel.Children.Add(new Border { Child = footer, BorderBrush = Rule, BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 18, 0, 0) });

        var paper = new Border
        {
            Child = panel,
            Background = Brushes.White,
            Padding = new Thickness(30, 26, 30, 24),
            CornerRadius = new CornerRadius(6),
            FlowDirection = Direction(print),
            Language = XmlLanguage.GetLanguage(print.Language == DocumentLanguage.Ar ? "ar-SY" : "en-US"),
        };

        if (print.Watermark is { Length: > 0 } mark)
        {
            var stamp = Text(mark, style.Heading, 64, FontWeights.Bold, WatermarkInk);
            stamp.HorizontalAlignment = HorizontalAlignment.Center;
            stamp.VerticalAlignment = VerticalAlignment.Top;
            stamp.Margin = new Thickness(0, 160, 0, 0);
            stamp.RenderTransformOrigin = new Point(0.5, 0.5);
            stamp.RenderTransform = new RotateTransform(-28);
            stamp.IsHitTestVisible = false;
            var layered = new Grid();
            layered.Children.Add(paper);
            layered.Children.Add(stamp);
            return layered;
        }

        return paper;
    }

    // A4 pages

    /// <summary>The document body for the A4 pages: the title, the numbered sections, the signature boxes.</summary>
    public static FlowDocument Body(DocumentPrintDto print, PaperStyle style)
    {
        ArgumentNullException.ThrowIfNull(print);
        ArgumentNullException.ThrowIfNull(style);
        var flow = new FlowDocument
        {
            FontFamily = style.Body,
            FontSize = 11.5,
            Foreground = Ink,
            Background = Brushes.White,
            FlowDirection = Direction(print),
            Language = XmlLanguage.GetLanguage(print.Language == DocumentLanguage.Ar ? "ar-SY" : "en-US"),
            TextAlignment = TextAlignment.Justify,
            LineHeight = 19,
            PageWidth = A4.Width,
            PageHeight = A4.Height,
            ColumnWidth = A4.Width,
            ColumnGap = 0,
            PagePadding = ContentPadding,
        };

        flow.Blocks.Add(new Paragraph(new Run(DocumentPreview.Ink(print.Title, print.Language)))
        {
            FontFamily = style.Heading,
            FontSize = 19,
            FontWeight = FontWeights.Bold,
            Foreground = Brand,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 12),
            KeepWithNext = true,
        });

        foreach (var section in print.Sections)
        {
            flow.Blocks.Add(new Paragraph(new Run(SectionTitle(section, print.Language)))
            {
                FontFamily = style.Heading,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = Accent,
                TextAlignment = TextAlignment.Left,
                Margin = new Thickness(0, 12, 0, 4),
                KeepWithNext = true,
            });

            List? bullets = null;
            foreach (var block in section.Blocks)
            {
                var paragraph = new Paragraph { Margin = new Thickness(0, 0, 0, block.Kind == PrintBlockKind.Bullet ? 3 : 6) };
                foreach (var run in block.Runs)
                {
                    paragraph.Inlines.Add(new Run(DocumentPreview.Ink(run.Text, print.Language)) { FontWeight = run.Bold ? FontWeights.Bold : FontWeights.Normal });
                }

                if (block.Kind == PrintBlockKind.Bullet)
                {
                    bullets ??= new List { MarkerStyle = TextMarkerStyle.Disc, Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(22, 0, 0, 0) };
                    bullets.ListItems.Add(new ListItem(paragraph));
                    continue;
                }

                if (bullets is not null)
                {
                    flow.Blocks.Add(bullets);
                    bullets = null;
                }

                flow.Blocks.Add(paragraph);
            }

            if (bullets is not null)
            {
                flow.Blocks.Add(bullets);
            }
        }

        if (Signatures(print, style) is { } signatures)
        {
            // One block: the boxes never split across two pages.
            flow.Blocks.Add(new BlockUIContainer(signatures) { Margin = new Thickness(0, 24, 0, 0) });
        }

        return flow;
    }

    /// <summary>The A4 pages: the body paginated, each page with the header, the footer and the page number.</summary>
    public static DocumentPaginator Paginator(DocumentPrintDto print, PaperStyle style)
    {
        var flow = Body(print, style);
        var inner = ((IDocumentPaginatorSource)flow).DocumentPaginator;
        inner.PageSize = A4;
        return new A4Paginator(inner, print, style);
    }

    /// <summary>The A4 pages as images for the print preview (at most <paramref name="maxPages"/>), and the page count.</summary>
    public static (IReadOnlyList<BitmapSource> Pages, int Count) RenderPages(DocumentPrintDto print, PaperStyle style, double scale = 1.25, int maxPages = 30)
    {
        var paginator = Paginator(print, style);
        paginator.ComputePageCount();
        var pages = new List<BitmapSource>();
        for (var i = 0; i < Math.Min(paginator.PageCount, maxPages); i++)
        {
            using var page = paginator.GetPage(i);
            var bitmap = new RenderTargetBitmap(
                (int)Math.Ceiling(A4.Width * scale), (int)Math.Ceiling(A4.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            var sheet = new DrawingVisual();
            using (var context = sheet.RenderOpen())
            {
                context.DrawRectangle(Brushes.White, null, new Rect(A4));
            }

            bitmap.Render(sheet);
            bitmap.Render(page.Visual);
            bitmap.Freeze();
            pages.Add(bitmap);
        }

        return (pages, paginator.PageCount);
    }

    // Print, PDF and the archive file

    /// <summary>
    /// Prints on A4 (the printer the admin picks), or saves a PDF through Windows' "Microsoft Print to PDF" printer
    /// (Windows asks where to save it). True when it was sent. Nothing happens in the smoke screenshots.
    /// </summary>
    public static bool Print(FrameworkElement owner, PageContext context, DocumentPrintDto print, bool asPdf)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(print);
        if (context.IsSample)
        {
            return false; // no printer in CI
        }

        var dialog = new PrintDialog();
        if (asPdf && PdfPrinter() is { } pdf)
        {
            dialog.PrintQueue = pdf;
            dialog.PrintTicket = pdf.DefaultPrintTicket;
        }
        else
        {
            if (asPdf)
            {
                context.Ui.Toast(PrintText.NoPdfPrinter, ToastKind.Warning);
            }

            if (dialog.ShowDialog() != true)
            {
                return false;
            }
        }

        dialog.PrintTicket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA4, A4.Width, A4.Height);
        dialog.PrintTicket.PageOrientation = PageOrientation.Portrait;
        try
        {
            dialog.PrintDocument(Paginator(print, PaperStyle.From(owner)), DocumentPreview.JobName(print));
        }
        catch (Exception ex) when (ex is PrintSystemException or InvalidOperationException or IOException)
        {
            context.Ui.Toast(PrintText.PrintFailed.Format(context.Language, ex.Message), ToastKind.Error);
            return false;
        }

        context.Ui.Toast(asPdf ? PrintText.PdfSent : PrintText.PrintSent);
        return true;
    }

    /// <summary>Saves the archive copy (a standalone HTML page, A4) where the admin picks.</summary>
    public static async Task SaveHtmlAsync(FrameworkElement owner, PageContext context, DocumentPrintDto print, Func<Task<byte[]>> export)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(print);
        ArgumentNullException.ThrowIfNull(export);
        if (context.IsSample)
        {
            return; // no file dialogs in the smoke screenshots
        }

        var language = context.Language;
        var dialog = new SaveFileDialog
        {
            Filter = PrintText.HtmlFilter.For(language) + "|*.html",
            FileName = DocumentRender.FileName(print, DocumentExportFormat.Html),
            DefaultExt = ".html",
            AddExtension = true,
            OverwritePrompt = true,
        };
        var window = Window.GetWindow(owner);
        if ((window is null ? dialog.ShowDialog() : dialog.ShowDialog(window)) != true)
        {
            return;
        }

        try
        {
            var bytes = await export().ConfigureAwait(true);
            await File.WriteAllBytesAsync(dialog.FileName, bytes).ConfigureAwait(true);
            context.Ui.Toast(PrintText.HtmlSaved);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.Ui.Toast(ReportsText.ExportFailed.Format(language, ex.Message), ToastKind.Error);
        }
    }

    /// <summary>The logo for white paper (the ink "T" of the Light theme), whatever theme is on screen.</summary>
    public static ImageSource? PaperLogo()
    {
        try
        {
            var dictionary = new ResourceDictionary { Source = new Uri(LightLogo, UriKind.Absolute) };
            return dictionary["Image.Logo"] as ImageSource;
        }
#pragma warning disable CA1031 // The document prints without the logo rather than not at all.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    private static PrintQueue? PdfPrinter()
    {
        try
        {
            var server = new LocalPrintServer();
            var queues = server.GetPrintQueues([EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections]);
            return queues.FirstOrDefault(q => q.Name.Contains("Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase))
                ?? queues.FirstOrDefault(q => q.Name.Contains("PDF", StringComparison.OrdinalIgnoreCase));
        }
        catch (PrintSystemException)
        {
            return null;
        }
    }

    private static FlowDirection Direction(DocumentPrintDto print) => print.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    /// <summary>A name in the header: left to right when it has no Arabic letters (e.g. "TitanFit" in an Arabic header).</summary>
    private static void Direction(TextBlock block, string? text)
    {
        if (!BidiText.HasRtl(text))
        {
            block.FlowDirection = FlowDirection.LeftToRight;
            block.HorizontalAlignment = HorizontalAlignment.Left;
        }
    }

    private static string SectionTitle(PrintSectionDto section, DocumentLanguage language) =>
        section.Number.ToString(CultureInfo.InvariantCulture) + ". " + DocumentPreview.Ink(section.Title, language);

    private static TextBlock Text(string? text, FontFamily font, double size, FontWeight weight, Brush brush) => new()
    {
        Text = text ?? "",
        FontFamily = font,
        FontSize = size,
        FontWeight = weight,
        Foreground = brush,
        TextWrapping = TextWrapping.Wrap,
    };

    private static TextBlock Runs(PrintBlockDto block, PaperStyle style, DocumentLanguage language, double size)
    {
        var text = new TextBlock { FontFamily = style.Body, FontSize = size, Foreground = Ink, TextWrapping = TextWrapping.Wrap };
        foreach (var run in block.Runs)
        {
            text.Inlines.Add(new Run(DocumentPreview.Ink(run.Text, language)) { FontWeight = run.Bold ? FontWeights.Bold : FontWeights.Normal });
        }

        return text;
    }

    private static SolidColorBrush Frozen(byte r, byte g, byte b, byte a = 0xFF)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    /// <summary>Wraps the body's pages: the watermark under the text, the header and the footer with the page number on top.</summary>
    private sealed class A4Paginator(DocumentPaginator inner, DocumentPrintDto print, PaperStyle style) : DocumentPaginator
    {
        public override bool IsPageCountValid => inner.IsPageCountValid;

        public override int PageCount => inner.PageCount;

        public override Size PageSize
        {
            get => inner.PageSize;
            set => inner.PageSize = value;
        }

        public override IDocumentPaginatorSource Source => inner.Source;

        public override void ComputePageCount() => inner.ComputePageCount();

        public override DocumentPage GetPage(int pageNumber)
        {
            if (!inner.IsPageCountValid)
            {
                inner.ComputePageCount();
            }

            var page = inner.GetPage(pageNumber);
            var root = new ContainerVisual();
            if (print.Watermark is { Length: > 0 } mark)
            {
                root.Children.Add(Watermark(mark));
            }

            var body = new ContainerVisual();
            body.Children.Add(page.Visual);
            root.Children.Add(body);

            var width = A4.Width - (2 * Side);
            var header = Header(print, style);
            Place(header, new Rect(Side, Top, width, HeaderHeight));
            root.Children.Add(header);

            var footer = Footer(pageNumber + 1, Math.Max(inner.PageCount, pageNumber + 1));
            Place(footer, new Rect(Side, A4.Height - Bottom - FooterHeight, width, FooterHeight));
            root.Children.Add(footer);

            return new DocumentPage(root, PageSize, new Rect(PageSize), new Rect(Side, Top, width, A4.Height - Top - Bottom));
        }

        private static void Place(FrameworkElement element, Rect at)
        {
            element.Width = at.Width;
            element.Height = at.Height;
            element.Measure(at.Size);
            element.Arrange(at);
            element.UpdateLayout();
        }

        private FrameworkElement Footer(int page, int pages)
        {
            var grid = new Grid { FlowDirection = Direction(print) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var text = Text(DocumentPreview.Ink(print.Footer.Text, print.Language), style.Body, 9.5, FontWeights.Normal, Grey);
            text.TextWrapping = TextWrapping.NoWrap;
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            text.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(text);
            var number = Text(DocumentPreview.PageLabel(print.Footer.PageLabel, page, pages), style.Heading, 10, FontWeights.Bold, Brand);
            number.TextWrapping = TextWrapping.NoWrap;
            number.Margin = new Thickness(16, 0, 0, 0);
            number.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(number, 1);
            grid.Children.Add(number);
            return new Border
            {
                Child = grid,
                BorderBrush = Rule,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(0, 6, 0, 0),
                FlowDirection = Direction(print),
            };
        }

        private Visual Watermark(string mark)
        {
            var visual = new DrawingVisual();
            using var context = visual.RenderOpen();
            var text = new FormattedText(
                mark,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(style.Heading, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                120,
                WatermarkInk,
                1.0);
            context.PushTransform(new RotateTransform(-32, A4.Width / 2, A4.Height / 2));
            context.DrawText(text, new Point((A4.Width - text.Width) / 2, (A4.Height - text.Height) / 2));
            context.Pop();
            return visual;
        }
    }
}
