namespace Gym.Infrastructure.Services;

/// <summary>
/// The weekly report (H2): the week that contains a day (from <see cref="GymSettings.WeekStartsOn"/>, Saturday by
/// default), the week before for the comparison, both with the profit report's figures, and the differences of the stock
/// counts applied in the week. In today's input currency, older amounts converted like the other reports.
/// </summary>
public sealed class WeeklyReportService(SettingsService settings, FinanceService finance, StockCountService counts, CurrencyService currencies)
{
    public async Task<WeeklyReportDto> GetAsync(DateOnly day, CancellationToken ct = default)
    {
        var current = await settings.GetAsync(ct);
        var (from, to) = StockCountRules.WeekOf(day, current.WeekStartsOn);
        var week = Figures(await finance.ProfitAsync(from, to, ct));
        var previous = Figures(await finance.ProfitAsync(from.AddDays(-7), to.AddDays(-7), ct));
        var money = await currencies.ConverterAsync(current.InputCurrency, ct);
        var differences = await counts.DifferencesAsync(from, to, money, ct);
        return new WeeklyReportDto(current.InputCurrency, current.WeekStartsOn, week, previous, differences);
    }

    private static WeekFiguresDto Figures(ProfitReportDto profit) =>
        new(profit.From, profit.To, profit.Subscriptions, profit.PrivateTraining, profit.Cafeteria, profit.ExpensesByCategory);
}
