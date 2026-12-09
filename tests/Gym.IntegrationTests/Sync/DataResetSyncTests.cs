using Gym.Client;
using Gym.IntegrationTests.Api;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// v0.8 (owner, 2026-12-09) "Reset data" and the stations: the reset gives the database a new epoch (the restore's
/// mechanism), so a Reception and a Cafeteria PC clear their copy by themselves at their next sync and load the server's
/// again; work a PC had not sent yet is still sent afterwards. Every station table then equals the server's.
/// </summary>
public sealed class DataResetSyncTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task After_a_reset_the_reception_and_cafeteria_pcs_clear_their_copy_at_the_next_sync()
    {
        Assert.False(string.IsNullOrEmpty(ApiFactory.PgDump), $"Set {ApiFactory.PgDumpVariable} to a pg_dump of PostgreSQL 17.");
        fx.Time.Set(TestTimeProvider.DefaultStart);
        var admin = await fx.AdminAsync();
        var (_, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var (_, cashier) = await fx.StaffAsync(StaffRole.Cashier);
        var product = await admin.NewProductAsync(price: 2m, stock: 20);
        var known = await admin.NewMemberAsync(firstName: "Known", lastName: "Member");
        var planId = await admin.PlanIdAsync(1);

        var reception = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception R");
        var cafeteria = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria R");
        try
        {
            await reception.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            await cafeteria.LoginAsync(cashier.Username!, ApiFactory.StaffPassword);

            // A day of work on both PCs, sent to the server.
            await reception.Api.CreateMemberAsync(new CreateMemberRequest("Station", "Member", NationalNo: TestData.NationalNo(), PlanId: planId));
            await reception.Api.CheckInAsync(new CheckInRequest("Reception R", Code: known.QrCode));
            await cafeteria.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria R", [new(product.Id, 3)]));
            Assert.True(await reception.Api.Sync.SyncNowAsync());
            Assert.True(await cafeteria.Api.Sync.SyncNowAsync());
            Assert.Equal(2, (await reception.Api.SearchMembersAsync()).Items.Count);
            await Compare.AssertSameAsync(fx, reception);
            await Compare.AssertSameAsync(fx, cafeteria);

            // The till goes offline and sells one more (not sent yet) while the manager resets the data.
            cafeteria.Offline = true;
            cafeteria.Api.Engine.MarkOffline();
            await cafeteria.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria R", [new(product.Id, 1)]));
            Assert.Equal(1, cafeteria.Api.Sync.PendingCount);

            var result = await admin.ResetDataAsync(new ResetDataRequest(ApiFactory.AdminPassword));
            Assert.Equal((2, 1), (result.Members, result.Sales));

            // The next sync: each PC sees the new epoch, clears its copy and loads the server's again.
            cafeteria.Offline = false;
            Assert.True(await reception.Api.Sync.SyncNowAsync());
            Assert.True(await cafeteria.Api.Sync.SyncNowAsync());
            Assert.Equal(0, cafeteria.Api.Sync.PendingCount);
            Assert.Empty(cafeteria.Api.Sync.Attention);

            var desk = await Compare.StationAsync(reception);
            Assert.Empty(desk.Single(t => t.Table == "members").Rows);
            Assert.Empty(desk.Single(t => t.Table == "subscriptions").Rows);
            Assert.Empty(desk.Single(t => t.Table == "check_ins").Rows);
            Assert.NotEmpty(desk.Single(t => t.Table == "staff").Rows);
            Assert.NotEmpty(desk.Single(t => t.Table == "plans").Rows);
            Assert.Empty((await reception.Api.SearchMembersAsync()).Items);

            // The till's unsent sale was still sent: after the reset it is the first receipt (number 1), below zero stock.
            var sale = Assert.Single(await admin.GetSalesAsync(fx.Today, fx.Today));
            Assert.Equal(1, sale.Number);
            var till = await Compare.StationAsync(cafeteria);
            Assert.Single(till.Single(t => t.Table == "sales").Rows);
            Assert.NotEmpty(till.Single(t => t.Table == "products").Rows);
            Assert.Equal(-1, (await cafeteria.Api.GetProductAsync(product.Id)).Stock);

            var rows = await Compare.AssertSameAsync(fx, reception) + await Compare.AssertSameAsync(fx, cafeteria);

            // Work goes on: a new member gets number 1.
            var fresh = await reception.Api.CreateMemberAsync(new CreateMemberRequest("First", "After", NationalNo: TestData.NationalNo(), PlanId: planId));
            Assert.True(await reception.Api.Sync.SyncNowAsync());
            Assert.Equal(1, (await admin.GetMemberAsync(fresh.Id)).MemberNo);
            await Compare.AssertSameAsync(fx, reception);
            output.WriteLine($"Reset with backup {result.BackupFileName}: {result.RowsDeleted} rows deleted; both PCs cleared and reloaded, {rows} rows identical to the server.");
        }
        finally
        {
            cafeteria.Offline = false;
            await reception.DisposeAsync();
            await cafeteria.DisposeAsync();
            reception.DeleteFiles();
            cafeteria.DeleteFiles();
        }
    }
}
