namespace Gym.Contracts;

// H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)"): cafeteria stock counts and the weekly report.

/// <summary>Starts a stock count: every item (or one category's) with its system quantity and price now.</summary>
public sealed record StartStockCountRequest(int? CategoryId = null, string? Note = null);

/// <summary>The counted quantity of one item (0 or more; null takes the count back to "not counted").</summary>
public sealed record SetCountedQuantityRequest(int? CountedQuantity);

/// <summary>Applies the differences as stock movements of the kind "count adjustment" with this note.</summary>
public sealed record ApplyStockCountRequest(string? Note = null);

/// <summary>
/// One item of a count: the system quantity at the start, the counted quantity (null: not counted yet), the difference
/// (counted − system) and its value at the price of the start, and the stock now.
/// </summary>
public sealed record StockCountLineDto(
    int ProductId,
    string NameEn,
    string NameAr,
    int CategoryId,
    string CategoryNameEn,
    string CategoryNameAr,
    string? Barcode,
    int SystemQuantity,
    int? CountedQuantity,
    decimal UnitPrice,
    int CurrentStock,
    DateTime? CountedAt = null,
    string? CountedBy = null)
{
    public int? Difference => CountedQuantity - SystemQuantity;

    public decimal DifferenceValue => (Difference ?? 0) * UnitPrice;

    public bool IsCounted => CountedQuantity is not null;
}

/// <summary>A stock count with its lines (in the order of the categories and names) and totals.</summary>
public sealed record StockCountDto(
    int Id,
    StockCountStatus Status,
    int? CategoryId,
    DateTime StartedAt,
    string StartedBy,
    DateTime? ClosedAt,
    string? ClosedBy,
    string? Note,
    Currency Currency,
    IReadOnlyList<StockCountLineDto> Lines)
{
    public int CountedLines => Lines.Count(l => l.IsCounted);

    /// <summary>The counted items whose quantity differs from the system's.</summary>
    public int DifferentLines => Lines.Count(l => l.Difference is not null and not 0);

    public int DifferenceQuantity => Lines.Sum(l => l.Difference ?? 0);

    public decimal DifferenceValue => Lines.Sum(l => l.DifferenceValue);
}

/// <summary>A count in the history list (newest first).</summary>
public sealed record StockCountSummaryDto(
    int Id,
    StockCountStatus Status,
    int? CategoryId,
    DateTime StartedAt,
    string StartedBy,
    DateTime? ClosedAt,
    string? ClosedBy,
    string? Note,
    Currency Currency,
    int Lines,
    int CountedLines,
    int DifferentLines,
    int DifferenceQuantity,
    decimal DifferenceValue);

/// <summary>One item's difference in a count applied during the report week (value in the report's currency).</summary>
public sealed record StockCountDifferenceDto(
    int CountId,
    DateTime AppliedAt,
    int ProductId,
    string NameEn,
    string NameAr,
    int Difference,
    decimal Value);

/// <summary>
/// One week's figures (in the report's currency): revenue (subscriptions, private training, cafeteria), the expenses by
/// category and the profit, like the profit report.
/// </summary>
public sealed record WeekFiguresDto(
    DateOnly From,
    DateOnly To,
    decimal Subscriptions,
    decimal PrivateTraining,
    decimal Cafeteria,
    IReadOnlyList<ExpenseCategoryTotalDto> ExpensesByCategory)
{
    public decimal Revenue => Subscriptions + PrivateTraining + Cafeteria;

    public decimal Expenses => ExpensesByCategory.Sum(c => c.Total);

    public decimal Profit => Revenue - Expenses;
}

/// <summary>
/// The weekly report (<c>GET /api/reports/weekly?date=</c>): the week that contains the day (from
/// <see cref="WeekStartsOn"/>, the setting, Saturday by default), the week before for the comparison, and the differences
/// of the stock counts applied during the week. Amounts in today's input currency (older ones converted like the other
/// reports).
/// </summary>
public sealed record WeeklyReportDto(
    Currency Currency,
    DayOfWeek WeekStartsOn,
    WeekFiguresDto Week,
    WeekFiguresDto PreviousWeek,
    IReadOnlyList<StockCountDifferenceDto> CountDifferences)
{
    public decimal RevenueChange => Week.Revenue - PreviousWeek.Revenue;

    public decimal ExpensesChange => Week.Expenses - PreviousWeek.Expenses;

    public decimal ProfitChange => Week.Profit - PreviousWeek.Profit;

    public decimal CountDifferenceValue => CountDifferences.Sum(d => d.Value);
}
