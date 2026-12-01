using Gym.Admin;
using Gym.Admin.Logic;
using Gym.Cafeteria.Receipts;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception.Logic;
using Gym.UI;

namespace Gym.Tests.Foundation;

/// <summary>
/// The stations with prices in Syrian pounds (owner, 2026-12-01): no rate, no dollars, every payment in pounds; the
/// sample data switches like the server (so the smoke screenshots show it); reports, receipts and forms in pounds.
/// </summary>
public sealed class SypModeTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    [Fact]
    public void The_station_state_follows_the_input_currency()
    {
        var rates = new ExchangeRates();
        rates.Set(Status(Currency.Syp));

        Assert.True(rates.IsSypMode);
        Assert.True(rates.CanTakeSyp);
        Assert.Null(rates.ToSyp(230_000m)); // nothing to convert: the price is pounds already
        Assert.Equal(new PaymentAmount(Currency.Syp, 230_000m, null, Currency.Syp), rates.Due(230_000m, Currency.Usd));
        Assert.Equal(new PaymentRequest(Currency.Syp, null), rates.Payment(Currency.Usd));
        Assert.Equal("230,000 SYP", rates.Format(230_000m, AppLanguage.English));
        Assert.Equal("230,000 SYP", rates.FormatWithSyp(230_000m, AppLanguage.English));
        Assert.Equal(230_000m, rates.Parse("230,000"));
        Assert.Null(rates.Parse("12.5"));

        rates.Set(Status(Currency.Usd));
        Assert.False(rates.IsSypMode);
        Assert.Equal("$20.00 · 230,000 SYP", rates.FormatWithSyp(20m, AppLanguage.English));
        Assert.Equal(new PaymentRequest(Currency.Syp, 7), rates.Payment(Currency.Syp));
    }

    [Fact]
    public void Reception_asks_for_the_prices_in_pounds_and_shows_no_dollar_line()
    {
        var due = PaymentDue.For([230_000m, 287_500m], Currency.Usd, 11_500m, 500, Currency.Syp);

        Assert.Equal(new PaymentAmount(Currency.Syp, 517_500m, null, Currency.Syp), due);
        Assert.Equal("", PaymentDue.OtherLine(517_500m, due, 500, AppLanguage.English));
        Assert.Equal("", PaymentDue.PaidLine(Currency.Syp, 230_000m, AppLanguage.English, Currency.Syp));
        Assert.Equal("230,000 SYP", PaymentDue.PaidLine(Currency.Syp, 230_000m, AppLanguage.English, Currency.Usd));
    }

    [Fact]
    public void Admin_forms_read_whole_pounds_in_pounds()
    {
        Assert.Equal(((decimal?)230_000m, (LocalText?)null), FormChecks.Amount("230,000", Currency.Syp));
        Assert.Equal(AdminText.AmountInvalidSyp, FormChecks.Amount("12.50", Currency.Syp).Error);
        Assert.Equal(((decimal?)12.5m, (LocalText?)null), FormChecks.Amount("12.50", Currency.Usd));
        Assert.True(SettingsForm.Validate("3", "287,500", "1", Currency.Syp).IsValid);
        Assert.False(SettingsForm.Validate("3", "25.50", "1", Currency.Syp).IsValid);
        Assert.Equal(AdminText.PriceSyp, AdminText.PriceLabel(Currency.Syp));
    }

    [Fact]
    public async Task The_sample_switches_like_the_server_and_keeps_the_history()
    {
        var api = new SampleGymApi(Today);
        await api.LoginAsync("admin", SampleGymApi.SamplePassword);
        var settingsChanged = 0;
        api.Live.SettingsChanged += _ => settingsChanged++;
        var pastSales = await api.GetSalesAsync(Today, Today);
        var plansBefore = await api.GetPlansAsync(includeInactive: true);

        var result = await api.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Syp));

        Assert.Equal((Currency.Usd, Currency.Syp, SampleGymApi.SampleRate), (result.Change.FromCurrency, result.Change.ToCurrency, result.Change.SypPerUsd));
        Assert.Equal(1, settingsChanged);
        var plans = await api.GetPlansAsync(includeInactive: true);
        Assert.Equal(plansBefore.Select(p => p.Price * SampleGymApi.SampleRate), plans.Select(p => p.Price));
        Assert.All(plans, p => Assert.Equal(Currency.Syp, p.PriceCurrency));
        Assert.All(await api.GetProductsAsync(includeInactive: true), p => Assert.Equal(Currency.Syp, p.PriceCurrency));
        Assert.Equal((Currency.Syp, 25m * SampleGymApi.SampleRate), ((await api.GetSettingsAsync()).InputCurrency, (await api.GetSettingsAsync()).PrivateTrainingMonthlyFee));
        Assert.Equal(Currency.Syp, (await api.GetExchangeRateAsync()).InputCurrency);
        Assert.Equal(pastSales.Select(s => (s.PriceCurrency, s.Total)), (await api.GetSalesAsync(Today, Today)).Select(s => (s.PriceCurrency, s.Total)));

        // Reports over today: the dollar sales of the morning count in pounds too, in pounds.
        var report = await api.GetSalesReportAsync(Today, Today);
        Assert.Equal(Currency.Syp, report.Currency);
        Assert.True(report.Total > pastSales.Sum(s => s.Total) * 1_000m);
        Assert.Equal("currency_unchanged", (await Assert.ThrowsAsync<Gym.Client.GymApiException>(() => api.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Syp)))).Code);

        // Back to dollars needs a rate.
        Assert.Equal("exchange_rate_required", (await Assert.ThrowsAsync<Gym.Client.GymApiException>(() => api.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Usd)))).Code);
        await api.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Usd, SampleGymApi.SampleRate));
        Assert.Equal(plansBefore.Select(p => p.Price), (await api.GetPlansAsync(includeInactive: true)).Select(p => p.Price));
        Assert.Equal(2, (await api.GetCurrencyChangesAsync()).Count);
    }

    [Fact]
    public async Task The_sample_keeps_the_same_rate_for_today()
    {
        var api = new SampleGymApi(Today);
        api.SimulateExchangeRate(ExchangeRateState.Stale);
        var before = (await api.GetExchangeRateAsync()).Rate!;

        var kept = await api.KeepExchangeRateAsync();

        Assert.Equal((Today, before.SypPerUsd, true), (kept.Date, kept.SypPerUsd, kept.Kept));
        Assert.Equal(ExchangeRateState.Today, (await api.GetRateReminderStatusAsync()).State);
    }

    [Fact]
    public void A_report_in_pounds_has_no_currency_table_unless_dollars_were_taken()
    {
        var day = new DateOnly(2026, 12, 1);
        var onlyPounds = new SalesReportDto(day, day, 2, 43_125m, [new DayAmount(day, 2, 43_125m)], [], [], new CurrencyTotals(0m, 43_125m, 0m, 43_125m, 0, 2), Currency.Syp);
        var both = onlyPounds with { Paid = new CurrencyTotals(2.5m, 14_375m, 28_750m, 14_375m, 1, 1) };

        var document = ReportTables.Sales(onlyPounds, AppLanguage.English);
        Assert.Equal("43,125 SYP", document.Totals[1].Display);
        Assert.Equal("43125", document.Totals[1].Raw);
        Assert.Equal(3, document.Tables.Count);
        Assert.Equal(4, document.Totals.Count);

        var mixed = ReportTables.Sales(both, AppLanguage.English);
        Assert.Equal(4, mixed.Tables.Count);
        Assert.Equal("$2.50", mixed.Totals[4].Display); // the dollars taken before the switch
        Assert.Equal(new[] { "US dollars", "1", "$2.50", "28,750 SYP" }, mixed.Tables[3].Rows[0].Select(c => c.Display));
        Assert.Equal("Value in SYP", mixed.Tables[3].Columns[3].Header);
    }

    [Fact]
    public void A_receipt_in_pounds_shows_pounds_only()
    {
        ReceiptLineDto[] lines = [new(1, "Water", "مياه", 2, 2_875m, 5_750m)];
        var receipt = new ReceiptDto(9, 2001, DateTime.UtcNow, "Cafeteria 1", 4, "Ahmad", 7, lines, 5_750m, 10_000m, 4_250m, Currency.Syp, 5_750m, null, Currency.Syp);

        var text = ReceiptLayout.ForSale(receipt, AppLanguage.English).ToPlainText();

        Assert.Contains("2 × 2,875: 5,750 SYP", text, StringComparison.Ordinal);
        Assert.Contains("Total: 5,750 SYP", text, StringComparison.Ordinal);
        Assert.Contains("Change: 4,250 SYP", text, StringComparison.Ordinal);
        Assert.DoesNotContain("$", text, StringComparison.Ordinal);
    }

    private static ExchangeRateStatusDto Status(Currency currency) =>
        new(Today, new ExchangeRateDto(7, Today, 11_500m, 1, "Admin", DateTime.UtcNow), ExchangeRateState.Today, 1, currency);
}
