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

        builder.WithMetadata(new RequiredPermissions(names));
        return builder.AddEndpointFilter(async (context, next) =>
        {
            var access = await context.HttpContext.AccessAsync();
            if (!names.Any(access.Allows))
            {
                throw new ForbiddenException("not_allowed", "The manager has not allowed this for this login.");
            }

            return await next(context);
        });
    }
}

/// <summary>
/// v0.8: endpoints only a full administrator may call (no permission can be granted for them: "Reset data"). Answers 403
/// <c>not_allowed</c> to everyone else; the metadata <see cref="AdministratorOnly"/> says so (the tests list it).
/// </summary>
internal static class AdministratorFilter
{
    public static TBuilder RequireAdministrator<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.WithMetadata(new AdministratorOnly());
        return builder.AddEndpointFilter(async (context, next) =>
        {
            var access = await context.HttpContext.AccessAsync();
            if (!access.IsAdministrator)
            {
                throw new ForbiddenException("not_allowed", "Only a full administrator can do this.");
            }

            return await next(context);
        });
    }
}

/// <summary>v0.8: the endpoint is for full administrators only (endpoint metadata).</summary>
public sealed record AdministratorOnly;

/// <summary>The permissions an endpoint needs (any of them), as endpoint metadata (the tests list every endpoint's).</summary>
public sealed record RequiredPermissions(IReadOnlyList<string> Names);
