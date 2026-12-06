namespace Gym.Domain;

/// <summary>
/// The ready text of the four templates (H3), in Arabic and English: general and sensible for a gym in Syria, with
/// placeholders, no legal citations. Seeded as version 1 of each template and used again by "Restore default". The
/// owner edits them in Admin > Documents &amp; contracts (each save is a new version).
/// </summary>
public static partial class DocumentDefaults
{
    /// <summary>The informational note the screens show with the templates (never a block).</summary>
    public const string LegalNoteEn = "These templates are general examples for a gym. Have a lawyer review them before you rely on them.";

    public const string LegalNoteAr = "هذه النماذج أمثلة عامة لنادٍ رياضي، ويُنصح بمراجعتها مع محامٍ قبل اعتمادها.";

    /// <summary>The four templates in their order: code, audience, names, a one-line description.</summary>
    public static IReadOnlyList<DocumentDefault> All { get; } =
    [
        new(DocumentCodes.PrivacyPolicy, DocumentAudience.Everyone, "Privacy policy", "سياسة الخصوصية", 1,
            "What data the gym keeps about members and staff, why, who sees it and how it is protected.",
            "البيانات التي يحفظها النادي عن المشتركين والموظفين، ولماذا، ومن يطّلع عليها، وكيف تُحمى.",
            PrivacyAr, PrivacyEn),
        new(DocumentCodes.CompanyPolicy, DocumentAudience.Staff, "Company policy and staff rules", "سياسة الشركة ونظام العمل", 2,
            "Working hours, attendance, leave, overtime, the penalties ladder, conduct, cash and confidentiality.",
            "ساعات العمل والحضور والإجازات والعمل الإضافي وسلم العقوبات والسلوك والنقد والسرية.",
            CompanyAr, CompanyEn),
        new(DocumentCodes.MemberTerms, DocumentAudience.Members, "Membership terms and conditions", "شروط وأحكام الاشتراك", 3,
            "Membership, renewal, payments, refunds and freezing, gym rules, health and liability, conduct.",
            "الاشتراك والتجديد والدفع والاسترداد والتجميد وقواعد الصالة والصحة والمسؤولية والسلوك.",
            TermsAr, TermsEn),
        new(DocumentCodes.EmploymentContract, DocumentAudience.Staff, "Employment contract", "عقد عمل", 4,
            "A fixed-term contract per employee: position, dates, probation, pay, hours, leave, termination, signatures.",
            "عقد محدد المدة لكل موظف: المنصب والمدة والتجربة والأجر والدوام والإجازات والإنهاء والتواقيع.",
            ContractAr, ContractEn),
    ];

    /// <summary>The default of a template code (null for an unknown code).</summary>
    public static DocumentDefault? For(string? code) => All.FirstOrDefault(d => d.Code == code);

    /// <summary>The template rows to seed (one per code).</summary>
    public static DocumentTemplate NewTemplate(DocumentDefault d)
    {
        ArgumentNullException.ThrowIfNull(d);
        return new DocumentTemplate { Code = d.Code, Audience = d.Audience, NameEn = d.NameEn, NameAr = d.NameAr, SortOrder = d.SortOrder };
    }

    /// <summary>A section of the ready text (line ends as "\n" whatever the checkout's line ends are).</summary>
    private static DocumentSection S(string title, string body) => new(title, body.Replace("\r\n", "\n", StringComparison.Ordinal).Trim());
}

/// <summary>One template's ready text and description.</summary>
public sealed record DocumentDefault(
    string Code,
    DocumentAudience Audience,
    string NameEn,
    string NameAr,
    int SortOrder,
    string DescriptionEn,
    string DescriptionAr,
    IReadOnlyList<DocumentSection> SectionsAr,
    IReadOnlyList<DocumentSection> SectionsEn)
{
    public IReadOnlyList<DocumentSection> Sections(DocumentLanguage language) => language == DocumentLanguage.En ? SectionsEn : SectionsAr;
}
