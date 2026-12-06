using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client;

/// <summary>
/// H3 documents and contracts (docs/PLAN.md "Documents and contracts (H3)"): the templates (any login reads; the
/// <c>documents</c> permission edits), their versions, the placeholders, the document settings, the print model and the
/// archive files, the acceptances (a Reception PC records them offline) and the staff contracts (<c>documents.contracts</c>).
/// </summary>
public partial interface IGymApi
{
    // Templates

    /// <summary>The templates with their current version (a Reception PC reads its copy, also offline).</summary>
    Task<IReadOnlyList<DocumentTemplateDto>> GetDocumentTemplatesAsync(CancellationToken ct = default);

    /// <summary>A template with the text of a version (default: the current one).</summary>
    Task<DocumentTemplateDetailDto> GetDocumentTemplateAsync(int id, int? versionId = null, CancellationToken ct = default);

    /// <summary>Saves a template's names and text: a new version when the text changed.</summary>
    Task<DocumentTemplateDetailDto> SaveDocumentTemplateAsync(int id, SaveDocumentTemplateRequest request, CancellationToken ct = default);

    /// <summary>The built-in text again, as a new version marked default.</summary>
    Task<DocumentTemplateDetailDto> RestoreDefaultDocumentTemplateAsync(int id, CancellationToken ct = default);

    /// <summary>A template's versions, newest first.</summary>
    Task<IReadOnlyList<DocumentVersionDto>> GetDocumentVersionsAsync(int templateId, CancellationToken ct = default);

    Task<DocumentVersionDetailDto> GetDocumentVersionAsync(int versionId, CancellationToken ct = default);

    /// <summary>Every placeholder with its labels and an example (the editor's list).</summary>
    Task<IReadOnlyList<PlaceholderInfo>> GetDocumentPlaceholdersAsync(CancellationToken ct = default);

    /// <summary>The gym's details for the documents and the contracts' notice days.</summary>
    Task<DocumentSettingsDto> GetDocumentSettingsAsync(CancellationToken ct = default);

    Task<DocumentSettingsDto> UpdateDocumentSettingsAsync(DocumentSettingsDto settings, CancellationToken ct = default);

    /// <summary>The print model of a template (filled for a member or a staff member, a version, an acceptance).</summary>
    Task<DocumentPrintDto> PrintDocumentAsync(int templateId, DocumentPrintOptions? options = null, CancellationToken ct = default);

    /// <summary>A template as an archive file (HTML or text, UTF-8).</summary>
    Task<byte[]> ExportDocumentAsync(int templateId, DocumentExportFormat format, DocumentPrintOptions? options = null, CancellationToken ct = default);

    // Acceptances

    /// <summary>Records an acceptance or an acknowledgement (never required; a Reception PC queues it, also offline).</summary>
    Task<DocumentAcceptanceDto> RecordAcceptanceAsync(AcceptDocumentRequest request, CancellationToken ct = default);

    /// <summary>The acceptances of a member, a staff member and / or a template, newest first.</summary>
    Task<IReadOnlyList<DocumentAcceptanceDto>> GetAcceptancesAsync(Guid? memberId = null, int? staffId = null, int? templateId = null, CancellationToken ct = default);

    /// <summary>Where a member or a staff member stands with each template he is asked to accept.</summary>
    Task<IReadOnlyList<AcceptanceStatusDto>> GetAcceptanceStatusAsync(Guid? memberId = null, int? staffId = null, CancellationToken ct = default);

    /// <summary>An acceptance's signature image (PNG), or null.</summary>
    Task<byte[]?> GetAcceptanceSignatureAsync(Guid id, CancellationToken ct = default);

    // Staff contracts

    /// <summary>The contracts (of a staff member, in a state), newest start first.</summary>
    Task<IReadOnlyList<StaffContractDto>> GetStaffContractsAsync(int? staffId = null, ContractStatus? status = null, CancellationToken ct = default);

    Task<StaffContractDetailDto> GetStaffContractAsync(int id, CancellationToken ct = default);

    /// <summary>A new draft from the contract template for a staff member.</summary>
    Task<StaffContractDetailDto> CreateStaffContractAsync(CreateStaffContractRequest request, CancellationToken ct = default);

    /// <summary>Edits a draft (409 <c>contract_signed</c> once signed).</summary>
    Task<StaffContractDetailDto> UpdateStaffContractAsync(int id, UpdateStaffContractRequest request, CancellationToken ct = default);

    /// <summary>A draft takes the contract template's current text again.</summary>
    Task<StaffContractDetailDto> ReloadStaffContractTextAsync(int id, CancellationToken ct = default);

    /// <summary>Signs a draft (on the screen or on paper); the filled text is frozen.</summary>
    Task<StaffContractDetailDto> SignStaffContractAsync(int id, SignStaffContractRequest request, CancellationToken ct = default);

    /// <summary>A renewal: a new draft linked to this contract.</summary>
    Task<StaffContractDetailDto> RenewStaffContractAsync(int id, RenewStaffContractRequest request, CancellationToken ct = default);

    /// <summary>Ends a signed contract early.</summary>
    Task<StaffContractDetailDto> TerminateStaffContractAsync(int id, TerminateStaffContractRequest request, CancellationToken ct = default);

    /// <summary>Deletes a draft (409 <c>contract_signed</c> for a signed one).</summary>
    Task DeleteStaffContractAsync(int id, CancellationToken ct = default);

    /// <summary>A contract's signature image (PNG), or null.</summary>
    Task<byte[]?> GetContractSignatureAsync(int id, ContractSigner signer, CancellationToken ct = default);

    /// <summary>The contracts to look at: expiring, or expired without a renewal (dashboard reminder).</summary>
    Task<IReadOnlyList<ContractReminderDto>> GetContractRemindersAsync(CancellationToken ct = default);

    /// <summary>The print model of a contract (its language unless given).</summary>
    Task<DocumentPrintDto> PrintStaffContractAsync(int id, DocumentLanguage? language = null, bool logo = true, CancellationToken ct = default);

    /// <summary>A contract as an archive file (HTML or text, UTF-8).</summary>
    Task<byte[]> ExportStaffContractAsync(int id, DocumentExportFormat format, DocumentLanguage? language = null, CancellationToken ct = default);
}
