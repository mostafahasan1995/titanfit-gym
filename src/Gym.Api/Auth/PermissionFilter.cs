namespace Gym.Api.Auth;

/// <summary>
/// The permissions of H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)"): an endpoint that needs some answers 403
/// <c>not_allowed</c> unless the login has any of them (a full administrator has all). Checked against the database on
/// each request, so a change of a position's set or an override applies at once.
/// </summary>
internal static class PermissionFilter
{
    /// <summary>Lets the request through when the login has any of <paramref name="names"/>.</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, params string[] names)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(names);
        if (names.Length == 0)
        {
            throw new ArgumentException("Name at least one permission.", nameof(names));
        }

        return builder.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            await http.RequestServices.GetRequiredService<PermissionService>().EnsureAnyAsync(http.User.StaffId(), names, http.RequestAborted);
            return await next(context);
        });
    }
}
