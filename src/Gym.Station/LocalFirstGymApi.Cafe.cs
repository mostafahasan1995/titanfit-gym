namespace Gym.Station;

/// <summary>
/// H2 on a station: the weekly report and the stock counts need the server (like a new cafeteria item, docs/PLAN.md
/// "Dynamic staff, lists and network (H2)"); the movements of an applied count reach this PC by the sync.
/// </summary>
public sealed partial class LocalFirstGymApi
{
    public Task<WeeklyReportDto> GetWeeklyReportAsync(DateOnly date, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetWeeklyReportAsync(date, c), ct);

    public Task<IReadOnlyList<StockCountSummaryDto>> GetStockCountsAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetStockCountsAsync(from, to, c), ct);

    public Task<StockCountDto> StartStockCountAsync(StartStockCountRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.StartStockCountAsync(request, c), ct);

    public Task<StockCountDto> GetStockCountAsync(int id, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetStockCountAsync(id, c), ct);

    public Task<StockCountDto> SetCountedQuantityAsync(int id, int productId, SetCountedQuantityRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SetCountedQuantityAsync(id, productId, request, c), ct);

    /// <summary>Applied on the server; the count adjustments are on this PC right after (the sync).</summary>
    public Task<StockCountDto> ApplyStockCountAsync(int id, ApplyStockCountRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.ApplyStockCountAsync(id, request, c), ct);

    public Task<StockCountDto> CancelStockCountAsync(int id, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CancelStockCountAsync(id, c), ct);
}
