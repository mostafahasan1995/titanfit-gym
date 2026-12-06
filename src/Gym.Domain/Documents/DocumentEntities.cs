namespace Gym.Domain;

// Documents and contracts (H3, docs/PLAN.md "Documents and contracts (H3)"): the printable templates (privacy policy,
// company policy, member terms, employment contract) with a version per save, the members' and staff's acceptances
// (recorded, never required) and the staff contracts (server only). Synced to the Reception PCs: the templates, their
// versions and the acceptances (without the signature image), so a reception PC records an acceptance offline.

/// <summary>The language of a document (Arabic is the default).</summary>
public enum DocumentLanguage
{
    Ar = 0,
    En = 1,
}

/// <summary>Who a template is for.</summary>
public enum DocumentAudience
{
    Members = 0,
    Staff = 1,
    Everyone = 2,
}

/// <summary>
/// A staff contract's state, computed (never stored) from its dates, its signature, a termination and a signed renewal:
/// see <see cref="ContractRules.StatusOf"/>.
/// </summary>
public enum ContractStatus
{
    /// <summary>Not signed yet: the text, the dates and the values can still change.</summary>
    Draft = 0,

    /// <summary>Signed, starts later.</summary>
    Signed = 1,

    /// <summary>Signed and running.</summary>
    Active = 2,

    /// <summary>Running and within the notice days before its end (a notice and a reminder, never a block).</summary>
    Expiring = 3,

    /// <summary>Its end date has passed and no signed renewal follows it.</summary>
    Expired = 4,

    /// <summary>A signed contract follows it (renewal chain).</summary>
    Renewed = 5,

    /// <summary>Ended early by the manager (a date and a note).</summary>
    Terminated = 6,
}

/// <summary>How a contract was signed.</summary>
public enum ContractSignMethod
{
    /// <summary>Signatures drawn on the screen (PNG images, kept with the contract).</summary>
    OnScreen = 0,

    /// <summary>Printed and signed on paper (the date is recorded; the paper is kept by the gym).</summary>
    Paper = 1,
}

/// <summary>Who signs a contract.</summary>
public enum ContractSigner
{
    Employee = 0,
    Manager = 1,
}

/// <summary>When an acceptance was recorded.</summary>
public enum AcceptanceContext
{
    Registration = 0,
    Renewal = 1,
    Other = 2,
}

/// <summary>The four built-in templates (one row each, added at the start when missing).</summary>
public static class DocumentCodes
{
    public const string PrivacyPolicy = "privacy_policy";
    public const string CompanyPolicy = "company_policy";
    public const string MemberTerms = "member_terms";
    public const string EmploymentContract = "employment_contract";

    public static IReadOnlyList<string> All { get; } = [PrivacyPolicy, CompanyPolicy, MemberTerms, EmploymentContract];
}

/// <summary>A printable document: its code, audience and names. The text is in its versions. Synced to the Reception PCs.</summary>
public class DocumentTemplate
{
    public const int CodeMaxLength = 32;
    public const int NameMaxLength = 128;

    public int Id { get; set; }

    /// <summary>One of <see cref="DocumentCodes"/>.</summary>
    public string Code { get; set; } = "";

    public DocumentAudience Audience { get; set; }

    public string NameEn { get; set; } = "";

    public string NameAr { get; set; } = "";

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>
/// One saved text of a template (every save makes a new one; the highest <see cref="Number"/> is the current text). The
/// sections are JSON (<c>[{ "title", "body" }]</c>) per language; a body holds paragraphs, "- " bullets, **bold** and
/// placeholders like <c>{{staff.name}}</c>. Synced to the Reception PCs.
/// </summary>
public class DocumentTemplateVersion
{
    public const int NoteMaxLength = 200;

    /// <summary>The longest sections JSON of one language.</summary>
    public const int SectionsMaxLength = 200_000;

    public int Id { get; set; }

    public int TemplateId { get; set; }

    /// <summary>1, 2, 3... per template.</summary>
    public int Number { get; set; }

    public string SectionsAr { get; set; } = "[]";

    public string SectionsEn { get; set; } = "[]";

    /// <summary>The built-in default text (seeded, or "Restore default").</summary>
    public bool IsDefault { get; set; }

