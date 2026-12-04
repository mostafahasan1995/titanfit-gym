using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>A permission the manager may give or take from the Reception role, with its one-line explanation.</summary>
public sealed record PermissionItem(string Name, LocalText Title, LocalText Explanation);

/// <summary>
/// The Permissions page: the Reception role's grantable permissions (<see cref="PermissionNames.Reception"/>, in that
/// order), what is allowed now (a missing row means allowed), and the save request. Finance has no permission: it is
/// Admin only and never on this list.
/// </summary>
public static class PermissionList
{
    public static IReadOnlyList<PermissionItem> Reception { get; } = PermissionNames.Reception.Select(Item).ToList();

    /// <summary>The finance areas named on the page as Admin only.</summary>
    public static IReadOnlyList<LocalText> AdminOnlyAreas { get; } =
    [
        PermissionsText.Salaries, PermissionsText.Deductions, PermissionsText.Bonuses,
        PermissionsText.PayrollSheets, PermissionsText.ExpensesArea, PermissionsText.ProfitArea,
    ];

    public static PermissionItem Item(string name) => name switch
    {
        PermissionNames.CheckIn => new(name, PermissionsText.CheckIn, PermissionsText.CheckInHint),
        PermissionNames.MembersView => new(name, PermissionsText.MembersView, PermissionsText.MembersViewHint),
        PermissionNames.MembersCreate => new(name, PermissionsText.MembersCreate, PermissionsText.MembersCreateHint),
        PermissionNames.MembersRenew => new(name, PermissionsText.MembersRenew, PermissionsText.MembersRenewHint),
        PermissionNames.MembersEdit => new(name, PermissionsText.MembersEdit, PermissionsText.MembersEditHint),
        PermissionNames.MembersQr => new(name, PermissionsText.MembersQr, PermissionsText.MembersQrHint),
        PermissionNames.PrivateTrainers => new(name, PermissionsText.PrivateTrainers, PermissionsText.PrivateTrainersHint),
        PermissionNames.StaffAttendance => new(name, PermissionsText.StaffAttendance, PermissionsText.StaffAttendanceHint),
        _ => new(name, new LocalText(name, name), new LocalText(name, name)),
    };

    /// <summary>What the Reception role may do now, per name (a missing row means allowed).</summary>
    public static IReadOnlyDictionary<string, bool> Allowed(IReadOnlyList<PermissionDto> permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        return PermissionNames.Reception.ToDictionary(name => name, name => PermissionNames.Allows(StaffRole.Reception, permissions, name), StringComparer.Ordinal);
    }

    /// <summary>The switches as the save request (every grantable name, in the page order).</summary>
    public static SetPermissionsRequest Request(IReadOnlyDictionary<string, bool> allowed)
    {
        ArgumentNullException.ThrowIfNull(allowed);
        return new SetPermissionsRequest(
            StaffRole.Reception,
            PermissionNames.Reception.Select(name => new PermissionSetting(name, !allowed.TryGetValue(name, out var on) || on)).ToList());
    }

    /// <summary>True when a switch differs from what is saved.</summary>
    public static bool HasChanges(IReadOnlyDictionary<string, bool> saved, IReadOnlyDictionary<string, bool> shown)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(shown);
        return PermissionNames.Reception.Any(name =>
            (!saved.TryGetValue(name, out var a) || a) != (!shown.TryGetValue(name, out var b) || b));
    }

    /// <summary>The newest change (who and when), or null when nothing was ever changed.</summary>
    public static PermissionDto? LastChange(IReadOnlyList<PermissionDto> permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        return permissions.Where(p => p.UpdatedAt is not null).OrderByDescending(p => p.UpdatedAt).FirstOrDefault();
    }
}
