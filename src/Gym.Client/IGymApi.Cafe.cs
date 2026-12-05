using Gym.Contracts;

namespace Gym.Client;

/// <summary>H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the weekly report and the cafeteria stock counts.</summary>
public partial interface IGymApi
{
    /// <summary>
    /// The week that contains <paramref name="date"/> (from the setting, Saturday by default) and the week before: revenue,
    /// expenses by category, profit, and the stock count differences applied in the week (<c>reports.weekly</c>).
    /// </summary>
    Task<WeeklyReportDto> GetWeeklyReportAsync(DateOnly date, CancellationToken ct = default);

    /// <summary>The stock counts started in the days, newest first (<c>cafeteria.stock-count</c>; needs the server).</summary>
    Task<IReadOnlyList<StockCountSummaryDto>> GetStockCountsAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default);

    /// <summary>Starts a count: a snapshot of the system quantities and prices (every item, or one category's).</summary>
    Task<StockCountDto> StartStockCountAsync(StartStockCountRequest request, CancellationToken ct = default);

    Task<StockCountDto> GetStockCountAsync(int id, CancellationToken ct = default);

    /// <summary>The counted quantity of one item (null: not counted); 409 <c>stock_count_closed</c> once applied or cancelled.</summary>
    Task<StockCountDto> SetCountedQuantityAsync(int id, int productId, SetCountedQuantityRequest request, CancellationToken ct = default);

    /// <summary>Applies the differences as "count adjustment" stock movements with the note.</summary>
    Task<StockCountDto> ApplyStockCountAsync(int id, ApplyStockCountRequest request, CancellationToken ct = default);

    /// <summary>Drops the count without changing the stock.</summary>
    Task<StockCountDto> CancelStockCountAsync(int id, CancellationToken ct = default);
}
