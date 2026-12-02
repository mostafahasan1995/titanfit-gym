using Gym.Client;
using Gym.IntegrationTests.Api;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// Repeat check-ins (owner, 2026-12-02): a member let in again the same day is recorded and marked repeat (a warning,
/// never a block); a second scan within 2 minutes is the same entry; a refused scan is not an entry; today's check-ins
/// count people. Online through the API, offline on real station files, and late: the server applies an offline scan as
/// of the time it was made, and every station ends up with the server's rows and marks. Own database (class fixture), a
/// day of its own per test, so the counts are exact.
/// </summary>
public sealed class RepeatCheckInTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Online_a_member_back_the_same_day_is_a_repeat_a_double_scan_is_the_same_entry_and_today_counts_people()
    {
        var day = DateOnly.FromDateTime(TestTimeProvider.DefaultStart.UtcDateTime).AddDays(10);
        var admin = await fx.AdminAsync();
        var reception = await fx.ReceptionAsync();
        fx.Time.SetToday(day.AddDays(-40));
        var expired = await admin.NewMemberAsync(planMonths: 1, firstName: "Expired");
        fx.Time.SetToday(day, 7);
        var omar = await admin.NewMemberAsync(planMonths: 3, firstName: "Omar");
        var sara = await admin.NewMemberAsync(planMonths: 1, firstName: "Sara");
        var first = await CheckInAtAsync(reception, omar, "07:00:00");
        var twice = await CheckInAtAsync(reception, omar, "07:01:30");
        var noon = await CheckInAtAsync(reception, omar, "11:30:00");
        var evening = await CheckInAtAsync(reception, omar, "16:45:00");
        await CheckInAtAsync(reception, sara, "08:00:00");
        var refused = await CheckInAtAsync(reception, expired, "09:00:00");
        var refusedAgain = await CheckInAtAsync(reception, expired, "09:00:30");

        Assert.Equal((CheckInResult.Active, false), (first.Result, first.IsRepeat));
        Assert.Empty(first.EarlierToday);
        Assert.True(twice.SameEntry);
        Assert.Equal((first.Id, first.At, false), (twice.Id, twice.At, twice.IsRepeat));
        Assert.True(noon.Admitted && noon.IsRepeat);
        Assert.Equal(new[] { At(day, "07:00") }, noon.EarlierToday);
        Assert.Equal(new[] { At(day, "07:00"), At(day, "11:30") }, evening.EarlierToday);
        Assert.False(refused.Admitted || refusedAgain.SameEntry || refusedAgain.IsRepeat);

        // Every entry is listed (not the double scan), each repeat with its mark and earlier times.
        fx.Time.SetToday(day, 18);
        var history = await admin.GetCheckInsAsync(day, day, omar.Id);
        Assert.Equal(new[] { evening.Id, noon.Id, first.Id }, history.Select(c => c.Id));
        Assert.Equal(new[] { true, true, false }, history.Select(c => c.IsRepeat));
        Assert.Equal(evening.EarlierToday, history[0].EarlierToday);
        await using (var db = fx.CreateDbContext())
        {
            Assert.Equal(3, await db.CheckIns.CountAsync(c => c.MemberId == omar.Id));
            Assert.Equal(2, await db.CheckIns.CountAsync(c => c.MemberId == expired.Id));
        }

        // Today counts people: Omar and Sara (Omar's 3 entries are 1 person + 2 repeats); the refused scans apart.
        var dashboard = await admin.GetDashboardAsync();
        Assert.Equal((2, 2, 2), (dashboard.CheckInsToday, dashboard.RepeatEntriesToday, dashboard.DeniedToday));
        Assert.Equal(1, dashboard.CheckInsByHour.Single(h => h.Hour == 7).Count);
        var attendance = await admin.GetAttendanceReportAsync(day, day);
        Assert.Equal((6, 4, 2, 2, 2), (attendance.TotalScans, attendance.Admitted, attendance.Denied, attendance.UniqueMembers, attendance.RepeatEntries));
        Assert.Equal(new DayCount(day, 2, 2), Assert.Single(attendance.ByDay));
        output.WriteLine($"Online: 4 entries of 2 people (2 repeats), a double scan not recorded, 2 refused scans; dashboard {dashboard.CheckInsToday} people.");
    }

    [Fact]
    public async Task Offline_a_reception_pc_marks_repeats_itself_and_the_server_agrees_after_the_sync()
    {
        var day = DateOnly.FromDateTime(TestTimeProvider.DefaultStart.UtcDateTime).AddDays(12);
        fx.Time.SetToday(day, 9);
        var admin = await fx.AdminAsync();
        var (_, staff) = await fx.StaffAsync(StaffRole.Reception);
        var member = await admin.NewMemberAsync(planMonths: 3, firstName: "Offline");
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception O");
        try
        {
            await station.LoginAsync(staff.Username!, ApiFactory.StaffPassword);
            station.Offline = true;

            var first = await CheckInAtAsync(station, member, day, "09:00:00");
            var twice = await CheckInAtAsync(station, member, day, "09:01:00");
            var back = await CheckInAtAsync(station, member, day, "12:00:00");
            Assert.False(first.IsRepeat);
            Assert.True(twice.SameEntry);
            Assert.Equal(first.Id, twice.Id);
            Assert.Equal(new[] { At(day, "09:00") }, back.EarlierToday);
            Assert.Equal(2, (await station.Api.GetCheckInsAsync(day, day, member.Id)).Count);
            Assert.Equal(3, station.Api.Sync.PendingCount); // the double scan is sent too: the server decides

            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.Equal(0, station.Api.Sync.PendingCount);
            Assert.Empty(station.Api.Sync.Attention);

            var server = await admin.GetCheckInsAsync(day, day, member.Id);
            Assert.Equal(new[] { true, false }, server.Select(c => c.IsRepeat));
            Assert.Equal(new[] { At(day, "09:00") }, server[0].EarlierToday);
            AssertSameMarks(server, await station.Api.GetCheckInsAsync(day, day, member.Id));
            var rows = await Compare.AssertSameAsync(fx, station);
            output.WriteLine($"Offline: 1 entry, a double scan and a repeat on the PC; after the sync the server has the same 2 entries and marks ({rows} rows identical).");
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    [Fact]
    public async Task Two_receptions_offline_and_a_late_scan_end_up_with_the_servers_entries_and_marks()
    {
        var day = DateOnly.FromDateTime(TestTimeProvider.DefaultStart.UtcDateTime).AddDays(14);
        fx.Time.SetToday(day, 8);
        var admin = await fx.AdminAsync();
        var (_, staff1) = await fx.StaffAsync(StaffRole.Reception);
        var (_, staff2) = await fx.StaffAsync(StaffRole.Reception);
        var (desk, _) = await fx.StaffAsync(StaffRole.Reception);
        var both = await admin.NewMemberAsync(planMonths: 3, firstName: "Both");
        var late = await admin.NewMemberAsync(planMonths: 3, firstName: "Late");
        var r1 = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception 1");
        var r2 = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception 2");
        try
        {
            await r1.LoginAsync(staff1.Username!, ApiFactory.StaffPassword);
            await r2.LoginAsync(staff2.Username!, ApiFactory.StaffPassword);
            r1.Offline = true;
            r2.Offline = true;

            // The same member at both desks within 2 minutes: each PC records it (neither knows the other's).
            var atDesk1 = await CheckInAtAsync(r1, both, day, "09:00:00");
            var atDesk2 = await CheckInAtAsync(r2, both, day, "09:01:30");
            Assert.False(atDesk1.IsRepeat || atDesk2.IsRepeat || atDesk2.SameEntry);
            var lateMorning = await CheckInAtAsync(r1, late, day, "10:00:00");
            Assert.False(lateMorning.IsRepeat);
            var backAtDesk2 = await CheckInAtAsync(r2, both, day, "13:00:00");
            Assert.Equal(new[] { At(day, "09:01:30") }, backAtDesk2.EarlierToday); // the PC's own view

            // Reception 2 comes back first. Then "Late" is let in online at 11:00: the server does not know his 10:00 yet.
            r2.Offline = false;
            Assert.True(await r2.Api.Sync.SyncNowAsync());
            fx.Time.SetToday(day, 11);
            var online = await desk.CheckInAsync(new CheckInRequest("Reception 3", Code: late.QrCode));
            Assert.False(online.IsRepeat);

            // Reception 1 comes back: its 09:00 scan is within 2 minutes of Reception 2's entry (the same entry, nothing
            // recorded); its 10:00 entry is recorded as of 10:00, so the 11:00 entry becomes the repeat.
            fx.Time.SetToday(day, 14);
            r1.Offline = false;
            Assert.True(await r1.Api.Sync.SyncNowAsync());
            Assert.True(await r2.Api.Sync.SyncNowAsync());
            Assert.Empty(r1.Api.Sync.Attention);
            Assert.Equal(0, r1.Api.Sync.PendingCount + r2.Api.Sync.PendingCount);

            var serverBoth = await admin.GetCheckInsAsync(day, day, both.Id);
            Assert.Equal(new[] { At(day, "13:00"), At(day, "09:01:30") }, serverBoth.Select(c => c.At));
            Assert.Equal(new[] { At(day, "09:01:30") }, serverBoth[0].EarlierToday);
            var serverLate = await admin.GetCheckInsAsync(day, day, late.Id);
            Assert.Equal(2, serverLate.Count);
            Assert.Equal(new[] { At(day, "11:00"), At(day, "10:00") }, serverLate.Select(c => c.At));
            Assert.Equal(new[] { true, false }, serverLate.Select(c => c.IsRepeat));
            Assert.Equal(new[] { At(day, "10:00") }, serverLate[0].EarlierToday);

            foreach (var station in new[] { r1, r2 })
            {
                AssertSameMarks(serverBoth, await station.Api.GetCheckInsAsync(day, day, both.Id));
                AssertSameMarks(serverLate, await station.Api.GetCheckInsAsync(day, day, late.Id));
                await Compare.AssertSameAsync(fx, station);
            }

            var dashboard = await admin.GetDashboardAsync();
            Assert.Equal((2, 2), (dashboard.CheckInsToday, dashboard.RepeatEntriesToday));
            output.WriteLine("Two receptions offline: the double scan across desks kept once, the late 10:00 entry made the 11:00 one the repeat; server and both PCs identical.");
        }
        finally
        {
            foreach (var station in new[] { r1, r2 })
            {
                await station.DisposeAsync();
                station.DeleteFiles();
            }
        }
    }

    private static DateTime At(DateOnly day, string time) =>
        day.ToDateTime(TimeOnly.Parse(time, System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Utc);

    private Task<CheckInResultDto> CheckInAtAsync(GymApiClient client, MemberDto member, string time)
    {
        fx.Time.Set(new DateTimeOffset(At(fx.Today, time)));
        return client.CheckInAsync(new CheckInRequest("Reception 1", Code: member.QrCode));
    }

    private Task<CheckInResultDto> CheckInAtAsync(StationHarness station, MemberDto member, DateOnly day, string time)
    {
        fx.Time.Set(new DateTimeOffset(At(day, time)));
        return station.Api.CheckInAsync(new CheckInRequest(station.Name, Code: member.QrCode));
    }

    /// <summary>The station lists the server's entries with the same repeat marks and earlier times.</summary>
    internal static void AssertSameMarks(IReadOnlyList<CheckInResultDto> server, IReadOnlyList<CheckInResultDto> station)
    {
        Assert.Equal(server.Select(c => (c.Id, c.At, c.Result, c.IsRepeat)), station.Select(c => (c.Id, c.At, c.Result, c.IsRepeat)));
        for (var i = 0; i < server.Count; i++)
        {
            Assert.Equal(server[i].EarlierToday, station[i].EarlierToday);
        }
    }
}
