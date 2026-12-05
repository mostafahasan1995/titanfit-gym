using System.Net;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// H2 sample data and rules (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the weekly report (this week and the
/// week before, from the profit figures), stock counts (two applied with differences, one open), and yesterday's shift
/// closed offline and synced later.
/// </summary>
public sealed partial class SampleGymApi
{
    private readonly List<SampleCount> stockCounts = [];

    public async Task<WeeklyReportDto> GetWeeklyReportAsync(DateOnly date, CancellationToken ct = default)
    {
        var start = settings.WeekStartsOn ?? GymSettings.DefaultWeekStartsOn;
        var (from, to) = StockCountRules.WeekOf(date, start);
        var week = Figures(await GetProfitReportAsync(from, to, ct).ConfigureAwait(false));
        var previous = Figures(await GetProfitReportAsync(from.AddDays(-7), to.AddDays(-7), ct).ConfigureAwait(false));
        var money = Converter(settings.InputCurrency);
        var differences = stockCounts
            .Where(c => c.Status == StockCountStatus.Applied && c.ClosedAt is { } at && InRange(at, from, to))
            .SelectMany(c => c.Lines
                .Where(l => l.Counted is { } counted && counted != l.System)
                .Select(l => new StockCountDifferenceDto(
                    c.Id, c.ClosedAt!.Value, l.ProductId, Product(l.ProductId).NameEn, Product(l.ProductId).NameAr, l.Counted!.Value - l.System,
                    money.Amount(c.Currency, (l.Counted!.Value - l.System) * l.Price, null, c.ClosedAt!.Value))))
            .OrderBy(d => d.AppliedAt).ThenBy(d => d.NameEn, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new WeeklyReportDto(settings.InputCurrency, start, week, previous, differences);
    }

    public Task<IReadOnlyList<StockCountSummaryDto>> GetStockCountsAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        ListOf(stockCounts
            .Where(c => InRange(c.StartedAt, from, to))
            .OrderByDescending(c => c.StartedAt)
            .Select(c =>
            {
                var dto = ToDto(c);
                return new StockCountSummaryDto(
                    dto.Id, dto.Status, dto.CategoryId, dto.StartedAt, dto.StartedBy, dto.ClosedAt, dto.ClosedBy, dto.Note, dto.Currency, dto.Lines.Count,
                    dto.CountedLines, dto.DifferentLines, dto.DifferenceQuantity, dto.DifferenceValue);
            }));

    public Task<StockCountDto> StartStockCountAsync(StartStockCountRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.FromResult(ToDto(StartCount(request.CategoryId, request.Note, DateTime.UtcNow, Me, live: true)));
    }

    public Task<StockCountDto> GetStockCountAsync(int id, CancellationToken ct = default) => Task.FromResult(ToDto(Count(id)));

    public Task<StockCountDto> SetCountedQuantityAsync(int id, int productId, SetCountedQuantityRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var count = OpenCount(id);
        if (request.CountedQuantity is < 0)
        {
            throw Bad("invalid_quantity", "The counted quantity must be 0 or more.");
        }

        var line = count.Lines.FirstOrDefault(l => l.ProductId == productId);
        if (line is null)
        {
            var product = Product(productId);
            line = new SampleCountLine(productId, StockOf(productId), product.Price);
            count.Lines.Add(line);
        }

        line.Counted = request.CountedQuantity;
        line.CountedAt = request.CountedQuantity is null ? null : DateTime.UtcNow;
        line.CountedBy = request.CountedQuantity is null ? null : Me.FullName;
        return Task.FromResult(ToDto(count));
    }

    public Task<StockCountDto> ApplyStockCountAsync(int id, ApplyStockCountRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var count = OpenCount(id);
        ApplyCount(count, request.Note, DateTime.UtcNow, Me);
        var changed = count.Lines.Where(l => l.Counted is { } c && c != l.System).Select(l => ToLevel(Product(l.ProductId))).ToList();
        if (changed.Count > 0)
        {
            Live.PublishStockChanged(new StockChangedEvent(changed));
        }

        return Task.FromResult(ToDto(count));
    }

    public Task<StockCountDto> CancelStockCountAsync(int id, CancellationToken ct = default)
    {
        var count = OpenCount(id);
        count.Status = StockCountStatus.Cancelled;
        count.ClosedAt = DateTime.UtcNow;
        count.ClosedBy = Me.FullName;
        return Task.FromResult(ToDto(count));
    }

    /// <summary>
    /// Last week's and this week's applied counts (a bottle broken, a supplement short, one extra), today's open count with
    /// some items counted, and yesterday's shift closed offline at 22:05 and synced the next morning.
    /// </summary>
    private void SeedCafeNet()
    {
        var cashier = staff.First(s => s.Role == StaffRole.Cashier);
        var admin = staff.First(s => s.Role == StaffRole.Admin);
        var active = products.Where(p => p.IsActive).OrderBy(p => p.Id).ToList();
        if (active.Count < 6)
        {
            return;
        }

        var lastWeek = StartCount(null, "جرد الأسبوع الماضي", At(Today.AddDays(-8), 23, 0), admin);
        CountLine(lastWeek, active[0].Id, -2);
        CountLine(lastWeek, active[1].Id, 0);
        CountLine(lastWeek, active[2].Id, -1);
        CountLine(lastWeek, active[3].Id, 0);
        ApplyCount(lastWeek, "Weekly count", At(Today.AddDays(-8), 23, 30), admin);

        var drinks = active.First().CategoryId;
        var thisWeek = StartCount(drinks, "Drinks count", At(Today.AddDays(-1), 22, 30), cashier);
        foreach (var line in thisWeek.Lines)
        {
            line.Counted = line.System;
            line.CountedAt = thisWeek.StartedAt.AddMinutes(5);
            line.CountedBy = cashier.FullName;
        }

        if (thisWeek.Lines.Count > 0)
        {
            thisWeek.Lines[0].Counted = Math.Max(0, thisWeek.Lines[0].System - 1);
        }

        if (thisWeek.Lines.Count > 1)
        {
            thisWeek.Lines[1].Counted = thisWeek.Lines[1].System + 2;
        }

        ApplyCount(thisWeek, "Broken bottle; delivery not entered", At(Today.AddDays(-1), 22, 50), cashier);

        var open = StartCount(null, null, At(Today, 9, 0), cashier);
        foreach (var line in open.Lines.Take(4))
        {
            line.Counted = Math.Max(0, line.System - (line.ProductId % 2));
            line.CountedAt = open.StartedAt.AddMinutes(10);
            line.CountedBy = cashier.FullName;
        }

        // Yesterday's shift was closed on a till without the server; the close reached the server this morning.
        var yesterday = shifts.Where(s => s.ClosedAt is not null && LocalDay(s.OpenedAt) == Today.AddDays(-1)).OrderByDescending(s => s.Id).FirstOrDefault();
        if (yesterday is not null)
        {
            shifts[shifts.IndexOf(yesterday)] = yesterday with { ClosedOffline = true, CloseSyncedAt = At(Today, 7, 58) };
        }

        foreach (var (shift, index) in shifts.Select((s, i) => (s, i)).ToList())
        {
            if (shift.ClosedAt is { } closed && shift.CloseSyncedAt is null)
            {
                shifts[index] = shift with { CloseSyncedAt = closed };
            }
        }

        void CountLine(SampleCount count, int productId, int difference)
        {
            var line = count.Lines.First(l => l.ProductId == productId);
            line.Counted = Math.Max(0, line.System + difference);
            line.CountedAt = count.StartedAt.AddMinutes(10);
            line.CountedBy = count.StartedBy;
        }
    }

    /// <summary>A count started at <paramref name="at"/> (a seeded one in the past counts the stock of that moment).</summary>
    private SampleCount StartCount(int? categoryId, string? note, DateTime at, StaffDto by, bool live = false)
    {
        int Stock(int productId) => live ? StockOf(productId) : StockAt(productId, at);

        if (categoryId is { } id)
        {
            Category(id);
        }

        var count = new SampleCount
        {
            Id = stockCounts.Count == 0 ? 1 : stockCounts.Max(c => c.Id) + 1,
            CategoryId = categoryId,
            StartedAt = at,
            StartedBy = by.FullName,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            Currency = settings.InputCurrency,
        };
        count.Lines.AddRange(products
            .Where(p => (categoryId is null || p.CategoryId == categoryId) && (p.IsActive || Stock(p.Id) != 0))
            .Select(p => new SampleCountLine(p.Id, Stock(p.Id), p.Price)));
        stockCounts.Add(count);
        return count;
    }

    private void ApplyCount(SampleCount count, string? note, DateTime at, StaffDto by)
    {
        var text = string.IsNullOrWhiteSpace(note) ? count.Note : note.Trim();
        foreach (var line in count.Lines.Where(l => l.Counted is { } c && c != l.System))
        {
            AddMovement(Product(line.ProductId), line.Counted!.Value - line.System, StockMovementType.CountAdjustment, null,
                $"Stock count #{count.Id}" + (text is null ? "" : ": " + text), at, by);
        }

        count.Status = StockCountStatus.Applied;
        count.ClosedAt = at;
        count.ClosedBy = by.FullName;
        count.Note = text;
    }

    private int StockAt(int productId, DateTime at) => movements.Where(m => m.ProductId == productId && m.At <= at).Sum(m => m.Quantity);

    private SampleCount Count(int id) => stockCounts.FirstOrDefault(c => c.Id == id) ?? throw NotFound("stock_count_not_found", "No such stock count.");

    private SampleCount OpenCount(int id)
    {
        var count = Count(id);
        return count.Status == StockCountStatus.Open
            ? count
            : throw new GymApiException(HttpStatusCode.Conflict, "stock_count_closed", "This stock count was already applied or cancelled.");
    }

    private StockCountDto ToDto(SampleCount c) => new(
        c.Id, c.Status, c.CategoryId, c.StartedAt, c.StartedBy, c.ClosedAt, c.ClosedBy, c.Note, c.Currency,
        c.Lines
            .Select(l => (Line: l, Product: Product(l.ProductId)))
            .OrderBy(x => Category(x.Product.CategoryId).SortOrder).ThenBy(x => x.Product.NameEn, StringComparer.OrdinalIgnoreCase)
            .Select(x =>
            {
                var category = Category(x.Product.CategoryId);
                return new StockCountLineDto(
                    x.Product.Id, x.Product.NameEn, x.Product.NameAr, category.Id, category.NameEn, category.NameAr, x.Product.Barcode, x.Line.System,
                    x.Line.Counted, x.Line.Price, StockOf(x.Product.Id), x.Line.CountedAt, x.Line.CountedBy);
            })
            .ToList());

    private static WeekFiguresDto Figures(ProfitReportDto profit) =>
        new(profit.From, profit.To, profit.Subscriptions, profit.PrivateTraining, profit.Cafeteria, profit.ExpensesByCategory);

    private sealed class SampleCount
    {
        public int Id { get; init; }

        public StockCountStatus Status { get; set; }

        public int? CategoryId { get; init; }

        public DateTime StartedAt { get; init; }

        public string StartedBy { get; init; } = "";

        public DateTime? ClosedAt { get; set; }

        public string? ClosedBy { get; set; }

        public string? Note { get; set; }

        public Currency Currency { get; init; }

        public List<SampleCountLine> Lines { get; } = [];
    }

    private sealed class SampleCountLine(int productId, int system, decimal price)
    {
        public int ProductId { get; } = productId;

        public int System { get; } = system;

        public decimal Price { get; } = price;

        public int? Counted { get; set; }

        public DateTime? CountedAt { get; set; }

        public string? CountedBy { get; set; }
    }
}
