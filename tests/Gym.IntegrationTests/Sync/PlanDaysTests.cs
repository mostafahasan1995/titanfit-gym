using System.Net;
using Gym.Client;
using Gym.IntegrationTests.Api;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// v0.8 (owner, 2026-12-09): plans in days. The admin creates and edits a plan's days through the API; an N-day plan from
/// day D is valid D through D+N-1 (a 1-day plan: today only); renewals chain as before; the report counts by days; a
/// Reception PC offline renews with the same day rule and the server ends up with the same dates. Own database (class
/// fixture), a day of its own per test.
/// </summary>
public sealed class PlanDaysTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Plans_are_created_and_edited_in_days_and_renewals_run_through_day_N()
    {
        var day = DateOnly.FromDateTime(TestTimeProvider.DefaultStart.UtcDateTime).AddDays(30);
        fx.Time.SetToday(day);
        var admin = await fx.AdminAsync();
        var reception = await fx.ReceptionAsync();

        var oneDay = await admin.CreatePlanAsync(new SavePlanRequest(1, 3m));
        var week = await admin.CreatePlanAsync(new SavePlanRequest(5, 10m));
        week = await admin.UpdatePlanAsync(week.Id, new SavePlanRequest(7, 12m));
        Assert.Equal((1, 3m, true), (oneDay.Days, oneDay.Price, oneDay.IsActive));
        Assert.Equal((7, 12m), (week.Days, week.Price));
        Assert.Contains(await reception.GetPlansAsync(), p => p.Id == week.Id && p.Days == 7);
        foreach (var bad in new[] { 0, -1, 3651 })
        {
            var refused = await Assert.ThrowsAsync<GymApiException>(() => admin.CreatePlanAsync(new SavePlanRequest(bad, 1m)));
            Assert.Equal((HttpStatusCode.BadRequest, "validation"), (refused.StatusCode, refused.Code));
        }

        Assert.Equal(3650, (await admin.CreatePlanAsync(new SavePlanRequest(3650, 1_500m, IsActive: false))).Days);

        // A 1-day plan: valid today only ("expires today"), let in today.
        var member = await reception.CreateMemberAsync(new CreateMemberRequest("One", "Day", NationalNo: TestData.NationalNo(), PlanId: oneDay.Id));
        Assert.Equal((day, SubscriptionStatus.ExpiringSoon, 0), (member.Membership!.EndDate, member.Membership.Status, member.Membership.DaysLeft));
        Assert.True((await reception.CheckInAsync(new CheckInRequest("Reception 1", Code: member.QrCode))).Admitted);

        // Renewed the same day for 7 days: from tomorrow through day 7 (no paid day lost).
        var renewal = await reception.RenewMemberAsync(member.Id, week.Id);
        Assert.Equal((day.AddDays(1), day.AddDays(7), 7, 0), (renewal.StartDate, renewal.EndDate, renewal.Days, renewal.Months));
        Assert.Equal(day.AddDays(7), (await reception.GetMemberAsync(member.Id)).Membership?.EndDate);

        // Expired: refused at the door; a renewal then starts that day.
        fx.Time.SetToday(day.AddDays(10));
        Assert.False((await reception.CheckInAsync(new CheckInRequest("Reception 1", Code: member.QrCode))).Admitted);
        var late = await reception.RenewMemberAsync(member.Id, oneDay.Id);
        Assert.Equal((day.AddDays(10), day.AddDays(10)), (late.StartDate, late.EndDate));

        // The subscription report counts the memberships by their plan's days.
        var report = await admin.GetSubscriptionReportAsync(day, day.AddDays(10));
        Assert.Equal(
            new[] { (1, 2, 6m), (7, 1, 12m) },
            report.ByPlan.Where(r => r.Kind == SubscriptionKind.Membership).Select(r => (r.Days, r.Count, r.Total)));
        output.WriteLine($"Plans of 1, 7 and 3650 days; a 1-day plan ends {member.Membership.EndDate:yyyy-MM-dd}, the 7 days run {renewal.StartDate:yyyy-MM-dd} to {renewal.EndDate:yyyy-MM-dd}.");
        fx.Time.Set(TestTimeProvider.DefaultStart);
    }

    [Fact]
    public async Task Offline_a_reception_pc_renews_with_the_plan_days_and_the_server_agrees()
    {
        var day = DateOnly.FromDateTime(TestTimeProvider.DefaultStart.UtcDateTime).AddDays(60);
        fx.Time.SetToday(day);
        var admin = await fx.AdminAsync();
        var (_, staff) = await fx.StaffAsync(StaffRole.Reception);
        var week = await admin.CreatePlanAsync(new SavePlanRequest(7, 12m));
        var member = await admin.NewMemberAsync(planMonths: 1, firstName: "Offline"); // 30 days: day through day + 29
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception D");
        try
        {
            await station.LoginAsync(staff.Username!, ApiFactory.StaffPassword);
            Assert.Contains(await station.Api.GetPlansAsync(), p => p.Id == week.Id && p.Days == 7);
            station.Offline = true;

            var local = await station.Api.RenewMemberAsync(member.Id, week.Id);
            Assert.Equal((day.AddDays(30), day.AddDays(36), 7, 0), (local.StartDate, local.EndDate, local.Days, local.Months));
            var newcomer = await station.Api.CreateMemberAsync(new CreateMemberRequest("New", "Offline", NationalNo: TestData.NationalNo(), PlanId: week.Id));
            Assert.Equal(day.AddDays(6), newcomer.Membership?.EndDate);
            Assert.Equal(2, station.Api.Sync.PendingCount);

            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.Equal(0, station.Api.Sync.PendingCount);
            Assert.Empty(station.Api.Sync.Attention);

            var server = (await admin.GetMemberSubscriptionsAsync(member.Id)).Single(s => s.PlanId == week.Id);
            Assert.Equal((local.StartDate, local.EndDate, 7, 0), (server.StartDate, server.EndDate, server.Days, server.Months));
            var rows = await Compare.AssertSameAsync(fx, station);
            output.WriteLine($"Offline 7-day renewal {local.StartDate:yyyy-MM-dd} to {local.EndDate:yyyy-MM-dd}, the same on the server; {rows} rows identical.");
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
            fx.Time.Set(TestTimeProvider.DefaultStart);
        }
    }
}
