using System.Globalization;
using System.Security.Claims;

namespace Gym.Api.Auth;

internal static class CurrentUser
{
    public static int StaffId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(GymClaims.StaffId), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : throw new InvalidOperationException("The request has no logged-in staff member.");

    /// <summary>The login's role from the token (H2: only Admin means something; null when none).</summary>
    public static StaffRole? Role(this ClaimsPrincipal user) =>
        Enum.TryParse<StaffRole>(user.FindFirstValue(GymClaims.Role), out var role) ? role : null;

    /// <summary>The login's effective permissions (H2), from the database (a change applies at once).</summary>
    public static async Task<AccessDto> AccessAsync(this HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.Items.TryGetValue(AccessKey, out var cached) && cached is AccessDto known)
        {
            return known;
        }

        var access = await http.RequestServices.GetRequiredService<PermissionService>().AccessAsync(http.User.StaffId(), http.RequestAborted);
        http.Items[AccessKey] = access;
        return access;
    }

    /// <summary>Whether the login has <paramref name="name"/> (H2).</summary>
    public static async Task<bool> AllowsAsync(this HttpContext http, string name) => (await http.AccessAsync()).Allows(name);

    private const string AccessKey = "gym.access";
}
