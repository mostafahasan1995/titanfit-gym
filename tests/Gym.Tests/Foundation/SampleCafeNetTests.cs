using System.Net;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Tests.Foundation;

/// <summary>
/// H2 items 5 and 7 on the sample (what the screens of stage 2 are built on): the week rule, the weekly report against the
/// week before with this week's count differences, the stock counts (two applied, one open) and their rules, and a shift
/// closed offline.
/// </summary>
public sealed class SampleCafeNetTests
{
    private readonly SampleGymApi api = new();

    [Theory]
    [InlineData("2026-12-05", DayOfWeek.Saturday, "2026-12-05", "2026-12-11")] // a Saturday starts its own week
    [InlineData("2026-12-11", DayOfWeek.Saturday, "2026-12-05", "2026-12-11")] // a Friday ends it
    [InlineData("2026-12-09", DayOfWeek.Monday, "2026-12-07", "2026-12-13")]
    [InlineData("2026-12-07", DayOfWeek.Sunday, "2026-12-06", "2026-12-12")]
    public void A_week_is_seven_days_from_the_set_first_day(string day, DayOfWeek start, string from, string to) =>
        Assert.Equal((DateOnly.Parse(from), DateOnly.Parse(to)), StockCountRules.WeekOf(DateOnly.Parse(day), start));

    [Fact]
    public async Task The_weekly_report_compares_with_the_week_before_and_lists_this_weeks_count_differences()
    {
        var report = await api.GetWeeklyReportAsync(api.Today);
        var (from, to) = StockCountRules.WeekOf(api.Today, DayOfWeek.Saturday);

        Assert.Equal(DayOfWeek.Saturday, report.WeekStartsOn);
        Assert.Equal((from, to), (report.Week.From, report.Week.To));
        Assert.Equal((from.AddDays(-7), to.AddDays(-7)), (report.PreviousWeek.From, report.PreviousWeek.To));
        Assert.True(report.Week.Cafeteria > 0 || report.PreviousWeek.Cafeteria > 0, "the sample sells every day");
        Assert.Equal(report.Week.Revenue - report.PreviousWeek.Revenue, report.RevenueChange);
        Assert.Equal(report.Week.Revenue - report.Week.Expenses, report.Week.Profit);

        // The same figures as the profit report of that week.
        var profit = await api.GetProfitReportAsync(from, to);
        Assert.Equal((profit.Revenue, profit.Expenses), (report.Week.Revenue, report.Week.Expenses));

        // Yesterday's applied count is in this week (or the week before when today starts a week).
        var all = (await api.GetWeeklyReportAsync(api.Today)).CountDifferences.Concat((await api.GetWeeklyReportAsync(api.Today.AddDays(-7))).CountDifferences).ToList();
        Assert.Contains(all, d => d.Difference != 0);
        Assert.All(all, d => Assert.Equal(d.Value != 0, d.Difference != 0));
    }

    [Fact]
    public async Task Stock_counts_have_a_history_and_an_open_one_whose_differences_are_applied_as_count_adjustments()
    {
        var counts = await api.GetStockCountsAsync();
        Assert.Equal(2, counts.Count(c => c.Status == StockCountStatus.Applied));
        var openSummary = Assert.Single(counts, c => c.Status == StockCountStatus.Open);
        Assert.Contains(counts, c => c.Status == StockCountStatus.Applied && c.DifferentLines > 0 && c.DifferenceValue != 0);

        await api.LoginAsync(SampleGymApi.UsernameFor(StaffRole.Cashier), SampleGymApi.SamplePassword);
        var open = await api.GetStockCountAsync(openSummary.Id);
        var line = open.Lines.First(l => l.CountedQuantity is null);
        var counted = await api.SetCountedQuantityAsync(open.Id, line.ProductId, new SetCountedQuantityRequest(line.SystemQuantity + 3));
        var after = counted.Lines.Single(l => l.ProductId == line.ProductId);
        Assert.Equal((3, 3 * line.UnitPrice), (after.Difference, after.DifferenceValue));

        var stockBefore = (await api.GetProductAsync(line.ProductId)).Stock;
        var applied = await api.ApplyStockCountAsync(open.Id, new ApplyStockCountRequest("Shelf recount"));
        Assert.Equal(StockCountStatus.Applied, applied.Status);
        Assert.Equal(stockBefore + 3, (await api.GetProductAsync(line.ProductId)).Stock);
        // Found by its note, not by time: the open count is seeded at 09:00 today, which is still ahead before 09:00.
        var movement = (await api.GetStockMovementsAsync(line.ProductId))
            .First(m => m.Type == StockMovementType.CountAdjustment && m.Note?.Contains("Shelf recount", StringComparison.Ordinal) == true);
        Assert.Equal((StockMovementType.CountAdjustment, 3), (movement.Type, movement.Quantity));
        Assert.Contains("Shelf recount", movement.Note, StringComparison.Ordinal);

        var closed = await Assert.ThrowsAsync<GymApiException>(() => api.ApplyStockCountAsync(open.Id, new ApplyStockCountRequest()));
        Assert.Equal((HttpStatusCode.Conflict, "stock_count_closed"), (closed.StatusCode, closed.Code));

        var started = await api.StartStockCountAsync(new StartStockCountRequest(Note: "Quick"));
        Assert.All(started.Lines, l => Assert.Equal(l.CurrentStock, l.SystemQuantity));
        Assert.Equal(StockCountStatus.Cancelled, (await api.CancelStockCountAsync(started.Id)).Status);
    }

    [Fact]
    public async Task Yesterdays_shift_was_closed_offline_and_synced_later()
    {
        var shifts = await api.GetShiftsAsync(api.Today.AddDays(-1), api.Today.AddDays(-1));
        var offline = Assert.Single(shifts, s => s.ClosedOffline);
        Assert.NotNull(offline.ClosedAt);
        Assert.True(offline.CloseSyncedAt > offline.ClosedAt, "synced after the close");
        Assert.All((await api.GetShiftsAsync(api.Today.AddDays(-6), api.Today)).Where(s => s.ClosedAt is not null), s => Assert.NotNull(s.CloseSyncedAt));
    }

    [Fact]
    public async Task The_gym_name_and_the_weeks_first_day_are_settings_kept_when_not_sent()
    {
        await api.LoginAsync(SampleGymApi.UsernameFor(StaffRole.Admin), SampleGymApi.SamplePassword);
        var settings = await api.UpdateSettingsAsync(new SettingsDto(3, 25m, 1, Currency.Usd, DayOfWeek.Monday, "Titan fit"));
        Assert.Equal((DayOfWeek.Monday, "Titan fit"), (settings.WeekStartsOn, settings.GymName));
        settings = await api.UpdateSettingsAsync(new SettingsDto(4, 25m));
        Assert.Equal((4, DayOfWeek.Monday, "Titan fit"), (settings.ExpiringSoonDays, settings.WeekStartsOn, settings.GymName));
        Assert.Equal(DayOfWeek.Monday, (await api.GetWeeklyReportAsync(api.Today)).WeekStartsOn);
    }
}
