using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

public static class WeeklyText
{
    public static LocalText Nav { get; } = new("Weekly report", "التقرير الأسبوعي");

    public static LocalText Title { get; } = new("Weekly report", "التقرير الأسبوعي");

    public static LocalText PreviousWeek { get; } = new("Previous week", "الأسبوع السابق");

    public static LocalText NextWeek { get; } = new("Next week", "الأسبوع التالي");

    public static LocalText ThisWeek { get; } = new("This week", "هذا الأسبوع");

    public static LocalText WeekStarts { get; } = new("Weeks start on {0} (Settings > Gym rules).", "يبدأ الأسبوع يوم {0} (الإعدادات > قواعد النادي).");

    public static LocalText VsBefore { get; } = new("Week before: {0}", "الأسبوع السابق: {0}");

    public static LocalText NoChange { get; } = new("no change", "دون تغيير");

    public static LocalText ChangeWithPercent { get; } = new("{0} ({1}\u00A0%)", "{0} ({1}\u00A0%)"); // no line break before the %

    public static LocalText RevenueBySource { get; } = new("Revenue by source", "الإيرادات حسب المصدر");

    public static LocalText ProfitTable { get; } = new("Profit of the week", "ربح الأسبوع");

    public static LocalText ColumnFigure { get; } = new("Figure", "البند");

    public static LocalText ColumnThisWeek { get; } = new("This week", "هذا الأسبوع");

    public static LocalText ColumnPrevious { get; } = new("Week before", "الأسبوع السابق");

    public static LocalText ColumnChange { get; } = new("Change", "التغيّر");

    public static LocalText CountTitle { get; } = new("Stock count differences", "فروقات الجرد");

    public static LocalText CountEmpty { get; } = new("No stock count was applied this week.", "لم يُطبَّق أي جرد في هذا الأسبوع.");

    public static LocalText CountTotal { get; } = new("Value of the differences", "قيمة الفروقات");

    public static LocalText ColumnProduct { get; } = new("Item", "الصنف");

    public static LocalText ColumnApplied { get; } = new("Applied on", "تاريخ التطبيق");

    public static LocalText ColumnDifference { get; } = new("Difference", "الفرق");

    public static LocalText ColumnValue { get; } = new("Value", "القيمة");

    public static LocalText Pieces { get; } = new("{0} pcs", "{0} قطعة");

    public static LocalText RevenueBefore { get; } = new("Revenue, week before", "إيرادات الأسبوع السابق");

    public static LocalText ExpensesBefore { get; } = new("Expenses, week before", "مصاريف الأسبوع السابق");

    public static LocalText ProfitBefore { get; } = new("Profit, week before", "ربح الأسبوع السابق");

    public static LocalText NoExpenses { get; } = new("No expenses in either week.", "لا توجد مصاريف في الأسبوعين.");
}

/// <summary>
/// Reports > Weekly report (H2): one week against the week before (revenue by source, expenses by category, profit) and
/// the week's stock count differences; previous / next week, this week, a day picker; CSV and Print.
/// </summary>
public partial class WeeklyReportPage : PageView
{
    private DateOnly day = FinanceUi.Today;
    private WeeklyReportDto? report;
    private ReportDocument? document;
    private bool updating;
    private int version;

    public WeeklyReportPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    public override Task OnShownAsync(CancellationToken cancellationToken) => LoadAsync(cancellationToken);

    public override void OnLanguageChanged() => Render();

    /// <summary>Smoke screenshots: the week before this one.</summary>
    internal Task ShowPreviousWeekForSmokeAsync()
    {
        day = FinanceUi.Today.AddDays(-7);
        return LoadAsync(CancellationToken.None);
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var mine = ++version;
        var result = await Context.Api.GetWeeklyReportAsync(day, cancellationToken).ConfigureAwait(true);
        if (mine != version)
        {
            return; // a newer request is on its way
        }

        report = result;
        updating = true;
        DayPicker.SelectedDate = day.ToDateTime(TimeOnly.MinValue);
        updating = false;
        Render();
    }

