namespace Gym.Contracts;

// Documents and contracts (H3, docs/PLAN.md "Documents and contracts (H3)"): the templates and their versions, the
// document settings (the gym's details for the placeholders), the print model, the staff contracts and the acceptances.
// Reading the templates needs only a login; editing them `documents`; the contracts `documents.contracts`.

/// <summary>A template with its current version (the highest number).</summary>
public sealed record DocumentTemplateDto(
    int Id,
    string Code,
    DocumentAudience Audience,
    string NameEn,
    string NameAr,
    int SortOrder,
    bool IsActive,
    int CurrentVersionId,
    int CurrentVersion,
    bool IsDefault,
    DateTime UpdatedAt,
    string? UpdatedBy,
    string DescriptionEn,
    string DescriptionAr)
{
    /// <summary>The employment contract template (staff contracts are made from it).</summary>
    public bool IsContract => Code == DocumentCodes.EmploymentContract;
}

/// <summary>
/// A template with the text of one version (the current one unless asked otherwise). <see cref="UnknownPlaceholders"/>:
/// keys used in the text that the system does not know (printed as written). The legal note is informational only.
/// </summary>
public sealed record DocumentTemplateDetailDto(
    DocumentTemplateDto Template,
    DocumentVersionDto Version,
    IReadOnlyList<DocumentSection> SectionsAr,
    IReadOnlyList<DocumentSection> SectionsEn,
    IReadOnlyList<string> UnknownPlaceholders,
    string LegalNoteEn = DocumentDefaults.LegalNoteEn,
    string LegalNoteAr = DocumentDefaults.LegalNoteAr)
{
    public IReadOnlyList<DocumentSection> Sections(DocumentLanguage language) => language == DocumentLanguage.En ? SectionsEn : SectionsAr;
}

/// <summary>One saved version of a template (history, newest first).</summary>
public sealed record DocumentVersionDto(int Id, int TemplateId, int Number, bool IsDefault, bool IsCurrent, string? Note, string? CreatedBy, DateTime CreatedAt);

public sealed record DocumentVersionDetailDto(DocumentVersionDto Version, IReadOnlyList<DocumentSection> SectionsAr, IReadOnlyList<DocumentSection> SectionsEn);

/// <summary>
/// Saves a template: a new version (the same text as the current one saves nothing new). Up to 100 sections per
/// language; a title up to 200 characters, a body up to 20,000 (<c>invalid_template</c>).
/// </summary>
public sealed record SaveDocumentTemplateRequest(
    string NameEn,
    string NameAr,
    IReadOnlyList<DocumentSection> SectionsAr,
    IReadOnlyList<DocumentSection> SectionsEn,
    string? Note = null,
    bool IsActive = true);

/// <summary>
/// The gym's details the placeholders are filled from (in the synced settings row) and the contracts' notice days. In a
/// PUT, null keeps a value and an empty text clears it; <see cref="GymName"/> is the H2 gym name (null keeps it).
/// </summary>
public sealed record DocumentSettingsDto(
    string? GymName,
    string? LegalName = null,
    string? Address = null,
    string? Phone = null,
    string? ManagerName = null,
    string? RegistrationNo = null,
    int? ContractNoticeDays = ContractRules.DefaultNoticeDays);

/// <summary>
/// What to print: the language, a subject (a member or a staff member: his placeholders are filled), a version (default:
/// the current one), an acceptance (its version, its subject and its signature), the logo in the header.
/// </summary>
public sealed record DocumentPrintOptions(
    DocumentLanguage Language = DocumentLanguage.Ar,
    Guid? MemberId = null,
    int? StaffId = null,
    int? VersionId = null,
    Guid? AcceptanceId = null,
    bool Logo = true);

/// <summary>The archive formats of a document (UTF-8 files).</summary>
public enum DocumentExportFormat
{
    Html = 0,
    Text = 1,
}

// The print model: what the apps lay out on A4 (the server and the stations build it the same way, DocumentRender).

