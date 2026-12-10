using System.Globalization;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// The custom fields of members and staff (H2): names and kinds, a value as shown (a choice's label, a date in the
/// language), a typed value checked and made canonical (<see cref="ListRules.NormalizeFieldValue"/>, the server's rule),
/// the choices typed one per line ("English | Arabic"), and the save request of a definition.
/// </summary>
public static class CustomFieldLogic
{
    public static LocalText KindName(CustomFieldKind kind) => kind switch
    {
        CustomFieldKind.Number => CustomFieldsText.KindNumber,
        CustomFieldKind.Date => CustomFieldsText.KindDate,
        CustomFieldKind.Choice => CustomFieldsText.KindChoice,
        _ => CustomFieldsText.KindText,
    };

    public static string Label(CustomFieldDto field, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(field);
        return HrFormat.Name(field.LabelEn, field.LabelAr, language);
    }

    public static string OtherLabel(CustomFieldDto field, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(field);
        return language == AppLanguage.Arabic ? field.LabelEn : field.LabelAr;
    }

    public static string OptionLabel(CustomFieldOptionDto option, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(option);
        return HrFormat.Name(option.LabelEn, option.LabelAr, language);
    }

    /// <summary>The stored value of a field, or null.</summary>
    public static string? ValueOf(IReadOnlyList<CustomFieldValueDto>? values, int definitionId) =>
        values?.FirstOrDefault(v => v.DefinitionId == definitionId)?.Value;

    /// <summary>A value as shown: a choice's label, a day in the language, a number or text as it is; "—" for none.</summary>
    public static string Display(CustomFieldDto field, string? value, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (string.IsNullOrWhiteSpace(value))
        {
            return AdminText.Dash.For(language);
        }

        return field.Kind switch
        {
            CustomFieldKind.Choice => field.Options.FirstOrDefault(o => o.Key == value) is { } option ? OptionLabel(option, language) : value,
            CustomFieldKind.Date => ParseDay(value) is { } day ? DateText.ShortDate(day, language) : value,
            _ => value,
        };
    }

    /// <summary>The active fields that have a value, in their order, with the value as shown.</summary>
    public static IReadOnlyList<(CustomFieldDto Field, string Value)> Shown(
        IReadOnlyList<CustomFieldDto> fields, IReadOnlyList<CustomFieldValueDto>? values, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return fields
            .Where(f => f.IsActive)
            .OrderBy(f => f.SortOrder).ThenBy(f => f.Id)
            .Select(f => (Field: f, Raw: ValueOf(values, f.Id)))
            .Where(x => !string.IsNullOrWhiteSpace(x.Raw))
            .Select(x => (Field: x.Field, Value: Display(x.Field, x.Raw, language)))
            .ToList();
    }

