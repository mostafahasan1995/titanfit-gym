using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Tests.H2;

/// <summary>The sample API follows the H2 rules, so the stage 2 screens can be built and screenshotted on it.</summary>
public sealed class SampleAccessTests
{
    [Fact]
    public async Task The_sample_logins_have_their_positions_permissions()
    {
        var api = new SampleGymApi(new DateOnly(2026, 12, 5));

        var sara = await api.LoginAsync("sara", SampleGymApi.SamplePassword);
        Assert.Equal(PermissionNames.ReceptionistDefaults.Order(), sara.Access!.Permissions.Order());
        var ahmad = await api.LoginAsync("ahmad", SampleGymApi.SamplePassword);
        Assert.Equal(PermissionNames.CashierDefaults.Order(), ahmad.Access!.Permissions.Order());
        var hiba = await api.LoginAsync("hiba", SampleGymApi.SamplePassword);
        Assert.True(hiba.Access!.Allows(PermissionNames.CafeteriaStockCount));
        var rana = await api.LoginAsync("rana", SampleGymApi.SamplePassword);
        Assert.True(rana.Access!.Allows(PermissionNames.MembersDelete));
        var admin = await api.LoginAsync("admin", SampleGymApi.SamplePassword);
        Assert.True(admin.Access!.IsAdministrator);

        var sets = await api.GetPositionPermissionsAsync();
        Assert.True(sets.Single(p => p.Code == PositionCodes.Administrator).IsAdministrator);
        Assert.Contains(PermissionNames.ReportsWeekly, sets.Single(p => p.Code == PositionCodes.Supervisor).Permissions);
        Assert.Equal(PermissionCatalog.All.Count, (await api.GetPermissionCatalogAsync()).Count);
    }

    [Fact]
    public async Task A_change_of_a_position_or_an_override_changes_the_access_at_once_and_is_audited()
    {
        var api = new SampleGymApi(new DateOnly(2026, 12, 5));
        await api.LoginAsync("admin", SampleGymApi.SamplePassword);
        var changes = new List<PermissionsChangedEvent>();
        api.Live.PermissionsChanged += changes.Add;
        var receptionist = (await api.GetPositionPermissionsAsync()).Single(p => p.Code == PositionCodes.Receptionist);

        await api.SetPositionPermissionsAsync(receptionist.PositionId, new SetPositionPermissionsRequest([PermissionNames.AppReception, PermissionNames.CheckIn]));
        await api.SetStaffPermissionsAsync(2, new SetStaffPermissionsRequest([new(PermissionNames.FinancePayroll, true)]));

        var sara = await api.GetStaffPermissionsAsync(2);
        Assert.Equal(new[] { PermissionNames.AppReception, PermissionNames.CheckIn, PermissionNames.FinancePayroll }, sara.Effective.Permissions);
        Assert.Equal(2, changes.Count);
        Assert.Equal(new[] { "permissions.staff", "permissions.position" }, (await api.GetAuditLogAsync()).Take(2).Select(a => a.Action));
        var administrator = (await api.GetPositionPermissionsAsync()).Single(p => p.IsAdministrator).PositionId;
        var refused = await Assert.ThrowsAsync<GymApiException>(() => api.SetPositionPermissionsAsync(administrator, new SetPositionPermissionsRequest([])));
        Assert.Equal("administrator_has_all", refused.Code);

        // The H1 page still works: it changes the Receptionist position.
        await api.SetPermissionsAsync(new SetPermissionsRequest(StaffRole.Reception, [new PermissionSetting(PermissionNames.MembersView, true)]));
        Assert.True((await api.GetPermissionsAsync()).Single(p => p.Name == PermissionNames.MembersView).Allowed);
        await api.LoginAsync("sara", SampleGymApi.SamplePassword);
        Assert.True((await api.GetMyAccessAsync()).Allows(PermissionNames.MembersView));
    }

    [Fact]
    public async Task Deleted_members_and_staff_are_hidden_refused_and_restored()
    {
        var api = new SampleGymApi(new DateOnly(2026, 12, 5));
        await api.LoginAsync("admin", SampleGymApi.SamplePassword);

        var deleted = Assert.Single((await api.SearchDeletedMembersAsync()).Items);
        Assert.True(deleted.IsDeleted);
        Assert.DoesNotContain((await api.SearchMembersAsync(pageSize: 200)).Items, m => m.Id == deleted.Id);
        Assert.Equal("سجل مكرر", (await api.GetMemberAsync(deleted.Id)).Deleted!.Note);
        Assert.Equal(CheckInResult.MemberDeleted, (await api.CheckInAsync(new CheckInRequest("Reception 1", MemberNo: deleted.MemberNo))).Result);
        Assert.Contains(await api.GetDeletedStaffAsync(), s => s.Id == 18);
        Assert.DoesNotContain(await api.GetStaffAsync(), s => s.Id == 18);

        var member = (await api.SearchMembersAsync()).Items[0];
        await api.DeleteMemberAsync(member.Id, "test");
        Assert.Equal(2, (await api.SearchDeletedMembersAsync()).Total);
        Assert.False((await api.RestoreMemberAsync(member.Id)).IsDeleted);

        var gone = await api.DeleteStaffAsync(6, "left");
        Assert.True(gone.IsDeleted);
        Assert.False(gone.IsActive);
        Assert.Equal(PunchOutcome.StaffDeleted, (await api.PunchAsync(new PunchRequest("Reception 1", Code: (await api.IssueAttendanceCardAsync(6)).Code))).Outcome);
        Assert.False((await api.RestoreStaffAsync(6)).IsDeleted);
        Assert.Contains(await api.GetAuditLogAsync(entity: "staff", entityId: "6"), a => a.Action == "staff.delete" && a.Note == "left");
    }
}
