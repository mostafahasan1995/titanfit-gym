namespace Gym.Domain;

/// <summary>
/// Subscription dates and status (docs/PLAN.md, "Business rules"). The only place these rules live:
/// check-in, search, the dashboard and the reports all call <see cref="GetStatus"/>.
/// </summary>
public static class SubscriptionRules
{
    /// <summary>Default for the "expiring soon" threshold in days. The live value is a setting.</summary>
    public const int DefaultExpiringSoonDays = 3;

    /// <summary>The longest plan the admin can type: 3,650 days (10 years, as the 120 months before v0.8).</summary>
    public const int MaxPlanDays = 3650;

    /// <summary>
    /// v0.8 (owner, 2026-12-09): a plan of <paramref name="days"/> days starting on <paramref name="startDate"/> is valid
    /// from that day through day N inclusive: <c>EndDate = StartDate + (days - 1)</c>. A 1-day plan is valid on its first
    /// day only; 30 days from 26 Nov end on 25 Dec. The end date is inclusive (the member can still enter on it).
    /// </summary>
    public static DateOnly CalculateEndDate(DateOnly startDate, int days)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        return startDate.AddDays(days - 1);
    }

    /// <summary>
    /// The days of a plan (or a membership) that was sold in months before v0.8 (migration <c>PlansInDays</c>, the same
    /// mapping in its SQL): each whole year is 365 days (12 months = 365, 24 = 730), any other number of months × 30
    /// (1 = 30, 3 = 90, 6 = 180, 18 = 540).
    /// </summary>
    public static int DaysForMonths(int months)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(months, 1);
        return months % 12 == 0 ? months / 12 * 365 : months * 30;
    }

    /// <summary>
    /// <list type="bullet">
    /// <item><c>Expired</c> when <c>today &gt; endDate</c> (overdue days = <c>today - endDate</c>).</item>
    /// <item><c>ExpiringSoon</c> when 0 to <paramref name="expiringSoonDays"/> days are left. The end date itself is still valid ("expires today").</item>
    /// <item><c>Active</c> otherwise.</item>
    /// </list>
    /// </summary>
    public static SubscriptionState GetStatus(DateOnly endDate, DateOnly today, int expiringSoonDays = DefaultExpiringSoonDays)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(expiringSoonDays);

        var daysLeft = endDate.DayNumber - today.DayNumber;
        if (daysLeft < 0)
        {
            return new SubscriptionState(SubscriptionStatus.Expired, 0, -daysLeft);
        }

        return daysLeft <= expiringSoonDays
            ? new SubscriptionState(SubscriptionStatus.ExpiringSoon, daysLeft, 0)
            : new SubscriptionState(SubscriptionStatus.Active, daysLeft, 0);
    }

    /// <summary>
    /// Start date of a new subscription (owner's decision on open item 5, 2026-11-26).
    /// While the current period is still valid (including its last day), the new one starts the day after
    /// the current end date, so no paid day is lost and none is counted twice. After it expired (or when
    /// there was none), the new one starts today.
    /// </summary>
    /// <param name="currentEndDate">The latest end date of the same kind of subscription, or null.</param>
    public static DateOnly GetRenewalStartDate(DateOnly? currentEndDate, DateOnly today) =>
        currentEndDate is { } end && end >= today ? end.AddDays(1) : today;
}
