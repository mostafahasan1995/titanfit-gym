using System.Security.Claims;
using Gym.Api.Auth;
using Gym.Api.Live;

namespace Gym.Api.Endpoints;

/// <summary>
/// H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the cafeteria stock counts (<c>cafeteria.stock-count</c>;
/// they need the server, like a new item) and the weekly report (<c>reports.weekly</c>).
/// </summary>
internal static class StockCountEndpoints
{
    public static void MapStockCountEndpoints(this RouteGroupBuilder api)
    {
        var counts = api.MapGroup("/stock-counts").WithTags("Cafeteria")
            .RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.CafeteriaStockCount);

        counts.MapGet("/", (DateOnly? from, DateOnly? to, StockCountService service, CancellationToken ct) => service.ListAsync(from, to, ct));

        counts.MapPost("/", async (StartStockCountRequest request, ClaimsPrincipal user, StockCountService service, CancellationToken ct) =>
        {
            var count = await service.StartAsync(request, user.StaffId(), ct);
            return Results.Created($"/api/stock-counts/{count.Id}", count);
        });

        counts.MapGet("/{id:int}", (int id, StockCountService service, CancellationToken ct) => service.GetAsync(id, ct));

        counts.MapPut("/{id:int}/lines/{productId:int}", (int id, int productId, SetCountedQuantityRequest request, ClaimsPrincipal user, StockCountService service, CancellationToken ct) =>
            service.SetCountedAsync(id, productId, request, user.StaffId(), ct));

        // The differences become stock movements ("count adjustment"); every till gets them by the sync.
        counts.MapPost("/{id:int}/apply", async (int id, ApplyStockCountRequest request, ClaimsPrincipal user, StockCountService service, StockService stock, LiveUpdates live, CancellationToken ct) =>
        {
            var (count, products) = await service.ApplyAsync(id, request, user.StaffId(), ct);
            if (products.Count > 0)
            {
                await live.StockChangedAsync(await stock.GetLevelsAsync(products, lowOnly: false, ct));
            }

            return count;
        });

        counts.MapPost("/{id:int}/cancel", (int id, ClaimsPrincipal user, StockCountService service, CancellationToken ct) =>
            service.CancelAsync(id, user.StaffId(), ct));

        api.MapGet("/reports/weekly", (DateOnly? date, WeeklyReportService service, GymClock clock, CancellationToken ct) => service.GetAsync(date ?? clock.Today, ct))
            .WithTags("Reports").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.ReportsWeekly);
    }
}
