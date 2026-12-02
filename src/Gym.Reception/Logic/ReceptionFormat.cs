using Gym.UI;

namespace Gym.Reception.Logic;

/// <summary>The grammatical case of a counted noun in Arabic: "يومان" after a verb, "يومين" after بعد / منذ.</summary>
public enum ArabicCase
{
    /// <summary>"متبقٍ يومان".</summary>
    Nominative,

    /// <summary>"بعد يومين", "منذ يومين".</summary>
    Genitive,
}

/// <summary>Counted days, months, hours and minutes in English and Arabic (one, two, 3 to 10, 11 and up follow different Arabic forms).</summary>
public static class ReceptionFormat
{
    /// <summary>"1 day", "25 days" / "يوم واحد", "يومان", "6 أيام", "25 يومًا".</summary>
    public static string Days(int count, AppLanguage language, ArabicCase arabicCase = ArabicCase.Nominative) => Counted(
        count, language, arabicCase,
        ReceptionText.DayOne, ReceptionText.DayTwo, ReceptionText.DayTwoGenitive, ReceptionText.DaysFew, ReceptionText.DaysMany, ReceptionText.DaysHundred);

    /// <summary>"1 month", "3 months" / "شهر واحد", "شهران", "3 أشهر", "12 شهرًا".</summary>
    public static string Months(int count, AppLanguage language, ArabicCase arabicCase = ArabicCase.Nominative) => Counted(
        count, language, arabicCase,
        ReceptionText.MonthOne, ReceptionText.MonthTwo, ReceptionText.MonthTwoGenitive, ReceptionText.MonthsFew, ReceptionText.MonthsMany, ReceptionText.MonthsHundred);

    /// <summary>"1 h", "3 h" / "ساعة", "ساعتين", "3 ساعات", "11 ساعة".</summary>
    public static string Hours(int count, AppLanguage language, ArabicCase arabicCase = ArabicCase.Nominative) => Counted(
        count, language, arabicCase,
        ReceptionText.HourOne, ReceptionText.HourTwo, ReceptionText.HourTwoGenitive, ReceptionText.HoursFew, ReceptionText.HoursMany, ReceptionText.HoursMany);

    /// <summary>"1 min", "10 min" / "دقيقة", "دقيقتين", "10 دقائق", "40 دقيقة".</summary>
    public static string Minutes(int count, AppLanguage language, ArabicCase arabicCase = ArabicCase.Nominative) => Counted(
        count, language, arabicCase,
        ReceptionText.MinuteOne, ReceptionText.MinuteTwo, ReceptionText.MinuteTwoGenitive, ReceptionText.MinutesFew, ReceptionText.MinutesMany, ReceptionText.MinutesMany);

    /// <summary>
    /// A time span in whole minutes (at least 1): "2 h 10 min", "45 min", "3 h" / "ساعتين و10 دقائق", "45 دقيقة", "3 ساعات"
    /// (Arabic after قبل: the genitive).
    /// </summary>
    public static string Duration(TimeSpan span, AppLanguage language)
    {
        var minutes = Math.Max(1, (int)Math.Floor(span.TotalMinutes));
        var (hours, rest) = (minutes / 60, minutes % 60);
        if (hours == 0)
        {
            return Minutes(rest, language, ArabicCase.Genitive);
        }

        var hoursText = Hours(hours, language, ArabicCase.Genitive);
        return rest == 0 ? hoursText : ReceptionText.HoursAndMinutes.Format(language, hoursText, Minutes(rest, language, ArabicCase.Genitive));
    }

    private static string Counted(
        int count, AppLanguage language, ArabicCase arabicCase,
        LocalText one, LocalText two, LocalText twoGenitive, LocalText few, LocalText many, LocalText hundred)
    {
        if (count == 1)
        {
            return one.For(language);
        }

        if (count == 2)
        {
            return (arabicCase == ArabicCase.Genitive ? twoGenitive : two).For(language);
        }

        var rest = count % 100;
        var text = rest is >= 3 and <= 10 ? few : rest is >= 11 and <= 99 ? many : hundred;
        return text.Format(language, count);
    }
}
