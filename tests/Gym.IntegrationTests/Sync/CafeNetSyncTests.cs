using Gym.Client;
using Gym.IntegrationTests.Api;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// H2 on real Cafeteria stations: a shift closed offline (opened online, or opened offline too) is closed on the PC at once
/// with its report, goes through the outbox after the sales and is closed on the server as of its time with "closed
/// offline" and when it arrived; a stock count applied on the server reaches the tills by the sync. Each station ends up
/// with the server's rows.
/// </summary>
public sealed class CafeNetSyncTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_shift_opened_and_closed_offline_reaches_the_server_with_its_sales_and_both_times()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(45));
        var admin = await fx.AdminAsync();
        var (_, cashier) = await fx.StaffAsync(StaffRole.Cashier);
        var product = await admin.NewProductAsync(price: 3m, stock: 10);
        var station = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria O");
        try
        {
            await station.LoginAsync(cashier.Username!, ApiFactory.StaffPassword);
            station.Offline = true;
            station.Api.Engine.MarkOffline();

            var opened = await station.Api.OpenShiftAsync(new OpenShiftRequest("Cafeteria O", 5m));
            Assert.True(opened.Id < 0, "opened offline: a provisional id");
            fx.Time.Advance(TimeSpan.FromMinutes(20));
            await station.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria O", [new(product.Id, 2)]));
            fx.Time.Advance(TimeSpan.FromHours(3));
            var closedAt = fx.Time.GetUtcNow().UtcDateTime;
            var local = await station.Api.CloseShiftAsync(opened.Id, new CloseShiftRequest(11m, "Closed without the server"));

            Assert.Equal((closedAt, true, (DateTime?)null), (local.Shift.ClosedAt, local.Shift.ClosedOffline, local.Shift.CloseSyncedAt));
            Assert.Equal((1, 6m, 11m, 0m), (local.SaleCount, local.SalesTotal, local.ExpectedCash, local.CashDifference));
            Assert.Null(await station.Api.GetCurrentShiftAsync());
            Assert.Equal(3, station.Api.Sync.PendingCount);

            fx.Time.Advance(TimeSpan.FromHours(10));
            var syncedAt = fx.Time.GetUtcNow().UtcDateTime;
            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.Equal(0, station.Api.Sync.PendingCount);
            Assert.Empty(station.Api.Sync.Attention);

            var shift = Assert.Single(await admin.GetShiftsAsync(DateOnly.FromDateTime(closedAt), DateOnly.FromDateTime(closedAt), cashier.Id));
            Assert.Equal((closedAt, true, syncedAt, 11m, "Closed without the server"), (shift.ClosedAt, shift.ClosedOffline, shift.CloseSyncedAt, shift.ClosingCash, shift.Note));
            var server = await admin.GetShiftSummaryAsync(shift.Id);
            Assert.Equal((1, 6m, 0m), (server.SaleCount, server.SalesTotal, server.CashDifference));
            var synced = await station.Api.GetShiftSummaryAsync(shift.Id);
            Assert.Equal((server.SaleCount, server.SalesTotal, server.ExpectedCash, server.Shift.CloseSyncedAt), (synced.SaleCount, synced.SalesTotal, synced.ExpectedCash, synced.Shift.CloseSyncedAt));
            output.WriteLine($"Closed offline at {closedAt:O}, synced at {syncedAt:O}; {await Compare.AssertSameAsync(fx, station)} rows identical to the server.");
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task Stock_count_adjustments_made_on_the_server_reach_the_tills()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(47));
        var admin = await fx.AdminAsync();
        var (_, cashier) = await fx.StaffAsync(StaffRole.Cashier);
        var product = await admin.NewProductAsync(price: 1m, stock: 12);
        var station = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria C");
        try
        {
            await station.LoginAsync(cashier.Username!, ApiFactory.StaffPassword);
            fx.Time.Advance(TimeSpan.FromMinutes(1));
            var count = await admin.StartStockCountAsync(new StartStockCountRequest());
            await admin.SetCountedQuantityAsync(count.Id, product.Id, new SetCountedQuantityRequest(9));
            await admin.ApplyStockCountAsync(count.Id, new ApplyStockCountRequest("Expired bottles"));

            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.Equal(9, (await station.Api.GetProductAsync(product.Id)).Stock);
            var movement = (await station.Api.GetStockMovementsAsync(product.Id)).First();
            Assert.Equal((StockMovementType.CountAdjustment, -3), (movement.Type, movement.Quantity));
            output.WriteLine($"Count adjustment on the till; {await Compare.AssertSameAsync(fx, station)} rows identical to the server.");
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }
}
