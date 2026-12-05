namespace Gym.Domain;

// Cafeteria stock counts (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"). Server only: a count needs the
// server, like a new cafeteria item; the stock movements it makes reach every till by the sync.

public enum StockCountStatus
{
    /// <summary>Started: the system quantities are kept as they were then; counted quantities are being entered.</summary>
    Open = 0,

    /// <summary>The differences became stock movements (<see cref="StockMovementType.CountAdjustment"/>).</summary>
    Applied = 1,

    /// <summary>Dropped without changing the stock.</summary>
    Cancelled = 2,
}

/// <summary>A stock count: a snapshot of the system quantities, the counted quantities, then apply or cancel.</summary>
public class StockCount
{
    public const int NoteMaxLength = 300;

    public int Id { get; set; }

    public StockCountStatus Status { get; set; }

    /// <summary>Only the items of this category were counted (null: every item).</summary>
    public int? CategoryId { get; set; }

    public DateTime StartedAt { get; set; }

    public int StartedById { get; set; }

    /// <summary>When it was applied or cancelled.</summary>
    public DateTime? ClosedAt { get; set; }

    public int? ClosedById { get; set; }

    public string? Note { get; set; }

    /// <summary>The input currency when the count started: the currency of the differences' value.</summary>
    public Currency Currency { get; set; } = Currency.Usd;

    public List<StockCountLine> Lines { get; set; } = [];
}

/// <summary>One item of a count: the system quantity at the start, the counted quantity (null: not counted yet), the price.</summary>
public class StockCountLine
{
    public int Id { get; set; }

    public int CountId { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    public int SystemQuantity { get; set; }

    public int? CountedQuantity { get; set; }

    /// <summary>The item's price when the count started (in <see cref="StockCount.Currency"/>), for the value of a difference.</summary>
    public decimal UnitPrice { get; set; }

    public DateTime? CountedAt { get; set; }

    public int? CountedById { get; set; }
}

/// <summary>The rules of a stock count and of the report week (H2).</summary>
public static class StockCountRules
{
    /// <summary>Counted − system (null while not counted).</summary>
    public static int? Difference(int systemQuantity, int? countedQuantity) => countedQuantity - systemQuantity;

    /// <summary>The difference × the unit price (0 while not counted).</summary>
    public static decimal DifferenceValue(int systemQuantity, int? countedQuantity, decimal unitPrice) =>
        (Difference(systemQuantity, countedQuantity) ?? 0) * unitPrice;

    /// <summary>The 7 days (first and last, both included) of the week that contains <paramref name="day"/>.</summary>
    public static (DateOnly From, DateOnly To) WeekOf(DateOnly day, DayOfWeek weekStartsOn)
    {
        var back = ((int)day.DayOfWeek - (int)weekStartsOn + 7) % 7;
        var from = day.AddDays(-back);
        return (from, from.AddDays(6));
    }
}
