using System.Security.Claims;
using Gym.Api.Auth;

namespace Gym.Api.Endpoints;

/// <summary>
/// The dynamic lists of H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)", decision 4): reading a list needs a
/// login, changing one <see cref="PermissionNames.Lists"/>; the recurring pay rules <see cref="PermissionNames.FinancePay"/>;
/// a staff member's custom field values <see cref="PermissionNames.Staff"/> (a member's travel with the member).
/// </summary>
internal static class ListEndpoints
{
    public static void MapListEndpoints(this RouteGroupBuilder api)
    {
        var lists = api.MapGroup("/lists").WithTags("Lists").RequireAuthorization(Policies.AnyStaff);

        lists.MapGet("/" + ListNames.PayItemTypes, (bool? includeInactive, ListService service, CancellationToken ct) =>
            service.PayItemTypesAsync(includeInactive ?? false, ct));
        lists.MapPost("/" + ListNames.PayItemTypes, async (SavePayItemTypeRequest request, ListService service, CancellationToken ct) =>
            Results.Created($"/api/lists/{ListNames.PayItemTypes}", await service.CreatePayItemTypeAsync(request, ct))).RequirePermission(PermissionNames.Lists);
        lists.MapPut("/" + ListNames.PayItemTypes + "/{id:int}", (int id, SavePayItemTypeRequest request, ListService service, CancellationToken ct) =>
            service.UpdatePayItemTypeAsync(id, request, ct)).RequirePermission(PermissionNames.Lists);

        lists.MapGet("/" + ListNames.LeaveTypes, (bool? includeInactive, ListService service, CancellationToken ct) =>
            service.LeaveTypesAsync(includeInactive ?? false, ct));
        lists.MapPost("/" + ListNames.LeaveTypes, async (SaveLeaveTypeRequest request, ListService service, CancellationToken ct) =>
            Results.Created($"/api/lists/{ListNames.LeaveTypes}", await service.CreateLeaveTypeAsync(request, ct))).RequirePermission(PermissionNames.Lists);
        lists.MapPut("/" + ListNames.LeaveTypes + "/{id:int}", (int id, SaveLeaveTypeRequest request, ListService service, CancellationToken ct) =>
            service.UpdateLeaveTypeAsync(id, request, ct)).RequirePermission(PermissionNames.Lists);

        lists.MapGet("/" + ListNames.PaymentMethods, (bool? includeInactive, ListService service, CancellationToken ct) =>
            service.PaymentMethodsAsync(includeInactive ?? false, ct));
        lists.MapPost("/" + ListNames.PaymentMethods, async (SavePaymentMethodRequest request, ListService service, CancellationToken ct) =>
            Results.Created($"/api/lists/{ListNames.PaymentMethods}", await service.CreatePaymentMethodAsync(request, ct))).RequirePermission(PermissionNames.Lists);
        lists.MapPut("/" + ListNames.PaymentMethods + "/{id:int}", (int id, SavePaymentMethodRequest request, ListService service, CancellationToken ct) =>
            service.UpdatePaymentMethodAsync(id, request, ct)).RequirePermission(PermissionNames.Lists);

        lists.MapGet("/" + ListNames.CustomFields, (CustomFieldEntity? entity, bool? includeInactive, ListService service, CancellationToken ct) =>
            service.CustomFieldsAsync(entity, includeInactive ?? false, ct));
        lists.MapPost("/" + ListNames.CustomFields, async (SaveCustomFieldRequest request, ListService service, CancellationToken ct) =>
            Results.Created($"/api/lists/{ListNames.CustomFields}", await service.CreateCustomFieldAsync(request, ct))).RequirePermission(PermissionNames.Lists);
        lists.MapPut("/" + ListNames.CustomFields + "/{id:int}", (int id, SaveCustomFieldRequest request, ListService service, CancellationToken ct) =>
            service.UpdateCustomFieldAsync(id, request, ct)).RequirePermission(PermissionNames.Lists);

        var rules = api.MapGroup("/pay-rules").WithTags("Payroll").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.FinancePay);
        rules.MapGet("/", (bool? includeInactive, PayRuleService service, CancellationToken ct) => service.ListAsync(includeInactive ?? true, ct));
        rules.MapPost("/", async (SavePayRuleRequest request, ClaimsPrincipal user, PayRuleService service, CancellationToken ct) =>
        {
            var rule = await service.CreateAsync(request, user.StaffId(), ct);
            return Results.Created($"/api/pay-rules/{rule.Id}", rule);
        });
        rules.MapPut("/{id:int}", (int id, SavePayRuleRequest request, ClaimsPrincipal user, PayRuleService service, CancellationToken ct) =>
            service.UpdateAsync(id, request, user.StaffId(), ct));
        rules.MapDelete("/{id:int}", async (int id, PayRuleService service, CancellationToken ct) =>
        {
            await service.DeleteAsync(id, ct);
            return Results.NoContent();
        });

        var staff = api.MapGroup("/staff").WithTags("Staff").RequireAuthorization(Policies.AnyStaff);
        staff.MapGet("/{id:int}/fields", (int id, ListService service, CancellationToken ct) => service.StaffFieldsAsync(id, ct))
            .RequirePermission(Readers.StaffDetails);
        staff.MapPut("/{id:int}/fields", (int id, IReadOnlyList<CustomFieldValueDto> fields, ListService service, CancellationToken ct) =>
            service.SetStaffFieldsAsync(id, fields, ct)).RequirePermission(PermissionNames.Staff);
    }
}
