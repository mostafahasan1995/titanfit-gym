using System.Text;
using Gym.Domain;

namespace Gym.UI;

public enum ReceiptRowKind
{
    /// <summary>The TITANFIT name at the top.</summary>
    Brand,

    /// <summary>A centred heading ("Cafeteria receipt", "Items sold").</summary>
    Title,

    /// <summary>Label and value in small type (receipt no., date, station, cashier).</summary>
    Info,

    Separator,

    /// <summary>An item name on its own line.</summary>
    Item,

    /// <summary>"2 × 1.50" under the item name, with the line total at the end.</summary>
    ItemDetail,

    /// <summary>The grand total in big type.</summary>
    Total,

    /// <summary>Label and amount (cash, change, shift figures).</summary>
    Amount,

    /// <summary>Centred small text at the bottom.</summary>
    Footer,
}

/// <summary>One line of a receipt: <see cref="Text"/> at the start side, <see cref="Value"/> (optional) at the end side.</summary>
public sealed record ReceiptRow(ReceiptRowKind Kind, string Text = "", string? Value = null);

/// <summary>A printed slip, line by line, in one language (drawn by <see cref="ReceiptView"/>).</summary>
public interface IReceiptSlip
{
    AppLanguage Language { get; }

    IReadOnlyList<ReceiptRow> Rows { get; }
}

/// <summary>A slip made by an app (e.g. the Reception's payment receipt).</summary>
public sealed record ReceiptSlip(AppLanguage Language, IReadOnlyList<ReceiptRow> Rows) : IReceiptSlip
{
    public const string BrandName = "TITANFIT";

    /// <summary>The rows as plain text, one per line ("label: value"), for tests and a future ESC/POS printer.</summary>
    public string ToPlainText() => PlainText(Rows);

    /// <summary>Rows as plain text, one per line ("label: value"; a separator is 32 dashes; no direction marks).</summary>
    public static string PlainText(IEnumerable<ReceiptRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var text = new StringBuilder();
        foreach (var row in rows)
        {
            var line = row.Kind == ReceiptRowKind.Separator
                ? new string('-', 32)
                : row.Value is null ? row.Text : $"{row.Text}: {row.Value}";
            text.AppendLine(line.Replace("‎", "", StringComparison.Ordinal).Replace("‏", "", StringComparison.Ordinal));
        }

        return text.ToString();
    }
}

/// <summary>
/// v0.8 (owner, 2026-12-09): printed receipts show Syrian pounds only, whatever currency the customer paid in; the screens
/// keep dollars and pounds. A dollar amount is converted at the rate stored with that payment or sale (the day's rate when
/// it was taken, also when the receipt is printed again later), rounded to the gym's SYP rounding step
/// (<see cref="CurrencyRules.ToSyp"/>). An amount already in pounds (the gym worked in pounds) stays as it is. A dollar
/// payment taken before any rate existed has no rate: it is the only case printed in dollars.
/// </summary>
public static class ReceiptMoney
{
    /// <summary>The amount in pounds, or null when a dollar amount has no rate to convert it.</summary>
    public static decimal? ToSyp(decimal amount, Currency currency, decimal? sypPerUsd, int roundingStep) =>
        currency == Currency.Syp ? amount
        : sypPerUsd is { } rate && rate > 0 ? CurrencyRules.ToSyp(amount, rate, roundingStep)
        : null;

    /// <summary>
    /// What the customer paid, in pounds: the pounds really taken for a payment in pounds, else the price converted
    /// (<see cref="ToSyp"/>); null without a rate.
    /// </summary>
    public static decimal? PaidSyp(decimal price, Currency priceCurrency, Currency paidIn, decimal paidAmount, decimal? sypPerUsd, int roundingStep) =>
        paidIn == Currency.Syp ? paidAmount : ToSyp(price, priceCurrency, sypPerUsd, roundingStep);

    /// <summary>"40,250 SYP" / "40,250 ل.س"; without a rate the dollar amount ("$3.50").</summary>
    public static string Format(decimal amount, Currency currency, decimal? sypPerUsd, int roundingStep, AppLanguage language) =>
        ToSyp(amount, currency, sypPerUsd, roundingStep) is { } syp ? Money.FormatSyp(syp, language) : Money.Format(currency, amount, language);
}
