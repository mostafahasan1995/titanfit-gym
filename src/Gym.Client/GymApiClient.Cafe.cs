using Gym.Contracts;

namespace Gym.Client;

/// <summary>H2: the weekly report and the stock counts.</summary>
public sealed partial class GymApiClient
{
    public Task<WeeklyReportDto> GetWeeklyReportAsync(DateOnly date, CancellationToken ct = default) =>
        GetAsync<WeeklyReportDto>("api/reports/weekly" + Query(("date", date)), ct);

    public Task<IReadOnlyList<StockCountSummaryDto>> GetStockCountsAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StockCountSummaryDto>>("api/stock-counts" + Query(("from", from), ("to", to)), ct);

    public Task<StockCountDto> StartStockCountAsync(StartStockCountRequest request, CancellationToken ct = default) =>
        PostAsync<StockCountDto>("api/stock-counts", request, ct);

    public Task<StockCountDto> GetStockCountAsync(int id, CancellationToken ct = default) => GetAsync<StockCountDto>($"api/stock-counts/{id}", ct);

    public Task<StockCountDto> SetCountedQuantityAsync(int id, int productId, SetCountedQuantityRequest request, CancellationToken ct = default) =>
        SendAsync<StockCountDto>(HttpMethod.Put, $"api/stock-counts/{id}/lines/{productId}", request, ct);

    public Task<StockCountDto> ApplyStockCountAsync(int id, ApplyStockCountRequest request, CancellationToken ct = default) =>
        PostAsync<StockCountDto>($"api/stock-counts/{id}/apply", request, ct);

    public Task<StockCountDto> CancelStockCountAsync(int id, CancellationToken ct = default) =>
        PostAsync<StockCountDto>($"api/stock-counts/{id}/cancel", null, ct);
}
