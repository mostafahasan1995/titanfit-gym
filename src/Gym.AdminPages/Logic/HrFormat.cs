using System.Globalization;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// How the HR pages show minutes, times, shifts, weeks and names (H1). Western digits; numbers inside Arabic text go
/// through <see cref="BidiText.FixNumbers"/>, so they keep their order.
/// </summary>
public static class HrFormat
{
    /// <summary>The gym's week starts on Saturday (as the reports' "this week").</summary>
    public const DayOfWeek FirstDayOfWeek = DayOfWeek.Saturday;

    /// <summary>"45 min", "7 h 30 min", "8 h" / "45 د"، "7 س 30 د"، "8 س". Negative values get a minus.</summary>
    public static string Minutes(int minutes, AppLanguage language)
    {
        var sign = minutes < 0 ? "-" : "";
        var abs = Math.Abs(minutes);
        var hours = abs / 60;
        var rest = abs % 60;
        var text = hours == 0
            ? HrText.MinutesShort.Format(language, sign + rest.ToString(CultureInfo.InvariantCulture))
            : rest == 0
                ? HrText.HoursShort.Format(language, sign + NumberText.Format(hours))
                : HrText.HoursMinutes.Format(language, sign + NumberText.Format(hours), rest.ToString("00", CultureInfo.InvariantCulture));
        return BidiText.FixNumbers(text, language);
    }

    /// <summary>"—" for 0, otherwise <see cref="Minutes"/>.</summary>
    public static string MinutesOrDash(int minutes, AppLanguage language) => minutes == 0 ? AdminText.Dash.For(language) : Minutes(minutes, language);

    /// <summary>"07:00".</summary>
    public static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"07:00–12:00" (in Arabic each time stays left-to-right and the range reads right to left).</summary>
    public static string TimeRange(TimeOnly start, TimeOnly end, AppLanguage language) =>
        BidiText.FixNumbers($"{Time(start)}–{Time(end)}", language);

    /// <summary>A compact time for the week grid: "7", "17:30" (whole hours without minutes).</summary>
    public static string ShortTime(TimeOnly time) =>
        time.Minute == 0 ? time.Hour.ToString(CultureInfo.InvariantCulture) : time.ToString("H:mm", CultureInfo.InvariantCulture);

    /// <summary>"7–12", "12–17:30" (the week grid; in Arabic each time keeps its order).</summary>
    public static string ShortRange(TimeOnly start, TimeOnly end, AppLanguage language) =>
        BidiText.FixNumbers($"{ShortTime(start)}–{ShortTime(end)}", language);

    /// <summary>"15 Nov" / "15 تشرين الثاني" (a day without its year, in tables).</summary>
    public static string DayMonth(DateOnly day, AppLanguage language)
    {
        var date = DateText.ShortDate(day, language);
        var year = day.Year.ToString(CultureInfo.InvariantCulture);
        return date.EndsWith(year, StringComparison.Ordinal) ? date[..^year.Length].TrimEnd() : date;
    }

