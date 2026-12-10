using System.Globalization;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Logic;

/// <summary>A figure against the week before: the difference and the percent (null when the week before was 0).</summary>
public sealed record WeekChange(decimal Delta, decimal? Percent);

/// <summary>One line of a comparison table: the name, this week, the week before.</summary>
public sealed record WeekLine(string Name, decimal ThisWeek, decimal PreviousWeek)
{
    public decimal Delta => ThisWeek - PreviousWeek;
}

/// <summary>
/// The weekly report (H2): the week of a day from the gym's first day of the week, the changes against the week before,
/// the revenue by source, the expenses by category of both weeks, the stock count differences, and the
/// <see cref="ReportDocument"/> for the CSV file and the print-out.
/// </summary>
public static class WeeklyTables
{
    /// <summary>The week (7 days) that contains <paramref name="day"/>, starting on <paramref name="startsOn"/>.</summary>
    public static (DateOnly From, DateOnly To) WeekOf(DateOnly day, DayOfWeek startsOn) => StockCountRules.WeekOf(day, startsOn);

    public static WeekChange Change(decimal current, decimal previous) =>
        new(current - previous, previous == 0m ? null : Math.Round((current - previous) * 100m / Math.Abs(previous), 1, MidpointRounding.AwayFromZero));

    /// <summary>"+$120.00 (+12.5 %)", "-$40.00 (-8 %)", "+$30.00" (nothing the week before) or "no change".</summary>
    public static string ChangeText(WeekChange change, Currency currency, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (change.Delta == 0m)
        {
            return WeeklyText.NoChange.For(language);
        }

        // In Arabic each sign stays with its number ("+$465.55", "-58.9 %"; not "$465.55+" or "58.9-"): the plus joins the
        // amount's left-to-right run and the percent is one left-to-right value (BidiText).
        var arabic = language == AppLanguage.Arabic;
        var plus = change.Delta > 0m ? (arabic ? BidiText.Lrm + "+" : "+") : "";
        var amount = plus + Money.Format(currency, change.Delta, language);
        if (change.Percent is not { } percent)
        {
            return amount;
        }

        var percentText = (percent > 0m ? "+" : "") + percent.ToString("0.#", CultureInfo.InvariantCulture);
        return WeeklyText.ChangeWithPercent.Format(language, amount, arabic ? BidiText.Ltr(percentText) : percentText);
    }

    /// <summary>Green when the change is good (more revenue or profit, fewer expenses), red when bad, grey when none.</summary>
    public static PillTone ChangeTone(decimal delta, bool higherIsBetter) =>
        delta == 0m ? PillTone.Neutral : (delta > 0m) == higherIsBetter ? PillTone.Good : PillTone.Bad;

    /// <summary>Subscriptions, private training, cafeteria (this week and the week before).</summary>
    public static IReadOnlyList<WeekLine> RevenueLines(WeeklyReportDto report, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(report);
        return
        [
            new(ProfitText.Subscriptions.For(language), report.Week.Subscriptions, report.PreviousWeek.Subscriptions),
            new(ProfitText.PrivateTraining.For(language), report.Week.PrivateTraining, report.PreviousWeek.PrivateTraining),
            new(ProfitText.Cafeteria.For(language), report.Week.Cafeteria, report.PreviousWeek.Cafeteria),
        ];
    }

    /// <summary>The expense categories of either week, the larger amounts of this week first.</summary>
    public static IReadOnlyList<WeekLine> ExpenseLines(WeeklyReportDto report, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(report);
        var ids = report.Week.ExpensesByCategory.Select(c => c.CategoryId)
            .Concat(report.PreviousWeek.ExpensesByCategory.Select(c => c.CategoryId))
            .Distinct();
        return ids
            .Select(id =>
            {
                var now = report.Week.ExpensesByCategory.FirstOrDefault(c => c.CategoryId == id);
                var before = report.PreviousWeek.ExpensesByCategory.FirstOrDefault(c => c.CategoryId == id);
                var named = now ?? before!;
                return new WeekLine(language == AppLanguage.Arabic ? named.NameAr : named.NameEn, now?.Total ?? 0m, before?.Total ?? 0m);
            })
            .OrderByDescending(l => l.ThisWeek)
            .ThenByDescending(l => l.PreviousWeek)
            .ThenBy(l => l.Name, StringComparer.CurrentCulture)
            .ToList();
    }

    /// <summary>"+2" or "-1" (pieces), kept left to right.</summary>
    public static string DifferenceText(int difference) =>
        (difference > 0 ? "+" : "") + difference.ToString(CultureInfo.InvariantCulture);

    /// <summary>"Weekly report · 5 Dec 2026 to 11 Dec 2026".</summary>
    public static string Title(WeeklyReportDto report, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(report);
        return WeeklyText.Title.For(language);
    }

