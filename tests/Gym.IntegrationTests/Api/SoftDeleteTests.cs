using System.Net;
using Gym.Client;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// H2 soft delete on the real API and PostgreSQL (docs/PLAN.md "Dynamic staff, lists and network (H2)"): a deleted member
/// is hidden, refused at check-in (logged), still counted in the reports and restored; a deleted staff member cannot sign
/// in, his kiosk scans are not recorded, his past pay stays; both audited, both need their permission.
/// </summary>
public sealed class SoftDeleteTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_deleted_member_is_hidden_refused_at_the_door_counted_in_the_reports_and_restored()
    {
        var admin = await fx.AdminAsync();
        var (reception, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var member = await reception.NewMemberAsync(firstName: "Deleted", lastName: "Tester" + Guid.NewGuid().ToString("N")[..4]);
        var paid = (await admin.GetSubscriptionReportAsync(fx.Today, fx.Today)).Total;

        // Reception may not delete until the manager allows it.
        var refused = await Assert.ThrowsAsync<GymApiException>(() => reception.DeleteMemberAsync(member.Id, "duplicate"));
        Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (refused.StatusCode, refused.Code));
        await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([new(PermissionNames.MembersDelete, true)]));

        var deleted = await reception.DeleteMemberAsync(member.Id, "duplicate");
        Assert.True(deleted.IsDeleted);
        Assert.Equal(("duplicate", receptionist.Id, receptionist.FullName), (deleted.Deleted!.Note, deleted.Deleted.ById, deleted.Deleted.By));
        Assert.DoesNotContain((await reception.SearchMembersAsync(member.LastName)).Items, m => m.Id == member.Id);
        var inDeleted = (await reception.SearchDeletedMembersAsync(member.LastName)).Items.Single(m => m.Id == member.Id);
        Assert.True(inDeleted.IsDeleted);

        // At the door: a red result, logged, never let in.
        var door = await reception.CheckInAsync(new CheckInRequest("Reception 1", MemberNo: member.MemberNo));
        Assert.Equal((CheckInResult.MemberDeleted, false), (door.Result, door.Admitted));
        Assert.Contains(await admin.GetCheckInsAsync(fx.Today, fx.Today, member.Id), c => c.Result == CheckInResult.MemberDeleted);

        // His payment stays in the reports.
        Assert.Equal(paid, (await admin.GetSubscriptionReportAsync(fx.Today, fx.Today)).Total);

        var restored = await reception.RestoreMemberAsync(member.Id);
        Assert.False(restored.IsDeleted);
        Assert.Contains((await reception.SearchMembersAsync(member.LastName)).Items, m => m.Id == member.Id);
        Assert.True((await reception.CheckInAsync(new CheckInRequest("Reception 1", MemberNo: member.MemberNo))).Admitted);

        var log = await admin.GetAuditLogAsync(entity: "member", entityId: member.Id.ToString());
        Assert.Equal(new[] { "member.restore", "member.delete" }, log.Select(a => a.Action));
        Assert.Equal(("duplicate", receptionist.FullName), (log[1].Note, log[1].StaffName));
    }

    [Fact]
    public async Task A_deleted_staff_member_cannot_sign_in_his_scans_are_not_recorded_and_his_past_stays()
    {
        var admin = await fx.AdminAsync();
        var (cashier, staff) = await fx.StaffAsync(StaffRole.Cashier);
        var card = await admin.IssueAttendanceCardAsync(staff.Id);
        Assert.Equal(PunchOutcome.Recorded, (await admin.PunchAsync(new PunchRequest("Admin desk", Code: card.Code))).Outcome);

        var deleted = await admin.DeleteStaffAsync(staff.Id, "left");
        Assert.True(deleted.IsDeleted);
        Assert.False(deleted.IsActive);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Assert.ThrowsAsync<GymApiException>(() => cashier.GetMeAsync())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Assert.ThrowsAsync<GymApiException>(() => fx.Anonymous().LoginAsync(staff.Username!, ApiFactory.StaffPassword))).StatusCode);
        fx.Time.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(PunchOutcome.StaffDeleted, (await admin.PunchAsync(new PunchRequest("Admin desk", Code: card.Code))).Outcome);
        Assert.Single(await admin.GetPunchesAsync(fx.Today, fx.Today, staff.Id));

        Assert.DoesNotContain(await admin.GetStaffAsync(), s => s.Id == staff.Id);
        Assert.DoesNotContain(await admin.GetEmployeesAsync(), e => e.Staff.Id == staff.Id);
        Assert.Contains(await admin.GetDeletedStaffAsync(), s => s.Id == staff.Id && s.Deleted!.Note == "left" && s.Deleted.By == "Owner");
        Assert.Equal(fx.Today, (await admin.GetEmployeeAsync(staff.Id)).EndedOn);

        // This month's payroll still has him (his days until today).
        var payroll = await admin.GetPayrollAsync(fx.Today.Year, fx.Today.Month);
        Assert.Contains(payroll.Lines, l => l.StaffId == staff.Id);

        var restored = await admin.RestoreStaffAsync(staff.Id);
        Assert.False(restored.IsDeleted);
        Assert.False(restored.IsActive);
        Assert.Contains(await admin.GetStaffAsync(), s => s.Id == staff.Id);
        Assert.Equal(new[] { "staff.restore", "staff.delete" }, (await admin.GetAuditLogAsync(entity: "staff", entityId: staff.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))).Select(a => a.Action));

        // Made active again, he signs in with his old password.
        await admin.UpdateStaffAsync(staff.Id, new UpdateStaffRequest(restored.FullName, restored.Type, IsActive: true, Username: restored.Username, Role: restored.Role));
        await fx.Anonymous().LoginAsync(staff.Username!, ApiFactory.StaffPassword);
    }

    [Fact]
    public async Task The_last_admin_cannot_be_deleted_and_reception_may_not_delete_staff()
    {
        var admin = await fx.AdminAsync();
        var me = await admin.GetMeAsync();
        var last = await Assert.ThrowsAsync<GymApiException>(() => admin.DeleteStaffAsync(me.Id));
        Assert.Equal("last_admin", last.Code);

        var reception = await fx.ReceptionAsync();
        var refused = await Assert.ThrowsAsync<GymApiException>(() => reception.DeleteStaffAsync(me.Id));
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }
}