    /// <summary>"15 Nov · 07:40": the local day (without its year) and time of a UTC moment.</summary>
    public static string DayMonthTime(DateTime utc, AppLanguage language)
    {
        var local = utc.ToLocalTime();
        return DayMonth(DateOnly.FromDateTime(local), language) + " · " + local.ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    /// <summary>The local time of a UTC punch: "07:02".</summary>
    public static string LocalTime(DateTime utc) => DateText.Time(utc);

    /// <summary>The English or Arabic name (the other one when it is empty).</summary>
    public static string Name(string? en, string? ar, AppLanguage language)
    {
        var first = language == AppLanguage.Arabic ? ar : en;
        var second = language == AppLanguage.Arabic ? en : ar;
        return !string.IsNullOrWhiteSpace(first) ? first.Trim() : second?.Trim() ?? "";
    }

    public static string PositionName(PositionDto position, AppLanguage language) => Name(position.NameEn, position.NameAr, language);

    public static string ShiftName(WorkShiftDto shift, AppLanguage language) => Name(shift.NameEn, shift.NameAr, language);

    /// <summary>"Trainers – morning · 07:00–12:00".</summary>
    public static string ShiftWithTimes(WorkShiftDto shift, AppLanguage language) =>
        ShiftName(shift, language) + " · " + TimeRange(shift.Start, shift.End, language);

    /// <summary>The employee's position name, or "No position".</summary>
    public static string PositionOf(EmployeeDto employee, AppLanguage language) =>
        employee.PositionId is null ? HrText.NoPosition.For(language) : Name(employee.PositionNameEn, employee.PositionNameAr, language);

    /// <summary>"Staff – morning" and on the next line "07:00–15:00", or "No shift set".</summary>
    public static string ShiftOf(EmployeeDto employee, AppLanguage language)
    {
        if (employee.ShiftId is null)
        {
            return HrText.NoShift.For(language);
        }

        var name = Name(employee.ShiftNameEn, employee.ShiftNameAr, language);
        return employee.ShiftStart is { } start && employee.ShiftEnd is { } end ? name + "\n" + TimeRange(start, end, language) : name;
    }

    /// <summary>"Friday" or "None".</summary>
    public static string DayOff(DayOfWeek? day, AppLanguage language) =>
        day is { } d ? HrText.DayName(d).For(language) : HrText.NoDayOff.For(language);

    /// <summary>"×1.5" (no trailing zeros).</summary>
    public static string Multiplier(decimal multiplier, AppLanguage language) =>
        HrText.Times.Format(language, multiplier.ToString("0.##", CultureInfo.InvariantCulture));

    /// <summary>"1.5" for a form field.</summary>
    public static string MultiplierValue(decimal multiplier) => multiplier.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The hourly rate (salary ÷ monthly hours) in the terms' currency, rounded for the screen: "$1.15 / hour".</summary>
    public static string HourlyRate(PositionTermsDto terms, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(terms);
        var rate = terms.Currency == Currency.Syp ? CurrencyRules.RoundSyp(terms.HourlyRate) : Math.Round(terms.HourlyRate, 2, MidpointRounding.AwayFromZero);
        return BidiText.FixNumbers(HrText.PerHour.Format(language, Money.Format(terms.Currency, rate, language)), language);
    }

    /// <summary>"1 day", "2 days", "5 days", "14 days" / "يوم واحد"، "يومان"، "5 أيام"، "14 يومًا".</summary>
    public static string Days(int days, AppLanguage language)
    {
        var text = days == 0 ? HrText.DaysZero.For(language) : AdminText.Counted(days, HrText.DayOne, HrText.DayTwo, HrText.DaysFew, HrText.DaysMany, language);

        // A balance below 0: the minus stays in front of the number in Arabic.
        return days < 0 && language == AppLanguage.Arabic ? text.Replace(NumberText.Format(days), BidiText.Ltr(NumberText.Format(days)), StringComparison.Ordinal) : text;
    }

    /// <summary>The Saturday on or before <paramref name="day"/>.</summary>
    public static DateOnly WeekStart(DateOnly day)
    {
        var back = ((int)day.DayOfWeek - (int)FirstDayOfWeek + 7) % 7;
        return day.AddDays(-back);
    }

    /// <summary>The 7 days of the week that starts on <paramref name="start"/> (Saturday to Friday).</summary>
    public static IReadOnlyList<DateOnly> WeekDays(DateOnly start) => [.. Enumerable.Range(0, 7).Select(i => start.AddDays(i))];

    /// <summary>The days of the week from Saturday to Friday (for the day-off pickers).</summary>
    public static IReadOnlyList<DayOfWeek> DaysSaturdayFirst { get; } =
        [DayOfWeek.Saturday, DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];

    /// <summary>"Sat 5 Dec" / "سبت 5 كانون الأول" (the column head of the week).</summary>
    public static string DayHead(DateOnly day, AppLanguage language) => HrText.DayShort(day.DayOfWeek).For(language) + " " + DayMonth(day, language);

    /// <summary>"5 – 11 Dec 2026" style: the first and the last day of a range.</summary>
    public static string DateRange(DateOnly from, DateOnly to, AppLanguage language) =>
        BidiText.FixNumbers(HrText.Range.Format(language, DateText.ShortDate(from, language), DateText.ShortDate(to, language)), language);

    /// <summary>The first day of <paramref name="day"/>'s month.</summary>
    public static DateOnly MonthStart(DateOnly day) => new(day.Year, day.Month, 1);

    /// <summary>The last day of <paramref name="day"/>'s month.</summary>
    public static DateOnly MonthEnd(DateOnly day) => MonthStart(day).AddMonths(1).AddDays(-1);

    /// <summary>The local day of a UTC time.</summary>
    public static DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(utc.ToLocalTime());

    /// <summary>A local day and time to UTC (what the server stores).</summary>
    public static DateTime ToUtc(DateOnly day, TimeOnly time) => day.ToDateTime(time, DateTimeKind.Local).ToUniversalTime();

    /// <summary>The local time of day of a UTC time.</summary>
    public static TimeOnly LocalTimeOf(DateTime utc) => TimeOnly.FromDateTime(utc.ToLocalTime());
}
