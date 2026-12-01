using Gym.Domain;
using static Gym.Tests.Domain.Dates;

namespace Gym.Tests.Domain;

/// <summary>
/// The input currency (owner, 2026-12-01): prices in Syrian pounds or US dollars, the conversion when it changes, "keep
/// same rate", and the totals over a period that spans a change.
/// </summary>
public sealed class InputCurrencyTests
{
    private static readonly DateTime Noon = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("20", "11500", 1, "230000")] // dollars to pounds: × the rate
    [InlineData("0.25", "11500", 1, "2875")]
    [InlineData("1.25", "11480", 500, "14500")] // 14,350 → nearest 500
    [InlineData("0.33", "11500", 1000, "4000")] // 3,795 → nearest 1,000
    public void Dollars_become_pounds_times_the_rate_rounded_to_the_step(string usd, string rate, int step, string syp)
    {
        Assert.Equal(Dec(syp), CurrencyRules.ConvertPrice(Dec(usd), Currency.Usd, Currency.Syp, Dec(rate), step));
    }

    [Theory]
    [InlineData("230000", "11500", "20")] // pounds to dollars: ÷ the rate, cents
    [InlineData("230000", "12000", "19.17")] // 19.1666…
    [InlineData("14375", "12000", "1.2")] // 1.1979…
    [InlineData("1", "11500", "0")]
    public void Pounds_become_dollars_divided_by_the_rate_rounded_to_cents(string syp, string rate, string usd)
    {
        Assert.Equal(Dec(usd), CurrencyRules.ConvertPrice(Dec(syp), Currency.Syp, Currency.Usd, Dec(rate), roundingStep: 500));
    }

    [Fact]
    public void The_same_currency_keeps_the_price_and_a_missing_rate_is_refused()
    {
        Assert.Equal(20.5m, CurrencyRules.ConvertPrice(20.5m, Currency.Usd, Currency.Usd, 0m));
        Assert.Equal("exchange_rate_required", Assert.Throws<DomainException>(() => CurrencyRules.ConvertPrice(20m, Currency.Usd, Currency.Syp, 0m)).Code);
        Assert.Equal("validation", Assert.Throws<DomainException>(() => CurrencyRules.ConvertPrice(CurrencyRules.MaxUsd, Currency.Usd, Currency.Syp, 1_000_000m)).Code);
    }

    [Fact]
    public void Amounts_in_pounds_are_whole_and_dollars_keep_cents()
    {
        Assert.Equal(230_001m, CurrencyRules.CheckAmount(230_000.5m, Currency.Syp, "Price"));
        Assert.Equal(12.35m, CurrencyRules.CheckAmount(12.345m, Currency.Usd, "Price"));
        Assert.Equal("validation", Assert.Throws<DomainException>(() => CurrencyRules.CheckAmount(-1m, Currency.Syp, "Price")).Code);
        Assert.Equal("validation", Assert.Throws<DomainException>(() => CurrencyRules.CheckAmount(CurrencyRules.MaxSyp + 1, Currency.Syp, "Price")).Code);
        Assert.Equal(CurrencyRules.MaxSyp, CurrencyRules.CheckAmount(CurrencyRules.MaxSyp, Currency.Syp, "Price"));
    }

    [Fact]
    public void A_price_in_pounds_is_paid_in_pounds_as_it_is_without_a_rate()
    {
        // Whatever the station asks for, a price in pounds is taken in pounds (no exchange rate in this mode).
        Assert.Equal(new PaymentAmount(Currency.Syp, 230_000m, null, Currency.Syp), CurrencyRules.Due(230_000m, Currency.Usd, 11_500m, 500, Currency.Syp));
        Assert.Equal(new PaymentAmount(Currency.Syp, 230_000m, null, Currency.Syp), CurrencyRules.Due(230_000m, Currency.Syp, null, 1, Currency.Syp));

        // A price in dollars works as before.
        Assert.Equal(new PaymentAmount(Currency.Syp, 230_000m, 11_500m), CurrencyRules.Due(20m, Currency.Syp, 11_500m, 1, Currency.Usd));
    }

    [Fact]
    public void Switching_the_settings_converts_the_private_training_fee()
    {
        var settings = new GymSettings { PrivateTrainingMonthlyFee = 25m, SypRoundingStep = 500 };

        settings.ChangeInputCurrency(Currency.Syp, 11_480m, Noon);
        Assert.Equal((Currency.Syp, 287_000m, Noon), (settings.InputCurrency, settings.PrivateTrainingMonthlyFee, settings.UpdatedAt)); // 287,000

        // In pounds a fee typed later is whole pounds.
        settings.Update(3, 300_000.4m, Noon, 500);
        Assert.Equal(300_000m, settings.PrivateTrainingMonthlyFee);

        Assert.Equal("currency_unchanged", Assert.Throws<DomainException>(() => settings.ChangeInputCurrency(Currency.Syp, 11_480m, Noon)).Code);
        settings.ChangeInputCurrency(Currency.Usd, 12_000m, Noon);
        Assert.Equal((Currency.Usd, 25m), (settings.InputCurrency, settings.PrivateTrainingMonthlyFee));
    }

    [Fact]
    public void Keep_same_rate_copies_the_last_rate_for_today_and_marks_it()
    {
        var last = ExchangeRate.Create(11_500m, D("2026-11-30"), 1, Noon.AddDays(-1));

        var kept = ExchangeRate.Keep(last, D("2026-12-01"), 4, Noon);

        Assert.Equal((11_500m, D("2026-12-01"), 4, Noon, true), (kept.SypPerUsd, kept.Date, kept.EnteredById, kept.EnteredAt, kept.Kept));
        Assert.False(last.Kept);
        Assert.Equal("no_exchange_rate", Assert.Throws<DomainException>(() => ExchangeRate.Keep(null, D("2026-12-01"), 4, Noon)).Code);
    }

    [Fact]
    public void A_sale_takes_the_currency_of_its_products_and_refuses_a_mix()
    {
        var sale = new Sale();
        sale.AddLine(new Product { Id = 1, Price = 14_375m, PriceCurrency = Currency.Syp }, 2);
        sale.SetPayment(CurrencyRules.Due(sale.Total, Currency.Usd, 11_500m, 1, sale.PriceCurrency), 30_000m);

        Assert.Equal((Currency.Syp, 28_750m, Currency.Syp, 28_750m, (decimal?)null), (sale.PriceCurrency, sale.Total, sale.Currency, sale.PaidAmount, sale.ExchangeRate));
        Assert.Equal(1_250m, sale.Change);
        Assert.Equal("prices_changed", Assert.Throws<ConflictException>(() => sale.AddLine(new Product { Id = 2, Price = 1m, PriceCurrency = Currency.Usd }, 1)).Code);
        Assert.Equal("prices_changed", Assert.Throws<ConflictException>(() => sale.SetPayment(new PaymentAmount(Currency.Usd, 2.5m, null), null)).Code);
    }

    [Fact]
    public void A_subscription_keeps_the_currency_of_its_price()
    {
        var due = CurrencyRules.Due(230_000m, Currency.Syp, null, 1, Currency.Syp);
        var subscription = Subscription.Start(Guid.NewGuid(), SubscriptionKind.Membership, 1, 230_000m, null, D("2026-12-01"), 7, Noon, 1, due);

        Assert.Equal((230_000m, Currency.Syp, Currency.Syp, 230_000m, (decimal?)null),
            (subscription.PricePaid, subscription.PriceCurrency, subscription.Currency, subscription.PaidAmount, subscription.ExchangeRate));
    }

    [Fact]
    public void An_open_shift_converts_its_opening_cash_and_a_closed_one_keeps_it()
    {
        var open = new Shift { OpeningCash = 10m, CashCurrency = Currency.Usd };
        var closed = new Shift { OpeningCash = 10m, CashCurrency = Currency.Usd, ClosedAt = Noon };

        open.ConvertCash(Currency.Syp, 11_500m, 1);
        closed.ConvertCash(Currency.Syp, 11_500m, 1);

        Assert.Equal((115_000m, Currency.Syp), (open.OpeningCash, open.CashCurrency));
        Assert.Equal((10m, Currency.Usd), (closed.OpeningCash, closed.CashCurrency));
    }

    [Fact]
    public void Totals_in_pounds_take_the_pounds_paid_or_the_dollars_at_their_own_rate()
    {
        var money = new MoneyConverter(Currency.Syp, [(Noon, 11_500m)]);
        var before = Noon.AddHours(-2);

        // Same currency: as recorded.
        Assert.Equal(230_000m, money.Payment(Currency.Syp, 230_000m, Currency.Syp, 230_000m, null, Noon.AddHours(1)));

        // A dollar price paid in pounds: the pounds really taken (rounded with the step of that day).
        Assert.Equal(229_500m, money.Payment(Currency.Usd, 20m, Currency.Syp, 229_500m, 11_480m, before));

        // A dollar price paid in dollars: at the day's rate stored with it, else at the rate of the switch after it.
        Assert.Equal(229_600m, money.Payment(Currency.Usd, 20m, Currency.Usd, 20m, 11_480m, before));
        Assert.Equal(230_000m, money.Payment(Currency.Usd, 20m, Currency.Usd, 20m, null, before));
        Assert.Equal(28_750m, money.Amount(Currency.Usd, 2.50m, 11_500m, before));
    }

    [Fact]
    public void Totals_in_dollars_use_the_rate_of_the_switch_that_ended_the_pound_period()
    {
        // Dollars until 1 Dec 12:00, pounds until 3 Dec 12:00 (back at 12,000), dollars again.
        var toSyp = Noon;
        var toUsd = Noon.AddDays(2);
        var money = new MoneyConverter(Currency.Usd, [(toUsd, 12_000m), (toSyp, 11_500m)], fallbackRate: 12_500m);

        Assert.Equal(19.17m, money.Payment(Currency.Syp, 230_000m, Currency.Syp, 230_000m, null, toSyp.AddDays(1)));
        Assert.Equal(20m, money.Payment(Currency.Usd, 20m, Currency.Syp, 230_000m, 11_500m, toSyp.AddHours(-1)));
        Assert.Equal(12_000m, money.RateAfter(toSyp.AddHours(1)));
        Assert.Equal(11_500m, money.RateAfter(toSyp.AddHours(-1)));
        Assert.Null(money.RateAfter(toUsd.AddHours(1)));

        // A pound amount after the last switch has no switch after it: the newest rate.
        Assert.Equal(18.40m, money.Amount(Currency.Syp, 230_000m, null, toUsd.AddHours(1)));
        Assert.Equal(0m, new MoneyConverter(Currency.Usd).Amount(Currency.Syp, 230_000m, null, Noon));
    }

    private static decimal Dec(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
