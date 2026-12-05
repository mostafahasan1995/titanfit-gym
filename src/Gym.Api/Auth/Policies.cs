namespace Gym.Api.Auth;

/// <summary>
/// Authorization policies. Since H2 every endpoint needs a login (<see cref="AnyStaff"/>) and the permission of what it
/// does (<see cref="PermissionFilter.RequirePermission"/>); roles no longer decide (docs/PLAN.md "Dynamic staff, lists and
/// network (H2)").
/// </summary>
internal static class Policies
{
    /// <summary>Any logged-in staff member (an active, not deleted login with a valid token).</summary>
    public const string AnyStaff = "AnyStaff";
}

/// <summary>Claim names in the access token.</summary>
internal static class GymClaims
{
    public const string StaffId = "sub";
    public const string Name = "name";
    public const string Role = "role";
    public const string SecurityStamp = "stamp";
}
