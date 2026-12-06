using System.Globalization;
using System.Text;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Cafeteria.Receipts;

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

/// <summary>
/// What a printed slip says, line by line, in one language: the sale receipt, the shift (Z) report and the printer
/// test page. Pure data: <see cref="ReceiptView"/> draws it (screen preview and Windows printing), and an ESC/POS
/// printer can later print the same rows as text. The brand name stays TITANFIT in both languages.
/// </summary>
public sealed record ReceiptLayout(AppLanguage Language, IReadOnlyList<ReceiptRow> Rows)
{
    public const string BrandName = "TITANFIT";

    /// <param name="paymentMethod">H2: the name of the payment method when it is not cash (else the cash line).</param>
    public static ReceiptLayout ForSale(ReceiptDto receipt, AppLanguage language, string? paymentMethod = null)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var rows = new List<ReceiptRow>
        {
            new(ReceiptRowKind.Brand, BrandName),
            new(ReceiptRowKind.Title, CafeteriaText.ReceiptTitle.For(language)),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Info, CafeteriaText.ReceiptNumber.For(language), SyncText.ReceiptNumber(receipt.Number, receipt.LocalNumber, language)),
            new(ReceiptRowKind.Info, CafeteriaText.ReceiptDate.For(language), DateText.DateAndTime(receipt.At, language)),
            new(ReceiptRowKind.Info, CafeteriaText.ReceiptStation.For(language), receipt.Station),
            new(ReceiptRowKind.Info, CafeteriaText.ReceiptCashier.For(language), receipt.CashierName),
            new(ReceiptRowKind.Separator),
        };

        // The prices as they were at the sale: dollars, or pounds once the gym works in pounds.
        var prices = receipt.PriceCurrency;
        foreach (var line in receipt.Lines)
        {
            rows.Add(new(ReceiptRowKind.Item, ProductName(line.NameEn, line.NameAr, language)));
            rows.Add(new(ReceiptRowKind.ItemDetail, QuantityTimesPrice(line.Quantity, line.UnitPrice, prices), Money.Format(prices, line.LineTotal, language)));
        }

        rows.Add(new(ReceiptRowKind.Separator));
        rows.Add(new(ReceiptRowKind.Total, CafeteriaText.Total.For(language), Money.Format(prices, receipt.Total, language)));
        var paidInSyp = receipt.Currency == Currency.Syp;
        if (prices == Currency.Syp)
        {
            // Prices in pounds: the total is the amount paid, no rate.
        }
        else if (paidInSyp)
        {
            // Paid in pounds: the amount due in pounds and the rate used.
            rows.Add(new(ReceiptRowKind.Total, CafeteriaText.TotalInSyp.For(language), Money.FormatSyp(AmountDue(receipt), language)));
        }
        else if (receipt.ExchangeRate is { } rate && rate > 0)
        {
            // Paid in dollars: the pounds at the day's rate, for information.
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.TotalInSyp.For(language), Money.FormatSyp(CurrencyRules.ToSyp(receipt.Total, rate), language)));
        }

        if (prices == Currency.Usd && receipt.ExchangeRate is { } used && used > 0)
        {
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.ReceiptRate.For(language), RateText(used, language)));
        }

        rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.ReceiptPayment.For(language),
            receipt.PaymentMethodId is not null && paymentMethod is { Length: > 0 } method
                ? method
                : (paidInSyp ? CafeteriaText.CashSyp : CafeteriaText.CashUsd).For(language)));
        if (receipt.CashReceived is { } cash)
        {
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.CashReceived.For(language), Money.Format(receipt.Currency, cash, language)));
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.Change.For(language), Money.Format(receipt.Currency, receipt.Change ?? 0, language)));
        }

        rows.Add(new(ReceiptRowKind.Separator));
        rows.Add(new(ReceiptRowKind.Footer, CafeteriaText.ReceiptThanks.For(language)));
        return new ReceiptLayout(language, rows);
    }

    /// <summary>The shift (Z) report printed when a shift is closed (or again later), in the shift's cash currency.</summary>
    public static ReceiptLayout ForShift(ShiftSummaryDto summary, AppLanguage language, DateTime printedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var shift = summary.Shift;
        var cash = shift.CashCurrency;
        var rows = new List<ReceiptRow>
        {
            new(ReceiptRowKind.Brand, BrandName),
            new(ReceiptRowKind.Title, CafeteriaText.ZReportTitle.For(language)),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Info, CafeteriaText.ShiftNumber.For(language), Number(shift.Id)),
            new(ReceiptRowKind.Info, CafeteriaText.ReceiptStation.For(language), shift.Station),
            new(ReceiptRowKind.Info, CafeteriaText.ReceiptCashier.For(language), shift.CashierName),
            new(ReceiptRowKind.Info, CafeteriaText.ShiftOpened.For(language), DateText.DateAndTime(shift.OpenedAt, language)),
            new(ReceiptRowKind.Info, CafeteriaText.ShiftClosed.For(language),
                shift.ClosedAt is { } closed ? DateText.DateAndTime(closed, language) : CafeteriaText.ShiftStillOpen.For(language)),
        };

        // H2: closed on a till without the server: when it reached the server (or that it still waits).
        if (shift.ClosedOffline && shift.ClosedAt is not null)
        {
            rows.Add(new(ReceiptRowKind.Info, CafeteriaStationText.ReportClosedOffline.For(language), shift.CloseSyncedAt is { } synced
                ? CafeteriaStationText.ReportSyncedAt.Format(language, DateText.DateAndTime(synced, language))
                : CafeteriaStationText.ReportWaitingSync.For(language)));
        }

        rows.AddRange(
        [
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Amount, CafeteriaText.SalesCount.For(language), Number(summary.SaleCount)),
            new(ReceiptRowKind.Total, CafeteriaText.SalesTotal.For(language), Money.Format(cash, summary.SalesTotal, language)),
            new(ReceiptRowKind.Amount, CafeteriaText.OpeningCash.For(language), Money.Format(cash, shift.OpeningCash, language)),
            new(ReceiptRowKind.Amount, CafeteriaText.ExpectedCash.For(language), Money.Format(cash, summary.ExpectedCash, language)),
            new(ReceiptRowKind.Amount, CafeteriaText.CountedCash.For(language),
                shift.ClosingCash is { } counted ? Money.Format(cash, counted, language) : CafeteriaText.NotCounted.For(language)),
        ]);

        if (summary.CashDifference is { } difference)
        {
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.CashDifference.For(language), SignedMoney(difference, cash, language)));
        }

        if (summary.Paid is { } paid && cash == Currency.Usd)
        {
            rows.Add(new(ReceiptRowKind.Separator));
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.PaidInUsd.For(language), Money.Format(paid.Usd, language)));
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.PaidInSyp.For(language), Money.FormatSyp(paid.Syp, language)));
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.PaidInSypValue.For(language), Money.Format(paid.SypValue, language)));
        }
        else if (summary.Paid is { UsdCount: > 0 } before)
        {
            // Prices in pounds, with dollar sales from before the switch in this shift: the dollars taken and their pounds.
            rows.Add(new(ReceiptRowKind.Separator));
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.PaidInUsd.For(language), Money.Format(before.Usd, language)));
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.PaidInUsdValue.For(language), Money.FormatSyp(before.UsdValue, language)));
            rows.Add(new(ReceiptRowKind.Amount, CafeteriaText.PaidInSyp.For(language), Money.FormatSyp(before.Syp, language)));
        }

        rows.Add(new(ReceiptRowKind.Separator));
        rows.Add(new(ReceiptRowKind.Title, CafeteriaText.ItemsSold.For(language)));
        if (summary.Products.Count == 0)
        {
            rows.Add(new(ReceiptRowKind.Footer, CafeteriaText.NoSalesYet.For(language)));
        }

        foreach (var product in summary.Products)
        {
            rows.Add(new(ReceiptRowKind.Item, ProductName(product.NameEn, product.NameAr, language)));
            rows.Add(new(ReceiptRowKind.ItemDetail, CafeteriaText.PiecesSold.Format(language, Number(product.Quantity)), Money.Format(cash, product.Total, language)));
        }

        if (!string.IsNullOrWhiteSpace(shift.Note))
        {
            rows.Add(new(ReceiptRowKind.Separator));
            rows.Add(new(ReceiptRowKind.Info, CafeteriaText.ShiftNote.For(language), shift.Note.Trim()));
        }

        rows.Add(new(ReceiptRowKind.Separator));
        rows.Add(new(ReceiptRowKind.Footer, CafeteriaText.PrintedAt.Format(language, DateText.DateAndTime(printedAtUtc, language))));
        return new ReceiptLayout(language, rows);
    }

    /// <summary>A short page in both languages to check a printer (Arabic shaping, width, cut).</summary>
    public static ReceiptLayout TestPage(string printerName, string station, AppLanguage language, DateTime nowUtc)
    {
        var rows = new List<ReceiptRow>
        {
            new(ReceiptRowKind.Brand, BrandName),
            new(ReceiptRowKind.Title, CafeteriaText.TestPageTitle.For(language)),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Info, CafeteriaText.Printer.For(language), printerName),
            new(ReceiptRowKind.Info, CafeteriaText.ReceiptStation.For(language), station),
            new(ReceiptRowKind.Info, CafeteriaText.ReceiptDate.For(language), DateText.DateAndTime(nowUtc, language)),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Item, CafeteriaText.TestPageSample.En),
            new(ReceiptRowKind.Item, CafeteriaText.TestPageSample.Ar),
            new(ReceiptRowKind.ItemDetail, QuantityTimesPrice(2, 0.25m), Money.Format(0.50m, language)),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Footer, CafeteriaText.TestPageFooter.For(language)),
        };
        return new ReceiptLayout(language, rows);
    }

    /// <summary>The item name in the receipt language (the other one when it is empty).</summary>
    public static string ProductName(string nameEn, string nameAr, AppLanguage language)
    {
        var name = language == AppLanguage.Arabic ? nameAr : nameEn;
        var other = language == AppLanguage.Arabic ? nameEn : nameAr;
        return string.IsNullOrWhiteSpace(name) ? other : name;
    }

    /// <summary>"2 × 1.50" (dollars). Left-to-right marks keep it in that order inside Arabic text.</summary>
    public static string QuantityTimesPrice(int quantity, decimal unitPrice) => QuantityTimesPrice(quantity, unitPrice, Currency.Usd);

    /// <summary>"2 × 1.50" in dollars, "2 × 17,250" in pounds.</summary>
    public static string QuantityTimesPrice(int quantity, decimal unitPrice, Currency currency) =>
        $"‎{Number(quantity)} × {Money.FormatAmount(currency, unitPrice)}‎";

    /// <summary>What the customer had to pay in the sale's currency: the pounds for a sale paid in pounds, else the dollar total.</summary>
    public static decimal AmountDue(ReceiptDto receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        return receipt.Currency == Currency.Syp ? receipt.PaidAmount : receipt.Total;
    }

    /// <summary>"$1 = 11,500 SYP" (left-to-right runs kept in Arabic).</summary>
    public static string RateText(decimal sypPerUsd, AppLanguage language) =>
        BidiText.FixNumbers(CafeteriaText.RateValue.Format(language, Money.FormatSyp(sypPerUsd, language)), language);

    /// <summary>The rows as plain text, one per line ("label: value"), for tests and a future ESC/POS printer.</summary>
    public string ToPlainText()
    {
        var text = new StringBuilder();
        foreach (var row in Rows)
        {
            var line = row.Kind == ReceiptRowKind.Separator
                ? new string('-', 32)
                : row.Value is null ? row.Text : $"{row.Text}: {row.Value}";
            text.AppendLine(line.Replace("‎", "", StringComparison.Ordinal).Replace("\u200F", "", StringComparison.Ordinal));
        }

        return text.ToString();
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string SignedMoney(decimal amount, Currency currency, AppLanguage language) =>
        amount > 0 ? (language == AppLanguage.Arabic ? "‎+‎" : "+") + Money.Format(currency, amount, language) : Money.Format(currency, amount, language);
}
