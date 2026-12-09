using System.Security.Claims;
using Gym.Api.Auth;

namespace Gym.Api.Endpoints;

internal static class MaintenanceEndpoints
{
    /// <summary>
    /// v0.8 (owner, 2026-12-09): "Reset data" for the test phase, full administrators only, with the own password typed
    /// again. A backup first (nothing deleted when it fails), then all activity deleted in one transaction and a new
    /// database epoch, so the stations clear their copy at their next sync (docs/PLAN.md "v0.8 (owner, 2026-12-09)").
    /// A write like the others (WriteGate: one at a time, the stations get SyncChanged after it).
    /// </summary>
    public static void MapMaintenanceEndpoints(this RouteGroupBuilder api)
    {
        var maintenance = api.MapGroup("/maintenance").WithTags("Maintenance").RequireAuthorization(Policies.AnyStaff);

        // Not tied to the request: closing the Admin app does not stop the reset half way (the deletes are one transaction).
        maintenance.MapPost("/reset-data", (ResetDataRequest request, ClaimsPrincipal user, DataResetService service) =>
            service.ResetAsync(user.StaffId(), request.Password, CancellationToken.None)).RequireAdministrator();
    }
}
