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
        sync.MapGet("/changes", (string scope, long? since, int? limit, ClaimsPrincipal user, ChangeFeedService feed, CancellationToken ct) =>
        {
            EnsureScope(user, scope);
            return feed.GetChangesAsync(scope, since ?? 0, limit ?? ChangeFeedService.DefaultPageSize, ct);
        });

        // A station's queued operations, in order; each is applied once (its id), refused ones come back with their code.
        sync.MapPost("/push", async (SyncPushRequest request, ClaimsPrincipal user, SyncApplyService applier, StockService stock, LiveUpdates live, CancellationToken ct) =>
        {
            EnsureScope(user, request.Scope);
            var result = await applier.PushAsync(request, user.StaffId(), user.Role(), ct);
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

        var alerts = api.MapGroup("/alerts").WithTags("Sync").RequireAuthorization(Policies.Admin);
        alerts.MapGet("/", (bool? all, AlertService service, CancellationToken ct) => service.ListAsync(all ?? false, ct));
        alerts.MapPost("/{id:long}/resolve", async (long id, ClaimsPrincipal user, AlertService service, CancellationToken ct) =>
        {
            await service.ResolveAsync(id, user.StaffId(), ct);
            return Results.NoContent();
        });
    }

    /// <summary>A Reception PC (Reception or Admin login) reads the reception data, a Cafeteria PC (Cashier or Admin) the cafeteria data.</summary>
    private static void EnsureScope(ClaimsPrincipal user, string? scope)
    {
        if (!SyncScopeNames.IsValid(scope))
        {
            throw new DomainException("invalid_scope", $"Unknown sync scope '{scope}'.");
        }

        var allowed = user.IsAdmin()
            || (scope == SyncScopeNames.Reception && user.IsInRole(GymRoles.Reception))
            || (scope == SyncScopeNames.Cafeteria && user.IsInRole(GymRoles.Cashier));
        if (!allowed)
        {
            throw new ForbiddenException("not_allowed", "This login may not read this station's data.");
        }
    }
}