/// <summary>
/// A document ready to lay out on A4: the header (gym details, logo flag, a reference such as the contract number or the
/// version), numbered sections of paragraphs and bullets with bold runs, the signature boxes, the footer (text and a page
/// label with <c>{page}</c> and <c>{pages}</c>), a watermark for a draft.
/// </summary>
public sealed record DocumentPrintDto(
    string Code,
    string Title,
    DocumentLanguage Language,
    bool RightToLeft,
    PrintHeaderDto Header,
    IReadOnlyList<PrintSectionDto> Sections,
    IReadOnlyList<PrintSignatureDto> Signatures,
    PrintFooterDto Footer,
    string? Watermark,
    DateTime GeneratedAt);

public sealed record PrintHeaderDto(
    string GymName,
    string? LegalName,
    string? Address,
    string? Phone,
    string? RegistrationNo,
    bool ShowLogo,
    string? Reference);

/// <summary><see cref="PageLabel"/>: e.g. "Page {page} of {pages}" (the app puts the numbers in).</summary>
public sealed record PrintFooterDto(string Text, string PageLabel);

public sealed record PrintSectionDto(int Number, string Title, IReadOnlyList<PrintBlockDto> Blocks);

public enum PrintBlockKind
{
    Paragraph = 0,
    Bullet = 1,
}

public sealed record PrintBlockDto(PrintBlockKind Kind, IReadOnlyList<PrintRunDto> Runs)
{
    public string Text => string.Concat(Runs.Select(r => r.Text));
}

public sealed record PrintRunDto(string Text, bool Bold = false);

/// <summary>
/// A signature box: who (<see cref="Role"/> <c>employee</c>, <c>employer</c>, <c>member</c>), its label, the name, the image
/// drawn on the screen (PNG) if any, the day signed, or signed on paper.
/// </summary>
public sealed record PrintSignatureDto(string Role, string Label, string? Name, byte[]? Image = null, DateOnly? SignedOn = null, bool OnPaper = false);

// Staff contracts

/// <summary>
/// A staff contract (no text): dates, the computed <see cref="Status"/> and <see cref="DaysLeft"/> (to the end; null for a
/// draft or a terminated one), how and when it was signed, a termination, the renewal chain (the previous contract and the
/// newest renewal with its state).
/// </summary>
public sealed record StaffContractDto(
    int Id,
    string Number,
    int StaffId,
    string StaffName,
    string? PositionNameEn,
    string? PositionNameAr,
    int TemplateId,
    int TemplateVersionId,
    int TemplateVersion,
    DocumentLanguage Language,
    DateOnly StartDate,
    int Months,
    DateOnly EndDate,
    int ProbationMonths,
    DateOnly? ProbationEnd,
    ContractStatus Status,
    int? DaysLeft,
    ContractSignMethod? SignMethod,
    DateOnly? SignedOn,
    bool HasEmployeeSignature,
    bool HasManagerSignature,
    string? SignedBy,
    DateTime? SignedAt,
    DateOnly? TerminatedOn,
    string? TerminationNote,
    int? PreviousContractId,
    int? RenewalId,
    ContractStatus? RenewalStatus,
    string? Note,
    string CreatedBy,
    DateTime CreatedAt,
    string? UpdatedBy,
    DateTime? UpdatedAt)
{
    public bool IsSigned => SignedOn is not null;
}

/// <summary>
/// A contract with its text: the template text and extra clauses (with placeholders; editable while a draft), the
/// placeholder values in the contract's language (a draft: today's data, the position's pay in the start month, the gym's
/// details, then the manager's <see cref="Overrides"/>; signed: the values frozen at signing), and the filled text in both
/// languages (frozen once signed).
/// </summary>
public sealed record StaffContractDetailDto(
    StaffContractDto Contract,
    IReadOnlyList<DocumentSection> SectionsAr,
    IReadOnlyList<DocumentSection> SectionsEn,
    IReadOnlyList<DocumentSection> ExtraClausesAr,
    IReadOnlyList<DocumentSection> ExtraClausesEn,
    IReadOnlyDictionary<string, string?> Values,
    IReadOnlyDictionary<string, string> Overrides,
    IReadOnlyList<DocumentSection> RenderedAr,
    IReadOnlyList<DocumentSection> RenderedEn);

