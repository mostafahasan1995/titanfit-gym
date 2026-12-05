using System.Net;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception;
using Gym.Reception.Logic;
using Gym.UI;

namespace Gym.Tests.Reception;

/// <summary>What the manager allows reception, as the Reception app applies it (H1), and the fingerprint texts.</summary>
public sealed class ReceptionPermissionsTests
{
    [Theory]
    [InlineData("check-in", PermissionNames.CheckIn)]
    [InlineData("new-member", PermissionNames.MembersCreate)]
    [InlineData("members", PermissionNames.MembersView)]
    [InlineData("private-trainers", PermissionNames.PrivateTrainers)]
    [InlineData("staff-attendance", PermissionNames.StaffAttendance)]
    public void Each_page_needs_its_permission(string pageId, string permission) =>
        Assert.Equal(permission, ReceptionPermissions.ForPage(pageId));

    [Fact]
    public void Every_reception_permission_has_a_page_or_an_action()
    {
        var pages = new[] { "check-in", "new-member", "members", "private-trainers", "staff-attendance" }.Select(ReceptionPermissions.ForPage);
        var actions = new[] { PermissionNames.MembersRenew, PermissionNames.MembersEdit, PermissionNames.MembersQr };

        Assert.Equal(PermissionNames.Reception.OrderBy(n => n, StringComparer.Ordinal), pages.Concat(actions).OfType<string>().OrderBy(n => n, StringComparer.Ordinal));
        Assert.Null(ReceptionPermissions.ForPage("controls"));
    }

    [Fact]
    public void The_receptionist_position_may_do_everything_reception_did_before_H2()
    {
        var receptionist = PermissionRules.Effective(StaffRole.Reception, PermissionNames.ReceptionistDefaults, []);

        Assert.Empty(ReceptionPermissions.Denied(receptionist));
        Assert.True(ReceptionPermissions.Allows(receptionist, PermissionNames.StaffAttendance));
        Assert.False(ReceptionPermissions.Allows(receptionist, PermissionNames.MembersDelete));
    }

    [Fact]
    public void The_position_set_and_the_overrides_decide_not_the_role()
    {
        var position = PermissionNames.ReceptionistDefaults.Where(n => n != PermissionNames.MembersRenew).ToList();
        var access = PermissionRules.Effective(
            StaffRole.Reception, position, [new(PermissionNames.PrivateTrainers, false), new(PermissionNames.MembersDelete, true)]);

        Assert.Equal(new[] { PermissionNames.MembersRenew, PermissionNames.PrivateTrainers }, ReceptionPermissions.Denied(access));
        Assert.True(access.Allows(PermissionNames.MembersDelete));
        Assert.Empty(ReceptionPermissions.Denied(PermissionRules.Effective(StaffRole.Admin, [], [new(PermissionNames.CheckIn, false)])));
        Assert.Equal(PermissionNames.Reception, ReceptionPermissions.Denied(PermissionRules.Effective(StaffRole.Cashier, PermissionNames.CashierDefaults, [])));
        Assert.Equal(PermissionNames.Reception, ReceptionPermissions.Denied(AccessDto.None));

        // A cashier by role given the reception set by his position can do reception's work (any feature to any position).
        Assert.Empty(ReceptionPermissions.Denied(PermissionRules.Effective(StaffRole.Cashier, PermissionNames.ReceptionistDefaults, [])));
    }

    [Fact]
    public void Permissions_are_the_same_when_they_allow_the_same_things()
    {
        var a = PermissionRules.Effective(StaffRole.Reception, PermissionNames.ReceptionistDefaults, []);
        var b = PermissionRules.Effective(null, [.. PermissionNames.ReceptionistDefaults.Reverse()], [new(PermissionNames.MembersQr, true)]);
        var oneOff = PermissionRules.Effective(StaffRole.Reception, PermissionNames.ReceptionistDefaults, [new(PermissionNames.MembersQr, false)]);

        Assert.True(ReceptionPermissions.Same(a, b));
        Assert.False(ReceptionPermissions.Same(a, oneOff));
    }

    [Fact]
    public void A_refusal_by_permission_says_who_decides()
    {
        var refused = new GymApiException(HttpStatusCode.Forbidden, "not_allowed", "Not allowed.");

        Assert.Equal(ReceptionHrText.ErrorNotAllowed.En, ReceptionErrors.Describe(refused, AppLanguage.English));
        Assert.Equal(ReceptionHrText.ErrorNotAllowed.Ar, ReceptionErrors.Describe(refused, AppLanguage.Arabic));
        Assert.Equal(
            ReceptionHrText.ErrorInvalidTemplate.En,
            ReceptionErrors.Describe(new GymApiException(HttpStatusCode.BadRequest, "invalid_template", "Bad template."), AppLanguage.English));
    }

    [Theory]
    [InlineData(0, "Not enrolled", "غير مسجّلة")]
    [InlineData(1, "1 finger enrolled", "إصبع واحد مسجّل")]
    [InlineData(2, "2 fingers enrolled", "إصبعان مسجّلان")]
    [InlineData(4, "4 fingers enrolled", "4 أصابع مسجّلة")]
    public void The_fingerprint_line_counts_the_fingers(int count, string english, string arabic)
    {
        Assert.Equal(english, ReceptionHrText.Enrolment(count, AppLanguage.English));
        Assert.Equal(arabic, ReceptionHrText.Enrolment(count, AppLanguage.Arabic));
    }

    [Fact]
    public void Every_finger_has_a_name_in_both_languages()
    {
        var names = Enum.GetValues<FingerPosition>().Select(ReceptionHrText.FingerName).ToList();

        Assert.Equal(10, names.Select(n => n.En).Distinct().Count());
        Assert.Equal(10, names.Select(n => n.Ar).Distinct().Count());
    }
}
