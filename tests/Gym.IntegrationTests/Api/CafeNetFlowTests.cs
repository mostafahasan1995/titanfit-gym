using System.Net;
using Gym.Client;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// H2 on the real API and PostgreSQL (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the weekly report against
/// the week before with the week's stock count differences, the week's first day and the gym name settings, and the stock
/// counts (snapshot, counted quantities, apply as count adjustments while a sale happened, cancel, history, permission).
/// The business clock is UTC.
/// </summary>
public sealed class CafeNetFlowTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    private static DateTimeOffset At(int month, int day, int hour, int minute = 0) => new(2027, month, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_weekly_report_compares_saturday_to_friday_with_the_week_before_and_lists_the_count_differences()
    {
        var admin = await fx.AdminAsync();
        var rent = (await admin.GetExpenseCategoriesAsync()).Single(c => c.Code == ExpenseCategoryCodes.Rent);
        fx.Time.Set(At(2, 20, 9));
        var product = await admin.NewProductAsync(price: 2.5m, stock: 40);

        // The week before (Saturday 27 Feb to Friday 5 Mar 2027): one membership, two items sold, one expense.
        fx.Time.Set(At(3, 1, 10));
        await admin.NewMemberAsync(planMonths: 1); // $20
        await admin.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(product.Id, 2)])); // $5
        await admin.CreateExpenseAsync(new SaveExpenseRequest(rent.Id, new DateOnly(2027, 3, 2), 30m, "Last week"));

        // The week (Saturday 6 Mar to Friday 12 Mar): two memberships, three items, one expense and a count two short.
        fx.Time.Set(At(3, 6, 8));
        await admin.NewMemberAsync(planMonths: 1);
        fx.Time.Set(At(3, 12, 22));
        await admin.NewMemberAsync(planMonths: 1);
        await admin.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(product.Id, 3)])); // $7.50
        await admin.CreateExpenseAsync(new SaveExpenseRequest(rent.Id, new DateOnly(2027, 3, 9), 50m, "This week"));
        var count = await admin.StartStockCountAsync(new StartStockCountRequest(Note: "Friday count"));
        await admin.SetCountedQuantityAsync(count.Id, product.Id, new SetCountedQuantityRequest(33)); // the system had 35
        await admin.ApplyStockCountAsync(count.Id, new ApplyStockCountRequest());

        // A Saturday after the week: nothing of it in this report.
        fx.Time.Set(At(3, 13, 10));
        await admin.NewMemberAsync(planMonths: 1);

        var report = await admin.GetWeeklyReportAsync(new DateOnly(2027, 3, 10));

        Assert.Equal((DayOfWeek.Saturday, Currency.Usd), (report.WeekStartsOn, report.Currency));
        Assert.Equal((new DateOnly(2027, 3, 6), new DateOnly(2027, 3, 12)), (report.Week.From, report.Week.To));
        Assert.Equal((new DateOnly(2027, 2, 27), new DateOnly(2027, 3, 5)), (report.PreviousWeek.From, report.PreviousWeek.To));
        Assert.Equal((40m, 0m, 7.5m, 50m, -2.5m), (report.Week.Subscriptions, report.Week.PrivateTraining, report.Week.Cafeteria, report.Week.Expenses, report.Week.Profit));
        Assert.Equal((20m, 5m, 30m, -5m), (report.PreviousWeek.Subscriptions, report.PreviousWeek.Cafeteria, report.PreviousWeek.Expenses, report.PreviousWeek.Profit));
        Assert.Equal((22.5m, 20m, 2.5m), (report.RevenueChange, report.ExpensesChange, report.ProfitChange));
        Assert.Equal(rent.Id, Assert.Single(report.Week.ExpensesByCategory).CategoryId);
        var difference = Assert.Single(report.CountDifferences);
        Assert.Equal((count.Id, product.Id, -2, -5m), (difference.CountId, difference.ProductId, difference.Difference, difference.Value));
        Assert.Equal(-5m, report.CountDifferenceValue);

        // The week starts on another day when the manager says so (the gym name too); a request without them keeps them.
        var settings = await admin.GetSettingsAsync();
        Assert.Equal((DayOfWeek.Saturday, "TitanFit"), (settings.WeekStartsOn, settings.GymName));
        settings = await admin.UpdateSettingsAsync(settings with { WeekStartsOn = DayOfWeek.Monday, GymName = "  Titan fit " });
        Assert.Equal((DayOfWeek.Monday, "Titan fit"), (settings.WeekStartsOn, settings.GymName));
        settings = await admin.UpdateSettingsAsync(new SettingsDto(settings.ExpiringSoonDays, settings.PrivateTrainingMonthlyFee, settings.SypRoundingStep));
        Assert.Equal((DayOfWeek.Monday, "Titan fit"), (settings.WeekStartsOn, settings.GymName));
        var monday = await admin.GetWeeklyReportAsync(new DateOnly(2027, 3, 10));
        Assert.Equal((new DateOnly(2027, 3, 8), new DateOnly(2027, 3, 14)), (monday.Week.From, monday.Week.To));
        Assert.Equal(40m, monday.Week.Subscriptions); // Friday's and the Saturday after (Saturday the 6th is the week before now)
        await admin.UpdateSettingsAsync(settings with { WeekStartsOn = DayOfWeek.Saturday });

        // Only with the permission (a cashier has neither the weekly report nor the stock counts by default).
        var cashier = await fx.CashierAsync();
        var refused = await Assert.ThrowsAsync<GymApiException>(() => cashier.GetWeeklyReportAsync(new DateOnly(2027, 3, 10)));
        Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (refused.StatusCode, refused.Code));
        refused = await Assert.ThrowsAsync<GymApiException>(() => cashier.GetStockCountsAsync());
        Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (refused.StatusCode, refused.Code));
    }

    [Fact]
    public async Task A_stock_count_keeps_the_snapshot_and_applies_counted_minus_snapshot_so_sales_while_counting_still_count()
    {
        var admin = await fx.AdminAsync();
        fx.Time.Set(At(5, 3, 21));
        var water = await admin.NewProductAsync(price: 1.25m, stock: 10);
        var chips = await admin.NewProductAsync(price: 0.5m, stock: 4);
        var hidden = await admin.NewProductAsync(price: 3m);
        await admin.UpdateProductAsync(hidden.Id, new SaveProductRequest(hidden.NameEn, hidden.NameAr, hidden.CategoryId, hidden.Price, hidden.Barcode, IsActive: false));

        var count = await admin.StartStockCountAsync(new StartStockCountRequest(Note: "Monthly"));
        Assert.Equal(StockCountStatus.Open, count.Status);
        Assert.Equal((10, (int?)null), (count.Lines.Single(l => l.ProductId == water.Id).SystemQuantity, count.Lines.Single(l => l.ProductId == water.Id).CountedQuantity));
        Assert.DoesNotContain(count.Lines, l => l.ProductId == hidden.Id); // inactive without stock is not counted

        fx.Time.Advance(TimeSpan.FromMinutes(5));
        count = await admin.SetCountedQuantityAsync(count.Id, water.Id, new SetCountedQuantityRequest(7));
        count = await admin.SetCountedQuantityAsync(count.Id, chips.Id, new SetCountedQuantityRequest(4));
        var line = count.Lines.Single(l => l.ProductId == water.Id);
        Assert.Equal((-3, -3.75m, true), (line.Difference, line.DifferenceValue, line.IsCounted));
        Assert.Equal((2, 1, -3, -3.75m), (count.CountedLines, count.DifferentLines, count.DifferenceQuantity, count.DifferenceValue));
        var negative = await Assert.ThrowsAsync<GymApiException>(() => admin.SetCountedQuantityAsync(count.Id, water.Id, new SetCountedQuantityRequest(-1)));
        Assert.Equal("invalid_quantity", negative.Code);

        // A sale while counting: the count adjustment is counted − snapshot (−3), so the sale still counts (10 − 1 − 3 = 6).
        await admin.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(water.Id, 1)]));
        fx.Time.Advance(TimeSpan.FromMinutes(5));
        var applied = await admin.ApplyStockCountAsync(count.Id, new ApplyStockCountRequest("Shelf 2 recounted"));
        Assert.Equal((StockCountStatus.Applied, "Shelf 2 recounted"), (applied.Status, applied.Note));
        Assert.Equal(fx.Time.GetUtcNow().UtcDateTime, applied.ClosedAt);
        Assert.Equal((6, 4), ((await admin.GetProductAsync(water.Id)).Stock, (await admin.GetProductAsync(chips.Id)).Stock));
        var movement = Assert.Single(await admin.GetStockMovementsAsync(water.Id, new DateOnly(2027, 5, 3), new DateOnly(2027, 5, 3)), m => m.Type == StockMovementType.CountAdjustment);
        Assert.Equal((-3, $"Stock count #{count.Id}: Shelf 2 recounted"), (movement.Quantity, movement.Note));
        Assert.DoesNotContain(await admin.GetStockMovementsAsync(chips.Id, new DateOnly(2027, 5, 3), new DateOnly(2027, 5, 3)), m => m.Type == StockMovementType.CountAdjustment);

        var again = await Assert.ThrowsAsync<GymApiException>(() => admin.ApplyStockCountAsync(count.Id, new ApplyStockCountRequest()));
        Assert.Equal((HttpStatusCode.Conflict, "stock_count_closed"), (again.StatusCode, again.Code));
        again = await Assert.ThrowsAsync<GymApiException>(() => admin.SetCountedQuantityAsync(count.Id, water.Id, new SetCountedQuantityRequest(1)));
        Assert.Equal("stock_count_closed", again.Code);

        // A count of one category, cancelled: nothing changes; an item not in it joins with its stock now.
        var other = await admin.StartStockCountAsync(new StartStockCountRequest(CategoryId: water.CategoryId));
        Assert.All(other.Lines, l => Assert.Equal(water.CategoryId, l.CategoryId));
        await admin.UpdateProductAsync(hidden.Id, new SaveProductRequest(hidden.NameEn, hidden.NameAr, hidden.CategoryId, hidden.Price, hidden.Barcode, IsActive: true));
        other = await admin.SetCountedQuantityAsync(other.Id, hidden.Id, new SetCountedQuantityRequest(2));
        Assert.Equal((0, 2), (other.Lines.Single(l => l.ProductId == hidden.Id).SystemQuantity, other.Lines.Single(l => l.ProductId == hidden.Id).CountedQuantity));
        var cancelled = await admin.CancelStockCountAsync(other.Id);
        Assert.Equal(StockCountStatus.Cancelled, cancelled.Status);
        Assert.Equal(0, (await admin.GetProductAsync(hidden.Id)).Stock);

        var history = await admin.GetStockCountsAsync(new DateOnly(2027, 5, 3), new DateOnly(2027, 5, 3));
        Assert.Equal(new[] { other.Id, count.Id }, history.Select(c => c.Id));
        var summary = history.Single(c => c.Id == count.Id);
        Assert.Equal((StockCountStatus.Applied, 2, 1, -3, -3.75m), (summary.Status, summary.CountedLines, summary.DifferentLines, summary.DifferenceQuantity, summary.DifferenceValue));
        var missing = await Assert.ThrowsAsync<GymApiException>(() => admin.GetStockCountAsync(999_999));
        Assert.Equal((HttpStatusCode.NotFound, "stock_count_not_found"), (missing.StatusCode, missing.Code));
    }
}
