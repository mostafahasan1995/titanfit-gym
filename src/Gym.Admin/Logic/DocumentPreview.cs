using System.Globalization;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// The live preview of a template while it is edited (H3): the text not saved yet, filled with the gym's own details
/// (Document settings), today, and the example values of the other placeholders (the staff member, the member, the
/// contract), so the owner sees how a printed copy reads. The print of a saved version comes from the server.
/// </summary>
public static class DocumentPreview
{
    /// <summary>The gym's details on a document, from the document settings.</summary>
    public static DocumentGymInfo Gym(DocumentSettingsDto settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new DocumentGymInfo(
            string.IsNullOrWhiteSpace(settings.GymName) ? GymSettings.DefaultGymName : settings.GymName.Trim(),
            settings.LegalName, settings.Address, settings.Phone, settings.ManagerName, settings.RegistrationNo);
    }

    /// <summary>
    /// The values of every placeholder for the preview: the gym's details and today as they are, the rest from the
    /// examples of the placeholder list (in the document's language).
    /// </summary>
    public static IReadOnlyDictionary<string, string?> Values(
        DocumentSettingsDto settings, DateOnly today, DocumentLanguage language, IEnumerable<PlaceholderInfo>? placeholders = null)
    {
        var values = DocumentPlaceholders.Values(new DocumentContext(Gym(settings), today), language).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        foreach (var info in placeholders ?? DocumentPlaceholders.All)
        {
            if (info.Group is DocumentPlaceholders.GroupGym or DocumentPlaceholders.GroupGeneral)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(values.GetValueOrDefault(info.Key)))
            {
                values[info.Key] = language == DocumentLanguage.En ? info.ExampleEn : info.ExampleAr;
            }
        }

