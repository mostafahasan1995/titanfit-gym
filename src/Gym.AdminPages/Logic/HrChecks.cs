using System.Globalization;
using System.IO;
using Gym.Admin.Pages;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// Reads what the admin typed on the HR pages (H1). Each check gives the value or the message to show under the input.
/// They only check the form; the rules themselves (pay, overtime, absences) are the server's.
/// </summary>
public static class HrChecks
{
    /// <summary>The largest photo of a medical report the server takes.</summary>
    public const long MaxPhotoBytes = 5L * 1024 * 1024;

    /// <summary>The national number on the Syrian ID card: 11 digits.</summary>
    public const int NationalNoLength = 11;

    /// <summary>
    /// A time of day: "7", "07", "7:30", "07:30", "1730", "17.30" (Western or Arabic-Indic digits), 00:00 to 23:59.
    /// </summary>
    public static (TimeOnly? Value, LocalText? Error) Time(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, AdminText.Required);
        }

        var value = SearchText.NormalizeDigits(text.Trim()).Replace('٫', ':').Replace('.', ':').Replace('٬', ':');
        string hours;
        string minutes;
        var colon = value.IndexOf(':', StringComparison.Ordinal);
        if (colon >= 0)
        {
            hours = value[..colon];
            minutes = value[(colon + 1)..];
        }
        else if (value.Length <= 2)
        {
            hours = value;
            minutes = "0";
        }
        else
        {
            hours = value[..^2];
            minutes = value[^2..];
        }

        return hours.Length is >= 1 and <= 2 && minutes.Length is >= 1 and <= 2
            && int.TryParse(hours, NumberStyles.None, CultureInfo.InvariantCulture, out var h)
            && int.TryParse(minutes, NumberStyles.None, CultureInfo.InvariantCulture, out var m)
            && h is >= 0 and <= 23 && m is >= 0 and <= 59
            ? (new TimeOnly(h, m), null)
            : (null, HrText.TimeInvalid);
    }

    /// <summary>A start and an end on the same day (a shift, an overtime request): the end after the start.</summary>
    public static LocalText? TimeRange(TimeOnly start, TimeOnly end) => end > start ? null : HrText.EndAfterStart;

    /// <summary>An overtime multiplier above 0 and up to 10 ("1", "1.5", "×1.25", "١٫٥"). Empty: null without an error when optional.</summary>
    public static (decimal? Value, LocalText? Error) Multiplier(string? text, bool optional = false)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return optional ? (null, null) : (null, AdminText.Required);
        }

        var value = SearchText.NormalizeDigits(text.Trim()).Replace('٫', '.').TrimStart('×', 'x', 'X').Trim();
        return decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var multiplier)
            && multiplier > 0m && multiplier <= 10m
            ? (multiplier, null)
            : (null, HrText.MultiplierInvalid);
    }

    /// <summary>The national number for the ID card scan: empty (none) or 11 digits (Arabic-Indic digits are read too).</summary>
    public static (string? Value, LocalText? Error) NationalNo(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, null);
        }

        var digits = SearchText.NormalizeDigits(text.Trim());
        return digits.Length == NationalNoLength && digits.All(char.IsAsciiDigit) ? (digits, null) : (null, HrText.NationalNoInvalid);
    }

    /// <summary>A day range: both days picked, the last not before the first. Returns the error for the "to" field.</summary>
    public static (LocalText? FromError, LocalText? ToError) DayRange(DateOnly? from, DateOnly? to) =>
        (from is null ? HrText.DateRequired : null,
         to is null ? HrText.DateRequired : from is { } f && to < f ? HrText.ToBeforeFrom : null);

    /// <summary>A sick leave needs a reason or a photo of the medical report (owner's decision 4); other leave needs neither.</summary>
    public static LocalText? SickLeave(LeaveType type, string? reason, bool hasPhoto) =>
        type == LeaveType.Sick && string.IsNullOrWhiteSpace(reason) && !hasPhoto ? LeaveText.SickNeedsReason : null;

    /// <summary>The content type of a report photo by its file name, and whether its size is fine.</summary>
    public static (string? ContentType, LocalText? Error) Photo(string fileName, long length)
    {
        var extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        var type = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => null,
        };
        if (type is null)
        {
            return (null, HrErrors.AttachmentType);
        }

        return length is <= 0 or > MaxPhotoBytes ? (null, HrErrors.AttachmentTooBig) : (type, null);
    }

    /// <summary>
    /// The months a pay change can start from: last month (its payroll may still be a draft) to a year ahead. A paid
    /// month is refused by the server (<c>payroll_paid</c>).
    /// </summary>
    public static IReadOnlyList<DateOnly> EffectiveMonths(DateOnly today)
    {
        var first = HrFormat.MonthStart(today).AddMonths(-1);
        return [.. Enumerable.Range(0, 14).Select(i => first.AddMonths(i))];
    }

    /// <summary>Minutes from a form ("45", "1:30" for 90); 0 to <paramref name="max"/>.</summary>
    public static (int? Value, LocalText? Error) Minutes(string? text, int max)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, AdminText.Required);
        }

        var value = SearchText.NormalizeDigits(text.Trim());
        var colon = value.IndexOf(':', StringComparison.Ordinal);
        int minutes;
        if (colon >= 0)
        {
            if (!int.TryParse(value[..colon], NumberStyles.None, CultureInfo.InvariantCulture, out var h)
                || !int.TryParse(value[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var m) || m > 59)
            {
                return (null, AdminText.WholeNumber);
            }

            minutes = h * 60 + m;
        }
        else if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out minutes))
        {
            return (null, AdminText.WholeNumber);
        }

        return minutes <= max ? (minutes, null) : (null, FormChecks.RangeError(0, max));
    }
}