    public string? Note { get; set; }

    public int? CreatedById { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// A member's acceptance of the terms (or the privacy policy), or a staff member's acknowledgement of the company policy
/// (or the privacy policy): the version shown, the language, when, where and who recorded it, an optional signature. Never
/// required by anything. Made on a Reception PC (also offline: the id comes from the PC) or online. Synced to the
/// Reception PCs without the signature image (<see cref="HasSignature"/> tells there is one).
/// </summary>
public class DocumentAcceptance
{
    public const int StationMaxLength = 100;
    public const int NoteMaxLength = 200;

    public Guid Id { get; set; }

    public int TemplateId { get; set; }

    public int TemplateVersionId { get; set; }

    public Guid? MemberId { get; set; }

    public int? StaffId { get; set; }

    public DocumentLanguage Language { get; set; }

    public AcceptanceContext Context { get; set; }

    public DateTime AcceptedAt { get; set; }

    public string? Station { get; set; }

    public int? RecordedById { get; set; }

    public bool HasSignature { get; set; }

    /// <summary>The signature drawn on the screen (PNG, at most <see cref="ContractRules.MaxSignatureBytes"/>); server only.</summary>
    public byte[]? Signature { get; set; }

    public string? Note { get; set; }
}

/// <summary>
/// An employment contract of a staff member, made from the contract template. A draft keeps the template text (with its
/// placeholders), the extra clauses, a snapshot of the data the placeholders are filled from and the manager's own values;
/// signing freezes the filled text (<see cref="RenderedAr"/>, <see cref="RenderedEn"/>): later template edits never
/// change it. A renewal is a new contract pointing to the one before (<see cref="PreviousContractId"/>). Server only.
/// </summary>
public class StaffContract
{
    public const int NoteMaxLength = 500;

    public int Id { get; set; }

    public int StaffId { get; set; }

    public int TemplateId { get; set; }

    /// <summary>The template version the text was taken from.</summary>
    public int TemplateVersionId { get; set; }

    public int? PreviousContractId { get; set; }

    /// <summary>The language printed by default.</summary>
    public DocumentLanguage Language { get; set; }

    public DateOnly StartDate { get; set; }

    public int Months { get; set; }

    /// <summary>The last day (<see cref="ContractRules.EndDate"/>), kept for the lists and the reminders.</summary>
    public DateOnly EndDate { get; set; }

    public int ProbationMonths { get; set; }

    /// <summary>The template text (JSON sections with placeholders), editable while a draft.</summary>
    public string SectionsAr { get; set; } = "[]";

    public string SectionsEn { get; set; } = "[]";

    /// <summary>The contract's own extra clauses (JSON sections), printed after the template's.</summary>
    public string ExtraAr { get; set; } = "[]";

    public string ExtraEn { get; set; } = "[]";

    /// <summary>The data the placeholders are filled from (JSON snapshot: gym, staff, position, pay, shift), taken at creation or "Refill".</summary>
    public string Snapshot { get; set; } = "{}";

    /// <summary>The manager's own placeholder values (JSON object key → text), over the snapshot's.</summary>
    public string Overrides { get; set; } = "{}";

    /// <summary>The filled text frozen at signing (JSON sections, the extra clauses included); null while a draft.</summary>
    public string? RenderedAr { get; set; }

    public string? RenderedEn { get; set; }

    public ContractSignMethod? SignMethod { get; set; }

    /// <summary>The day it was signed (null: a draft).</summary>
    public DateOnly? SignedOn { get; set; }

    public byte[]? EmployeeSignature { get; set; }

    public byte[]? ManagerSignature { get; set; }

    public int? SignedById { get; set; }

    public DateTime? SignedAt { get; set; }

    public DateOnly? TerminatedOn { get; set; }

    public string? TerminationNote { get; set; }

    public int? TerminatedById { get; set; }

    public string? Note { get; set; }

    public int CreatedById { get; set; }

    public DateTime CreatedAt { get; set; }

    public int? UpdatedById { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public bool IsSigned => SignedOn is not null;
}

/// <summary>One section of a document: a title and a body (paragraphs, "- " bullets, **bold**, placeholders).</summary>
public sealed record DocumentSection(string Title, string Body);
