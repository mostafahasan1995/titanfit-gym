using System.Globalization;

namespace Gym.Infrastructure.Services;

/// <summary>
/// Cafeteria stock counts (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"): start a count (a snapshot of the
/// system quantities and prices), enter the counted quantities, see the differences in quantity and value, apply them as
/// stock movements of the kind <see cref="StockMovementType.CountAdjustment"/> (counted − the quantity at the start, so
/// the sales made while counting still count) or cancel. Server only: the movements reach the tills by the sync. Nothing
/// is refused for the stock level (a difference may take an item below zero).
/// </summary>
public sealed class StockCountService(GymDbContext db, GymClock clock, SettingsService settings)
{
    public const int MaxHistory = 200;

    /// <summary>The counts started in the days (both included, newest first); without days the last 200.</summary>
    public async Task<IReadOnlyList<StockCountSummaryDto>> ListAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var query = db.StockCounts.AsNoTracking();
        if (from is not null || to is not null)
        {
            var last = to ?? clock.Today;
            var (start, end) = clock.UtcRange(from ?? last.AddYears(-5), last);
            query = query.Where(c => c.StartedAt >= start && c.StartedAt < end);
        }

        var counts = await query.OrderByDescending(c => c.StartedAt).ThenByDescending(c => c.Id).Take(MaxHistory).ToListAsync(ct);
        var ids = counts.Select(c => c.Id).ToList();
        var lines = await db.StockCountLines.AsNoTracking().Where(l => ids.Contains(l.CountId)).ToListAsync(ct);
        var names = await NamesAsync(ct);
        return counts.Select(c =>
        {
            var own = lines.Where(l => l.CountId == c.Id).ToList();
            var counted = own.Where(l => l.CountedQuantity is not null).ToList();
            return new StockCountSummaryDto(
                c.Id, c.Status, c.CategoryId, c.StartedAt, names.GetValueOrDefault(c.StartedById, ""), c.ClosedAt,
                c.ClosedById is { } by ? names.GetValueOrDefault(by) : null, c.Note, c.Currency, own.Count, counted.Count,
                counted.Count(l => l.CountedQuantity != l.SystemQuantity),
                counted.Sum(l => l.CountedQuantity!.Value - l.SystemQuantity),
                counted.Sum(l => StockCountRules.DifferenceValue(l.SystemQuantity, l.CountedQuantity, l.UnitPrice)));
        }).ToList();
    }

    public async Task<StockCountDto> GetAsync(int id, CancellationToken ct = default)
    {
        var count = await db.StockCounts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw NotFound(id);
        var lines = await db.StockCountLines.AsNoTracking()
            .Where(l => l.CountId == id)
            .Select(l => new
            {
                Line = l,
                l.Product!.NameEn,
                l.Product.NameAr,
                l.Product.CategoryId,
                CategoryNameEn = l.Product.Category!.NameEn,
                CategoryNameAr = l.Product.Category.NameAr,
                CategorySort = l.Product.Category.SortOrder,
                l.Product.Barcode,
                Stock = l.Product.Movements.Sum(m => m.Quantity),
            })
            .ToListAsync(ct);
        var names = await NamesAsync(ct);
        var dtos = lines
            .OrderBy(l => l.CategorySort).ThenBy(l => l.CategoryId).ThenBy(l => l.NameEn, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.Line.ProductId)
            .Select(l => new StockCountLineDto(
                l.Line.ProductId, l.NameEn, l.NameAr, l.CategoryId, l.CategoryNameEn, l.CategoryNameAr, l.Barcode, l.Line.SystemQuantity,
                l.Line.CountedQuantity, l.Line.UnitPrice, l.Stock, l.Line.CountedAt, l.Line.CountedById is { } by ? names.GetValueOrDefault(by) : null))
            .ToList();
        return new StockCountDto(
            count.Id, count.Status, count.CategoryId, count.StartedAt, names.GetValueOrDefault(count.StartedById, ""), count.ClosedAt,
            count.ClosedById is { } closer ? names.GetValueOrDefault(closer) : null, count.Note, count.Currency, dtos);
    }

    /// <summary>
    /// A new count: every active item (or one category's) and every inactive item that still has stock, with its system
    /// quantity and price now. Several counts may be open at once (e.g. one per category).
    /// </summary>
    public async Task<StockCountDto> StartAsync(StartStockCountRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.CategoryId is { } categoryId && !await db.ProductCategories.AnyAsync(c => c.Id == categoryId, ct))
        {
            throw new NotFoundException("category_not_found", $"Category {categoryId} does not exist.");
        }

        var products = await db.Products.AsNoTracking()
            .Where(p => request.CategoryId == null || p.CategoryId == request.CategoryId)
            .Select(p => new { p.Id, p.IsActive, p.Price, Stock = p.Movements.Sum(m => m.Quantity) })
            .ToListAsync(ct);
        var count = new StockCount
        {
            Status = StockCountStatus.Open,
            CategoryId = request.CategoryId,
            StartedAt = clock.UtcNow,
            StartedById = staffId,
            Note = Guard.Optional(request.Note, "Note", StockCount.NoteMaxLength),
            Currency = await settings.GetInputCurrencyAsync(ct),
        };
        count.Lines.AddRange(products
            .Where(p => p.IsActive || p.Stock != 0)
            .Select(p => new StockCountLine { ProductId = p.Id, SystemQuantity = p.Stock, UnitPrice = p.Price }));
        db.StockCounts.Add(count);
        await db.SaveChangesAsync(ct);
        return await GetAsync(count.Id, ct);
    }

    /// <summary>
    /// The counted quantity of one item (null: not counted). An item that is not in the count yet (e.g. added after the
    /// start) joins it with its system quantity now.
    /// </summary>
    public async Task<StockCountDto> SetCountedAsync(int id, int productId, SetCountedQuantityRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var count = await OpenCountAsync(id, ct);
        if (request.CountedQuantity is < 0 or > StockService.MaxStockIn)
        {
            throw new DomainException("invalid_quantity", "The counted quantity must be 0 or more.");
        }

        var line = await db.StockCountLines.FirstOrDefaultAsync(l => l.CountId == id && l.ProductId == productId, ct);
        if (line is null)
        {
            var product = await db.Products.AsNoTracking()
                .Where(p => p.Id == productId)
                .Select(p => new { p.Price, Stock = p.Movements.Sum(m => m.Quantity) })
                .FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("product_not_found", $"Product {productId} does not exist.");
            line = new StockCountLine { CountId = count.Id, ProductId = productId, SystemQuantity = product.Stock, UnitPrice = product.Price };
            db.StockCountLines.Add(line);
        }

        line.CountedQuantity = request.CountedQuantity;
        line.CountedAt = request.CountedQuantity is null ? null : clock.UtcNow;
        line.CountedById = request.CountedQuantity is null ? null : staffId;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Applies the counted lines that differ: one movement each (counted − the system quantity at the start) with the note.
    /// Lines not counted change nothing. Returns the count and the items whose stock changed.
    /// </summary>
    public async Task<(StockCountDto Count, IReadOnlyList<int> Products)> ApplyAsync(int id, ApplyStockCountRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var transaction = await Transactions.BeginAsync(db, ct);
        var count = await OpenCountAsync(id, ct);
        var note = Guard.Optional(request.Note, "Note", StockCount.NoteMaxLength) ?? count.Note;
        var lines = await db.StockCountLines.AsNoTracking().Where(l => l.CountId == id && l.CountedQuantity != null).ToListAsync(ct);
        var now = clock.UtcNow;
        var changed = new List<int>();
        var text = string.Create(CultureInfo.InvariantCulture, $"Stock count #{id}");
        if (note is not null)
        {
            text = text + ": " + note;
        }

        if (text.Length > StockMovement.NoteMaxLength)
        {
            text = text[..StockMovement.NoteMaxLength];
        }

        foreach (var line in lines)
        {
            var difference = line.CountedQuantity!.Value - line.SystemQuantity;
            if (difference == 0)
            {
                continue;
            }

            db.StockMovements.Add(new StockMovement
            {
                ProductId = line.ProductId,
                Quantity = difference,
                Type = StockMovementType.CountAdjustment,
                Note = text,
                StaffId = staffId,
                At = now,
            });
            changed.Add(line.ProductId);
        }

        count.Status = StockCountStatus.Applied;
        count.ClosedAt = now;
        count.ClosedById = staffId;
        count.Note = note;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (await GetAsync(id, ct), changed);
    }

    public async Task<StockCountDto> CancelAsync(int id, int staffId, CancellationToken ct = default)
    {
        var count = await OpenCountAsync(id, ct);
        count.Status = StockCountStatus.Cancelled;
        count.ClosedAt = clock.UtcNow;
        count.ClosedById = staffId;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>The differences of the counts applied in the local days (both included), in the report's currency.</summary>
    public async Task<IReadOnlyList<StockCountDifferenceDto>> DifferencesAsync(DateOnly from, DateOnly to, MoneyConverter money, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(money);
        var (start, end) = clock.UtcRange(from, to);
        var rows = await db.StockCountLines.AsNoTracking()
            .Join(db.StockCounts.AsNoTracking(), l => l.CountId, c => c.Id, (l, c) => new { Line = l, Count = c })
            .Where(x => x.Count.Status == StockCountStatus.Applied && x.Count.ClosedAt >= start && x.Count.ClosedAt < end
                        && x.Line.CountedQuantity != null && x.Line.CountedQuantity != x.Line.SystemQuantity)
            .Select(x => new
            {
                x.Count.Id,
                AppliedAt = x.Count.ClosedAt!.Value,
                x.Count.Currency,
                x.Line.ProductId,
                x.Line.Product!.NameEn,
                x.Line.Product.NameAr,
                x.Line.SystemQuantity,
                Counted = x.Line.CountedQuantity!.Value,
                x.Line.UnitPrice,
            })
            .ToListAsync(ct);
        return rows
            .OrderBy(r => r.AppliedAt).ThenBy(r => r.Id).ThenBy(r => r.NameEn, StringComparer.OrdinalIgnoreCase)
            .Select(r => new StockCountDifferenceDto(
                r.Id, r.AppliedAt, r.ProductId, r.NameEn, r.NameAr, r.Counted - r.SystemQuantity,
                money.Amount(r.Currency, (r.Counted - r.SystemQuantity) * r.UnitPrice, null, r.AppliedAt)))
            .ToList();
    }

    private async Task<StockCount> OpenCountAsync(int id, CancellationToken ct)
    {
        var count = await db.StockCounts.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw NotFound(id);
        return count.Status == StockCountStatus.Open
            ? count
            : throw new ConflictException("stock_count_closed", $"Stock count {id} was already {count.Status.ToString().ToLowerInvariant()}.");
    }

    private Task<Dictionary<int, string>> NamesAsync(CancellationToken ct) =>
        db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct);

    private static NotFoundException NotFound(int id) => new("stock_count_not_found", $"Stock count {id} does not exist.");
}
