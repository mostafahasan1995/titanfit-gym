using System.IO;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Gym.Admin.Logic;
using Gym.UI;
using Gym.UI.Shell;
using Microsoft.Win32;

namespace Gym.Admin.Pages;

/// <summary>The paper size of a printed payslip.</summary>
public enum PaperSize
{
    A5,
    A4,
}

/// <summary>
/// Files and print-outs of the finance pages: the CSV file of a sheet or report (UTF-8 with BOM, like the Reports page),
/// a report on paper, and the payslip on A5 or A4 paper with the gym logo. Nothing is opened in the smoke screenshots.
/// </summary>
internal static class FinanceOutput
{
    private const string LightLogo = "pack://application:,,,/Gym.UI;component/Themes/Logo.Light.xaml";

    /// <summary>Saves the report as a CSV file the admin picks.</summary>
    public static async Task SaveCsvAsync(FrameworkElement owner, PageContext context, ReportDocument report)
    {
        if (context.IsSample)
        {
            return; // no file dialogs in the smoke screenshots
        }

        var language = context.Language;
        var dialog = new SaveFileDialog
        {
            Filter = ReportsText.CsvFilter.For(language) + "|*.csv",
            FileName = CsvExport.FileName(report),
            DefaultExt = ".csv",
            AddExtension = true,
            OverwritePrompt = true,
        };
        var window = Window.GetWindow(owner);
        var chosen = window is null ? dialog.ShowDialog() : dialog.ShowDialog(window);
        if (chosen != true)
        {
            return;
        }

        try
        {
            await File.WriteAllBytesAsync(dialog.FileName, CsvExport.ToBytes(CsvExport.Build(report, language))).ConfigureAwait(true);
            context.Ui.Toast(ReportsText.Exported);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            context.Ui.Toast(ReportsText.ExportFailed.Format(language, ex.Message), ToastKind.Error);
        }
    }

    /// <summary>Prints a report (title, period, totals, tables) on the printer the admin picks.</summary>
    public static void PrintReport(FrameworkElement owner, PageContext context, ReportDocument report)
    {
        if (context.IsSample)
        {
            return; // no printer in CI
        }

        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var language = context.Language;
        var flow = NewDocument(owner, language);
        flow.PageWidth = dialog.PrintableAreaWidth;
        flow.PageHeight = dialog.PrintableAreaHeight;
        flow.ColumnWidth = dialog.PrintableAreaWidth;
        flow.PagePadding = new Thickness(48);
        flow.Blocks.Add(Title("TITANFIT · " + report.Title, 20));
        flow.Blocks.Add(new Paragraph(new Run(report.Range)) { FontSize = 13, Margin = new Thickness(0, 0, 0, 14) });
        flow.Blocks.Add(PrintTable(
            [ReportsText.Totals.For(language), ""],
            report.Totals.Select(t => (IReadOnlyList<string>)new[] { t.Label, t.Display }),
            boldLast: false));
        foreach (var table in report.Tables)
        {
            flow.Blocks.Add(new Paragraph(new Run(table.Title)) { FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 16, 0, 4) });
            flow.Blocks.Add(PrintTable(
                table.Columns.Select(c => c.Header).ToList(),
                table.Rows.Select(r => (IReadOnlyList<string>)r.Select(c => c.Display).ToList()),
                boldLast: false));
        }

