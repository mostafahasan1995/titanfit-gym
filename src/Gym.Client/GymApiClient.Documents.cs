using System.Net;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client;

// H3 documents and contracts (routes in docs/PLAN.md "API overview").
public sealed partial class GymApiClient
{
    public Task<IReadOnlyList<DocumentTemplateDto>> GetDocumentTemplatesAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<DocumentTemplateDto>>("api/documents/templates", ct);

    public Task<DocumentTemplateDetailDto> GetDocumentTemplateAsync(int id, int? versionId = null, CancellationToken ct = default) =>
        GetAsync<DocumentTemplateDetailDto>(Doc(id) + Query(("versionId", versionId)), ct);

    public Task<DocumentTemplateDetailDto> SaveDocumentTemplateAsync(int id, SaveDocumentTemplateRequest request, CancellationToken ct = default) =>
        SendAsync<DocumentTemplateDetailDto>(HttpMethod.Put, Doc(id), request, ct);

    public Task<DocumentTemplateDetailDto> RestoreDefaultDocumentTemplateAsync(int id, CancellationToken ct = default) =>
        PostAsync<DocumentTemplateDetailDto>(Doc(id) + "/restore-default", null, ct);

    public Task<IReadOnlyList<DocumentVersionDto>> GetDocumentVersionsAsync(int templateId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<DocumentVersionDto>>(Doc(templateId) + "/versions", ct);

    public Task<DocumentVersionDetailDto> GetDocumentVersionAsync(int versionId, CancellationToken ct = default) =>
        GetAsync<DocumentVersionDetailDto>(FormattableString.Invariant($"api/documents/versions/{versionId}"), ct);

    public Task<IReadOnlyList<PlaceholderInfo>> GetDocumentPlaceholdersAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PlaceholderInfo>>("api/documents/placeholders", ct);

    public Task<DocumentSettingsDto> GetDocumentSettingsAsync(CancellationToken ct = default) => GetAsync<DocumentSettingsDto>("api/documents/settings", ct);

    public Task<DocumentSettingsDto> UpdateDocumentSettingsAsync(DocumentSettingsDto settings, CancellationToken ct = default) =>
        SendAsync<DocumentSettingsDto>(HttpMethod.Put, "api/documents/settings", settings, ct);

    public Task<DocumentPrintDto> PrintDocumentAsync(int templateId, DocumentPrintOptions? options = null, CancellationToken ct = default) =>
        GetAsync<DocumentPrintDto>(Doc(templateId) + "/print" + PrintQuery(options ?? new DocumentPrintOptions(), null), ct);

    public Task<byte[]> ExportDocumentAsync(int templateId, DocumentExportFormat format, DocumentPrintOptions? options = null, CancellationToken ct = default) =>
        GetBytesAsync(Doc(templateId) + "/export" + PrintQuery(options ?? new DocumentPrintOptions(), format), ct);

    public Task<DocumentAcceptanceDto> RecordAcceptanceAsync(AcceptDocumentRequest request, CancellationToken ct = default) =>
        PostAsync<DocumentAcceptanceDto>("api/documents/acceptances", request, ct);

    public Task<IReadOnlyList<DocumentAcceptanceDto>> GetAcceptancesAsync(Guid? memberId = null, int? staffId = null, int? templateId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<DocumentAcceptanceDto>>("api/documents/acceptances" + Query(("memberId", memberId), ("staffId", staffId), ("templateId", templateId)), ct);

    public Task<IReadOnlyList<AcceptanceStatusDto>> GetAcceptanceStatusAsync(Guid? memberId = null, int? staffId = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<AcceptanceStatusDto>>("api/documents/acceptances/status" + Query(("memberId", memberId), ("staffId", staffId)), ct);

    public Task<byte[]?> GetAcceptanceSignatureAsync(Guid id, CancellationToken ct = default) =>
        BytesOrNullAsync($"api/documents/acceptances/{id}/signature", ct);

    public Task<IReadOnlyList<StaffContractDto>> GetStaffContractsAsync(int? staffId = null, ContractStatus? status = null, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<StaffContractDto>>("api/staff-contracts" + Query(("staffId", staffId), ("status", status)), ct);

    public Task<StaffContractDetailDto> GetStaffContractAsync(int id, CancellationToken ct = default) => GetAsync<StaffContractDetailDto>(Contract(id), ct);

    public Task<StaffContractDetailDto> CreateStaffContractAsync(CreateStaffContractRequest request, CancellationToken ct = default) =>
        PostAsync<StaffContractDetailDto>("api/staff-contracts", request, ct);

    public Task<StaffContractDetailDto> UpdateStaffContractAsync(int id, UpdateStaffContractRequest request, CancellationToken ct = default) =>
        SendAsync<StaffContractDetailDto>(HttpMethod.Put, Contract(id), request, ct);

    public Task<StaffContractDetailDto> ReloadStaffContractTextAsync(int id, CancellationToken ct = default) =>
        PostAsync<StaffContractDetailDto>(Contract(id) + "/reload-text", null, ct);

    public Task<StaffContractDetailDto> SignStaffContractAsync(int id, SignStaffContractRequest request, CancellationToken ct = default) =>
        PostAsync<StaffContractDetailDto>(Contract(id) + "/sign", request, ct);

    public Task<StaffContractDetailDto> RenewStaffContractAsync(int id, RenewStaffContractRequest request, CancellationToken ct = default) =>
        PostAsync<StaffContractDetailDto>(Contract(id) + "/renew", request, ct);

    public Task<StaffContractDetailDto> TerminateStaffContractAsync(int id, TerminateStaffContractRequest request, CancellationToken ct = default) =>
        PostAsync<StaffContractDetailDto>(Contract(id) + "/terminate", request, ct);

    public Task DeleteStaffContractAsync(int id, CancellationToken ct = default) => SendAsync(HttpMethod.Delete, Contract(id), null, ct);

    public Task<byte[]?> GetContractSignatureAsync(int id, ContractSigner signer, CancellationToken ct = default) =>
        BytesOrNullAsync(Contract(id) + "/signatures/" + signer, ct);

    public Task<IReadOnlyList<ContractReminderDto>> GetContractRemindersAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ContractReminderDto>>("api/staff-contracts/reminders", ct);

    public Task<DocumentPrintDto> PrintStaffContractAsync(int id, DocumentLanguage? language = null, bool logo = true, CancellationToken ct = default) =>
        GetAsync<DocumentPrintDto>(Contract(id) + "/print" + Query(("lang", language), ("logo", logo)), ct);

    public Task<byte[]> ExportStaffContractAsync(int id, DocumentExportFormat format, DocumentLanguage? language = null, CancellationToken ct = default) =>
        GetBytesAsync(Contract(id) + "/export" + Query(("format", format), ("lang", language)), ct);

    private static string Doc(int id) => FormattableString.Invariant($"api/documents/templates/{id}");

    private static string Contract(int id) => FormattableString.Invariant($"api/staff-contracts/{id}");

    private static string PrintQuery(DocumentPrintOptions o, DocumentExportFormat? format) =>
        Query(("format", format), ("lang", o.Language), ("memberId", o.MemberId), ("staffId", o.StaffId), ("versionId", o.VersionId), ("acceptanceId", o.AcceptanceId), ("logo", format is null ? (object)o.Logo : null));

    private async Task<byte[]?> BytesOrNullAsync(string url, CancellationToken ct)
    {
        try
        {
            return await GetBytesAsync(url, ct).ConfigureAwait(false);
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}
