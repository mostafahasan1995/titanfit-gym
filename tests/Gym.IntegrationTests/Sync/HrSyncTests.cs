using System.Net;
using Gym.Client;
using Gym.IntegrationTests.Api;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// H1 on a real Reception station: the staff kiosk works offline on the PC's own copy (cards, national numbers, shifts,
/// permissions), the punches go through the outbox and the server applies them as of their time with the same rules; the
/// station ends up with the server's rows. The permissions the manager sets follow to the PC and are checked there offline.
/// </summary>
public sealed class HrSyncTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_reception_pc_takes_staff_punches_offline_and_the_server_applies_them_with_the_same_rules()
    {
        var day = new DateOnly(2026, 12, 10); // a Thursday
        fx.Time.SetToday(day, 6);
        var admin = await fx.AdminAsync();
        var (_, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var cleaning = (await admin.GetPositionsAsync()).Single(p => p.Code == PositionCodes.Cleaning);
        var morning = (await admin.GetWorkShiftsAsync()).First(s => s.Group == ShiftGroup.Staff);
        var staff = await admin.CreateStaffAsync(new CreateStaffRequest("Cleaner K", StaffType.Other, PositionId: cleaning.Id));
        await admin.UpdateEmploymentAsync(staff.Id, new UpdateEmploymentRequest(cleaning.Id, morning.Id, DayOfWeek.Friday, "03030303031", HiredOn: day.AddDays(-30)));
        var card = await admin.IssueAttendanceCardAsync(staff.Id);

        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception K");
        try
        {
            await station.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            Assert.Equal(5, (await station.Api.GetWorkShiftsAsync()).Count);
            Assert.All(await station.Api.GetPermissionsAsync(), p => Assert.True(p.Allowed));
            Assert.Equal(new TimeOnly(7, 0), (await station.Api.GetHrSettingsAsync()).GymOpensAt);
            station.Offline = true;

            fx.Time.Set(new DateTimeOffset(day.ToDateTime(new TimeOnly(7, 3)), TimeSpan.Zero));
            var inPunch = await station.Api.PunchAsync(new PunchRequest("Reception K", Code: card.Code));
            fx.Time.Set(new DateTimeOffset(day.ToDateTime(new TimeOnly(7, 4)), TimeSpan.Zero));
            var twice = await station.Api.PunchAsync(new PunchRequest("Reception K", NationalNo: "03030303031"));
            fx.Time.Set(new DateTimeOffset(day.ToDateTime(new TimeOnly(15, 30)), TimeSpan.Zero));
            var outPunch = await station.Api.PunchAsync(new PunchRequest("Reception K", Code: card.Code));

            Assert.Equal((PunchOutcome.Recorded, PunchDirection.In, 3), (inPunch.Outcome, inPunch.Punch!.Direction, inPunch.LateMinutes));
            Assert.True(inPunch.Punch.Id < 0, "a punch made offline has a provisional id");
            Assert.Equal((PunchOutcome.SamePunch, inPunch.Punch.Id), (twice.Outcome, twice.Punch!.Id));
            Assert.Equal((PunchOutcome.Recorded, PunchDirection.Out, 30), (outPunch.Outcome, outPunch.Punch!.Direction, outPunch.OvertimeMinutes));
            var today = await station.Api.GetAttendanceTodayAsync();
            Assert.Equal((0, 2), (today.PresentCount, today.Recent.Count(p => p.StaffId == staff.Id)));
            Assert.Equal(3, station.Api.Sync.PendingCount); // the double scan is sent too: the server decides

            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.Equal(0, station.Api.Sync.PendingCount);
            var server = (await admin.GetPunchesAsync(day, day, staff.Id)).OrderBy(p => p.At).ToList();
            Assert.Equal(
                new[] { (PunchDirection.In, new TimeOnly(7, 3)), (PunchDirection.Out, new TimeOnly(15, 30)) },
                server.Select(p => (p.Direction, TimeOnly.FromDateTime(p.At))));
            Assert.All(server, p => Assert.Equal((PunchMethod.QrCard, "Reception K"), (p.Method, p.Station)));
            var month = await admin.GetAttendanceDaysAsync(day, day, staff.Id);
            Assert.Equal((AttendanceDayStatus.Present, 3, 30), (month[0].Status, month[0].LateMinutes, month[0].OvertimeMinutes));

            var serverRows = await Compare.ServerAsync(fx, ModelScope.Reception);
            var stationRows = await Compare.StationAsync(station);
            foreach (var table in new[] { "attendance_punches", "staff_cards", "positions", "work_shifts", "position_permissions", "staff_permissions", "staff" })
            {
                Assert.Equal(serverRows.Single(t => t.Table == table).Rows, stationRows.Single(t => t.Table == table).Rows);
            }

            // The manager unticks the kiosk for reception: the PC gets it and refuses, also offline.
            await admin.SetPermissionsAsync(new SetPermissionsRequest(StaffRole.Reception, [new PermissionSetting(PermissionNames.StaffAttendance, false)]));
            Assert.True(await station.Api.Sync.SyncNowAsync());
            station.Offline = true;
            var refused = await Assert.ThrowsAsync<GymApiException>(() => station.Api.PunchAsync(new PunchRequest("Reception K", Code: card.Code)));
            Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (refused.StatusCode, refused.Code));
            Assert.Equal(0, station.Api.Sync.PendingCount);
            output.WriteLine($"Offline: 3 scans (1 the same punch), sent and applied as 2 punches; {serverRows.Sum(t => t.Rows.Count)} reception rows identical.");
        }
        finally
        {
            station.Offline = false;
            await admin.SetPermissionsAsync(new SetPermissionsRequest(StaffRole.Reception, [new PermissionSetting(PermissionNames.StaffAttendance, true)]));
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }
}