    private async Task ReloadAsync()
    {
        try
        {
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void Render()
    {
        if (report is not { } r)
        {
            return;
        }

        var language = Context.Language;
        var currency = r.Currency;
        document = WeeklyTables.Build(r, language);
        WeekText.Text = BidiText.FixNumbers(ReportTables.RangeText(r.Week.From, r.Week.To, language), language);
        StartsText.Text = WeeklyText.WeekStarts.Format(language, HrText.DayName(r.WeekStartsOn).For(language));
        NextButton.IsEnabled = r.Week.To < FinanceUi.Today;
        ThisWeekButton.IsEnabled = r.Week.To < FinanceUi.Today || r.Week.From > FinanceUi.Today;

        RevenueText.Text = Money.Format(currency, r.Week.Revenue, language);
        ExpensesValue.Text = Money.Format(currency, r.Week.Expenses, language);
        ProfitValue.Text = Money.Format(currency, r.Week.Profit, language);
        ProfitLabel.Text = ProfitTables.ProfitLabel(r.Week.Profit).For(language);
        var good = r.Week.Profit >= 0m;
        ProfitIcon.Data = good ? FinanceIcons.TrendUp : UiIcons.Alert;
        ProfitIcon.SetResourceReference(Gym.UI.Controls.Icon.ForegroundProperty, good ? "Brush.Good" : "Brush.Bad");
        ProfitValue.SetResourceReference(TextBlock.ForegroundProperty, good ? "Brush.Good" : "Brush.Bad");
        ProfitCard.SetResourceReference(Border.BorderBrushProperty, good ? "Brush.GoodLine" : "Brush.BadLine");
        ShowChange(RevenueChange, r.Week.Revenue, r.PreviousWeek.Revenue, higherIsBetter: true, currency, language);
        ShowChange(ExpensesChange, r.Week.Expenses, r.PreviousWeek.Expenses, higherIsBetter: false, currency, language);
        ShowChange(ProfitChange, r.Week.Profit, r.PreviousWeek.Profit, higherIsBetter: true, currency, language);

        ComparePanel.Children.Clear();
        AddTable(WeeklyText.RevenueBySource, WeeklyTables.RevenueLines(r, language), ProfitText.TotalRevenue, r.Week.Revenue, r.PreviousWeek.Revenue, true, currency, language);
        var expenses = WeeklyTables.ExpenseLines(r, language);
        AddTable(ProfitText.ExpensesByCategory, expenses, ProfitText.TotalExpenses, r.Week.Expenses, r.PreviousWeek.Expenses, false, currency, language);
        if (expenses.Count == 0)
        {
            ComparePanel.Children.Add(FinanceUi.Caption(WeeklyText.NoExpenses.For(language)));
        }

        CountPanel.Children.Clear();
        foreach (var difference in r.CountDifferences.OrderBy(d => d.AppliedAt).ThenBy(d => d.ProductId))
        {
            CountPanel.Children.Add(CountRow(difference, currency, language));
        }

        CountEmpty.Visibility = r.CountDifferences.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CountTotal.Text = Money.Format(currency, r.CountDifferenceValue, language);
    }

    private static void ShowChange(TextBlock block, decimal current, decimal previous, bool higherIsBetter, Currency currency, AppLanguage language)
    {
        var change = WeeklyTables.Change(current, previous);
        block.Text = BidiText.FixNumbers(
            WeeklyText.VsBefore.Format(language, Money.Format(currency, previous, language)) + " · " + WeeklyTables.ChangeText(change, currency, language),
            language);
        block.SetResourceReference(TextBlock.ForegroundProperty, WeeklyTables.ChangeTone(change.Delta, higherIsBetter) switch
        {
            PillTone.Good => "Brush.Good",
            PillTone.Bad => "Brush.Bad",
            _ => "Brush.TextSecondary",
        });
    }

    /// <summary>A comparison table: the name, this week, the week before and the change; a total line at the end.</summary>
    private void AddTable(
        LocalText title, IReadOnlyList<WeekLine> lines, LocalText totalLabel, decimal total, decimal totalBefore, bool higherIsBetter,
        Currency currency, AppLanguage language)
    {
        var heading = new TextBlock { Text = title.For(language), FontSize = 17, Margin = new Thickness(0, ComparePanel.Children.Count == 0 ? 0 : 18, 0, 8) };
        heading.SetResourceReference(StyleProperty, "Text.H2");
        ComparePanel.Children.Add(heading);
        ComparePanel.Children.Add(TableRow(
            [WeeklyText.ColumnFigure.For(language), WeeklyText.ColumnThisWeek.For(language), WeeklyText.ColumnPrevious.For(language), WeeklyText.ColumnChange.For(language)],
            header: true,
            total: false,
            changeTone: null));
        foreach (var line in lines)
        {
            ComparePanel.Children.Add(TableRow(
                [line.Name, Money.Format(currency, line.ThisWeek, language), Money.Format(currency, line.PreviousWeek, language), Delta(line.Delta, currency, language)],
                header: false,
                total: false,
                changeTone: WeeklyTables.ChangeTone(line.Delta, higherIsBetter)));
        }

        ComparePanel.Children.Add(TableRow(
            [totalLabel.For(language), Money.Format(currency, total, language), Money.Format(currency, totalBefore, language), Delta(total - totalBefore, currency, language)],
            header: false,
            total: true,
            changeTone: WeeklyTables.ChangeTone(total - totalBefore, higherIsBetter)));
    }

    private static string Delta(decimal delta, Currency currency, AppLanguage language) =>
        delta == 0m ? "–" : (delta > 0m ? "+" : "") + Money.Format(currency, delta, language);

    private static Border TableRow(IReadOnlyList<string> cells, bool header, bool total, PillTone? changeTone)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star), MinWidth = 90 });
        for (var i = 1; i < cells.Count; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 70 });
        }

        for (var i = 0; i < cells.Count; i++)
        {
            var text = new TextBlock
            {
                FontSize = header ? 12 : 14,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0),
                ToolTip = cells[i],
            };
            BidiText.SetText(text, cells[i]);
            text.SetResourceReference(StyleProperty, header ? "Text.Caption" : total ? "Text.Strong" : "Text.Body");
            if (!header && i > 0)
            {
                text.SetResourceReference(TextBlock.ForegroundProperty, i == 3
                    ? changeTone switch { PillTone.Good => "Brush.Good", PillTone.Bad => "Brush.Bad", _ => "Brush.TextSecondary" }
                    : i == 1 ? "Brush.Gold" : "Brush.TextTertiary");
            }

            Grid.SetColumn(text, i);
            grid.Children.Add(text);
        }

        var row = new Border { Child = grid, Padding = new Thickness(0, header ? 0 : 7, 0, header ? 6 : 7), BorderThickness = new Thickness(0, 0, 0, 1) };
        row.SetResourceReference(Border.BorderBrushProperty, total ? "Brush.Border" : "Brush.Line");
        return row;
    }

    private static DockPanel CountRow(StockCountDifferenceDto difference, Currency currency, AppLanguage language)
    {
        var value = new TextBlock { Text = Money.Format(currency, difference.Value, language), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 14 };
        value.SetResourceReference(StyleProperty, "Text.Strong");
        value.SetResourceReference(TextBlock.ForegroundProperty, difference.Value < 0m ? "Brush.Bad" : "Brush.Gold");
        DockPanel.SetDock(value, Dock.Right);
        var quantity = new TextBlock
        {
            Text = BidiText.Ltr(WeeklyTables.DifferenceText(difference.Difference)),
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 14,
        };
        quantity.SetResourceReference(StyleProperty, "Text.Strong");
        quantity.SetResourceReference(TextBlock.ForegroundProperty, difference.Difference < 0 ? "Brush.Bad" : "Brush.Good");
        DockPanel.SetDock(quantity, Dock.Right);
        var name = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 14 };
        name.SetResourceReference(StyleProperty, "Text.Body");
        BidiText.SetText(name, language == AppLanguage.Arabic ? difference.NameAr : difference.NameEn);
        var applied = FinanceUi.Caption(DateText.ShortDate(DateOnly.FromDateTime(difference.AppliedAt.ToLocalTime()), language));
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(name);
        texts.Children.Add(applied);
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        row.Children.Add(value);
        row.Children.Add(quantity);
        row.Children.Add(texts);
        return row;
    }

    private async void OnPreviousClick(object sender, RoutedEventArgs e)
    {
        day = day.AddDays(-7);
        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        day = day.AddDays(7);
        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnThisWeekClick(object sender, RoutedEventArgs e)
    {
        day = FinanceUi.Today;
        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnDayChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (updating || DayPicker.SelectedDate is not { } picked)
        {
            return;
        }

        day = DateOnly.FromDateTime(picked);
        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (document is { } doc)
        {
            await FinanceOutput.SaveCsvAsync(this, Context, doc).ConfigureAwait(true);
        }
    }

    private void OnPrintClick(object sender, RoutedEventArgs e)
    {
        if (document is { } doc)
        {
            FinanceOutput.PrintReport(this, Context, doc);
        }
    }
}