    /// <summary>A stored day (yyyy-MM-dd), or null.</summary>
    public static DateOnly? ParseDay(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    /// <summary>A day as stored (yyyy-MM-dd).</summary>
    public static string DayValue(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>
    /// A typed value checked against the field's kind and made canonical (null: no value, clears it), or the error to show.
    /// </summary>
    public static (string? Value, LocalText? Error) Normalize(CustomFieldDto field, string? text)
    {
        ArgumentNullException.ThrowIfNull(field);
        try
        {
            return (ListRules.NormalizeFieldValue(field.Kind, text, field.Options.Select(o => o.Key).ToList(), field.LabelEn), null);
        }
        catch (DomainException)
        {
            return (null, field.Kind switch
            {
                CustomFieldKind.Number => CustomFieldsText.NumberInvalid,
                CustomFieldKind.Date => CustomFieldsText.DateInvalid,
                CustomFieldKind.Choice => CustomFieldsText.ChoiceInvalid,
                _ => CustomFieldsText.TextTooLong,
            });
        }
    }

    /// <summary>"A+, A-, B+, B-, O+ …" (the first five choices in the language).</summary>
    public static string OptionsText(CustomFieldDto field, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(field);
        var labels = field.Options.Take(5).Select(o => InSentence(OptionLabel(o, language), language)).ToList();
        var text = string.Join(language == AppLanguage.Arabic ? "، " : ", ", labels);
        return field.Options.Count > 5 ? text + " …" : text;
    }

    /// <summary>
    /// A name without Arabic letters inside Arabic text ("A+", "Weight (kg)"): one left-to-right value, so it does not come
    /// out as "+A" or "(Weight (kg". Other names and English text are returned unchanged.
    /// </summary>
    public static string InSentence(string name, AppLanguage language) =>
        language == AppLanguage.Arabic && !BidiText.HasRtl(name) ? BidiText.Ltr(name) : name;

    /// <summary>The choices for the edit box, one per line: "English | Arabic" (one name when both are the same).</summary>
    public static string OptionsEditText(IReadOnlyList<CustomFieldOptionDto> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return string.Join(
            Environment.NewLine,
            options.Select(o => string.Equals(o.LabelEn, o.LabelAr, StringComparison.Ordinal) ? o.LabelEn : $"{o.LabelEn} | {o.LabelAr}"));
    }

    /// <summary>
    /// The choices typed one per line ("English | Arabic", or one name for both). A choice whose English name was already
    /// there keeps its key (the stored values stay); a new one gets its key from the server.
    /// </summary>
    public static IReadOnlyList<CustomFieldOptionDto> ParseOptions(string? text, IReadOnlyList<CustomFieldOptionDto> existing)
    {
        ArgumentNullException.ThrowIfNull(existing);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var options = new List<CustomFieldOptionDto>();
        foreach (var line in (text ?? "").Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            var bar = trimmed.IndexOf('|', StringComparison.Ordinal);
            var en = (bar < 0 ? trimmed : trimmed[..bar]).Trim();
            var ar = (bar < 0 ? trimmed : trimmed[(bar + 1)..]).Trim();
            if (en.Length == 0)
            {
                en = ar;
            }

            if (ar.Length == 0)
            {
                ar = en;
            }

            if (en.Length == 0)
            {
                continue;
            }

            var key = existing.FirstOrDefault(o => !used.Contains(o.Key)
                && (string.Equals(o.LabelEn, en, StringComparison.OrdinalIgnoreCase) || string.Equals(o.LabelAr, ar, StringComparison.Ordinal)))?.Key ?? "";
            if (key.Length > 0)
            {
                used.Add(key);
            }

            options.Add(new CustomFieldOptionDto(key, en, ar));
        }

        return options;
    }

    /// <summary>The order of a new field: after the last one of its entity.</summary>
    public static int NextSortOrder(IEnumerable<CustomFieldDto> fields, CustomFieldEntity entity)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return fields.Where(f => f.Entity == entity).Select(f => f.SortOrder).DefaultIfEmpty(0).Max() + 1;
    }

    public sealed record FieldResult(
        SaveCustomFieldRequest? Request, LocalText? EnError, LocalText? ArError, LocalText? OptionsError, LocalText? OrderError)
    {
        public bool IsValid => Request is not null;
    }

    /// <summary>A field definition: both labels, the choices of a choice field, the order (0 to 999).</summary>
    public static FieldResult Validate(
        CustomFieldEntity entity, string? labelEn, string? labelAr, CustomFieldKind kind, string? optionsText, string? order, bool active,
        CustomFieldDto? current)
    {
        var (en, enError) = FormChecks.Required(labelEn);
        var (ar, arError) = FormChecks.Required(labelAr);
        var options = kind == CustomFieldKind.Choice
            ? ParseOptions(optionsText, current?.Options ?? Array.Empty<CustomFieldOptionDto>())
            : Array.Empty<CustomFieldOptionDto>();
        LocalText? optionsError = kind == CustomFieldKind.Choice && options.Count == 0 ? CustomFieldsText.OptionsNeeded : null;
        var (sort, orderError) = FormChecks.WholeNumber(order, 0, 999);
        if (en is null || ar is null || optionsError is not null || sort is not { } sortOrder)
        {
            return new FieldResult(null, enError, arError, optionsError, orderError);
        }

        return new FieldResult(new SaveCustomFieldRequest(entity, en, ar, kind, options, sortOrder, active), null, null, null, null);
    }
}
