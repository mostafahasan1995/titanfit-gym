using System.Globalization;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Reception.Logic;

/// <summary>
/// The manager's own member fields (H2 custom fields) at reception: which ones to show, their values as shown and as typed,
/// and the check of a typed value (the same rule the server and the station use, <see cref="ListRules.NormalizeFieldValue"/>).
/// Always optional: a blank value is no value.
/// </summary>
public static class MemberFields
{
    public const int TextMaxLength = MemberFieldValue.ValueMaxLength;

    /// <summary>The active member fields in the manager's order.</summary>
    public static IReadOnlyList<CustomFieldDto> Active(IEnumerable<CustomFieldDto> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return fields.Where(f => f.IsActive && f.Entity == CustomFieldEntity.Member).OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToList();
    }

    public static string Label(CustomFieldDto field, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(field);
        return language == AppLanguage.Arabic && !string.IsNullOrWhiteSpace(field.LabelAr) ? field.LabelAr : field.LabelEn;
    }

    public static string OptionLabel(CustomFieldOptionDto option, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(option);
        return language == AppLanguage.Arabic && !string.IsNullOrWhiteSpace(option.LabelAr) ? option.LabelAr : option.LabelEn;
    }

    /// <summary>A member's stored value of a field, or null.</summary>
    public static string? ValueOf(IReadOnlyList<CustomFieldValueDto>? values, int definitionId) =>
        values?.FirstOrDefault(v => v.DefinitionId == definitionId)?.Value is { Length: > 0 } value ? value : null;

    /// <summary>A stored value as shown: the choice's label, the day in words, the number or text as stored; null for none.</summary>
    public static string? Display(CustomFieldDto field, string? value, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return field.Kind switch
        {
            CustomFieldKind.Choice => field.Options.FirstOrDefault(o => o.Key == value) is { } option ? OptionLabel(option, language) : value,
            CustomFieldKind.Date => TryDay(value) is { } day ? DateText.ShortDate(day, language) : value,
            _ => value,
        };
    }

    /// <summary>A stored value in an edit box: a day as dd/MM/yyyy, the rest as stored.</summary>
    public static string ForInput(CustomFieldDto field, string? value)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field.Kind == CustomFieldKind.Date && TryDay(value) is { } day
            ? day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
            : value ?? "";
    }

    /// <summary>The value to store for what was typed (null: no value), or the reason it does not fit the field.</summary>
    public static (string? Value, string? Error) Read(CustomFieldDto field, string? input, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(field);
        try
        {
            return (ListRules.NormalizeFieldValue(field.Kind, input, field.Options.Select(o => o.Key).ToList(), field.LabelEn), null);
        }
        catch (DomainException)
        {
            var error = field.Kind switch
            {
                CustomFieldKind.Number => ReceptionStationText.FieldNumberInvalid,
                CustomFieldKind.Date => ReceptionStationText.FieldDateInvalid,
                CustomFieldKind.Choice => ReceptionStationText.FieldChoiceInvalid,
                _ => ReceptionStationText.FieldTooLong,
            };
            return (null, error.For(language));
        }
    }

    /// <summary>The facts of a member's fields for the details card: label and shown value ("—" for none).</summary>
    public static IReadOnlyList<(string Label, string Value)> Facts(
        IEnumerable<CustomFieldDto> fields, IReadOnlyList<CustomFieldValueDto>? values, AppLanguage language) =>
        Active(fields).Select(f => (Label(f, language), Display(f, ValueOf(values, f.Id), language) ?? "—")).ToList();

    private static DateOnly? TryDay(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
}

/// <summary>
/// Where a member stands with the membership terms (H3): "Terms accepted · version 3 on 4 Dec 2026", "Accepted version 2 on
/// … · the terms are now version 3", "Terms not accepted yet". A notice only: nothing is ever refused for it.
/// </summary>
public static class TermsStatus
{
    /// <summary>The member terms' status among a member's statuses (by the template code).</summary>
    public static AcceptanceStatusDto? Terms(IEnumerable<AcceptanceStatusDto> statuses)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        return statuses.FirstOrDefault(s => s.Code == DocumentCodes.MemberTerms);
    }

    public static string Line(AcceptanceStatusDto? status, AppLanguage language)
    {
        if (status?.Latest is not { } latest)
        {
            return ReceptionStationText.TermsNotAccepted.For(language);
        }

        var day = DateText.ShortDate(DateOnly.FromDateTime(latest.AcceptedAt.ToLocalTime()), language);
        var text = status!.AcceptedCurrent
            ? ReceptionStationText.TermsAccepted.Format(language, latest.Version, day)
            : ReceptionStationText.TermsOlder.Format(language, latest.Version, day, status.CurrentVersion);
        return BidiText.FixNumbers(text, language);
    }

    /// <summary>Green when the current version is accepted, amber for an older one, grey for none.</summary>
    public static PillTone Tone(AcceptanceStatusDto? status) => status?.Latest is null
        ? PillTone.Neutral
        : status!.AcceptedCurrent ? PillTone.Good : PillTone.Warning;

    /// <summary>The terms step comes after a renewal only when the member has not accepted the current version.</summary>
    public static bool AskAtRenewal(AcceptanceStatusDto? status) => status is not null && !status.AcceptedCurrent;
}
