using System.Globalization;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Reception.Logic;

/// <summary>
/// The printed receipt of a membership or private training payment (v0.8, owner 2026-12-09: printed receipts in Syrian
/// pounds only, whatever currency was paid; the screens keep dollars and pounds). The total is the pounds really taken
/// for a payment in pounds, else the price × the rate stored with that payment (the day's rate when it was paid, also
/// when the receipt is printed again later), rounded to the gym's SYP rounding step (<see cref="ReceiptMoney"/>). A dollar
/// payment from before any rate existed has no rate: printed in dollars. Drawn and printed by <see cref="ReceiptView"/>.
/// </summary>
public static class PaymentReceipt
{
    /// <param name="memberNoText">"#00412", or empty for a member made offline (shown as "No. pending").</param>
    /// <param name="paymentMethod">The payment method's name when it is not cash (else the cash line).</param>
    public static ReceiptSlip For(
        SubscriptionDto payment, string memberName, string memberNoText, AppLanguage language, int roundingStep, string? paymentMethod = null)
    {
        ArgumentNullException.ThrowIfNull(payment);
        var training = payment.Kind == SubscriptionKind.PrivateTraining;
        var total = TotalSyp(payment, roundingStep);
        var rows = new List<ReceiptRow>
        {
            new(ReceiptRowKind.Brand, ReceiptSlip.BrandName),
            new(ReceiptRowKind.Title, (training ? ReceptionReceiptText.TitlePrivate : ReceptionReceiptText.TitleMembership).For(language)),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Info, ReceptionReceiptText.Number.For(language),
                payment.Id > 0 ? payment.Id.ToString(CultureInfo.InvariantCulture) : ReceptionReceiptText.NumberPending.For(language)),
            new(ReceiptRowKind.Info, ReceptionReceiptText.Date.For(language), DateText.DateAndTime(payment.CreatedAt, language)),
            new(ReceiptRowKind.Info, ReceptionReceiptText.ReceivedBy.For(language), payment.CreatedBy),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Item, memberName),
            new(ReceiptRowKind.Info, ReceptionReceiptText.MemberNo.For(language), SyncText.MemberNumberText(memberNoText, language)),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Item, (training ? ReceptionReceiptText.PrivateTraining : ReceptionReceiptText.Membership).Format(language, PlanLengthText.Of(payment, language))),
            new(ReceiptRowKind.Info, ReceptionReceiptText.From.For(language), DateText.ShortDate(payment.StartDate, language)),
            new(ReceiptRowKind.Info, ReceptionReceiptText.To.For(language), DateText.ShortDate(payment.EndDate, language)),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Total, ReceptionReceiptText.Total.For(language),
                total is { } syp ? Money.FormatSyp(syp, language) : Money.Format(payment.PriceCurrency, payment.PricePaid, language)),
            new(ReceiptRowKind.Amount, ReceptionReceiptText.Payment.For(language),
                payment.PaymentMethodId is not null && paymentMethod is { Length: > 0 } method
                    ? method
                    : (payment.Currency == Currency.Syp ? ReceptionReceiptText.CashSyp : ReceptionReceiptText.CashUsd).For(language)),
            new(ReceiptRowKind.Separator),
            new(ReceiptRowKind.Footer, ReceptionReceiptText.Thanks.For(language)),
        };
        return new ReceiptSlip(language, rows);
    }

    /// <summary>The payment in pounds as the receipt prints it (null: a dollar payment without a rate).</summary>
    public static decimal? TotalSyp(SubscriptionDto payment, int roundingStep)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return ReceiptMoney.PaidSyp(payment.PricePaid, payment.PriceCurrency, payment.Currency, payment.PaidAmount, payment.ExchangeRate, roundingStep);
    }

    /// <summary>The payment a receipt is shown for: the one chosen in the list, else the newest.</summary>
    public static SubscriptionDto? Pick(IEnumerable<SubscriptionDto> payments, int? selectedId)
    {
        ArgumentNullException.ThrowIfNull(payments);
        var list = payments.ToList();
        return list.FirstOrDefault(p => p.Id == selectedId) ?? list.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).FirstOrDefault();
    }
}
