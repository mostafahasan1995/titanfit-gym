using Gym.Contracts;
using Gym.Domain;

namespace Gym.UI.Station;

/// <summary>The strings of the PC's section setting (A1).</summary>
public static class StationSectionText
{
    public static LocalText Section { get; } = new("This PC's section", "قسم هذا الجهاز");

    public static LocalText SectionHint { get; } = new("For this app only: its sales, payments and shifts on this PC use this section's cash box and warehouse.", "لهذا البرنامج فقط: مبيعاته ودفعاته وورديته على هذا الجهاز تُسجَّل على صندوق هذا القسم ومستودعه.");

    public static LocalText Default { get; } = new("As the app (default)", "حسب التطبيق (الافتراضي)");

    /// <summary>0 = the id: the setting names a section this PC does not know (yet).</summary>
    public static LocalText Unknown { get; } = new("Section {0}", "القسم {0}");
}

/// <summary>A section to choose for the PC; <see cref="Id"/> null: the app's own.</summary>
public sealed record StationSectionChoice(int? Id, string Name);

/// <summary>Which sections a PC can work for (A1).</summary>
public static class StationSections
{
    /// <summary>The sections every gym starts with, for a PC that has not copied the manager's list yet.</summary>
    public static IReadOnlyList<SectionDto> BuiltIn { get; } =
        Gym.Domain.Section.Defaults().Select(s => new SectionDto(s.Id, s.Code, s.NameEn, s.NameAr, s.WarehouseId, s.SortOrder, true)).ToList();

    /// <summary>The app's own first, then the active sections in the manager's order; the saved one stays in the list.</summary>
    public static IReadOnlyList<StationSectionChoice> Choices(IReadOnlyList<SectionDto> sections, int? current, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(sections);
        var list = sections.Where(s => s.IsActive || s.Id == current).OrderBy(s => s.SortOrder).ThenBy(s => s.Id)
            .Select(s => new StationSectionChoice(s.Id, Name(s.NameEn, s.NameAr, language)))
            .Prepend(new StationSectionChoice(null, StationSectionText.Default.For(language)))
            .ToList();
        if (current is { } id && sections.All(s => s.Id != id))
        {
            list.Add(new StationSectionChoice(id, StationSectionText.Unknown.Format(language, id)));
        }

        return list;
    }

    /// <summary>The name in the language, the other one when it is empty.</summary>
    public static string Name(string nameEn, string nameAr, AppLanguage language)
    {
        var (name, other) = language == AppLanguage.Arabic ? (nameAr, nameEn) : (nameEn, nameAr);
        return string.IsNullOrWhiteSpace(name) ? other : name;
    }
}
