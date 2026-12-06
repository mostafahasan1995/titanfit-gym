using System.Security.Claims;
using Gym.Api.Auth;

namespace Gym.Api.Endpoints;

/// <summary>
/// Documents and contracts (H3, docs/PLAN.md "Documents and contracts (H3)"): reading the templates, the placeholders and
/// the document settings needs a login (the stations hold a copy); editing them <see cref="PermissionNames.Documents"/>;
/// printing a template the documents or the Reception app (a staff member's with documents, contracts or staff; the pay
/// only with the pay or contracts permission); acceptances the Reception app, documents or staff; the staff contracts
/// <see cref="PermissionNames.DocumentsContracts"/> (their reminders also the dashboard).
/// </summary>
internal static class DocumentEndpoints
{
    private static readonly string[] PrintNames =
        [PermissionNames.Documents, PermissionNames.DocumentsContracts, PermissionNames.AppReception, PermissionNames.MembersView, PermissionNames.Staff];

    private static readonly string[] AcceptanceNames =
        [PermissionNames.Documents, PermissionNames.AppReception, PermissionNames.MembersView, PermissionNames.Staff];

    public static void MapDocumentEndpoints(this RouteGroupBuilder api)
    {
        var docs = api.MapGroup("/documents").WithTags("Documents").RequireAuthorization(Policies.AnyStaff);

        docs.MapGet("/templates", (DocumentService service, CancellationToken ct) => service.ListAsync(ct));
        docs.MapGet("/templates/{id:int}", (int id, int? versionId, DocumentService service, CancellationToken ct) => service.GetAsync(id, versionId, ct));
        docs.MapPut("/templates/{id:int}", (int id, SaveDocumentTemplateRequest request, ClaimsPrincipal user, DocumentService service, CancellationToken ct) =>
            service.SaveAsync(id, request, user.StaffId(), ct)).RequirePermission(PermissionNames.Documents);
        docs.MapPost("/templates/{id:int}/restore-default", (int id, ClaimsPrincipal user, DocumentService service, CancellationToken ct) =>
            service.RestoreDefaultAsync(id, user.StaffId(), ct)).RequirePermission(PermissionNames.Documents);
        docs.MapGet("/templates/{id:int}/versions", (int id, DocumentService service, CancellationToken ct) => service.VersionsAsync(id, ct))
            .RequirePermission(PermissionNames.Documents);
        docs.MapGet("/versions/{id:int}", (int id, DocumentService service, CancellationToken ct) => service.VersionAsync(id, ct))
            .RequirePermission(PermissionNames.Documents);
        docs.MapGet("/placeholders", () => DocumentPlaceholders.All);
        docs.MapGet("/settings", (DocumentService service, CancellationToken ct) => service.GetSettingsAsync(ct));
        docs.MapPut("/settings", (DocumentSettingsDto request, DocumentService service, CancellationToken ct) => service.UpdateSettingsAsync(request, ct))
            .RequirePermission(PermissionNames.Documents, PermissionNames.Settings);

        docs.MapGet("/templates/{id:int}/print", (
                int id, DocumentLanguage? lang, Guid? memberId, int? staffId, int? versionId, Guid? acceptanceId, bool? logo,
                HttpContext http, DocumentService service, CancellationToken ct) =>
            PrintTemplateAsync(id, new DocumentPrintOptions(lang ?? DocumentLanguage.Ar, memberId, staffId, versionId, acceptanceId, logo ?? true), http, service, ct))
            .RequirePermission(PrintNames);
        docs.MapGet("/templates/{id:int}/export", async (
                int id, DocumentExportFormat? format, DocumentLanguage? lang, Guid? memberId, int? staffId, int? versionId, Guid? acceptanceId,
                HttpContext http, DocumentService service, CancellationToken ct) =>
            ExportFile(await PrintTemplateAsync(id, new DocumentPrintOptions(lang ?? DocumentLanguage.Ar, memberId, staffId, versionId, acceptanceId), http, service, ct), format))
            .RequirePermission(PrintNames);

        docs.MapPost("/acceptances", async (AcceptDocumentRequest request, ClaimsPrincipal user, DocumentService service, CancellationToken ct) =>
        {
            var acceptance = await service.AcceptAsync(request, user.StaffId(), null, ct);
            return Results.Created($"/api/documents/acceptances/{acceptance.Id}", acceptance);
        }).RequirePermission(AcceptanceNames);
        docs.MapGet("/acceptances", (Guid? memberId, int? staffId, int? templateId, DocumentService service, CancellationToken ct) =>
            service.AcceptancesAsync(memberId, staffId, templateId, ct)).RequirePermission(AcceptanceNames);
        docs.MapGet("/acceptances/status", (Guid? memberId, int? staffId, DocumentService service, CancellationToken ct) =>
            service.AcceptanceStatusAsync(memberId, staffId, ct)).RequirePermission(AcceptanceNames);
        docs.MapGet("/acceptances/{id:guid}/signature", async (Guid id, DocumentService service, CancellationToken ct) =>
            await service.AcceptanceSignatureAsync(id, ct) is { } png ? Results.File(png, "image/png") : Results.NotFound())
            .RequirePermission(AcceptanceNames);

        var contracts = api.MapGroup("/staff-contracts").WithTags("Documents").RequireAuthorization(Policies.AnyStaff);

        contracts.MapGet("/", (int? staffId, ContractStatus? status, ContractService service, CancellationToken ct) => service.ListAsync(staffId, status, ct))
            .RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapGet("/reminders", (ContractService service, CancellationToken ct) => service.RemindersAsync(ct))
            .RequirePermission(PermissionNames.DocumentsContracts, PermissionNames.Dashboard);
        contracts.MapGet("/{id:int}", (int id, ContractService service, CancellationToken ct) => service.GetAsync(id, ct))
            .RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapPost("/", async (CreateStaffContractRequest request, ClaimsPrincipal user, ContractService service, CancellationToken ct) =>
        {
            var contract = await service.CreateAsync(request, user.StaffId(), ct);
            return Results.Created($"/api/staff-contracts/{contract.Contract.Id}", contract);
        }).RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapPut("/{id:int}", (int id, UpdateStaffContractRequest request, ClaimsPrincipal user, ContractService service, CancellationToken ct) =>
            service.UpdateAsync(id, request, user.StaffId(), ct)).RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapPost("/{id:int}/reload-text", (int id, ClaimsPrincipal user, ContractService service, CancellationToken ct) =>
            service.ReloadTextAsync(id, user.StaffId(), ct)).RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapPost("/{id:int}/sign", (int id, SignStaffContractRequest request, ClaimsPrincipal user, ContractService service, CancellationToken ct) =>
            service.SignAsync(id, request, user.StaffId(), ct)).RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapPost("/{id:int}/renew", async (int id, RenewStaffContractRequest request, ClaimsPrincipal user, ContractService service, CancellationToken ct) =>
        {
            var renewal = await service.RenewAsync(id, request, user.StaffId(), ct);
            return Results.Created($"/api/staff-contracts/{renewal.Contract.Id}", renewal);
        }).RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapPost("/{id:int}/terminate", (int id, TerminateStaffContractRequest request, ClaimsPrincipal user, ContractService service, CancellationToken ct) =>
            service.TerminateAsync(id, request, user.StaffId(), ct)).RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapDelete("/{id:int}", async (int id, ContractService service, CancellationToken ct) =>
        {
            await service.DeleteAsync(id, ct);
            return Results.NoContent();
        }).RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapGet("/{id:int}/signatures/{signer}", async (int id, ContractSigner signer, ContractService service, CancellationToken ct) =>
            await service.SignatureAsync(id, signer, ct) is { } png ? Results.File(png, "image/png") : Results.NotFound())
            .RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapGet("/{id:int}/print", (int id, DocumentLanguage? lang, bool? logo, ContractService service, CancellationToken ct) =>
            service.PrintAsync(id, lang, logo ?? true, ct)).RequirePermission(PermissionNames.DocumentsContracts);
        contracts.MapGet("/{id:int}/export", async (int id, DocumentExportFormat? format, DocumentLanguage? lang, ContractService service, CancellationToken ct) =>
            ExportFile(await service.PrintAsync(id, lang, true, ct), format)).RequirePermission(PermissionNames.DocumentsContracts);
    }

    /// <summary>A staff member's document needs documents, contracts or staff; his pay shows with the pay or the contracts permission.</summary>
    private static async Task<DocumentPrintDto> PrintTemplateAsync(int id, DocumentPrintOptions options, HttpContext http, DocumentService service, CancellationToken ct)
    {
        var access = await http.AccessAsync();
        if (options.StaffId is not null && !access.AllowsAny(PermissionNames.Documents, PermissionNames.DocumentsContracts, PermissionNames.Staff))
        {
            throw new ForbiddenException("not_allowed", "The manager has not allowed this for this login.");
        }

        return await service.PrintAsync(id, options, access.AllowsAny(PermissionNames.FinancePay, PermissionNames.DocumentsContracts), ct);
    }

    private static IResult ExportFile(DocumentPrintDto print, DocumentExportFormat? format)
    {
        var kind = format ?? DocumentExportFormat.Html;
        return Results.File(DocumentRender.Export(print, kind), DocumentRender.ContentType(kind), DocumentRender.FileName(print, kind));
    }
}
