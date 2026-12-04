namespace Gym.Api.Auth;

/// <summary>
/// The reception permissions the manager set (H1, Admin > Permissions): an endpoint that needs one answers 403
/// <c>not_allowed</c> to a Reception login without it. Admin can always do everything.
/// </summary>
internal static class PermissionFilter
{
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string name)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            await http.RequestServices.GetRequiredService<PermissionService>().EnsureAsync(http.User.Role(), name, http.RequestAborted);
            return await next(context);
        });
}
