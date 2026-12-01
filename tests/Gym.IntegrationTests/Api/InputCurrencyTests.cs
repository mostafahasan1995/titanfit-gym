using System.Net;
using Gym.Client;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// The input currency through the real API on its own database (owner, 2026-12-01): "keep same rate", the switch to
/// Syrian pounds (every price converted at the last rate, open shifts too, history untouched), payments and sales in
/// pounds, reports and the dashboard over a day that spans the switch, and the way back to dollars with a new rate.
/// </summary>
public sealed class InputCurrencyTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    private static readonly DateTimeOffset Day1 = TestTimeProvider.DefaultStart; // 26 Nov, 09:00
    private static readonly DateTimeOffset Day2 = Day1.AddDays(1);

    /// <summary>One story on one database, step by step (the steps build on each other).</summary>
    [Fact]
    public async Task Keep_switch_to_pounds_report_across_the_switch_and_back_to_dollars()
    {
        var state = new Story();
        await DollarsByDefaultAndKeepSameRateAsync(state);
        await PaymentsInDollarsBeforeTheSwitchAsync(state);
        await SwitchToPoundsConvertsEveryPriceAsync(state);
        await PaymentsAndSalesInPoundsAsync(state);
        await TotalsOverTheDayOfTheSwitchAreInPoundsAsync(state);
        await BackToDollarsNeedsARateAsync(state);
    }

    [Fact]
    public async Task The_reminder_reads_the_status_without_a_login_on_the_server_pc()
    {
        var status = await fx.Anonymous().GetRateReminderStatusAsync();

        Assert.Equal(fx.Today, status.Today);
        Assert.True(status.InputCurrency is Currency.Usd or Currency.Syp);
    }

    private async Task DollarsByDefaultAndKeepSameRateAsync(Story story)
    {
        fx.Time.Set(Day1);
        var admin = await fx.AdminAsync();
        var reception = await fx.ReceptionAsync();
        Assert.Equal(Currency.Usd, (await admin.GetSettingsAsync()).InputCurrency);
        Assert.Equal(Currency.Usd, (await reception.GetExchangeRateAsync()).InputCurrency);

        // Nothing to keep yet; reception may not keep.
        var nothing = await Assert.ThrowsAsync<GymApiException>(() => admin.KeepExchangeRateAsync());
        Assert.Equal((HttpStatusCode.BadRequest, "no_exchange_rate"), (nothing.StatusCode, nothing.Code));
        await AssertForbiddenAsync(() => reception.KeepExchangeRateAsync());
        await AssertForbiddenAsync(() => reception.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Syp)));

        await admin.SetExchangeRateAsync(new SetExchangeRateRequest(11_500m));

        // Next day: yesterday's rate is old; "Keep same rate" makes it today's (kept).
        fx.Time.Set(Day2);
        Assert.Equal(ExchangeRateState.Stale, (await reception.GetExchangeRateAsync()).State);
        var kept = await admin.KeepExchangeRateAsync();
        Assert.Equal((fx.Today, 11_500m, true, "Owner"), (kept.Date, kept.SypPerUsd, kept.Kept, kept.EnteredBy));
        var status = await reception.GetExchangeRateAsync();
        Assert.Equal((ExchangeRateState.Today, kept.Id), (status.State, status.Rate!.Id));
        var history = await admin.GetExchangeRatesAsync();
        Assert.Equal(new[] { true, false }, history.Select(r => r.Kept));
        story.RateId = kept.Id;
    }

    private async Task PaymentsInDollarsBeforeTheSwitchAsync(Story story)
    {
        fx.Time.Set(Day2.AddMinutes(10));
        var reception = await fx.ReceptionAsync();
        var (cashier, _) = await fx.StaffAsync(StaffRole.Cashier);
        story.Cashier = cashier;

        // A new member pays 1 month, $20, in dollars (the day's rate is kept with it).
        var member = await reception.NewMemberAsync(planMonths: 1);
        var first = Assert.Single(await reception.GetMemberSubscriptionsAsync(member.Id));
        Assert.Equal((20m, Currency.Usd, Currency.Usd, 20m, (decimal?)11_500m), (first.PricePaid, first.PriceCurrency, first.Currency, first.PaidAmount, first.ExchangeRate));
        story.MemberId = member.Id;

        // A shift with $10 opening cash; 2 × $1.25 paid in pounds.
        var shake = await cashier.NewProductAsync(price: 1.25m, stock: 20);
        story.ProductId = shake.Id;
        story.Shift = await cashier.OpenShiftAsync(new OpenShiftRequest("Cafeteria 1", OpeningCash: 10m));
        Assert.Equal(Currency.Usd, story.Shift.CashCurrency);
        var sale = await cashier.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(shake.Id, 2)], 30_000m, new PaymentRequest(Currency.Syp, story.RateId)));
        Assert.Equal((Currency.Usd, 2.50m, Currency.Syp, 28_750m), (sale.PriceCurrency, sale.Total, sale.Currency, sale.PaidAmount));
        story.DollarSaleId = sale.Id;
    }

    private async Task SwitchToPoundsConvertsEveryPriceAsync(Story story)
    {
        fx.Time.Set(Day2.AddHours(1)); // 10:00
        var admin = await fx.AdminAsync();
        var before = await admin.GetSettingsAsync();

        var result = await admin.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Syp));

        // Every price at the last rate, $1 = 11,500 (rounding step 1).
        Assert.Equal((Currency.Usd, Currency.Syp, 11_500m, 4, 1), (result.Change.FromCurrency, result.Change.ToCurrency, result.Change.SypPerUsd, result.Change.PlansConverted, result.Change.ProductsConverted));
        Assert.Equal((Currency.Syp, before.PrivateTrainingMonthlyFee * 11_500m), (result.Settings.InputCurrency, result.Settings.PrivateTrainingMonthlyFee));
        var plans = await admin.GetPlansAsync(includeInactive: true);
        Assert.All(plans, p => Assert.Equal(Currency.Syp, p.PriceCurrency));
        Assert.Equal(new[] { 230_000m, 632_500m, 1_150_000m, 2_070_000m }, plans.OrderBy(p => p.Months).Select(p => p.Price));
        var shake = await admin.GetProductAsync(story.ProductId);
        Assert.Equal((14_375m, Currency.Syp), (shake.Price, shake.PriceCurrency));
        var status = await story.Cashier!.GetExchangeRateAsync();
        Assert.Equal(Currency.Syp, status.InputCurrency);

        // The open shift now counts in pounds; the sale already made keeps its dollars.
        var shift = (await story.Cashier.GetCurrentShiftAsync())!;
        Assert.Equal((115_000m, Currency.Syp), (shift.OpeningCash, shift.CashCurrency));
        var oldSale = await admin.GetSaleAsync(story.DollarSaleId);
        Assert.Equal((Currency.Usd, 2.50m, 1.25m), (oldSale.PriceCurrency, oldSale.Total, oldSale.Lines[0].UnitPrice));
        Assert.Equal((Currency.Usd, 20m), (await admin.GetMemberSubscriptionsAsync(story.MemberId)).Select(s => (s.PriceCurrency, s.PricePaid)).Single());

        // The same currency again, or settings saved for dollars meanwhile, are refused.
        var again = await Assert.ThrowsAsync<GymApiException>(() => admin.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Syp)));
        Assert.Equal("currency_unchanged", again.Code);
        var stale = await Assert.ThrowsAsync<GymApiException>(() => admin.UpdateSettingsAsync(before));
        Assert.Equal((HttpStatusCode.Conflict, "currency_changed"), (stale.StatusCode, stale.Code));
        var saved = await admin.UpdateSettingsAsync(result.Settings with { PrivateTrainingMonthlyFee = 300_000.4m });
        Assert.Equal(300_000m, saved.PrivateTrainingMonthlyFee); // whole pounds

        // New prices are typed in pounds.
        var plan = await admin.CreatePlanAsync(new SavePlanRequest(2, 450_000m));
        Assert.Equal((450_000m, Currency.Syp), (plan.Price, plan.PriceCurrency));
        await admin.UpdatePlanAsync(plan.Id, new SavePlanRequest(2, 450_000m, IsActive: false));
    }

    private async Task PaymentsAndSalesInPoundsAsync(Story story)
    {
        fx.Time.Set(Day2.AddHours(1).AddMinutes(30)); // 10:30
        var reception = await fx.ReceptionAsync();
        var plan = await reception.PlanIdAsync(1);

        // In pounds whatever the station asks for: no rate.
        var renewed = await reception.RenewMemberAsync(story.MemberId, plan, new PaymentRequest(Currency.Usd, story.RateId));
        Assert.Equal((230_000m, Currency.Syp, Currency.Syp, 230_000m, (decimal?)null),
            (renewed.PricePaid, renewed.PriceCurrency, renewed.Currency, renewed.PaidAmount, renewed.ExchangeRate));

        var sale = await story.Cashier!.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(story.ProductId, 1)], 20_000m));
        Assert.Equal((Currency.Syp, 14_375m, Currency.Syp, 14_375m, (decimal?)null), (sale.PriceCurrency, sale.Total, sale.Currency, sale.PaidAmount, sale.ExchangeRate));
        Assert.Equal(5_625m, sale.Change);
        Assert.Equal(story.Shift!.Id, sale.ShiftId);
        var tooLow = await Assert.ThrowsAsync<GymApiException>(() =>
            story.Cashier.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(story.ProductId, 1)], 14_000m)));
        Assert.Equal("cash_received_too_low", tooLow.Code);
    }

    private async Task TotalsOverTheDayOfTheSwitchAreInPoundsAsync(Story story)
    {
        var admin = await fx.AdminAsync();
        var day = DateOnly.FromDateTime(Day2.UtcDateTime);

        // Subscriptions: $20 taken in dollars before the switch (× its rate 11,500) + 230,000 pounds after.
        var subscriptions = await admin.GetSubscriptionReportAsync(day, day);
        Assert.Equal((Currency.Syp, 2, 460_000m), (subscriptions.Currency, subscriptions.Count, subscriptions.Total));
        Assert.Equal(new CurrencyTotals(20m, 230_000m, 230_000m, 230_000m, 1, 1), subscriptions.Paid);

        // Sales: 28,750 pounds taken for the dollar sale + 14,375 pounds after the switch.
        var sales = await admin.GetSalesReportAsync(day, day);
        Assert.Equal((Currency.Syp, 2, 43_125m), (sales.Currency, sales.SaleCount, sales.Total));
        Assert.Equal(new CurrencyTotals(0m, 43_125m, 0m, 43_125m, 0, 2), sales.Paid);
        Assert.Equal((3, 43_125m), (sales.ByProduct.Single().Quantity, sales.ByProduct.Single().Total));

        // The open shift: its opening cash in pounds plus both sales.
        var summary = await story.Cashier!.GetShiftSummaryAsync(story.Shift!.Id);
        Assert.Equal((Currency.Syp, 2, 43_125m, 158_125m), (summary.Shift.CashCurrency, summary.SaleCount, summary.SalesTotal, summary.ExpectedCash));

        var dashboard = await admin.GetDashboardAsync();
        Assert.Equal((Currency.Syp, 460_000m, 43_125m, 503_125m), (dashboard.Currency, dashboard.RevenueSubscriptions, dashboard.RevenueCafeteria, dashboard.RevenueTotal));

        var close = await story.Cashier.CloseShiftAsync(story.Shift.Id, new CloseShiftRequest(158_000m));
        Assert.Equal((Currency.Syp, -125m), (close.Shift.CashCurrency, close.CashDifference));
    }

    private async Task BackToDollarsNeedsARateAsync(Story story)
    {
        fx.Time.Set(Day2.AddHours(2)); // 11:00
        var admin = await fx.AdminAsync();

        var noRate = await Assert.ThrowsAsync<GymApiException>(() => admin.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Usd)));
        Assert.Equal("exchange_rate_required", noRate.Code);

        var result = await admin.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Usd, 12_000m));
        Assert.Equal((Currency.Usd, 12_000m, 25m), (result.Settings.InputCurrency, result.Change.SypPerUsd, result.Settings.PrivateTrainingMonthlyFee));
        Assert.Equal(19.17m, (await admin.GetPlansAsync()).Single(p => p.Months == 1).Price); // 230,000 ÷ 12,000
        Assert.Equal(1.20m, (await admin.GetProductAsync(story.ProductId)).Price); // 14,375 ÷ 12,000
        var status = await admin.GetExchangeRateAsync();
        Assert.Equal((Currency.Usd, ExchangeRateState.Today, 12_000m, false), (status.InputCurrency, status.State, status.Rate!.SypPerUsd, status.Rate.Kept));

        // The closed shift stays in pounds; the report of the day is in dollars again: the pound payment at the rate of
        // the switch that ended the pound period (12,000).
        Assert.Equal(Currency.Syp, (await admin.GetShiftSummaryAsync(story.Shift!.Id)).Shift.CashCurrency);
        var day = DateOnly.FromDateTime(Day2.UtcDateTime);
        var report = await admin.GetSubscriptionReportAsync(day, day);
        Assert.Equal((Currency.Usd, 39.17m), (report.Currency, report.Total));
        Assert.Equal(new CurrencyTotals(20m, 230_000m, 20m, 19.17m, 1, 1), report.Paid);

        var changes = await admin.GetCurrencyChangesAsync();
        Assert.Equal(new[] { (Currency.Syp, Currency.Usd, 12_000m), (Currency.Usd, Currency.Syp, 11_500m) }, changes.Select(c => (c.FromCurrency, c.ToCurrency, c.SypPerUsd)));
        Assert.All(changes, c => Assert.Equal("Owner", c.ChangedBy));
    }

    private static async Task AssertForbiddenAsync(Func<Task> call) =>
        Assert.Equal(HttpStatusCode.Forbidden, (await Assert.ThrowsAsync<GymApiException>(call)).StatusCode);

    private sealed class Story
    {
        public int RateId { get; set; }

        public Guid MemberId { get; set; }

        public GymApiClient? Cashier { get; set; }

        public int ProductId { get; set; }

        public ShiftDto? Shift { get; set; }

        public long DollarSaleId { get; set; }
    }
}
