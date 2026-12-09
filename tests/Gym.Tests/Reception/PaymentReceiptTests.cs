using Gym.Contracts;
using Gym.Domain;
using Gym.Reception;
using Gym.Reception.Logic;
using Gym.UI;
using static Gym.Tests.Domain.Dates;

namespace Gym.Tests.Reception;

/// <summary>
/// v0.8 (owner, 2026-12-09): the printed receipt of a membership or private training payment is in Syrian pounds only, at
/// the rate stored with the payment and the SYP rounding step; the plan's length in days.
/// </summary>
public sealed class PaymentReceiptTests
{
    private static readonly DateTime PaidAt = new(2026, 12, 9, 10, 30, 0, DateTimeKind.Utc);

    /// <summary>A 30-day plan of $20 paid in dollars on a day of 11,500.</summary>
    private static SubscriptionDto Payment() => new(
        412, Guid.NewGuid(), SubscriptionKind.Membership, 1, 0, D("2026-12-09"), D("2027-01-07"), 20m, 2, "سارة منصور", PaidAt,
        Currency.Usd, 20m, 11_500m, Currency.Usd, null, 30);

    [Fact]
    public void A_membership_paid_in_dollars_prints_in_pounds_with_its_days()
    {
        var slip = PaymentReceipt.For(Payment(), "Lina Haddad", "#00412", AppLanguage.English, 1);
        var text = slip.ToPlainText();

        Assert.Equal(new ReceiptRow(ReceiptRowKind.Brand, "TITANFIT"), slip.Rows[0]);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Title, "Membership receipt"), slip.Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Info, "Payment no.", "412"), slip.Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Info, "Received by", "سارة منصور"), slip.Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Item, "Lina Haddad"), slip.Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Info, "Member no.", "#00412"), slip.Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Item, "Membership · 30 days"), slip.Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Info, "From", DateText.ShortDate(D("2026-12-09"), AppLanguage.English)), slip.Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Info, "To (inclusive)", DateText.ShortDate(D("2027-01-07"), AppLanguage.English)), slip.Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Total, "Total", "230,000 SYP"), slip.Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Amount, "Payment", "Cash, US dollars"), slip.Rows);
        Assert.DoesNotContain("$", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_payment_in_pounds_prints_the_pounds_taken()
    {
        var syp = Payment() with { Currency = Currency.Syp, PaidAmount = 230_000m };

        // The pounds taken, also when the rounding step changed since.
        Assert.Equal(230_000m, PaymentReceipt.TotalSyp(syp, 5_000));
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Amount, "Payment", "Cash, Syrian pounds"), PaymentReceipt.For(syp, "Lina", "#00412", AppLanguage.English, 1).Rows);
    }

    [Fact]
    public void Dollars_are_converted_at_the_payment_s_own_rate_and_rounded_to_the_step()
    {
        // $55 at 11,575 = 636,625: step 1 keeps it, step 500 gives 636,500, a reprint on another day keeps the stored rate.
        var payment = Payment() with { PricePaid = 55m, PaidAmount = 55m, ExchangeRate = 11_575m, Days = 90 };

        Assert.Equal(636_625m, PaymentReceipt.TotalSyp(payment, 1));
        Assert.Equal(636_500m, PaymentReceipt.TotalSyp(payment, 500));
        Assert.Equal(660_000m, PaymentReceipt.TotalSyp(payment with { ExchangeRate = 12_000m }, 1));
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Total, "Total", "636,500 SYP"), PaymentReceipt.For(payment, "Lina", "#00412", AppLanguage.English, 500).Rows);
    }

    [Fact]
    public void Without_a_rate_and_with_prices_in_pounds()
    {
        var noRate = Payment() with { ExchangeRate = null };
        var inPounds = Payment() with { PricePaid = 230_000m, PriceCurrency = Currency.Syp, Currency = Currency.Syp, PaidAmount = 230_000m, ExchangeRate = null };

        Assert.Null(PaymentReceipt.TotalSyp(noRate, 1));
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Total, "Total", "$20.00"), PaymentReceipt.For(noRate, "Lina", "#00412", AppLanguage.English, 1).Rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Total, "Total", "230,000 SYP"), PaymentReceipt.For(inPounds, "Lina", "#00412", AppLanguage.English, 1).Rows);
    }

    [Fact]
    public void The_Arabic_receipt_counts_the_days_and_the_private_training_months()
    {
        var membership = PaymentReceipt.For(Payment() with { Days = 1, EndDate = D("2026-12-09") }, "لينا حداد", "#00412", AppLanguage.Arabic, 1).ToPlainText();
        var service = Payment() with { Kind = SubscriptionKind.PrivateTraining, PlanId = null, Months = 3, Days = 0, PricePaid = 75m, PaidAmount = 75m };
        var training = PaymentReceipt.For(service, "لينا حداد", "#00412", AppLanguage.Arabic, 1).ToPlainText();

        Assert.Contains("إيصال اشتراك", membership, StringComparison.Ordinal);
        Assert.Contains("اشتراك · يوم واحد", membership, StringComparison.Ordinal);
        Assert.Contains("المجموع: 230,000 ل.س", membership, StringComparison.Ordinal);
        Assert.Contains("الدفع: نقدًا بالدولار", membership, StringComparison.Ordinal);
        Assert.Contains("إيصال تدريب خاص", training, StringComparison.Ordinal);
        Assert.Contains("تدريب خاص · 3 أشهر", training, StringComparison.Ordinal);
        Assert.Contains("المجموع: 862,500 ل.س", training, StringComparison.Ordinal);
        Assert.DoesNotContain(membership, c => c is >= '٠' and <= '٩');
    }

    [Fact]
    public void An_offline_payment_prints_without_its_numbers_and_a_method_by_name()
    {
        var offline = Payment() with { Id = -3, PaymentMethodId = 2 };
        var rows = PaymentReceipt.For(offline, "Lina", "#-3", AppLanguage.English, 1, "Card").Rows;

        Assert.Contains(new ReceiptRow(ReceiptRowKind.Info, "Payment no.", "Saved on this PC (offline)"), rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Info, "Member no.", "No. pending"), rows);
        Assert.Contains(new ReceiptRow(ReceiptRowKind.Amount, "Payment", "Card"), rows);
    }

    [Fact]
    public void The_receipt_is_for_the_chosen_payment_or_the_newest()
    {
        var older = Payment() with { Id = 1, CreatedAt = PaidAt.AddDays(-40) };
        var newest = Payment() with { Id = 2 };

        Assert.Equal(2, PaymentReceipt.Pick([older, newest], null)!.Id);
        Assert.Equal(1, PaymentReceipt.Pick([older, newest], 1)!.Id);
        Assert.Equal(2, PaymentReceipt.Pick([older, newest], 99)!.Id);
        Assert.Null(PaymentReceipt.Pick([], null));
    }

    [Fact]
    public void Every_receipt_string_has_English_and_Arabic()
    {
        Assert.Empty(LocalTextAudit.FindProblems(typeof(ReceptionReceiptText).Assembly));
        Assert.Empty(LocalTextAudit.FindProblems(typeof(PlanLengthText).Assembly));
    }
}
