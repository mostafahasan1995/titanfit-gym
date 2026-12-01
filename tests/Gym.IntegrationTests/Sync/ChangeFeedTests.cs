using System.Net;
using System.Text.Json;
using Gym.Client;
using Gym.IntegrationTests.Api;

namespace Gym.IntegrationTests.Sync;

/// <summary>The server side of the sync: the change feed, the idempotent push, the alerts and the member change log.</summary>
public sealed class ChangeFeedTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_feed_pages_every_change_once_in_version_order_without_password_hashes()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart);
        var admin = await fx.AdminAsync();
        var reception = await fx.ReceptionAsync();
        for (var i = 0; i < 30; i++)
        {
            await admin.NewMemberAsync(planMonths: 1, firstName: "Feed" + i);
        }

        var all = new List<SyncRowDto>();
        long since = 0;
        var pages = 0;
        SyncChangesDto page;
        do
        {
            page = await ((GymApiClient)reception).GetSyncChangesAsync(SyncScopeNames.Reception, since, 7);
            Assert.True(page.Rows.Count + page.Tombstones.Count <= 7);
            Assert.All(page.Rows, r => Assert.True(r.Version > since));
            all.AddRange(page.Rows);
            Assert.True(page.Next >= since);
            since = page.Next;
            pages++;
        }
        while (page.HasMore);

        Assert.True(pages >= 10, $"{pages} pages");
        Assert.Equal(all.Count, all.Select(r => r.Version).Distinct().Count());
        Assert.Equal(all.Select(r => r.Version).OrderBy(v => v), all.Select(r => r.Version));
        Assert.True(all.Count(r => r.Table == "members") >= 30);
        Assert.Contains(all, r => r.Table == "staff");
        Assert.All(all.Where(r => r.Table == "staff"), r => Assert.Equal(JsonValueKind.Null, r.Data.GetProperty("password_hash").ValueKind));
        Assert.Equal(since, page.MaxVersion);

        // Nothing new: an empty page at the same version.
        var empty = await reception.GetSyncChangesAsync(SyncScopeNames.Reception, since, 50);
        Assert.Empty(empty.Rows);
        Assert.False(empty.HasMore);
        Assert.Equal(since, empty.Next);
    }

    [Fact]
    public async Task A_deleted_row_comes_as_a_tombstone()
    {
        var admin = await fx.AdminAsync();
        var reception = await fx.ReceptionAsync();
        var member = await admin.NewMemberAsync();
        var checkIn = await reception.CheckInAsync(new CheckInRequest("Reception 1", Code: member.QrCode));
        var since = (await reception.GetSyncChangesAsync(SyncScopeNames.Reception, 0, 2000)).MaxVersion;

        await using (var db = fx.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"DELETE FROM check_ins WHERE id = {checkIn.Id}");
        }

        var page = await reception.GetSyncChangesAsync(SyncScopeNames.Reception, since, 50);
        var tombstone = Assert.Single(page.Tombstones);
        Assert.Equal(("check_ins", checkIn.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)), (tombstone.Table, tombstone.Key));
        Assert.True(tombstone.Version > since);
    }

    [Fact]
    public async Task An_operation_sent_twice_is_applied_once_and_a_refused_one_alerts_the_admin()
    {
        var admin = await fx.AdminAsync();
        var (reception, staff) = await fx.StaffAsync(StaffRole.Reception);
        var member = await admin.NewMemberAsync();
        var opId = Guid.NewGuid();
        var checkIn = new SyncOperationDto(
            opId, SyncOpKinds.CheckIn, fx.Time.GetUtcNow().UtcDateTime, staff.Id, Offline: true,
            JsonSerializer.SerializeToElement(new CheckInRequest("Reception 9", Code: member.QrCode), GymJson.Options));
        var request = new SyncPushRequest("station-test", "Reception 9", SyncScopeNames.Reception, [checkIn]);

        var first = Assert.Single((await reception.PushSyncAsync(request)).Results);
        var second = Assert.Single((await reception.PushSyncAsync(request)).Results);
        Assert.Equal((SyncOpStatus.Applied, false), (first.Status, first.Duplicate));
        Assert.Equal((SyncOpStatus.Applied, true), (second.Status, second.Duplicate));
        Assert.Equal(first.Outcome!.CheckInId, second.Outcome!.CheckInId);
        await using (var db = fx.CreateDbContext())
        {
            Assert.Equal(1, await db.CheckIns.CountAsync(c => c.Station == "Reception 9"));
        }

        var refused = new SyncOperationDto(
            Guid.NewGuid(), SyncOpKinds.MemberRenew, fx.Time.GetUtcNow().UtcDateTime, staff.Id, Offline: true,
            JsonSerializer.SerializeToElement(new MemberRenewOp(Guid.NewGuid(), await admin.PlanIdAsync(1)), GymJson.Options));
        var result = Assert.Single((await reception.PushSyncAsync(request with { Operations = [refused] })).Results);
        Assert.Equal((SyncOpStatus.Rejected, "member_not_found"), (result.Status, result.Code));

        var alert = Assert.Single(await admin.GetAlertsAsync(), a => a.Kind == AlertKinds.OperationRejected && a.Code == "member_not_found");
        Assert.Equal(("Reception 9", staff.FullName), (alert.Station, alert.StaffName));
        await admin.ResolveAlertAsync(alert.Id);
        Assert.DoesNotContain(await admin.GetAlertsAsync(), a => a.Id == alert.Id);
        Assert.Contains(await admin.GetAlertsAsync(includeResolved: true), a => a.Id == alert.Id && a.ResolvedAt is not null);
    }

    [Fact]
    public async Task A_station_reads_only_its_own_scope()
    {
        var cashier = await fx.CashierAsync();
        var error = await Assert.ThrowsAsync<GymApiException>(() => cashier.GetSyncChangesAsync(SyncScopeNames.Reception, 0, 10));
        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
        Assert.NotNull(await cashier.GetSyncChangesAsync(SyncScopeNames.Cafeteria, 0, 10));
    }

    [Fact]
    public async Task Every_edit_of_a_member_is_in_the_change_log()
    {
        var admin = await fx.AdminAsync();
        var member = await admin.NewMemberAsync();
        var update = new UpdateMemberRequest(member.FirstName, member.LastName, member.FatherName, member.MotherName, member.BirthDate, member.BirthPlace, member.NationalNo, "0999111222", member.Notes, member.Type);
        await admin.UpdateMemberAsync(member.Id, update);

        var change = Assert.Single(await admin.GetMemberChangesAsync(member.Id));
        Assert.Equal(("Applied", "0999111222", member.Phone), (change.Outcome, change.Values.Phone, change.Previous!.Phone));
        Assert.Equal("Admin", change.Station);
    }
}
