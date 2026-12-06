using System.Globalization;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Cafeteria.Inventory;

/// <summary>Which lines of a stock count the list shows.</summary>
public enum CountFilter
{
    All,
    NotCounted,
    Differences,
}

/// <summary>
/// The fast keypad of the stock count: digits typed (on the screen or the keyboard), back, clear; at most
/// <see cref="MaxDigits"/> digits, no leading zero.
/// </summary>
public sealed class KeypadEntry
{
    public const int MaxDigits = 6;

    public string Text { get; private set; } = "";

    public bool IsEmpty => Text.Length == 0;

    /// <summary>The number typed, or null when nothing is typed.</summary>
    public int? Value => int.TryParse(Text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;

    public void Digit(int digit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digit);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digit, 9);
        if (Text == "0")
        {
            Text = "";
        }

        if (Text.Length < MaxDigits)
        {
            Text += (char)('0' + digit);
        }
    }

    public void Back()
    {
        if (Text.Length > 0)
        {
            Text = Text[..^1];
        }
    }

    public void Clear() => Text = "";

    /// <summary>Shows a quantity already counted (or nothing).</summary>
    public void Set(int? value) => Text = value is { } v and >= 0 ? v.ToString(CultureInfo.InvariantCulture) : "";
}

/// <summary>
/// The stock count screen's logic (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"): the lines to show, the next
/// item to count, a scanned barcode, the live difference while typing, the history lines. A count needs the server; the
/// differences are applied as counted − the quantity at the start, so sales made while counting still count.
/// </summary>
public static class StockCountSheet
{
    /// <summary>The lines in the count's order that match the filter and the search (name in either language or barcode).</summary>
    public static IReadOnlyList<StockCountLineDto> Filter(IEnumerable<StockCountLineDto> lines, CountFilter filter, string? search)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var text = SearchText.NormalizeDigits(search ?? "").Trim();
        return lines
            .Where(l => filter switch
            {
                CountFilter.NotCounted => !l.IsCounted,
                CountFilter.Differences => l.Difference is not null and not 0,
                _ => true,
            })
            .Where(l => text.Length == 0
                        || l.NameEn.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                        || l.NameAr.Contains(text, StringComparison.CurrentCulture)
                        || (l.Barcode is { } code && code.Contains(text, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    /// <summary>The next line not counted yet after <paramref name="afterProductId"/> (wrapping around), or null when all are counted.</summary>
    public static StockCountLineDto? NextToCount(IReadOnlyList<StockCountLineDto> lines, int? afterProductId)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
        {
            return null;
        }

        var start = afterProductId is { } id ? lines.ToList().FindIndex(l => l.ProductId == id) : -1;
        for (var step = 1; step <= lines.Count; step++)
        {
            var line = lines[(start + step + lines.Count) % lines.Count];
            if (!line.IsCounted && line.ProductId != afterProductId)
            {
                return line;
            }
        }

        return null;
    }

    /// <summary>The line with this exact barcode (a scan), or null.</summary>
    public static StockCountLineDto? FindByBarcode(IEnumerable<StockCountLineDto> lines, string? code)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var scanned = (code ?? "").Trim();
        return scanned.Length == 0 ? null : lines.FirstOrDefault(l => string.Equals(l.Barcode, scanned, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The difference (counted − system) and its value at the count's price for a quantity being typed.</summary>
    public static (int? Difference, decimal Value) Preview(StockCountLineDto line, int? counted)
    {
        ArgumentNullException.ThrowIfNull(line);
        var difference = counted - line.SystemQuantity;
        return (difference, (difference ?? 0) * line.UnitPrice);
    }

    /// <summary>"+3", "−2", "0", or "—" when not counted (numbers always left to right).</summary>
    public static string DifferenceText(int? difference) => difference switch
    {
        null => "—",
        > 0 => "+" + difference.Value.ToString(CultureInfo.InvariantCulture),
        < 0 => "−" + Math.Abs(difference.Value).ToString(CultureInfo.InvariantCulture),
        _ => "0",
    };

    /// <summary>Green for more than the system, red for less, grey for none or not counted.</summary>
    public static PillTone DifferenceTone(int? difference) => difference switch
    {
        > 0 => PillTone.Good,
        < 0 => PillTone.Bad,
        _ => PillTone.Neutral,
    };

    public static LocalText StatusText(StockCountStatus status) => status switch
    {
        StockCountStatus.Open => CafeteriaStationText.StatusOpen,
        StockCountStatus.Applied => CafeteriaStationText.StatusApplied,
        _ => CafeteriaStationText.StatusCancelled,
    };

    public static PillTone StatusTone(StockCountStatus status) => status switch
    {
        StockCountStatus.Open => PillTone.Info,
        StockCountStatus.Applied => PillTone.Good,
        _ => PillTone.Neutral,
    };

    /// <summary>The item's name in the language (the other one when it is empty).</summary>
    public static string Name(StockCountLineDto line, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(line);
        return Receipts.ReceiptLayout.ProductName(line.NameEn, line.NameAr, language);
    }
}