        return values;
    }

    /// <summary>
    /// The print model of a text being edited: the title, the filled sections, blank signature boxes (a contract: the
    /// example employee and the gym's manager), the header with the version, the footer.
    /// </summary>
    public static DocumentPrintDto Build(
        DocumentTemplateDto template,
        string title,
        IReadOnlyList<DocumentSection> sections,
        DocumentLanguage language,
        DocumentSettingsDto settings,
        DateOnly today,
        int version,
        IEnumerable<PlaceholderInfo>? placeholders = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(sections);
        var values = Values(settings, today, language, placeholders);
        var gym = Gym(settings);
        var context = template.IsContract
            ? new DocumentContext(gym, today, new DocumentStaffInfo(0, values.GetValueOrDefault(DocumentPlaceholders.StaffName) ?? ""))
            : new DocumentContext(gym, today);
        var reference = DocumentRender.Label("version", language) + " " + version.ToString(CultureInfo.InvariantCulture);
        var name = string.IsNullOrWhiteSpace(title) ? (language == DocumentLanguage.En ? template.NameEn : template.NameAr) : title.Trim();
        return DocumentRender.Print(new DocumentPrintInput(
            template.Code,
            name,
            language,
            gym,
            DocumentText.Resolve(TemplateEditing.Tidy(sections), values),
            DocumentRender.SignaturesFor(template.Code, template.Audience, context, language),
            reference,
            gym.Name + " · " + name + " · " + reference,
            true,
            null,
            DateTime.UtcNow));
    }

    /// <summary>The placeholder groups the editor offers for a template, in this order (those its prints can fill).</summary>
    public static IReadOnlyList<string> Groups(string code) => code switch
    {
        DocumentCodes.EmploymentContract =>
            [DocumentPlaceholders.GroupStaff, DocumentPlaceholders.GroupContract, DocumentPlaceholders.GroupGym, DocumentPlaceholders.GroupGeneral],
        DocumentCodes.MemberTerms => [DocumentPlaceholders.GroupMember, DocumentPlaceholders.GroupGym, DocumentPlaceholders.GroupGeneral],
        DocumentCodes.CompanyPolicy => [DocumentPlaceholders.GroupStaff, DocumentPlaceholders.GroupGym, DocumentPlaceholders.GroupGeneral],
        _ => [DocumentPlaceholders.GroupGym, DocumentPlaceholders.GroupMember, DocumentPlaceholders.GroupStaff, DocumentPlaceholders.GroupGeneral],
    };

    /// <summary>The placeholders of <paramref name="groups"/>, grouped in that order (the chips of the picker).</summary>
    public static IReadOnlyList<(string Group, IReadOnlyList<PlaceholderInfo> Items)> Chips(IEnumerable<PlaceholderInfo> placeholders, IReadOnlyList<string> groups)
    {
        ArgumentNullException.ThrowIfNull(placeholders);
        ArgumentNullException.ThrowIfNull(groups);
        var all = placeholders.ToList();
        return groups
            .Select(g => (g, (IReadOnlyList<PlaceholderInfo>)all.Where(p => p.Group == g).ToList()))
            .Where(x => x.Item2.Count > 0)
            .ToList();
    }

    /// <summary>The name of a placeholder group (chips' headings).</summary>
    public static LocalText GroupName(string group) => group switch
    {
        DocumentPlaceholders.GroupGym => TemplatesText.GroupGym,
        DocumentPlaceholders.GroupStaff => TemplatesText.GroupStaff,
        DocumentPlaceholders.GroupContract => TemplatesText.GroupContract,
        DocumentPlaceholders.GroupMember => TemplatesText.GroupMember,
        _ => TemplatesText.GroupGeneral,
    };

    /// <summary>A placeholder's plain name in the UI language.</summary>
    public static string Label(PlaceholderInfo info, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(info);
        return language == AppLanguage.Arabic ? info.LabelAr : info.LabelEn;
    }

    /// <summary>The template's name in the UI language.</summary>
    public static string Name(DocumentTemplateDto template, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(template);
        return language == AppLanguage.Arabic ? template.NameAr : template.NameEn;
    }

    /// <summary>"Version 3 · the ready text" / "Version 2 · edited" (the template strip and the editor).</summary>
    public static string VersionLine(DocumentTemplateDto template, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(template);
        return TemplatesText.VersionLine.Format(
            language,
            NumberText.Format(template.CurrentVersion),
            (template.IsDefault ? TemplatesText.DefaultText : TemplatesText.EditedText).For(language));
    }

    /// <summary>Who a template is for, in words.</summary>
    public static LocalText AudienceName(DocumentAudience audience) => audience switch
    {
        DocumentAudience.Members => TemplatesText.ForMembers,
        DocumentAudience.Staff => TemplatesText.ForStaff,
        _ => TemplatesText.ForEveryone,
    };

    /// <summary>The document language of the UI language (the editor and print open in it).</summary>
    public static DocumentLanguage LanguageOf(AppLanguage language) => language == AppLanguage.Arabic ? DocumentLanguage.Ar : DocumentLanguage.En;

    /// <summary>The UI language that lays out a document's language (direction, digits, numbers in Arabic sentences).</summary>
    public static AppLanguage AppLanguageOf(DocumentLanguage language) => language == DocumentLanguage.Ar ? AppLanguage.Arabic : AppLanguage.English;

    /// <summary>
    /// The small line under the gym's name in a document's header: the address, the phone and the registration number
    /// (left-to-right values kept in order inside Arabic text).
    /// </summary>
    public static string HeaderMeta(PrintHeaderDto header, DocumentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(header);
        var ar = language == DocumentLanguage.Ar;
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(header.Address))
        {
            parts.Add(ar ? BidiText.FixNumbers(header.Address.Trim(), AppLanguage.Arabic) : header.Address.Trim());
        }

        if (!string.IsNullOrWhiteSpace(header.Phone))
        {
            parts.Add(DocumentRender.Label("phone", language) + " " + (ar ? BidiText.Ltr(header.Phone.Trim()) : header.Phone.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(header.RegistrationNo))
        {
            parts.Add(DocumentRender.Label("registration", language) + " " + (ar ? BidiText.Ltr(header.RegistrationNo.Trim()) : header.RegistrationNo.Trim()));
        }

        return string.Join(" · ", parts);
    }

    /// <summary>The footer's page label with the numbers: "Page 2 of 3" / "صفحة 2 من 3".</summary>
    public static string PageLabel(string label, int page, int pages)
    {
        ArgumentNullException.ThrowIfNull(label);
        return label
            .Replace("{page}", page.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{pages}", pages.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    /// <summary>A body text in a document's language: numbers in groups kept in order in Arabic.</summary>
    public static string Ink(string text, DocumentLanguage language) =>
        language == DocumentLanguage.Ar ? BidiText.FixNumbers(text, AppLanguage.Arabic) : text;

    /// <summary>
    /// The lines of a signature box: the name ("Name: …" or a line to write on), and the day: "Date: 06/12/2026",
    /// "Signed on paper on 06/12/2026", or a line to fill in.
    /// </summary>
    public static (string Name, string Day) SignatureLines(PrintSignatureDto box, DocumentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(box);
        var name = DocumentRender.Label("name", language) + ": " + (string.IsNullOrWhiteSpace(box.Name) ? DocumentText.Blank + DocumentText.Blank : box.Name.Trim());
        string day;
        if (box.SignedOn is { } on)
        {
            day = (box.OnPaper ? DocumentRender.Label("paper", language) + " " : DocumentRender.Label("date", language) + ": ") + DocumentPlaceholders.Date(on);
        }
        else
        {
            day = DocumentRender.Label("date", language) + ": " + DocumentText.Blank;
        }

        return (Ink(name, language), Ink(day, language));
    }

    /// <summary>A file name for the saved archive or the PDF job ("employment_contract-C-00007-ar").</summary>
    public static string JobName(DocumentPrintDto print)
    {
        ArgumentNullException.ThrowIfNull(print);
        var file = DocumentRender.FileName(print, DocumentExportFormat.Html);
        return file.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ? file[..^5] : file;
    }
}
