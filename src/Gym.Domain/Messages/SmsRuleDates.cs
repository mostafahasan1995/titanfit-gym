using System.Globalization;

namespace Gym.Domain;

/// <summary>When the automatic messages are due. Pure date rules: the day comes from the membership as it is today.</summary>
public static class SmsRuleDates
{
    /// <summary>The most days before or after an end date that can be chosen.</summary>
    public const int MaxDays = 365;

    /// <summary>
    /// The N of "N days before the end" that is due today, or null. A renewal, a refund or any other change of the end date
    /// counts at once, because only the end date of today is looked at.
    /// </summary>
    public static int? EndingSoon(DateOnly membershipEnd, DateOnly today, IEnumerable<int> daysBefore)
    {
        ArgumentNullException.ThrowIfNull(daysBefore);
        var left = membershipEnd.DayNumber - today.DayNumber;
        return left >= 0 && daysBefore.Contains(left) ? left : null;
    }

    /// <summary>
    /// The N of "N days after the end" that is due for a member who still comes, or null: the largest N reached, when he came
    /// since the end and his last visit is at most <paramref name="cameWithin"/> days ago (somebody who left gets nothing).
    /// </summary>
    public static int? StillAttending(DateOnly membershipEnd, DateOnly lastVisit, DateOnly today, IEnumerable<int> daysAfter, int cameWithin)
    {
        ArgumentNullException.ThrowIfNull(daysAfter);
        var since = today.DayNumber - membershipEnd.DayNumber;
        if (since <= 0 || lastVisit <= membershipEnd || today.DayNumber - lastVisit.DayNumber > cameWithin)
        {
            return null;
        }

        var due = daysAfter.Where(n => n >= 1 && n <= since).ToList();
        return due.Count == 0 ? null : due.Max();
    }

    /// <summary>
    /// Whether the rules of today run now: at the chosen hour, or later the same day when the PC was off, inside the allowed
    /// hours. An hour before the allowed ones waits for them.
    /// </summary>
    public static bool IsDue(DateTime localNow, TimeOnly hour, DateOnly? lastRunOn, TimeOnly allowedFrom, TimeOnly allowedTo)
    {
        var time = TimeOnly.FromDateTime(localNow);
        return lastRunOn != DateOnly.FromDateTime(localNow) && time >= hour && IsAllowed(time, allowedFrom, allowedTo);
    }

    /// <summary>Inside the allowed hours; the same hour twice = all day; from 20:00 to 02:00 goes over midnight.</summary>
    public static bool IsAllowed(TimeOnly time, TimeOnly from, TimeOnly to) =>
        from == to || (from < to ? time >= from && time < to : time >= from || time < to);

    /// <summary>The next moment (local) inside the allowed hours: now, or the next time they begin.</summary>
    public static DateTime NextAllowed(DateTime local, TimeOnly from, TimeOnly to)
    {
        if (IsAllowed(TimeOnly.FromDateTime(local), from, to))
        {
            return local;
        }

        var begin = local.Date + from.ToTimeSpan();
        return begin > local ? begin : begin.AddDays(1);
    }

    /// <summary>
    /// The key of a reminder: one per membership, rule and N, for ever. The membership is the paid period, so a renewal gets
    /// its own reminders and a moved end date does not repeat one.
    /// </summary>
    public static string Key(SmsRuleKind kind, int subscriptionId, int days) => kind switch
    {
        SmsRuleKind.EndingSoon => string.Create(CultureInfo.InvariantCulture, $"ending:{subscriptionId}:{days}"),
        SmsRuleKind.StillAttending => string.Create(CultureInfo.InvariantCulture, $"attending:{subscriptionId}:{days}"),
        _ => string.Create(CultureInfo.InvariantCulture, $"welcome:{subscriptionId}"),
    };

    /// <summary>Test rows have keys of their own, so what was tried in test mode is still sent for real later.</summary>
    public static string TestKey(string key) => "test:" + key;

    /// <summary>The days of a rule, cleaned: 1 to <see cref="MaxDays"/> (0 = the last day itself, before the end only), once each.</summary>
    public static IReadOnlyList<int> CleanDays(IEnumerable<int>? days, SmsRuleKind kind) =>
        (days ?? []).Where(d => d >= (kind == SmsRuleKind.EndingSoon ? 0 : 1) && d <= MaxDays).Distinct().Order().ToList();
}