/// <summary>A new draft from the contract template for a staff member (1-120 months, 0-12 months of probation).</summary>
public sealed record CreateStaffContractRequest(
    int StaffId,
    DateOnly StartDate,
    int Months,
    int ProbationMonths = 0,
    DocumentLanguage Language = DocumentLanguage.Ar,
    string? Note = null);

/// <summary>
/// Edits a draft (409 <c>contract_signed</c> once signed: the text is frozen). Null lists keep the text; <see cref="Overrides"/>
/// (when given) replaces the manager's own values: a key with a value wins over the data (keys must be known placeholders,
/// the <c>contract.*</c> ones come from the dates).
/// </summary>
public sealed record UpdateStaffContractRequest(
    DateOnly StartDate,
    int Months,
    int ProbationMonths,
    DocumentLanguage Language = DocumentLanguage.Ar,
    IReadOnlyList<DocumentSection>? SectionsAr = null,
    IReadOnlyList<DocumentSection>? SectionsEn = null,
    IReadOnlyList<DocumentSection>? ExtraClausesAr = null,
    IReadOnlyList<DocumentSection>? ExtraClausesEn = null,
    IReadOnlyDictionary<string, string>? Overrides = null,
    string? Note = null);

/// <summary>
/// Signs a draft: on the screen (at least one PNG signature, each at most 200 KB) or on paper (the day). The filled text is
/// frozen. <see cref="SignedOn"/> defaults to today.
/// </summary>
public sealed record SignStaffContractRequest(
    ContractSignMethod Method,
    DateOnly? SignedOn = null,
    byte[]? EmployeeSignature = null,
    byte[]? ManagerSignature = null,
    string? Note = null);

/// <summary>A renewal: a new draft for the same employee, linked to this contract; it starts the day after its end and lasts as long, unless given.</summary>
public sealed record RenewStaffContractRequest(DateOnly? StartDate = null, int? Months = null, int ProbationMonths = 0, string? Note = null);

/// <summary>Ends a signed contract early (a day and a note).</summary>
public sealed record TerminateStaffContractRequest(DateOnly EndedOn, string? Note = null);

/// <summary>A contract to look at (dashboard and the contracts page): expiring, or expired without a renewal, of a current employee.</summary>
public sealed record ContractReminderDto(
    int ContractId,
    string Number,
    int StaffId,
    string StaffName,
    DateOnly EndDate,
    int DaysLeft,
    ContractStatus Status,
    int? RenewalId);

// Acceptances

/// <summary>
/// Records that a member accepted (or a staff member acknowledged) a template: a member or a staff member (exactly one),
/// the version shown (default: the current one), the language, the moment (registration, renewal), an optional PNG
/// signature (at most 200 KB), a note. Never required by anything. <see cref="Id"/> is given by a station (offline).
/// </summary>
public sealed record AcceptDocumentRequest(
    int TemplateId,
    Guid? MemberId = null,
    int? StaffId = null,
    int? VersionId = null,
    DocumentLanguage Language = DocumentLanguage.Ar,
    AcceptanceContext Context = AcceptanceContext.Other,
    byte[]? Signature = null,
    string? Note = null,
    string? Station = null,
    Guid? Id = null);

public sealed record DocumentAcceptanceDto(
    Guid Id,
    int TemplateId,
    string Code,
    string NameEn,
    string NameAr,
    int VersionId,
    int Version,
    bool IsCurrentVersion,
    Guid? MemberId,
    string? MemberName,
    int? StaffId,
    string? StaffName,
    DocumentLanguage Language,
    AcceptanceContext Context,
    DateTime AcceptedAt,
    string? Station,
    string? RecordedBy,
    bool HasSignature,
    string? Note);

/// <summary>Where a member or staff member stands with a template: its current version and his newest acceptance.</summary>
public sealed record AcceptanceStatusDto(
    int TemplateId,
    string Code,
    string NameEn,
    string NameAr,
    int CurrentVersionId,
    int CurrentVersion,
    DocumentAcceptanceDto? Latest)
{
    /// <summary>His newest acceptance is of the current version (false: never, or an older version).</summary>
    public bool AcceptedCurrent => Latest?.VersionId == CurrentVersionId;
}
