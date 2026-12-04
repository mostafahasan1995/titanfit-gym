using Gym.Contracts;
using Gym.Domain;

namespace Gym.Reception.Logic;

/// <summary>
/// What the manager allows the Reception role (Admin > Permissions, H1), as the Reception app applies it: a page that is
/// not allowed shows a clear message instead of its content, an action that is not allowed is disabled with the reason.
/// No rows means everything is allowed (what reception does today); an admin signed in at reception may do everything.
/// The server checks the same rules (<see cref="PermissionNames.Allows"/>).
/// </summary>
public static class ReceptionPermissions
{
    /// <summary>The permission a sidebar page needs, or null.</summary>
    public static string? ForPage(string pageId) => pageId switch
    {
        "check-in" => PermissionNames.CheckIn,
        "new-member" => PermissionNames.MembersCreate,
        "members" => PermissionNames.MembersView,
        "private-trainers" => PermissionNames.PrivateTrainers,
        "staff-attendance" => PermissionNames.StaffAttendance,
        _ => null,
    };

    public static bool Allows(StaffRole? role, IReadOnlyList<PermissionDto> permissions, string name) =>
        PermissionNames.Allows(role, permissions, name);

    /// <summary>The Reception permissions this role does not have, in the Permissions page order.</summary>
    public static IReadOnlyList<string> Denied(StaffRole? role, IReadOnlyList<PermissionDto> permissions) =>
        PermissionNames.Reception.Where(name => !PermissionNames.Allows(role, permissions, name)).ToList();

    /// <summary>True when both lists allow and forbid the same things (who changed them and when do not matter).</summary>
    public static bool Same(IReadOnlyList<PermissionDto> a, IReadOnlyList<PermissionDto> b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return PermissionNames.Reception.All(name =>
            PermissionNames.Allows(StaffRole.Reception, a, name) == PermissionNames.Allows(StaffRole.Reception, b, name));
    }
}
