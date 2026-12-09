using Gym.Contracts;
using Gym.Domain;

namespace Gym.UI;

/// <summary>
/// The length of a plan or a payment in words, in English and Arabic with the right counted form (v0.8: plans in days):
/// "1 day", "7 days", "30 days" / "يوم واحد"، "يومان"، "7 أيام"، "30 يومًا"، "100 يوم". The private training service stays in
/// months: "1 month", "3 months" / "شهر واحد"، "3 أشهر"، "12 شهرًا".
/// </summary>
public static class PlanLengthText
{
    public static LocalText DayOne { get; } = new("1 day", "يوم واحد");

    public static LocalText DayTwo { get; } = new("2 days", "يومان");

    public static LocalText DaysFew { get; } = new("{0} days", "{0} أيام");

    public static LocalText DaysMany { get; } = new("{0} days", "{0} يومًا");

    public static LocalText DaysHundred { get; } = new("{0} days", "{0} يوم");

    public static LocalText MonthOne { get; } = new("1 month", "شهر واحد");

    public static LocalText MonthTwo { get; } = new("2 months", "شهران");

    public static LocalText MonthsFew { get; } = new("{0} months", "{0} أشهر");

    public static LocalText MonthsMany { get; } = new("{0} months", "{0} شهرًا");

    public static LocalText MonthsHundred { get; } = new("{0} months", "{0} شهر");

    /// <summary>A plan's length: "30 days" / "30 يومًا".</summary>
    public static string Days(int days, AppLanguage language) =>
        Counted(days, language, DayOne, DayTwo, DaysFew, DaysMany, DaysHundred);

    /// <summary>The private training service's length: "3 months" / "3 أشهر".</summary>
    public static string Months(int months, AppLanguage language) =>
        Counted(months, language, MonthOne, MonthTwo, MonthsFew, MonthsMany, MonthsHundred);

    /// <summary>
    /// A payment's length: a membership in days (one paid before v0.8 without its days: its months in days), the private
    /// training service in months.
    /// </summary>
    public static string Of(SubscriptionDto payment, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return payment.Kind == SubscriptionKind.PrivateTraining
            ? Months(payment.Months, language)
            : Days(DaysOf(payment), language);
    }

    /// <summary>A membership's days (a row from before v0.8 without them: its months in days).</summary>
    public static int DaysOf(SubscriptionDto payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return payment.Days > 0 ? payment.Days : SubscriptionRules.DaysForMonths(Math.Max(1, payment.Months));
    }

    /// <summary>Arabic: 1 and 2 have their own words; then by the last two digits 3-10 the plural, 11-99 the singular with tanween, 00-02 the plain singular (100 يوم، 101 يوم، 103 أيام).</summary>
    private static string Counted(int count, AppLanguage language, LocalText one, LocalText two, LocalText few, LocalText many, LocalText hundred)
    {
        if (count == 1)
        {
            return one.For(language);
        }

        if (count == 2)
        {
            return two.For(language);
        }

        var rest = Math.Abs(count) % 100;
        var text = rest is >= 3 and <= 10 ? few : rest is >= 11 and <= 99 ? many : hundred;
        return text.Format(language, NumberText.Format(count));
    }
}