    /// <summary>The week for the CSV file and the print-out: the totals, revenue and expenses against the week before, the count differences.</summary>
    public static ReportDocument Build(WeeklyReportDto report, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(report);
        var currency = report.Currency;
        ReportCell Amount(decimal value) => ReportTables.MoneyCell(value, currency, language);
        IReadOnlyList<ReportColumn> Compare(LocalText first) =>
        [
            new(first.For(language), ReportColumnKind.Text),
            new(WeeklyText.ColumnThisWeek.For(language), ReportColumnKind.Money),
            new(WeeklyText.ColumnPrevious.For(language), ReportColumnKind.Money),
            new(WeeklyText.ColumnChange.For(language), ReportColumnKind.Money),
        ];
        IReadOnlyList<ReportCell> Line(WeekLine line) => [ReportTables.TextCell(line.Name), Amount(line.ThisWeek), Amount(line.PreviousWeek), Amount(line.Delta)];

        var revenueRows = RevenueLines(report, language).Select(Line).ToList();
        revenueRows.Add(Line(new WeekLine(ProfitText.TotalRevenue.For(language), report.Week.Revenue, report.PreviousWeek.Revenue)));
        var expenseRows = ExpenseLines(report, language).Select(Line).ToList();
        expenseRows.Add(Line(new WeekLine(ProfitText.TotalExpenses.For(language), report.Week.Expenses, report.PreviousWeek.Expenses)));
        var profitRows = new List<IReadOnlyList<ReportCell>>
        {
            Line(new WeekLine(ProfitText.Revenue.For(language), report.Week.Revenue, report.PreviousWeek.Revenue)),
            Line(new WeekLine(ProfitText.Expenses.For(language), report.Week.Expenses, report.PreviousWeek.Expenses)),
            Line(new WeekLine(ProfitTables.ProfitLabel(report.Week.Profit).For(language), report.Week.Profit, report.PreviousWeek.Profit)),
        };
        var countRows = report.CountDifferences
            .OrderBy(d => d.AppliedAt).ThenBy(d => d.ProductId)
            .Select(d => Cells(
                ReportTables.TextCell(language == AppLanguage.Arabic ? d.NameAr : d.NameEn),
                ReportTables.DateCell(DateOnly.FromDateTime(d.AppliedAt.ToLocalTime()), language),
                new ReportCell(DifferenceText(d.Difference), d.Difference.ToString(CultureInfo.InvariantCulture)),
                Amount(d.Value)))
            .ToList();

        var countColumns = new List<ReportColumn>
        {
            new(WeeklyText.ColumnProduct.For(language), ReportColumnKind.Text),
            new(WeeklyText.ColumnApplied.For(language), ReportColumnKind.Text),
            new(WeeklyText.ColumnDifference.For(language), ReportColumnKind.Number),
            new(WeeklyText.ColumnValue.For(language), ReportColumnKind.Money),
        };
        var tables = new List<ReportTable>
        {
            new ReportTable(WeeklyText.ProfitTable.For(language), Compare(WeeklyText.ColumnFigure), profitRows),
            new ReportTable(WeeklyText.RevenueBySource.For(language), Compare(ProfitText.ColumnSource), revenueRows),
            new ReportTable(ProfitText.ExpensesByCategory.For(language), Compare(ProfitText.ColumnCategory), expenseRows),
            new ReportTable(WeeklyText.CountTitle.For(language), countColumns, countRows),
        };

        return new ReportDocument(
            "weekly",
            WeeklyText.Title.For(language),
            ReportTables.RangeText(report.Week.From, report.Week.To, language),
            report.Week.From,
            report.Week.To,
            [
                Total(ProfitText.Revenue, report.Week.Revenue, currency, language),
                Total(ProfitText.Expenses, report.Week.Expenses, currency, language),
                Total(ProfitTables.ProfitLabel(report.Week.Profit), report.Week.Profit, currency, language),
                Total(WeeklyText.RevenueBefore, report.PreviousWeek.Revenue, currency, language),
                Total(WeeklyText.ExpensesBefore, report.PreviousWeek.Expenses, currency, language),
                Total(WeeklyText.ProfitBefore, report.PreviousWeek.Profit, currency, language),
                Total(WeeklyText.CountTotal, report.CountDifferenceValue, currency, language),
            ],
            tables);
    }

    private static IReadOnlyList<ReportCell> Cells(params ReportCell[] cells) => cells;

    private static ReportTotal Total(LocalText label, decimal amount, Currency currency, AppLanguage language)
    {
        var cell = ReportTables.MoneyCell(amount, currency, language);
        return new ReportTotal(label.For(language), cell.Display, cell.Raw, true);
    }
}
