using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Gym.Contracts;
using Gym.UI.Controls;

namespace Gym.Reception.Views;

/// <summary>
/// Prints a document's print model (H3, <see cref="DocumentPrintDto"/>, e.g. the membership terms filled for a member) on
/// A4 through the Windows print dialog: the gym's header, the title and reference, the numbered sections with bullets and
/// bold runs, the signature boxes (with a signature image when there is one), and on every page the footer with
/// "Page 1 of 2". Right to left in Arabic. Black on white (paper).
/// </summary>
internal static class DocumentPrinter
{
    /// <summary>A4 at 96 dpi when the printer does not say.</summary>
    private static readonly Size A4 = new(793.7, 1122.5);

    private const double Margin = 56;

    /// <summary>Asks for the printer and prints; false when the dialog was cancelled.</summary>
    public static bool Print(DocumentPrintDto document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true)
        {
            return false;
        }

        var size = dialog.PrintableAreaWidth > 0 && dialog.PrintableAreaHeight > 0
            ? new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight)
            : A4;
        var flow = Build(document, size);
        var paginator = ((IDocumentPaginatorSource)flow).DocumentPaginator;
        paginator.PageSize = size;
        paginator.ComputePageCount();
        dialog.PrintDocument(new FooterPaginator(paginator, document.Footer, document.RightToLeft, flow.FontFamily), document.Title);
        return true;
    }

    /// <summary>The document as a flow document of one page width (pages cut by the printer's size).</summary>
    public static FlowDocument Build(DocumentPrintDto document, Size page)
    {
        ArgumentNullException.ThrowIfNull(document);
        var ink = Brushes.Black;
        var flow = new FlowDocument
        {
            PageWidth = page.Width,
            PageHeight = page.Height,
            PagePadding = new Thickness(Margin, Margin, Margin, Margin + 24),
            ColumnWidth = page.Width,
            FontSize = 12.5,
            Foreground = ink,
            Background = Brushes.White,
            FlowDirection = document.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            TextAlignment = TextAlignment.Left,
        };
        if (Application.Current?.TryFindResource("Font.Body") is FontFamily font)
        {
            flow.FontFamily = font;
        }

        // Header: the gym, its legal name, address, phone, registration number.
        var header = new Paragraph { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 2) };
        header.Inlines.Add(new Run(document.Header.GymName) { FontSize = 18, FontWeight = FontWeights.Bold });
        if (document.Header.LegalName is { Length: > 0 } legal && legal != document.Header.GymName)
        {
            header.Inlines.Add(new LineBreak());
            header.Inlines.Add(new Run(legal) { FontSize = 12 });
        }

        var contact = string.Join(" · ", new[] { document.Header.Address, document.Header.Phone, document.Header.RegistrationNo }.Where(p => !string.IsNullOrWhiteSpace(p)));
        if (contact.Length > 0)
        {
            header.Inlines.Add(new LineBreak());
            header.Inlines.Add(new Run(contact) { FontSize = 11 });
        }

        flow.Blocks.Add(header);
        flow.Blocks.Add(new Paragraph { BorderBrush = ink, BorderThickness = new Thickness(0, 0, 0, 0.8), Margin = new Thickness(0, 4, 0, 10), FontSize = 2 });

        var title = new Paragraph { TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 4, 0, 2) };
        title.Inlines.Add(new Run(document.Title) { FontSize = 17, FontWeight = FontWeights.Bold });
        if (document.Header.Reference is { Length: > 0 } reference)
        {
            title.Inlines.Add(new LineBreak());
            title.Inlines.Add(new Run(reference) { FontSize = 11 });
        }

        flow.Blocks.Add(title);

        foreach (var section in document.Sections)
        {
            var heading = new Paragraph { Margin = new Thickness(0, 12, 0, 4), KeepWithNext = true };
            heading.Inlines.Add(new Run(section.Number.ToString(CultureInfo.InvariantCulture) + ". " + section.Title) { FontSize = 13.5, FontWeight = FontWeights.Bold });
            flow.Blocks.Add(heading);
            List? bullets = null;
            foreach (var block in section.Blocks)
            {
                var paragraph = new Paragraph { Margin = new Thickness(0, 0, 0, 5), LineHeight = 19 };
                foreach (var run in block.Runs)
                {
                    paragraph.Inlines.Add(new Run(run.Text) { FontWeight = run.Bold ? FontWeights.Bold : FontWeights.Normal });
                }

                if (block.Kind == PrintBlockKind.Bullet)
                {
                    if (bullets is null)
                    {
                        bullets = new List { MarkerStyle = TextMarkerStyle.Disc, Margin = new Thickness(0, 0, 0, 5), Padding = new Thickness(22, 0, 0, 0) };
                        flow.Blocks.Add(bullets);
                    }

                    bullets.ListItems.Add(new ListItem(paragraph));
                }
                else
                {
                    bullets = null;
                    flow.Blocks.Add(paragraph);
                }
            }
        }

        if (document.Signatures.Count > 0)
        {
            flow.Blocks.Add(Signatures(document.Signatures, ink));
        }

        return flow;
    }

    /// <summary>The signature boxes side by side: label, name, the image or a line to sign on, the day.</summary>
    private static Table Signatures(IReadOnlyList<PrintSignatureDto> signatures, Brush ink)
    {
        var table = new Table { Margin = new Thickness(0, 26, 0, 0), CellSpacing = 18 };
        foreach (var _ in signatures)
        {
            table.Columns.Add(new TableColumn());
        }

        var row = new TableRow();
        foreach (var signature in signatures)
        {
            var cell = new TableCell { BorderBrush = ink, BorderThickness = new Thickness(0.8), Padding = new Thickness(10) };
            var label = new Paragraph { Margin = new Thickness(0, 0, 0, 4) };
            label.Inlines.Add(new Run(signature.Label) { FontWeight = FontWeights.Bold });
            if (signature.Name is { Length: > 0 } name)
            {
                label.Inlines.Add(new LineBreak());
                label.Inlines.Add(new Run(name));
            }

            cell.Blocks.Add(label);
            if (Images.FromBytes(signature.Image) is { } image)
            {
                cell.Blocks.Add(new BlockUIContainer(new Image { Source = image, Height = 64, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left }));
            }
            else
            {
                cell.Blocks.Add(new Paragraph(new Run("………………………………")) { Margin = new Thickness(0, 26, 0, 0) });
            }

            if (signature.SignedOn is { } day)
            {
                cell.Blocks.Add(new Paragraph(new Run(day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture))) { FontSize = 11, Margin = new Thickness(0, 4, 0, 0) });
            }

            row.Cells.Add(cell);
        }

        var group = new TableRowGroup();
        group.Rows.Add(row);
        table.RowGroups.Add(group);
        return table;
    }

    /// <summary>Adds the footer text and "Page 1 of 2" at the bottom of every page.</summary>
    private sealed class FooterPaginator(DocumentPaginator inner, PrintFooterDto footer, bool rightToLeft, FontFamily font) : DocumentPaginator
    {
        public override bool IsPageCountValid => inner.IsPageCountValid;

        public override int PageCount => inner.PageCount;

        public override Size PageSize
        {
            get => inner.PageSize;
            set => inner.PageSize = value;
        }

        public override IDocumentPaginatorSource Source => inner.Source;

        public override DocumentPage GetPage(int pageNumber)
        {
            var page = inner.GetPage(pageNumber);
            var visual = new ContainerVisual();
            visual.Children.Add(page.Visual);
            var label = footer.PageLabel
                .Replace("{page}", (pageNumber + 1).ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{pages}", PageCount.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
            var text = string.IsNullOrWhiteSpace(footer.Text) ? label : footer.Text + "   ·   " + label;
            var formatted = new FormattedText(
                text,
                CultureInfo.InvariantCulture,
                rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                new Typeface(font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                9.5,
                Brushes.Black,
                1.0)
            {
                MaxTextWidth = Math.Max(1, page.Size.Width - (2 * Margin)),
                TextAlignment = TextAlignment.Center,
            };
            var footerVisual = new DrawingVisual();
            using (var context = footerVisual.RenderOpen())
            {
                // A right-to-left text is drawn from its right edge.
                context.DrawText(formatted, new Point(rightToLeft ? page.Size.Width - Margin : Margin, page.Size.Height - Margin + 8));
            }

            visual.Children.Add(footerVisual);
            return new DocumentPage(visual, page.Size, page.BleedBox, page.ContentBox);
        }
    }
}
