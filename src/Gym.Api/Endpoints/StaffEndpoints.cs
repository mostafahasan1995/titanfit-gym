using System.Security.Claims;
using Gym.Api.Auth;
using Gym.Api.Live;
using Gym.Infrastructure.Storage;

namespace Gym.Api.Endpoints;

internal static class StaffEndpoints
{
    public static void MapStaffEndpoints(this RouteGroupBuilder api)
    {
        var staff = api.MapGroup("/staff").WithTags("Staff").RequireAuthorization(Policies.AnyStaff);

        // H2: the deleted staff are left out, unless deleted=true (only them, with who deleted them).
        staff.MapGet("/", (StaffType? type, bool? includeInactive, bool? deleted, StaffService service, CancellationToken ct) =>
            service.ListAsync(type, includeInactive ?? true, ct, deleted ?? false)).RequirePermission(PermissionNames.AppAdmin, PermissionNames.Staff);

        staff.MapGet("/{id:int}", (int id, StaffService service, CancellationToken ct) => service.GetAsync(id, ct))
            .RequirePermission(PermissionNames.AppAdmin, PermissionNames.Staff);

        staff.MapPost("/", async (CreateStaffRequest request, StaffService service, LiveUpdates live, CancellationToken ct) =>
        {
            var created = await service.CreateAsync(request, ct);
            await live.PermissionsChangedAsync(staffId: created.Id);
            return Results.Created($"/api/staff/{created.Id}", created);
        }).RequirePermission(PermissionNames.Staff);

        staff.MapPut("/{id:int}", async (int id, UpdateStaffRequest request, StaffService service, LiveUpdates live, CancellationToken ct) =>
        {
            var updated = await service.UpdateAsync(id, request, ct);
            await live.PermissionsChangedAsync(staffId: id);
            return updated;
        }).RequirePermission(PermissionNames.Staff);

        staff.MapPost("/{id:int}/password", async (int id, ResetPasswordRequest request, StaffService service, CancellationToken ct) =>
        {
            await service.ResetPasswordAsync(id, request.NewPassword, ct);
            return Results.NoContent();
        }).RequirePermission(PermissionNames.Staff);

        // H2: soft delete (inactive, last day, login revoked, history kept) and restore; audited. The last admin: last_admin.
        staff.MapPost("/{id:int}/delete", async (int id, DeleteRequest? request, ClaimsPrincipal user, StaffService service, LiveUpdates live, CancellationToken ct) =>
        {
            if (await service.DeleteAsync(id, request?.Note, user.StaffId(), ct))
            {
                await live.PermissionsChangedAsync(staffId: id);
            }

            return await service.GetAsync(id, ct);
        }).RequirePermission(PermissionNames.StaffDelete);

        staff.MapPost("/{id:int}/restore", async (int id, ClaimsPrincipal user, StaffService service, CancellationToken ct) =>
        {
            await service.RestoreAsync(id, user.StaffId(), ct);
            return await service.GetAsync(id, ct);
        }).RequirePermission(PermissionNames.StaffDelete);

        // v0.8: the staff photo (webcam or file in the Admin app). Body: the image bytes with Content-Type image/jpeg or
        // image/png (max 5 MB), like a member photo. A deleted staff member keeps his photo. The Reception PCs download it
        // with the sync (app.reception) for the attendance kiosk card, also offline.
        staff.MapPut("/{id:int}/photo", async (int id, HttpRequest request, StaffService service, PhotoStore photos, CancellationToken ct) =>
        {
            var extension = PhotoStore.ExtensionFor(request.ContentType)
                ?? throw new DomainException("unsupported_photo_type", "Send the photo as image/jpeg or image/png.");
            if (request.ContentLength > PhotoStore.MaxBytes)
            {
                throw new DomainException("photo_too_large", "The photo can be at most 5 MB.");
            }

            await service.EnsureExistsAsync(id, ct);
            var file = await photos.SaveStaffAsync(id, request.Body, extension, ct);
            photos.Delete(await service.SetPhotoAsync(id, file, ct));
            return await service.GetAsync(id, ct);
        }).RequirePermission(PermissionNames.Staff);

        staff.MapDelete("/{id:int}/photo", async (int id, StaffService service, PhotoStore photos, CancellationToken ct) =>
        {
            photos.Delete(await service.RemovePhotoAsync(id, ct));
            return await service.GetAsync(id, ct);
        }).RequirePermission(PermissionNames.Staff);

        staff.MapGet("/{id:int}/photo", async (int id, StaffService service, PhotoStore photos, CancellationToken ct) =>
        {
            var path = photos.GetPath(await service.GetPhotoFileAsync(id, ct));
            return path is null ? Results.NotFound() : Results.File(path, PhotoStore.ContentTypeFor(path));
        }).RequirePermission(PermissionNames.AppAdmin, PermissionNames.Staff, PermissionNames.AppReception, PermissionNames.StaffAttendance);

        // Club trainers' monthly ratings (1-5 stars + note). Setting a month again replaces that month's rating.
        staff.MapGet("/{id:int}/ratings", (int id, StaffService service, CancellationToken ct) => service.GetRatingsAsync(id, ct))
            .RequirePermission(PermissionNames.Staff);

        staff.MapPut("/{id:int}/ratings/{year:int}/{month:int}", (int id, int year, int month, SetRatingRequest request, ClaimsPrincipal user, StaffService service, CancellationToken ct) =>
            service.SetRatingAsync(id, year, month, request, user.StaffId(), ct)).RequirePermission(PermissionNames.Staff);

        staff.MapGet("/ratings", (int year, int month, StaffService service, CancellationToken ct) => service.GetMonthRatingsAsync(year, month, ct))
            .RequirePermission(PermissionNames.Staff);

        // H2: the audit log (deletes, restores, permission changes).
        api.MapGet("/audit-log", (DateTime? from, DateTime? to, string? entity, string? entityId, AuditService service, CancellationToken ct) =>
            service.ListAsync(from, to, entity, entityId, ct))
            .WithTags("Staff").RequireAuthorization(Policies.AnyStaff)
            .RequirePermission(PermissionNames.Permissions, PermissionNames.MembersDelete, PermissionNames.StaffDelete);
    }
}
