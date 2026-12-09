using System.Net;
using System.Text.Json;
using Gym.Client;
using Gym.Infrastructure.Sync;
using Gym.IntegrationTests.Api;
using Gym.Station;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// The owner's promise (2026-12-01): stations work offline, and after they reconnect and sync, every table each station
/// holds is identical to the server's, row by row. Real PostgreSQL, the real API in memory, real encrypted SQLite station
/// databases, the real sync engine; the network is switched off and on per station.
/// </summary>
public sealed class LocalFirstScenarioTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    private const int Seed = 20261201;
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0xFF, 0xD9];

    [Fact]
    public async Task Two_receptions_and_two_cafeterias_work_offline_then_match_the_server_row_by_row()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart);
        var admin = await fx.AdminAsync();
        await admin.SetExchangeRateAsync(new SetExchangeRateRequest(11_500m));
        var (_, rec1) = await fx.StaffAsync(StaffRole.Reception);
        var (_, rec2) = await fx.StaffAsync(StaffRole.Reception);
        var (_, cash1) = await fx.StaffAsync(StaffRole.Cashier);
        var (_, cash2) = await fx.StaffAsync(StaffRole.Cashier);
        // The default plans by the months they were sold with before v0.8 (now 30 / 90 / 180 / 365 days).
        var plans = (await admin.GetPlansAsync()).ToDictionary(p => p.Days == 365 ? 12 : p.Days / 30, p => p.Id);

        // The server's data before the stations come.
        var members = new List<MemberDto>();
        for (var i = 0; i < 14; i++)
        {
            members.Add(await admin.NewMemberAsync(planMonths: i % 5 == 4 ? null : new[] { 1, 3, 6 }[i % 3], firstName: "Member" + i));
        }

        var trainers = new[]
        {
            await admin.NewMemberAsync(planMonths: 3, type: MemberType.PrivateTrainer, firstName: "Trainer A"),
            await admin.NewMemberAsync(planMonths: 3, type: MemberType.PrivateTrainer, firstName: "Trainer B"),
        };
        var lastItems = await admin.NewProductAsync(price: 3m, stock: 2);
        var products = new List<ProductDto> { lastItems };
        for (var i = 0; i < 5; i++)
        {
            products.Add(await admin.NewProductAsync(price: 1.5m + i, stock: 30, minStock: 5));
        }

        var stations = new List<StationHarness>();
        try
        {
            var r1 = await OpenAsync(ModelScope.Reception, "Reception 1", rec1, stations);
            var r2 = await OpenAsync(ModelScope.Reception, "Reception 2", rec2, stations);
            var c1 = await OpenAsync(ModelScope.Cafeteria, "Cafeteria 1", cash1, stations);
            var c2 = await OpenAsync(ModelScope.Cafeteria, "Cafeteria 2", cash2, stations);

            // A new station's first sync is the server's copy.
            var initial = 0;
            foreach (var station in stations)
            {
                initial += await Compare.AssertSameAsync(fx, station);
            }

            output.WriteLine($"Initial sync: 4 stations, {initial} rows identical to the server.");
            await c1.Api.OpenShiftAsync(new OpenShiftRequest("Cafeteria 1", 50m));

            // The network goes down on every station.
            stations.ForEach(s => s.Offline = true);
            var random = new Random(Seed);
            var operations = 0;
            var refusedLocally = 0;

            // The conflict cases the owner decided, made on purpose.
            var renewedTwice = members[0];
            await Step(() => r1.Api.RenewMemberAsync(renewedTwice.Id, plans[1]));
            await Step(() => r2.Api.RenewMemberAsync(renewedTwice.Id, plans[1]));
            var editedTwice = members[1];
            await Step(() => EditPhoneAsync(r1, editedTwice.Id, "0944000001"));
            await Step(() => EditPhoneAsync(r2, editedTwice.Id, "0944000002"));
            var duplicateNational = TestData.NationalNo();
            await Step(() => r1.Api.CreateMemberAsync(new CreateMemberRequest("Twin", "One", NationalNo: duplicateNational, PlanId: plans[1])));
            await Step(() => r2.Api.CreateMemberAsync(new CreateMemberRequest("Twin", "Two", NationalNo: duplicateNational, PlanId: plans[1])));
            await Step(() => c1.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(lastItems.Id, 2)])));
            await Step(() => c2.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria 2", [new(lastItems.Id, 2)])));
            var adminEdited = members[2];
            await Step(() => EditPhoneAsync(r1, adminEdited.Id, "0944000003"));

            // Repeat check-ins (owner, 2026-12-02): a double scan, the same member at both desks within 2 minutes, a
            // refused scan before the first payment, a member back later the same day, and an earlier entry (Reception 2)
            // that reaches the server after a later one (Reception 1 syncs first).
            var repeater = members[3];
            var neverPaid = members[4];
            var lateComer = members[6];
            await Step(() => CheckInAsync(r1, repeater));
            await Step(() => CheckInAsync(r1, repeater)); // 30 s later: the same entry
            await Step(() => CheckInAsync(r2, repeater)); // 60 s later at the other desk: the server keeps one
            await Step(() => CheckInAsync(r2, neverPaid)); // refused: no subscription
            await Step(() => r2.Api.RenewMemberAsync(neverPaid.Id, plans[1]));
            await Step(() => CheckInAsync(r2, neverPaid)); // a minute after the refused scan: his first entry
            await Step(() => CheckInAsync(r2, lateComer));

            // Many mixed operations (a fixed seed, so every run is the same).
            var reserved = new HashSet<Guid> { editedTwice.Id, adminEdited.Id, repeater.Id, neverPaid.Id, lateComer.Id };
            for (var i = 0; i < 120; i++)
            {
                var reception = random.Next(2) == 0 ? r1 : r2;
                var planId = plans[new[] { 1, 3, 6 }[random.Next(3)]];
                await Step(() => RandomReceptionAsync(reception, random, trainers, planId, reserved));
                var cafeteria = random.Next(2) == 0 ? c1 : c2;
                await Step(() => RandomCafeteriaAsync(cafeteria, random, products.Skip(1).ToList()));
                if (i == 60)
                {
                    await Step(() => CheckInAsync(r2, repeater)); // an hour later: back at Reception 2
                }
            }

            await Step(() => CheckInAsync(r1, lateComer)); // two hours after his entry at Reception 2
            await Step(() => CheckInAsync(r1, repeater)); // and once more at Reception 1

            // Meanwhile the admin works online: a price, the rate, the fee, a member edit after the station's offline one.
            await admin.UpdateProductAsync(products[1].Id, new SaveProductRequest(products[1].NameEn, products[1].NameAr, products[1].CategoryId, 9.75m, products[1].Barcode, 5));
            await admin.SetExchangeRateAsync(new SetExchangeRateRequest(11_800m));
            var settings = await admin.GetSettingsAsync();
            await admin.UpdateSettingsAsync(settings with { PrivateTrainingMonthlyFee = 30m });
            var current = await admin.GetMemberAsync(adminEdited.Id);
            await admin.UpdateMemberAsync(adminEdited.Id, ToUpdate(current) with { Phone = "0955000999" });

            var pendingBefore = stations.Sum(s => s.Api.Sync.PendingCount);
            Assert.True(pendingBefore >= 200, $"only {pendingBefore} operations waiting");
            output.WriteLine($"Offline: {operations} operations made on 4 stations ({refusedLocally} refused on the station itself), {pendingBefore} waiting.");

            // The outbox of Reception 1 as it was: sent again later, twice, it must change nothing.
            List<OutboxEntry> r1Outbox;
            await using (var connection = r1.Api.Store.OpenConnection())
            {
                r1Outbox = (await Bookkeeping.PendingAsync(connection, null, CancellationToken.None)).ToList();
            }

            // Back online: every station syncs, then once more so each one has the others' changes.
            stations.ForEach(s => s.Offline = false);
            for (var round = 0; round < 2; round++)
            {
                foreach (var station in stations)
                {
                    Assert.True(await station.Api.Sync.SyncNowAsync(), $"{station.Name} could not sync");
                }
            }

            foreach (var station in stations)
            {
                Assert.Equal(0, station.Api.Sync.PendingCount);
            }

            // The second new member with the same national number was refused: on that station's list, never dropped.
            var refused = stations.SelectMany(s => s.Api.Sync.Attention.Select(a => (s.Name, a))).ToList();
            Assert.Contains(refused, r => r.a.Code == "duplicate_national_no" && r.a.Kind == SyncOpKinds.MemberCreate);
            output.WriteLine($"Needs attention after the sync: {string.Join("; ", refused.Select(r => $"{r.Name}: {r.a.Kind} {r.a.Code}"))}");

            // THE check: every table of every station equals the server, row by row.
            var compared = 0;
            foreach (var station in stations)
            {
                compared += await Compare.AssertSameAsync(fx, station);
            }

            output.WriteLine($"After the sync: 4 stations, {operations} offline operations, {compared} rows compared, 100% identical to the server.");

            // The owner's conflict rules, on the server.
            await using (var db = fx.CreateDbContext())
            {
                var renewals = await db.Subscriptions.Where(s => s.MemberId == renewedTwice.Id && s.Kind == SubscriptionKind.Membership).OrderBy(s => s.StartDate).ToListAsync();
                Assert.True(renewals.Count >= 3, "both offline renewals count");
                for (var i = 1; i < renewals.Count; i++)
                {
                    Assert.True(renewals[i].StartDate > renewals[i - 1].EndDate, "the renewals are chained");
                }

                var alerts = await db.SyncAlerts.ToListAsync();
                Assert.Contains(alerts, a => a.Kind == AlertKinds.RenewedTwice && a.MemberId == renewedTwice.Id);
                Assert.Contains(alerts, a => a.Kind == AlertKinds.MemberEditConflict && a.MemberId == editedTwice.Id);
                Assert.Contains(alerts, a => a.Kind == AlertKinds.NegativeStock && a.ProductId == lastItems.Id);
                Assert.Contains(alerts, a => a.Kind == AlertKinds.OperationRejected && a.Code == "duplicate_national_no");
                Assert.True(await new StockService(db, new GymClock(fx.Time)).CurrentStockAsync([lastItems.Id], default) is var stock && stock[lastItems.Id] == -2);

                // The last edit wins (Reception 2's, made later); Reception 1's stays in the change log.
                Assert.Equal("0944000002", (await db.Members.SingleAsync(m => m.Id == editedTwice.Id)).Phone);
                var log = await db.MemberChanges.Where(c => c.MemberId == editedTwice.Id).ToListAsync();
                Assert.Contains(log, c => c.Station == "Reception 1" && c.Outcome != MemberChangeOutcomes.Applied);

                // Offline sales keep the price the till charged, even though the admin changed it before they arrived.
                var repriced = await db.SaleLines.Where(l => l.ProductId == products[1].Id).ToListAsync();
                Assert.All(repriced, l => Assert.Equal(products[1].Price, l.UnitPrice));
                Assert.Equal(9.75m, (await db.Products.SingleAsync(p => p.Id == products[1].Id)).Price);

                // The admin's online edit was made after the station's offline one: it stays; the station's is logged.
                Assert.Equal("0955000999", (await db.Members.SingleAsync(m => m.Id == adminEdited.Id)).Phone);
                Assert.Contains(await db.MemberChanges.Where(c => c.MemberId == adminEdited.Id).ToListAsync(), c => c.Outcome == MemberChangeOutcomes.Overridden);
                output.WriteLine($"Alerts: {string.Join(", ", alerts.GroupBy(a => a.Kind).Select(g => $"{g.Key} {g.Count()}"))}");
            }

            // Repeat check-ins: the server's entries and marks, the same on both Reception PCs.
            var day = fx.Today;
            var repeats = await admin.GetCheckInsAsync(day, day, repeater.Id);
            Assert.Equal(3, repeats.Count); // the double scan and the other desk's scan 60 s later were the same entry
            Assert.Equal(new[] { true, true, false }, repeats.Select(c => c.IsRepeat));
            Assert.Equal(new[] { repeats[2].At, repeats[1].At }, repeats[0].EarlierToday);
            Assert.Equal(new[] { "Reception 1", "Reception 2", "Reception 1" }, repeats.Select(c => c.Station));
            var paidLate = await admin.GetCheckInsAsync(day, day, neverPaid.Id);
            Assert.Equal(new[] { (true, false), (false, false) }, paidLate.Select(c => (c.Admitted, c.IsRepeat)));
            var lateEntries = await admin.GetCheckInsAsync(day, day, lateComer.Id);
            Assert.Equal(new[] { "Reception 1", "Reception 2" }, lateEntries.Select(c => c.Station));
            Assert.Equal(new[] { true, false }, lateEntries.Select(c => c.IsRepeat)); // the later entry arrived first
            var allToday = await admin.GetCheckInsAsync(day, day);
            foreach (var station in new[] { r1, r2 })
            {
                foreach (var memberId in new[] { repeater.Id, neverPaid.Id, lateComer.Id })
                {
                    RepeatCheckInTests.AssertSameMarks(await admin.GetCheckInsAsync(day, day, memberId), await station.Api.GetCheckInsAsync(day, day, memberId));
                }

                RepeatCheckInTests.AssertSameMarks(allToday, await station.Api.GetCheckInsAsync(day, day));
            }

            var dashboard = await admin.GetDashboardAsync();
            Assert.Equal(allToday.Where(c => c.Admitted).Select(c => c.MemberId).Distinct().Count(), dashboard.CheckInsToday);
            Assert.Equal(allToday.Count(c => c.IsRepeat), dashboard.RepeatEntriesToday);
            output.WriteLine(
                $"Check-ins today: {allToday.Count} entries ({allToday.Count(c => c.Admitted)} admitted, {allToday.Count(c => c.IsRepeat)} repeats) of " +
                $"{dashboard.CheckInsToday} people; repeat marks identical on the server and both Reception PCs.");

            // Sending Reception 1's whole outbox again, twice: nothing changes on the server.
            var before = await SnapshotAsync();
            for (var again = 0; again < 2; again++)
            {
                foreach (var batch in r1Outbox.Chunk(100))
                {
                    var response = await r1.Remote.PushSyncAsync(new SyncPushRequest(
                        r1.Api.Store.StationId, r1.Name, SyncScopeNames.Reception,
                        batch.Select(e => new SyncOperationDto(e.OpId, e.Kind, e.At, e.StaffId, e.Offline, JsonDocument.Parse(e.Payload).RootElement.Clone())).ToList()));
                    Assert.All(response.Results, r => Assert.True(r.Duplicate || r.Status == SyncOpStatus.Rejected, $"{r.OpId} applied again"));
                }
            }

            Assert.Equal(before, await SnapshotAsync());
            output.WriteLine($"Reception 1's {r1Outbox.Count} operations sent twice more: no change (max version {before.MaxVersion}, {before.Rows} rows).");

            // A brand-new station gets the same copy by its first sync.
            var fresh = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception 3");
            stations.Add(fresh);
            await fresh.LoginAsync(rec1.Username!, ApiFactory.StaffPassword);
            output.WriteLine($"New station: {await Compare.AssertSameAsync(fx, fresh)} rows identical after its first sync.");

            async Task Step(Func<Task> operation)
            {
                fx.Time.Advance(TimeSpan.FromSeconds(30));
                operations++;
                try
                {
                    await operation();
                }
                catch (GymApiException e) when (e.StatusCode != HttpStatusCode.ServiceUnavailable)
                {
                    // Refused by the station itself (e.g. a rule the local data shows): nothing was queued.
                    refusedLocally++;
                }
            }
        }
        finally
        {
            foreach (var station in stations)
            {
                await station.DisposeAsync();
                station.DeleteFiles();
            }
        }
    }

    [Fact]
    public async Task A_schema_upgrade_keeps_the_unsent_operations_and_the_data()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(3));
        var admin = await fx.AdminAsync();
        var (_, staff) = await fx.StaffAsync(StaffRole.Reception);
        var member = await admin.NewMemberAsync();
        var folder = StationHarness.NewFolder();
        var key = StationHarness.NewKey();
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception U", folder, key);
        try
        {
            await station.LoginAsync(staff.Username!, ApiFactory.StaffPassword);
            station.Offline = true;
            await station.Api.CheckInAsync(new CheckInRequest("Reception U", Code: member.QrCode));
            var created = await station.Api.CreateMemberAsync(new CreateMemberRequest("Upgrade", "Kept", NationalNo: TestData.NationalNo(), PlanId: await admin.PlanIdAsync(1)));
            await station.Api.RenewMemberAsync(member.Id, await admin.PlanIdAsync(3));
            Assert.Equal(3, station.Api.Sync.PendingCount);
            int membersBefore;
            await using (var db = station.Api.Store.CreateContext())
            {
                membersBefore = await db.Members.CountAsync();
            }

            await station.DisposeAsync();

            // An older app version's database: a column the new model has is missing, and the schema hash is old.
            using (var old = await StationStore.OpenAsync(Path.Combine(folder, StationStore.FileName(ModelScope.Reception)), ModelScope.Reception, new FixedStationKey(key)))
            await using (var connection = old.OpenConnection())
            {
                await using var command = connection.CreateCommand();
                command.CommandText = "ALTER TABLE members DROP COLUMN notes; UPDATE local_meta SET value = 'OLD-VERSION' WHERE key = 'schema_hash';";
                await command.ExecuteNonQueryAsync();
            }

            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception U", folder, key);
            Assert.Equal("upgraded", station.Api.Store.SchemaAction);
            Assert.Equal(3, station.Api.Sync.PendingCount);
            await using (var db = station.Api.Store.CreateContext())
            {
                Assert.Equal(membersBefore, await db.Members.CountAsync());
                Assert.NotNull(await db.Members.FindAsync(created.Id));
            }

            await station.LoginAsync(staff.Username!, ApiFactory.StaffPassword);
            Assert.Equal(0, station.Api.Sync.PendingCount);
            Assert.Empty(station.Api.Sync.Attention);
            var compared = await Compare.AssertSameAsync(fx, station);
            output.WriteLine($"Schema upgrade: 3 waiting operations kept and sent, {compared} rows identical to the server.");
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task A_shift_is_closed_also_offline_and_the_server_gets_the_close_after_the_sales()
    {
        // H2 (owner, 2026-12-05): no more shift_close_offline / shift_close_pending; the close waits in the outbox.
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(5));
        var admin = await fx.AdminAsync();
        var (_, cashier) = await fx.StaffAsync(StaffRole.Cashier);
        var product = await admin.NewProductAsync(price: 2m, stock: 10);
        var station = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria S");
        try
        {
            await station.LoginAsync(cashier.Username!, ApiFactory.StaffPassword);
            var shift = await station.Api.OpenShiftAsync(new OpenShiftRequest("Cafeteria S", 20m));
            Assert.True(shift.Id > 0, "opened online: the server's shift");

            station.Offline = true;
            var receipt = await station.Api.CreateSaleAsync(new CreateSaleRequest("Cafeteria S", [new(product.Id, 3)]));
            Assert.True(receipt.IsProvisional, "an offline receipt has no official number yet");
            Assert.Matches("^[0-9A-Z]{4}-[0-9]{5}$", receipt.LocalNumber!);
            Assert.Equal(1, station.Api.Sync.PendingCount);
            Assert.Equal(receipt.At, station.Api.Sync.OldestPendingAt);
            Assert.True(station.Api.Sync.CanCloseShift);

            fx.Time.Advance(TimeSpan.FromMinutes(30));
            var offline = await station.Api.CloseShiftAsync(shift.Id, new CloseShiftRequest(26m));
            Assert.Equal((true, (DateTime?)null, 1, 0m), (offline.Shift.ClosedOffline, offline.Shift.CloseSyncedAt, offline.SaleCount, offline.CashDifference));
            Assert.Equal(2, station.Api.Sync.PendingCount);
            await using (var db = fx.CreateDbContext())
            {
                Assert.Null((await db.Shifts.AsNoTracking().SingleAsync(s => s.Id == shift.Id)).ClosedAt); // the server does not know yet
            }

            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.Equal(0, station.Api.Sync.PendingCount);
            Assert.Null(station.Api.Sync.OldestPendingAt);
            var summary = await admin.GetShiftSummaryAsync(shift.Id);
            Assert.Equal((offline.Shift.ClosedAt, true, 1, 0m), (summary.Shift.ClosedAt, summary.Shift.ClosedOffline, summary.SaleCount, summary.CashDifference));
            Assert.NotNull(summary.Shift.CloseSyncedAt);

            // The official number came on sync and stays linked to the printed one.
            var synced = (await station.Api.GetSalesAsync()).Single(s => s.LocalNumber == receipt.LocalNumber);
            Assert.True(synced.Number > 0);
            Assert.Equal(synced.Number, (await admin.GetSaleAsync(synced.Id)).Number);
            Assert.Equal(receipt.LocalNumber, (await admin.GetSaleAsync(synced.Id)).LocalNumber);

            // Online the close is applied at once: the server's summary with "synced at" comes back.
            var next = await station.Api.OpenShiftAsync(new OpenShiftRequest("Cafeteria S", 0m));
            var online = await station.Api.CloseShiftAsync(next.Id, new CloseShiftRequest(0m));
            Assert.Equal((false, online.Shift.ClosedAt), (online.Shift.ClosedOffline, online.Shift.CloseSyncedAt));
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task Offline_login_works_only_for_staff_who_signed_in_here_before_and_follows_the_server()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(7));
        var admin = await fx.AdminAsync();
        var (_, known) = await fx.StaffAsync(StaffRole.Reception);
        var (_, stranger) = await fx.StaffAsync(StaffRole.Reception);
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception L");
        try
        {
            await station.LoginAsync(known.Username!, ApiFactory.StaffPassword);
            station.Api.Logout();
            station.Offline = true;

            var offline = await station.Api.LoginAsync(known.Username!, ApiFactory.StaffPassword);
            Assert.Equal(known.Id, offline.Staff.Id);
            Assert.Equal(StaffRole.Reception, offline.Staff.Role);
            station.Api.Logout();

            var wrong = await Assert.ThrowsAsync<GymApiException>(() => station.Api.LoginAsync(known.Username!, "not-the-password"));
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
            var unknown = await Assert.ThrowsAsync<GymApiException>(() => station.Api.LoginAsync(stranger.Username!, ApiFactory.StaffPassword));
            Assert.Equal("offline_login_unavailable", unknown.Code);

            // The admin changes the password: at the next sync this PC forgets the old offline login.
            station.Offline = false;
            await station.LoginAsync(stranger.Username!, ApiFactory.StaffPassword);
            await admin.ResetStaffPasswordAsync(known.Id, "a-new-password");
            Assert.True(await station.Api.Sync.SyncNowAsync());
            station.Api.Logout();
            station.Offline = true;
            var revoked = await Assert.ThrowsAsync<GymApiException>(() => station.Api.LoginAsync(known.Username!, ApiFactory.StaffPassword));
            Assert.Equal("offline_login_unavailable", revoked.Code);
            Assert.Equal(stranger.Id, (await station.Api.LoginAsync(stranger.Username!, ApiFactory.StaffPassword)).Staff.Id);
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    private async Task<StationHarness> OpenAsync(ModelScope scope, string name, StaffDto staff, List<StationHarness> stations)
    {
        var station = await StationHarness.OpenAsync(fx, scope, name);
        stations.Add(station);
        await station.LoginAsync(staff.Username!, ApiFactory.StaffPassword);
        return station;
    }

    private static async Task EditPhoneAsync(StationHarness station, Guid memberId, string phone)
    {
        var member = await station.Api.GetMemberAsync(memberId);
        await station.Api.UpdateMemberAsync(memberId, ToUpdate(member) with { Phone = phone });
    }

    private static Task CheckInAsync(StationHarness station, MemberDto member) =>
        station.Api.CheckInAsync(new CheckInRequest(station.Name, Code: member.QrCode));

    private static UpdateMemberRequest ToUpdate(MemberDto m) =>
        new(m.FirstName, m.LastName, m.FatherName, m.MotherName, m.BirthDate, m.BirthPlace, m.NationalNo, m.Phone, m.Notes, m.Type);

    private static async Task RandomReceptionAsync(StationHarness station, Random random, MemberDto[] trainers, int planId, IReadOnlySet<Guid> reserved)
    {
        var page = await station.Api.SearchMembersAsync(pageSize: 100);
        var members = page.Items.Where(m => m.Type == MemberType.Regular && !reserved.Contains(m.Id)).OrderBy(m => m.Id).ToList();
        var member = members[random.Next(members.Count)];
        switch (random.Next(10))
        {
            case 0 or 1 or 2:
                var full = await station.Api.GetMemberAsync(member.Id);
                await station.Api.CheckInAsync(new CheckInRequest(station.Name, Code: full.QrCode));
                break;
            case 3:
                if (member.MemberNo > 0)
                {
                    await station.Api.CheckInAsync(new CheckInRequest(station.Name, MemberNo: member.MemberNo));
                }

                break;
            case 4:
                await station.Api.CreateMemberAsync(new CreateMemberRequest(
                    "Offline" + random.Next(1000), "Member", NationalNo: TestData.NationalNo(), Phone: "09" + random.Next(10_000_000, 99_999_999),
                    PlanId: random.Next(2) == 0 ? planId : null));
                break;
            case 5:
                await station.Api.RenewMemberAsync(member.Id, planId, random.Next(3) == 0 ? new PaymentRequest(Currency.Syp, (await station.Api.GetExchangeRateAsync()).Rate?.Id) : null);
                break;
            case 6:
                await EditPhoneAsync(station, member.Id, "093" + random.Next(1_000_000, 9_999_999));
                break;
            case 7:
                if (random.Next(2) == 0)
                {
                    await station.Api.UploadMemberPhotoAsync(member.Id, Jpeg, "image/jpeg");
                }
                else
                {
                    await station.Api.ReissueQrCodeAsync(member.Id);
                }

                break;
            case 8:
                await station.Api.AddPrivateServiceAsync(trainers[random.Next(trainers.Length)].Id, 1 + random.Next(3));
                break;
            default:
                var trainer = trainers[random.Next(trainers.Length)];
                if (member.PrivateTrainerId == trainer.Id)
                {
                    await station.Api.UnlinkClientAsync(trainer.Id, member.Id);
                }
                else
                {
                    await station.Api.LinkClientAsync(trainer.Id, member.Id);
                }

                break;
        }
    }

    private static async Task RandomCafeteriaAsync(StationHarness station, Random random, IReadOnlyList<ProductDto> products)
    {
        var product = products[random.Next(products.Count)];
        switch (random.Next(10))
        {
            case < 7:
                var other = products[random.Next(products.Count)];
                PaymentRequest? payment = random.Next(3) == 0 ? new PaymentRequest(Currency.Syp, (await station.Api.GetExchangeRateAsync()).Rate?.Id) : null;
                await station.Api.CreateSaleAsync(new CreateSaleRequest(station.Name, [new(product.Id, 1 + random.Next(2)), new(other.Id, 1)], Payment: payment));
                break;
            case 7 or 8:
                await station.Api.StockInAsync(new StockInRequest(product.Id, 5 + random.Next(15), "delivery"));
                break;
            default:
                await station.Api.AdjustStockAsync(new StockAdjustmentRequest(product.Id, CountedQuantity: 20 + random.Next(20), Note: "count"));
                break;
        }
    }

    private async Task<(long MaxVersion, int Rows)> SnapshotAsync()
    {
        await using var db = fx.CreateDbContext();
        long max = 0;
        var rows = 0;
        foreach (var table in SyncTables.All)
        {
            max = Math.Max(max, await table.MaxVersionAsync(db, CancellationToken.None));
            rows += await table.CountAsync(db, CancellationToken.None);
        }

        return (max, rows);
    }
}