        flow.Blocks.Add(Printed(language));
        dialog.PrintDocument(((IDocumentPaginatorSource)flow).DocumentPaginator, "TITANFIT " + report.Title);
    }

    /// <summary>The payslip as a document: for the preview (no page size) and for printing on <paramref name="paper"/>.</summary>
    public static FlowDocument Payslip(FrameworkElement owner, PayslipDocument slip, PaperSize? paper)
    {
        ArgumentNullException.ThrowIfNull(slip);
        var language = slip.Language;
        var flow = NewDocument(owner, language);
        flow.FontSize = paper == PaperSize.A4 ? 13 : 11.5;
        if (paper is { } size)
        {
            var (width, height) = PageSize(size);
            flow.PageWidth = width;
            flow.PageHeight = height;
            flow.ColumnWidth = width;
            flow.PagePadding = new Thickness(size == PaperSize.A4 ? 56 : 34);
        }
        else
        {
            flow.PagePadding = new Thickness(26, 22, 26, 22);
        }

        // Header: the logo, TITANFIT, the payslip and the month.
        var header = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 10) };
        header.Columns.Add(new TableColumn { Width = new GridLength(64) });
        header.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        var headerRow = new TableRow();
        var logo = PaperLogo();
        headerRow.Cells.Add(new TableCell(logo is null
            ? (Block)new Paragraph()
            : new BlockUIContainer(new Image { Source = logo, Width = 52, Height = 52, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left })));
        var titles = new TableCell { Padding = new Thickness(8, 0, 0, 0) };
        titles.Blocks.Add(new Paragraph(new Run("TITANFIT")) { FontSize = flow.FontSize + 9, FontWeight = FontWeights.Bold, Margin = new Thickness(0) });
        titles.Blocks.Add(new Paragraph(new Run($"{slip.Title} · {slip.Month}")) { FontSize = flow.FontSize + 3, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 0) });
        titles.Blocks.Add(new Paragraph(new Run(slip.Period)) { Margin = new Thickness(0, 2, 0, 0), Foreground = Brushes.DimGray });
        headerRow.Cells.Add(titles);
        var headerGroup = new TableRowGroup();
        headerGroup.Rows.Add(headerRow);
        header.RowGroups.Add(headerGroup);
        flow.Blocks.Add(header);

        // Who, and the status of the month.
        flow.Blocks.Add(new Paragraph(new Run(slip.StaffName)) { FontSize = flow.FontSize + 4, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 0) });
        flow.Blocks.Add(new Paragraph(new Run(slip.Position)) { Margin = new Thickness(0, 0, 0, 2) });
        flow.Blocks.Add(new Paragraph(new Run(slip.Status)) { Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 10) });

        // Earnings, deductions, the net.
        flow.Blocks.Add(Section(PayslipText.Earnings.For(language)));
        flow.Blocks.Add(Rows(slip.Earnings.Append(slip.Gross)));
        flow.Blocks.Add(Section(PayslipText.Deductions.For(language)));
        flow.Blocks.Add(slip.Deductions.Count == 0
            ? new Paragraph(new Run(PayslipText.NoDeductions.For(language))) { Foreground = Brushes.DimGray }
            : Rows(slip.Deductions.Append(slip.TotalDeductions)));
        var net = Rows([slip.Net]);
        net.Background = new SolidColorBrush(Color.FromRgb(0xEE, 0xF2, 0xF3));
        net.Margin = new Thickness(0, 10, 0, 0);
        flow.Blocks.Add(net);
        if (slip.NetSyp is { } pounds)
        {
            flow.Blocks.Add(new Paragraph(new Run(pounds)) { Foreground = Brushes.DimGray, Margin = new Thickness(0, 4, 0, 0) });
        }

        if (slip.Details.Count > 0)
        {
            flow.Blocks.Add(Section(PayslipText.Details.For(language)));
            flow.Blocks.Add(PrintTable(
                ["", "", ""],
                slip.Details.Select(d => (IReadOnlyList<string>)new[] { d.Date, d.Text, d.Amount }),
                boldLast: false,
                header: false));
        }

        if (slip.Notes.Count > 0)
        {
            flow.Blocks.Add(Section(PayslipText.Notes.For(language)));
            var list = new List { MarkerStyle = TextMarkerStyle.Disc, Margin = new Thickness(0), Padding = new Thickness(18, 0, 0, 0) };
            foreach (var note in slip.Notes)
            {
                list.ListItems.Add(new ListItem(new Paragraph(new Run(note)) { Margin = new Thickness(0) }));
            }

            flow.Blocks.Add(list);
        }

        flow.Blocks.Add(new Paragraph(new Run(PayslipText.ReceivedBy.For(language) + ": ____________________"))
        {
            Margin = new Thickness(0, 22, 0, 0),
        });
        flow.Blocks.Add(Printed(language));
        return flow;
    }

    /// <summary>
    /// The payslip on screen, as it prints: black on white paper (both themes), the logo for white paper, the payslip's
    /// language and direction. Plain elements, so the preview needs no document viewer.
    /// </summary>
    public static FrameworkElement PayslipPaper(FrameworkElement owner, PayslipDocument slip)
    {
        ArgumentNullException.ThrowIfNull(slip);
        var font = owner.TryFindResource("Font.Body") as FontFamily ?? new FontFamily("Segoe UI");
        var heading = owner.TryFindResource("Font.Heading") as FontFamily ?? font;
        var ink = Brushes.Black;
        var grey = Brushes.DimGray;
        var accent = new SolidColorBrush(Color.FromRgb(0x09, 0x6E, 0x7D));
        var rule = Brushes.LightGray;
        var panel = new StackPanel();

        TextBlock Text(string text, double size = 13, FontWeight? weight = null, Brush? brush = null, Thickness? margin = null) => new()
        {
            Text = text,
            FontFamily = font,
            FontSize = size,
            FontWeight = weight ?? FontWeights.Normal,
            Foreground = brush ?? ink,
            TextWrapping = TextWrapping.Wrap,
            Margin = margin ?? new Thickness(0),
        };

        void Section(string title) => panel.Children.Add(Text(title, 13, FontWeights.Bold, accent, new Thickness(0, 14, 0, 4)));

        void Row(PayslipRow row)
        {
            var bold = row.Kind is PayslipRowKind.Subtotal or PayslipRowKind.Net;
            var size = row.Kind == PayslipRowKind.Net ? 16 : 13;
            var amount = Text(row.Amount, size, bold ? FontWeights.Bold : FontWeights.SemiBold);
            amount.FontFamily = heading;
            amount.TextWrapping = TextWrapping.NoWrap;
            amount.Margin = new Thickness(12, 0, 0, 0);
            amount.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(amount, Dock.Right);
            var label = new StackPanel();
            label.Children.Add(Text(row.Label, size, bold ? FontWeights.Bold : FontWeights.Normal));
            if (!string.IsNullOrEmpty(row.Detail))
            {
                label.Children.Add(Text(row.Detail, 11, null, grey));
            }

            var line = new DockPanel();
            line.Children.Add(amount);
            line.Children.Add(label);
            panel.Children.Add(new Border
            {
                Child = line,
                Padding = row.Kind == PayslipRowKind.Net ? new Thickness(10, 8, 10, 8) : new Thickness(2, 5, 2, 5),
                Margin = row.Kind == PayslipRowKind.Net ? new Thickness(0, 12, 0, 0) : new Thickness(0),
                Background = row.Kind == PayslipRowKind.Net ? new SolidColorBrush(Color.FromRgb(0xEE, 0xF2, 0xF3)) : Brushes.Transparent,
                BorderBrush = rule,
                BorderThickness = row.Kind == PayslipRowKind.Net ? new Thickness(0) : new Thickness(0, 0, 0, 0.6),
                CornerRadius = new CornerRadius(row.Kind == PayslipRowKind.Net ? 6 : 0),
            });
        }

        // Header: the logo, TITANFIT, the payslip, the month and its days.
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        if (PaperLogo() is { } logo)
        {
            var image = new Image { Source = logo, Width = 52, Height = 52, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top };
            DockPanel.SetDock(image, Dock.Left);
            header.Children.Add(image);
        }

        var titles = new StackPanel();
        var brand = Text("TITANFIT", 20, FontWeights.Bold);
        brand.FontFamily = heading;
        brand.FlowDirection = FlowDirection.LeftToRight;
        brand.HorizontalAlignment = HorizontalAlignment.Left;
        titles.Children.Add(brand);
        titles.Children.Add(Text($"{slip.Title} · {slip.Month}", 15, FontWeights.SemiBold));
        titles.Children.Add(Text(slip.Period, 12, null, grey));
        header.Children.Add(titles);
        panel.Children.Add(header);

        panel.Children.Add(Text(slip.StaffName, 17, FontWeights.Bold, null, new Thickness(0, 6, 0, 0)));
        panel.Children.Add(Text(slip.Position, 13));
        panel.Children.Add(Text(slip.Status, 12, null, grey, new Thickness(0, 2, 0, 0)));

        Section(PayslipText.Earnings.For(slip.Language));
        foreach (var row in slip.Earnings.Append(slip.Gross))
        {
            Row(row);
        }

        Section(PayslipText.Deductions.For(slip.Language));
        if (slip.Deductions.Count == 0)
        {
            panel.Children.Add(Text(PayslipText.NoDeductions.For(slip.Language), 13, null, grey));
        }

        foreach (var row in slip.Deductions.Count == 0 ? Enumerable.Empty<PayslipRow>() : slip.Deductions.Append(slip.TotalDeductions))
        {
            Row(row);
        }

        Row(slip.Net);
        if (slip.NetSyp is { } pounds)
        {
            panel.Children.Add(Text(pounds, 12, null, grey, new Thickness(0, 4, 0, 0)));
        }

        if (slip.Details.Count > 0)
        {
            Section(PayslipText.Details.For(slip.Language));
            foreach (var detail in slip.Details)
            {
                var amount = Text(detail.Amount, 12, FontWeights.SemiBold);
                amount.TextWrapping = TextWrapping.NoWrap;
                amount.Margin = new Thickness(10, 0, 0, 0);
                DockPanel.SetDock(amount, Dock.Right);
                var date = Text(detail.Date, 12, null, grey);
                date.Width = 118;
                DockPanel.SetDock(date, Dock.Left);
                var line = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                line.Children.Add(amount);
                line.Children.Add(date);
                line.Children.Add(Text(detail.Text, 12));
                panel.Children.Add(line);
            }
        }

        if (slip.Notes.Count > 0)
        {
            Section(PayslipText.Notes.For(slip.Language));
            foreach (var note in slip.Notes)
            {
                panel.Children.Add(Text("• " + note, 12, null, null, new Thickness(0, 1, 0, 1)));
            }
        }

        panel.Children.Add(Text(PayslipText.ReceivedBy.For(slip.Language) + ": ____________________", 12, null, null, new Thickness(0, 20, 0, 0)));

        return new Border
        {
            Child = panel,
            Background = Brushes.White,
            Padding = new Thickness(24, 20, 24, 22),
            FlowDirection = slip.Language.ToFlowDirection(),
            Language = slip.Language.ToXmlLanguage(),
        };
    }

    /// <summary>Prints the payslip on A5 or A4 paper on the printer the admin picks. True when it was sent to the printer.</summary>
    public static bool PrintPayslip(FrameworkElement owner, PageContext context, PayslipDocument slip, PaperSize paper, string jobName)
    {
        if (context.IsSample)
        {
            return false; // no printer in CI
        }

        var dialog = new PrintDialog();
        var (width, height) = PageSize(paper);
        dialog.PrintTicket.PageMediaSize = new PageMediaSize(paper == PaperSize.A4 ? PageMediaSizeName.ISOA4 : PageMediaSizeName.ISOA5, width, height);
        if (dialog.ShowDialog() != true)
        {
            return false;
        }

        var flow = Payslip(owner, slip, paper);
        dialog.PrintDocument(((IDocumentPaginatorSource)flow).DocumentPaginator, jobName);
        return true;
    }

    /// <summary>A5 (148 x 210 mm) or A4 (210 x 297 mm) in device-independent pixels.</summary>
    public static (double Width, double Height) PageSize(PaperSize paper) =>
        paper == PaperSize.A4 ? (210 / 25.4 * 96, 297 / 25.4 * 96) : (148 / 25.4 * 96, 210 / 25.4 * 96);

    private static FlowDocument NewDocument(FrameworkElement owner, AppLanguage language) => new()
    {
        FontFamily = owner.TryFindResource("Font.Body") as FontFamily ?? new FontFamily("Segoe UI"),
        FontSize = 12,
        Foreground = Brushes.Black,
        Background = Brushes.White,
        FlowDirection = language.ToFlowDirection(),
        Language = language.ToXmlLanguage(),
    };

    /// <summary>The logo for white paper (ink "T", the variant of the Light theme), whatever theme is on screen.</summary>
    private static ImageSource? PaperLogo()
    {
        try
        {
            var dictionary = new ResourceDictionary { Source = new Uri(LightLogo, UriKind.Absolute) };
            return dictionary["Image.Logo"] as ImageSource;
        }
#pragma warning disable CA1031 // The payslip prints without the logo rather than not at all.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    private static Paragraph Title(string text, double size) =>
        new(new Run(text)) { FontSize = size, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 2) };

    private static Paragraph Section(string text) =>
        new(new Run(text)) { FontWeight = FontWeights.Bold, Margin = new Thickness(0, 12, 0, 4), Foreground = new SolidColorBrush(Color.FromRgb(0x09, 0x6E, 0x7D)) };

    private static Paragraph Printed(AppLanguage language) =>
        new(new Run(ReportsText.Printed.Format(language, DateText.DateAndTime(DateTime.UtcNow, language))))
        {
            FontSize = 9,
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 14, 0, 0),
        };

    /// <summary>Payslip lines: label and detail, amount at the end; totals and the net in bold.</summary>
    private static Table Rows(IEnumerable<PayslipRow> rows)
    {
        var table = new Table { CellSpacing = 0 };
        table.Columns.Add(new TableColumn { Width = new GridLength(2, GridUnitType.Star) });
        table.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        var group = new TableRowGroup();
        foreach (var row in rows)
        {
            var bold = row.Kind is PayslipRowKind.Subtotal or PayslipRowKind.Net;
            var label = new Paragraph(new Run(row.Label) { FontWeight = bold ? FontWeights.Bold : FontWeights.Normal }) { Margin = new Thickness(0) };
            if (!string.IsNullOrEmpty(row.Detail))
            {
                label.Inlines.Add(new LineBreak());
                label.Inlines.Add(new Run(row.Detail) { Foreground = Brushes.DimGray, FontSize = 10.5 });
            }

            var line = new TableRow();
            if (row.Kind == PayslipRowKind.Net)
            {
                line.FontSize = 15;
            }

            line.Cells.Add(Cell(label, bold));
            line.Cells.Add(Cell(new Paragraph(new Run(row.Amount)) { Margin = new Thickness(0), TextAlignment = TextAlignment.Right }, bold));
            group.Rows.Add(line);
        }

        table.RowGroups.Add(group);
        return table;
    }

    private static TableCell Cell(Block block, bool bold) => new(block)
    {
        Padding = new Thickness(6, 4, 6, 4),
        BorderBrush = Brushes.LightGray,
        BorderThickness = new Thickness(0, 0, 0, 0.5),
        FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
    };

    private static Table PrintTable(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows, bool boldLast, bool header = true)
    {
        var table = new Table { CellSpacing = 0 };
        for (var i = 0; i < headers.Count; i++)
        {
            table.Columns.Add(new TableColumn { Width = new GridLength(i == 1 || headers.Count == 2 && i == 0 ? 2 : 1, GridUnitType.Star) });
        }

        var group = new TableRowGroup();
        if (header)
        {
            var head = new TableRow { FontWeight = FontWeights.Bold, Background = new SolidColorBrush(Color.FromRgb(0xEE, 0xF2, 0xF3)) };
            foreach (var text in headers)
            {
                head.Cells.Add(Cell(new Paragraph(new Run(text)) { Margin = new Thickness(0) }, true));
            }

            group.Rows.Add(head);
        }

        var list = rows.ToList();
        for (var r = 0; r < list.Count; r++)
        {
            var line = new TableRow();
            foreach (var text in list[r])
            {
                line.Cells.Add(Cell(new Paragraph(new Run(text)) { Margin = new Thickness(0) }, boldLast && r == list.Count - 1));
            }

            group.Rows.Add(line);
        }

        table.RowGroups.Add(group);
        return table;
    }
}
