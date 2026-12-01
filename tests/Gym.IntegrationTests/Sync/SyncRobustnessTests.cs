using Gym.Client;
using Gym.Infrastructure.Sync;
using Gym.IntegrationTests.Api;
using Gym.Station;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// The station sync when things go wrong (review of 2026-12-01): a server error page, a refused token on an idle PC, two
/// PCs with the same name, a station name longer than the column, a stocktake that reaches the server late, offline sales
/// that arrive after the shift was closed, a password changed before the next sync. Real PostgreSQL, the real API, real
/// encrypted station files.
/// </summary>
public sealed class SyncRobustnessTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_server_error_page_counts_as_offline_for_a_saved_change_and_for_the_login()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(20));
        var admin = await fx.AdminAsync();
        var (_, staff) = await fx.StaffAsync(StaffRole.Reception);
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception E");
        try
        {
            await station.LoginAsync(staff.Username!, ApiFactory.StaffPassword);
            Assert.True(station.Api.Sync.IsOnline);

            // The server answers with an error page: the new member is saved on this PC, the screen gets no error.
            station.Network.ServerError = true;
            var created = await station.Api.CreateMemberAsync(new CreateMemberRequest("Error", "Page", NationalNo: TestData.NationalNo()));
            Assert.Equal("Error", created.FirstName);
            Assert.Equal(1, station.Api.Sync.PendingCount);
            Assert.False(station.Api.Sync.IsOnline);

            // The login falls back to the offline login, as when the cable is out.
            station.Api.Logout();
            var offline = await station.Api.LoginAsync(staff.Username!, ApiFactory.StaffPassword);
            Assert.Equal((staff.Id, ""), (offline.Staff.Id, offline.Token));

            station.Network.ServerError = false;
            station.Api.Logout();
            await station.LoginAsync(staff.Username!, ApiFactory.StaffPassword);
            Assert.Equal(0, station.Api.Sync.PendingCount);
            Assert.Empty(station.Api.Sync.Attention);
            Assert.Equal("Page", (await admin.GetMemberAsync(created.Id)).LastName);
            output.WriteLine("A 500 error page: the change waited on the PC and was sent later; the login fell back to offline.");
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task An_idle_station_whose_token_is_refused_logs_in_again_and_closes_the_shift()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(21));
        var admin = await fx.AdminAsync();
        var (_, cashier) = await fx.StaffAsync(StaffRole.Cashier);
        var product = await admin.NewProductAsync(price: 2m, stock: 10);
        var station = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria T");
        try
        {
            await station.LoginAsync(cashier.Username!, ApiFactory.StaffPassword);
            var shift = await station.Api.OpenShiftAsync(new OpenShiftRequest("Cafeteria T", 10m));
            await station.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria T", [new(product.Id, 1)]));
            Assert.Equal(0, station.Api.Sync.PendingCount);

            // Hours later the server no longer takes the token; nothing waits on this PC, so the pull is the only call.
            station.Remote.AccessToken = "expired-token-of-this-session";
            Assert.True(await station.Api.Sync.SyncNowAsync());
            var summary = await station.Api.CloseShiftAsync(shift.Id, new CloseShiftRequest(12m));
            Assert.NotNull(summary.Shift.ClosedAt);
            Assert.Equal(0m, summary.CashDifference);
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task Two_PCs_with_the_same_name_are_still_told_apart_in_an_edit_conflict()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(22));
        var admin = await fx.AdminAsync();
        var (_, rec1) = await fx.StaffAsync(StaffRole.Reception);
        var (_, rec2) = await fx.StaffAsync(StaffRole.Reception);
        var member = await admin.NewMemberAsync(firstName: "Twin");
        var first = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception 1");
        var second = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception 1");
        try
        {
            await first.LoginAsync(rec1.Username!, ApiFactory.StaffPassword);
            await second.LoginAsync(rec2.Username!, ApiFactory.StaffPassword);
            Assert.NotEqual(first.Api.Store.StationId, second.Api.Store.StationId);
            first.Offline = true;
            second.Offline = true;
            await EditPhoneAsync(first, member.Id, "0944000111");
            fx.Time.Advance(TimeSpan.FromMinutes(5));
            await EditPhoneAsync(second, member.Id, "0944000222");

            first.Offline = false;
            Assert.True(await first.Api.Sync.SyncNowAsync());
            second.Offline = false;
            Assert.True(await second.Api.Sync.SyncNowAsync());

            // The later edit wins; the earlier one (made without seeing it, on the other "Reception 1") is in the log and alerts.
            Assert.Equal("0944000222", (await admin.GetMemberAsync(member.Id)).Phone);
            var changes = await admin.GetMemberChangesAsync(member.Id);
            Assert.Equal(new[] { "Applied", "Overwritten" }, changes.OrderByDescending(c => c.EditedAt).Select(c => c.Outcome));
            Assert.Contains(await admin.GetAlertsAsync(), a => a.Kind == AlertKinds.MemberEditConflict && a.MemberId == member.Id);
            await using var db = fx.CreateDbContext();
            Assert.Equal(
                new[] { first.Api.Store.StationId, second.Api.Store.StationId }.Order(),
                (await db.MemberChanges.Where(c => c.MemberId == member.Id).Select(c => c.StationId!).ToListAsync()).Order());
        }
        finally
        {
            foreach (var station in new[] { first, second })
            {
                await station.DisposeAsync();
                station.DeleteFiles();
            }
        }
    }

    [Fact]
    public async Task A_station_name_longer_than_the_column_does_not_block_the_sync()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(23));
        var admin = await fx.AdminAsync();
        var (_, staff) = await fx.StaffAsync(StaffRole.Reception);
        var member = await admin.NewMemberAsync(firstName: "Long");
        const string name = "Reception at the main entrance, ground floor, next to the lockers, PC 2";
        Assert.True(name.Length > SyncOperationRecord.StationMaxLength);
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, name);
        try
        {
            await station.LoginAsync(staff.Username!, ApiFactory.StaffPassword);
            await EditPhoneAsync(station, member.Id, "0933000333");

            Assert.Equal(0, station.Api.Sync.PendingCount);
            Assert.Empty(station.Api.Sync.Attention);
            Assert.Equal("0933000333", (await admin.GetMemberAsync(member.Id)).Phone);
            Assert.Equal(name[..SyncOperationRecord.StationMaxLength], Assert.Single(await admin.GetMemberChangesAsync(member.Id)).Station);
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task A_stocktake_that_reaches_the_server_late_keeps_the_other_tills_sales()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(24));
        var admin = await fx.AdminAsync();
        var (_, cash1) = await fx.StaffAsync(StaffRole.Cashier);
        var (_, cash2) = await fx.StaffAsync(StaffRole.Cashier);
        var product = await admin.NewProductAsync(price: 1m, stock: 30);
        var till1 = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria 1");
        var till2 = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria 2");
        try
        {
            await till1.LoginAsync(cash1.Username!, ApiFactory.StaffPassword);
            await till2.LoginAsync(cash2.Username!, ApiFactory.StaffPassword);
            Assert.True(await till1.Api.Sync.SyncNowAsync());

            // Till 1 still counts as online when its cable is pulled: its count (20 where it has 30) cannot be sent now.
            till1.Offline = true;
            await till1.Api.AdjustStockAsync(new StockAdjustmentRequest(product.Id, CountedQuantity: 20, Note: "count"));
            Assert.Equal(1, till1.Api.Sync.PendingCount);

            // Meanwhile till 2 sells 5.
            await till2.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria 2", [new(product.Id, 5)]));

            till1.Offline = false;
            Assert.True(await till1.Api.Sync.SyncNowAsync());
            Assert.Equal(0, till1.Api.Sync.PendingCount);
            Assert.Equal(15, (await admin.GetStockAsync()).Single(l => l.ProductId == product.Id).Stock);
        }
        finally
        {
            foreach (var station in new[] { till1, till2 })
            {
                await station.DisposeAsync();
                station.DeleteFiles();
            }
        }
    }

    [Fact]
    public async Task Offline_sales_that_arrive_after_the_shift_was_closed_are_kept_and_alert_the_admin()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(25));
        var admin = await fx.AdminAsync();
        var (_, cashier) = await fx.StaffAsync(StaffRole.Cashier);
        var product = await admin.NewProductAsync(price: 2.5m, stock: 50);
        var till1 = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria 1");
        var till2 = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria 2");
        try
        {
            await till1.LoginAsync(cashier.Username!, ApiFactory.StaffPassword);
            await till2.LoginAsync(cashier.Username!, ApiFactory.StaffPassword);
            var shift = await till2.Api.OpenShiftAsync(new OpenShiftRequest("Cafeteria 2", 0m));
            Assert.True(await till1.Api.Sync.SyncNowAsync());

            // Till 1 goes offline and sells twice during the shift; the cashier closes the shift on till 2 meanwhile.
            till1.Offline = true;
            till1.Api.Engine.MarkOffline();
            fx.Time.Advance(TimeSpan.FromMinutes(1));
            await till1.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(product.Id, 1)]));
            await till1.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(product.Id, 2)]));
            fx.Time.Advance(TimeSpan.FromMinutes(10));
            var closed = await till2.Api.CloseShiftAsync(shift.Id, new CloseShiftRequest(0m));
            Assert.Equal(0, closed.SaleCount);

            // Till 1 comes back: nothing is refused, and the admin is told.
            till1.Offline = false;
            Assert.True(await till1.Api.Sync.SyncNowAsync());
            Assert.Equal(0, till1.Api.Sync.PendingCount);
            Assert.Empty(till1.Api.Sync.Attention);
            var alert = Assert.Single(await admin.GetAlertsAsync(), a => a.Kind == AlertKinds.SalesAfterShiftClose);
            Assert.Equal(("Cafeteria 1", cashier.FullName), (alert.Station, alert.StaffName));
            Assert.Equal($"shift={shift.Id};currency=Usd;count=2;total=7.5", alert.Detail);
            await using var db = fx.CreateDbContext();
            var late = await db.Sales.AsNoTracking().Where(s => s.CashierId == cashier.Id).ToListAsync();
            Assert.Equal(2, late.Count);
            Assert.All(late, s => Assert.NotEqual((int?)shift.Id, s.ShiftId));
        }
        finally
        {
            foreach (var station in new[] { till1, till2 })
            {
                await station.DisposeAsync();
                station.DeleteFiles();
            }
        }
    }

    [Fact]
    public async Task A_password_changed_before_the_next_sync_still_removes_the_offline_login()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(26));
        var admin = await fx.AdminAsync();
        var (_, known) = await fx.StaffAsync(StaffRole.Reception);
        var (_, other) = await fx.StaffAsync(StaffRole.Reception);
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception P");
        try
        {
            await station.LoginAsync(other.Username!, ApiFactory.StaffPassword);
            station.Api.Logout();

            // An online login, and the cable goes before any sync of that session; the admin then resets the password.
            await station.Api.LoginAsync(known.Username!, ApiFactory.StaffPassword);
            station.Offline = true;
            await admin.ResetStaffPasswordAsync(known.Id, "a-new-password");
            station.Api.Logout();

            // The next sync (another staff member's session) removes the old offline login.
            station.Offline = false;
            await station.LoginAsync(other.Username!, ApiFactory.StaffPassword);
            station.Api.Logout();
            station.Offline = true;
            var refused = await Assert.ThrowsAsync<GymApiException>(() => station.Api.LoginAsync(known.Username!, ApiFactory.StaffPassword));
            Assert.Equal("offline_login_unavailable", refused.Code);
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    private static async Task EditPhoneAsync(StationHarness station, Guid memberId, string phone)
    {
        // Like the Reception screen: the member as loaded (with his version), one field changed.
        var m = await station.Api.GetMemberAsync(memberId);
        await station.Api.UpdateMemberAsync(memberId, new UpdateMemberRequest(
            m.FirstName, m.LastName, m.FatherName, m.MotherName, m.BirthDate, m.BirthPlace, m.NationalNo, phone, m.Notes, m.Type, m.Version));
    }
}
