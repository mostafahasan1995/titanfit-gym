using Gym.Contracts;
using Gym.Domain;

namespace Gym.Reception.Logic;

/// <summary>
/// What the manager allows a login (H2: his position's permissions ± his overrides), as the Reception app applies it: a
/// page that is not allowed shows a clear message instead of its content, an action that is not allowed is disabled with
/// the reason. A full administrator may do everything. The server checks the same rules (<see cref="PermissionRules"/>).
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

    /// <summary>
    /// Whether the login may open a sidebar page (H2; v0.8 part 4): a Reception page by its permission (<see cref="ForPage"/>);
    /// a page of the Management group (the Admin pages) by the permission that opens it in the Admin app.
    /// </summary>
    public static bool CanOpenPage(string pageId, AccessDto access)
    {
        ArgumentNullException.ThrowIfNull(access);
        return Gym.Admin.StationManagement.Contains(pageId)
            ? Gym.Admin.StationManagement.CanOpen(pageId, access)
            : ForPage(pageId) is not { } name || access.Allows(name);
    }

    public static bool Allows(AccessDto access, string name)
    {
        ArgumentNullException.ThrowIfNull(access);
        return access.Allows(name);
    }

    /// <summary>The H1 reception permissions this login does not have, in the H1 Permissions page order.</summary>
    public static IReadOnlyList<string> Denied(AccessDto access)
    {
        ArgumentNullException.ThrowIfNull(access);
        return PermissionNames.Reception.Where(name => !access.Allows(name)).ToList();
    }

    /// <summary>True when both allow and forbid the same things.</summary>
    public static bool Same(AccessDto a, AccessDto b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return PermissionCatalog.Names.All(name => a.Allows(name) == b.Allows(name));
    }
}
