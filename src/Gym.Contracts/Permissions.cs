namespace Gym.Contracts;

/// <summary>
/// What the manager may allow or forbid the Reception role (Admin > Permissions, H1). Everything is allowed by default
/// (what reception can do today, plus the staff attendance kiosk), so nothing changes until he unticks something.
/// Finance (salaries, deductions, bonuses, payroll, expenses, profit) is Admin only and has no permission: it can never
/// be granted. The server checks them, and the stations too (also offline, from their copy).
/// </summary>
public static class PermissionNames
{
    /// <summary>Check members in (Reception > Check-in).</summary>
    public const string CheckIn = "check-in";

    /// <summary>The Members page: search and member details.</summary>
    public const string MembersView = "members.view";

    /// <summary>New member (with the first payment).</summary>
    public const string MembersCreate = "members.create";

    /// <summary>Renew a membership (take the payment).</summary>
    public const string MembersRenew = "members.renew";

    /// <summary>Change a member's data, phone, photo and fingerprints.</summary>
    public const string MembersEdit = "members.edit";

    /// <summary>Show, print and reissue a member's QR code.</summary>
    public const string MembersQr = "members.qr";

    /// <summary>Private trainers: the service payment, client links, trainer or regular.</summary>
    public const string PrivateTrainers = "private-trainers";

    /// <summary>The staff attendance kiosk at reception (every employee punches there, the receptionist too).</summary>
    public const string StaffAttendance = "staff-attendance";

    /// <summary>The Reception role's permissions, in the order the Permissions page lists them.</summary>
    public static IReadOnlyList<string> Reception { get; } =
        [CheckIn, MembersView, MembersCreate, MembersRenew, MembersEdit, MembersQr, PrivateTrainers, StaffAttendance];

    /// <summary>Only the Reception role's own names can be set; Admin can always do everything.</summary>
    public static bool IsGrantable(StaffRole role, string name) => role == StaffRole.Reception && Reception.Contains(name);

    /// <summary>
    /// Whether <paramref name="role"/> may do <paramref name="name"/>: an admin always; reception unless the manager
    /// unticked it (a missing row means allowed); any other role never.
    /// </summary>
    public static bool Allows(StaffRole? role, IEnumerable<PermissionDto> permissions, string name)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        return role switch
        {
            StaffRole.Admin => true,
            StaffRole.Reception => Reception.Contains(name)
                && permissions.FirstOrDefault(p => p.Role == StaffRole.Reception && p.Name == name)?.Allowed != false,
            _ => false,
        };
    }
}

/// <summary>Whether a role may do something (<see cref="PermissionNames"/>), who changed it last and when.</summary>
public sealed record PermissionDto(StaffRole Role, string Name, bool Allowed, string? UpdatedBy = null, DateTime? UpdatedAt = null);

public sealed record PermissionSetting(string Name, bool Allowed);

/// <summary>Sets a role's permissions (only <see cref="StaffRole.Reception"/>; an unknown name: <c>invalid_permission</c>).</summary>
public sealed record SetPermissionsRequest(StaffRole Role, IReadOnlyList<PermissionSetting> Permissions);
