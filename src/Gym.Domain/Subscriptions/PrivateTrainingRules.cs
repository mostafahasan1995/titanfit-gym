namespace Gym.Domain;

/// <summary>
/// The private training service a private trainer pays to train clients at the gym.
/// Price = months × one fixed monthly fee from the settings, the same for all private trainers.
/// Its status and the renewal chaining use the same rules as a membership. Its length stays in calendar months (v0.8
/// changed only the plans to days): <see cref="CalculateEndDate"/>.
/// </summary>
public static class PrivateTrainingRules
{
    /// <summary>The most months of the service paid at once.</summary>
    public const int MaxMonths = 36;

    public static decimal CalculatePrice(int months, decimal monthlyFee)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(months, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(monthlyFee);
        return checked(months * monthlyFee);
    }

    /// <summary>
    /// The service's end date, by calendar months as before v0.8: <c>EndDate = StartDate.AddMonths(months)</c>, a missing
    /// day clamps to the month's last day (31 Jan + 1 month = 28/29 Feb). Inclusive.
    /// </summary>
    public static DateOnly CalculateEndDate(DateOnly startDate, int months)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(months, 1);
        return startDate.AddMonths(months);
    }

    /// <summary>
    /// The months of the service a new private trainer pays together with his first plan (Reception, new member). Before
    /// v0.8 it was the plan's months; now the plan's days in months, the reverse of <see cref="SubscriptionRules.DaysForMonths"/>
    /// (30 / 90 / 180 / 365 days = 1 / 3 / 6 / 12 months): whole years × 12, otherwise days ÷ 30 rounded, at least 1 and at
    /// most <see cref="MaxMonths"/> (a 1-day or 7-day plan: 1 month).
    /// </summary>
    public static int MonthsForPlanDays(int days)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        var months = days % 365 == 0 ? days / 365 * 12 : (int)Math.Round(days / 30m, MidpointRounding.AwayFromZero);
        return Math.Clamp(months, 1, MaxMonths);
    }

    public static void EnsureCanHaveService(Member member)
    {
        if (member.Type != MemberType.PrivateTrainer)
        {
            throw new DomainException(
                "not_a_private_trainer",
                $"Member {MemberNumber.Format(member.MemberNo)} is not a private trainer.");
        }
    }
}
