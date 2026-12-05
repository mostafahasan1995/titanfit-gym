using System.Security.Claims;
using Gym.Api.Auth;
using Gym.Api.Live;
using Gym.Infrastructure.Sync;

namespace Gym.Api.Endpoints;

/// <summary>
/// The stations' sync (docs/PLAN.md, "Local-first storage and sync"): the change feed they pull into their local database,
/// the outbox operations they push, and the admin's alerts.
/// </summary>
internal static class SyncEndpoints
{
    public static void MapSyncEndpoints(this RouteGroupBuilder api)
    {
        var sync = api.MapGroup("/sync").WithTags("Sync").RequireAuthorization(Policies.AnyStaff);

        // The rows of a scope changed after "since", in version order, a page at a time (next = the next since).
        sync.MapGet("/changes", async (string scope, long? since, int? limit, HttpContext http, ChangeFeedService feed, CancellationToken ct) =>
        {
            await EnsureScopeAsync(http, scope);
            return await feed.GetChangesAsync(scope, since ?? 0, limit ?? ChangeFeedService.DefaultPageSize, ct);
        });

        // A station's queued operations, in order; each is applied once (its id), refused ones come back with their code.
        sync.MapPost("/push", async (SyncPushRequest request, HttpContext http, SyncApplyService applier, StockService stock, LiveUpdates live, CancellationToken ct) =>
        {
            await EnsureScopeAsync(http, request.Scope);
            var result = await applier.PushAsync(request, http.User.StaffId(), ct);
            foreach (var (memberId, kind) in result.Effects.Members.Distinct())
            {
                await live.MemberChangedAsync(memberId, kind);
            }

            foreach (var checkIn in result.Effects.CheckIns)
            {
                await live.CheckInAsync(checkIn);
            }

            foreach (var receipt in result.Effects.Receipts)
            {
                await live.SaleCompletedAsync(receipt);
            }

            foreach (var punch in result.Effects.Punches)
            {
                await live.StaffPunchedAsync(punch);
            }

            if (result.Effects.Products.Count > 0)
            {
                await live.StockChangedAsync(await stock.GetLevelsAsync(result.Effects.Products.ToList(), lowOnly: false, ct));
            }

            return result.Response;
        });

        var alerts = api.MapGroup("/alerts").WithTags("Sync").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Dashboard);
        alerts.MapGet("/", (bool? all, AlertService service, CancellationToken ct) => service.ListAsync(all ?? false, ct));
        alerts.MapPost("/{id:long}/resolve", async (long id, ClaimsPrincipal user, AlertService service, CancellationToken ct) =>
        {
            await service.ResolveAsync(id, user.StaffId(), ct);
            return Results.NoContent();
        });
    }

    /// <summary>A Reception PC needs <c>app.reception</c>, a Cafeteria PC <c>app.cafeteria</c> (H2; a full administrator has both).</summary>
    private static async Task EnsureScopeAsync(HttpContext http, string? scope)
    {
        if (!SyncScopeNames.IsValid(scope))
        {
            throw new DomainException("invalid_scope", $"Unknown sync scope '{scope}'.");
        }

        if (!await http.AllowsAsync(PermissionService.ForScope(scope)))
        {
            throw new ForbiddenException("not_allowed", "This login may not read this station's data.");
        }
    }
}
