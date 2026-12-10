using System.Globalization;
using Gym.Admin.Pages;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>Whose acceptances the list shows.</summary>
public enum AcceptanceAudience
{
    All,
    Members,
    Staff,
}

/// <summary>
/// The acceptances on screen (H3): who accepted which template version, filtered by members / staff, a template, an
/// older version only and a name; the words of a row; the templates a staff member acknowledges. Recorded, never required.
/// </summary>
public static class AcceptanceList
{
    public static IReadOnlyList<DocumentAcceptanceDto> Filter(
        IEnumerable<DocumentAcceptanceDto> all, AcceptanceAudience who, int? templateId, bool olderOnly, string? query)
    {
        ArgumentNullException.ThrowIfNull(all);
        var text = (query ?? "").Trim();
        return all
            .Where(a => who switch
            {
                AcceptanceAudience.Members => a.MemberId is not null,
                AcceptanceAudience.Staff => a.StaffId is not null,
                _ => true,
            })
            .Where(a => templateId is null || a.TemplateId == templateId)
            .Where(a => !olderOnly || !a.IsCurrentVersion)
            .Where(a => text.Length == 0 || (Person(a) ?? "").Contains(text, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(a => a.AcceptedAt)
            .ToList();
    }

    /// <summary>The member's or the staff member's name.</summary>
    public static string? Person(DocumentAcceptanceDto acceptance)
    {
        ArgumentNullException.ThrowIfNull(acceptance);
        return acceptance.MemberName ?? acceptance.StaffName;
    }

    public static LocalText Kind(DocumentAcceptanceDto acceptance)
    {
        ArgumentNullException.ThrowIfNull(acceptance);
        return acceptance.MemberId is not null ? AcceptancesText.KindMember : AcceptancesText.KindStaff;
    }

    public static string Document(DocumentAcceptanceDto acceptance, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(acceptance);
        return language == AppLanguage.Arabic ? acceptance.NameAr : acceptance.NameEn;
    }

    /// <summary>"Version 3".</summary>
    public static string Version(int number, AppLanguage language) =>
        AcceptancesText.VersionNumber.Format(language, number.ToString(CultureInfo.InvariantCulture));

    public static LocalText ContextName(AcceptanceContext context) => context switch
    {
        AcceptanceContext.Registration => AcceptancesText.AtRegistration,
        AcceptanceContext.Renewal => AcceptancesText.AtRenewal,
        _ => AcceptancesText.AtOther,
    };

    /// <summary>"12 acceptances · 3 of an older version".</summary>
    public static string Summary(IReadOnlyCollection<DocumentAcceptanceDto> list, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(list);
        var older = list.Count(a => !a.IsCurrentVersion);
        var count = AcceptancesText.Count.Format(language, NumberText.Format(list.Count));
        return older == 0 ? count : count + " · " + AcceptancesText.OlderCount.Format(language, NumberText.Format(older));
    }

    /// <summary>The templates a staff member acknowledges (company policy, privacy policy): staff or everyone, not the contract.</summary>
    public static IReadOnlyList<DocumentTemplateDto> StaffTemplates(IEnumerable<DocumentTemplateDto> templates)
    {
        ArgumentNullException.ThrowIfNull(templates);
        return templates
            .Where(t => t.IsActive && !t.IsContract && t.Audience is DocumentAudience.Staff or DocumentAudience.Everyone)
            .OrderBy(t => t.SortOrder)
            .ToList();
    }

    /// <summary>
    /// Where a staff member stands with a template: "Version 2 on 3 Dec 2026", "An older version (v1) on …" or "Not yet".
    /// </summary>
    public static string Standing(AcceptanceStatusDto status, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(status);
        if (status.Latest is not { } latest)
        {
            return AcceptancesText.NotYet.For(language);
        }

        var day = DateText.ShortDate(DateOnly.FromDateTime(latest.AcceptedAt.ToLocalTime()), language);
        return status.AcceptedCurrent
            ? AcceptancesText.AcceptedOn.Format(language, Version(latest.Version, language), day)
            : AcceptancesText.OlderOn.Format(language, Version(latest.Version, language), day);
    }
}

/// <summary>Staff messages for the server's H3 error codes (documents and contracts); the rest go to <see cref="AdminErrors"/>.</summary>
public static class DocumentErrors
{
    public static LocalText ContractSigned { get; } = new(
        "This contract is signed: its text is frozen. Renew it or end it instead.",
        "هذا العقد موقّع ونصّه مُجمَّد. جدّده أو أنهِه بدلًا من ذلك.");

    public static LocalText ContractNotSigned { get; } = new(
        "A draft is not ended: delete it instead.",
        "المسودة لا تُنهى: احذفها بدلًا من ذلك.");

    public static LocalText InvalidContract { get; } = new(
        "A contract lasts 1 to 120 months, with 0 to 12 months of probation.",
        "مدة العقد من شهر إلى 120 شهرًا، وفترة التجربة من 0 إلى 12 شهرًا.");

    public static LocalText SignatureRequired { get; } = new(
        "Draw at least one signature, or choose \"Signed on paper\".",
        "ارسم توقيعًا واحدًا على الأقل، أو اختر \"وُقّع على الورق\".");

    public static LocalText InvalidSignature { get; } = new("The signature could not be read. Clear it and sign again.", "تعذّرت قراءة التوقيع. امسحه ووقّع من جديد.");

    public static LocalText SignatureTooLarge { get; } = new(
        "The signature image is too large (200 KB at most). Clear it and sign again.",
        "صورة التوقيع كبيرة جدًا (200 كيلوبايت كحد أقصى). امسحها ووقّع من جديد.");

    public static LocalText InvalidTemplate { get; } = new(
        "The text is too long: up to 100 sections, a title up to 200 characters and a section up to 20,000.",
        "النص طويل جدًا: حتى 100 قسم، والعنوان حتى 200 حرف، والقسم حتى 20,000 حرف.");

    public static LocalText InvalidPlaceholder { get; } = new("That value cannot be set by hand.", "لا يمكن إدخال هذه القيمة يدويًا.");

    public static LocalText InvalidSetting { get; } = new("The contract notice is 0 to 365 days.", "مدة التنبيه قبل انتهاء العقد من 0 إلى 365 يومًا.");

    public static LocalText NotFound { get; } = new("It was removed meanwhile. The list was loaded again.", "حُذف في هذه الأثناء. أُعيد تحميل القائمة.");

    public static LocalText? For(string? code) => code switch
    {
        "contract_signed" => ContractSigned,
        "contract_not_signed" => ContractNotSigned,
        "invalid_contract" => InvalidContract,
        "signature_required" => SignatureRequired,
        "invalid_signature" => InvalidSignature,
        "signature_too_large" => SignatureTooLarge,
        "invalid_template" => InvalidTemplate,
        "invalid_placeholder" => InvalidPlaceholder,
        "invalid_setting" => InvalidSetting,
        "contract_not_found" or "document_template_not_found" or "document_version_not_found" or "acceptance_not_found" => NotFound,
        _ => null,
    };

    public static string Describe(Exception error, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error is GymApiException { Code: var code } && For(code) is { } text ? text.For(language) : AdminErrors.Describe(error, language);
    }
}

/// <summary>The document settings form (the gym's details for the placeholders and the contracts' notice days).</summary>
public static class DocumentSettingsForm
{
    /// <summary>The notice days typed: 0 to 365 (empty = the default 30).</summary>
    public static (int? Value, LocalText? Error) NoticeDays(string? text)
    {
        var trimmed = (text ?? "").Trim();
        if (trimmed.Length == 0)
        {
            return (ContractRules.DefaultNoticeDays, null);
        }

        return int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var days) && days <= ContractRules.MaxNoticeDays
            ? (days, null)
            : (null, DocumentErrors.InvalidSetting);
    }

    /// <summary>
    /// The settings to send: the gym name (required, kept when empty), the other details (empty clears one), the days.
    /// </summary>
    public static DocumentSettingsDto Build(string? gymName, string? legalName, string? address, string? phone, string? manager, string? registrationNo, int noticeDays) =>
        new(
            string.IsNullOrWhiteSpace(gymName) ? null : gymName.Trim(),
            (legalName ?? "").Trim(),
            (address ?? "").Trim(),
            (phone ?? "").Trim(),
            (manager ?? "").Trim(),
            (registrationNo ?? "").Trim(),
            noticeDays);
}

/// <summary>How large a signature drawn on the screen is saved (a PNG of at most 200 KB, <see cref="ContractRules.MaxSignatureBytes"/>).</summary>
public static class SignatureImage
{
    /// <summary>The widest saved image in pixels (a signature is crisp at that size on A4).</summary>
    public const double MaxWidth = 900;

    /// <summary>The scale of the drawing in the saved image: twice the screen, smaller for a very wide drawing.</summary>
    public static double Scale(double width, double height)
    {
        if (width <= 0 || height <= 0)
        {
            return 1;
        }

        return Math.Clamp(Math.Min(2.0, MaxWidth / width), 0.25, 2.0);
    }

    /// <summary>True when the bytes can be sent (a PNG within the limit).</summary>
    public static bool Fits(byte[]? png) => png is { Length: > 0 } bytes && bytes.Length <= ContractRules.MaxSignatureBytes && ContractRules.IsPng(bytes);
}
