using Gym.Domain;
using static Gym.Tests.Domain.Dates;

namespace Gym.Tests.Domain;

/// <summary>
/// v0.8 (owner, 2026-12-09): plans in days. An N-day plan starting on day D is valid D through D+N-1 inclusive; the private
/// training service keeps its calendar months; plans sold in months before map to days (migration PlansInDays).
/// </summary>
public sealed class SubscriptionEndDateTests
{
    [Theory]
    [InlineData("2026-12-09", 1, "2026-12-09")] // a 1-day plan: today only
    [InlineData("2026-12-09", 2, "2026-12-10")]
    [InlineData("2026-12-09", 7, "2026-12-15")]
    [InlineData("2026-12-09", 15, "2026-12-23")]
    [InlineData("2026-11-26", 30, "2026-12-25")]
    [InlineData("2026-01-15", 90, "2026-04-14")]
    [InlineData("2026-06-10", 180, "2026-12-06")]
    [InlineData("2026-11-26", 365, "2027-11-25")]
    [InlineData("2026-12-31", 1, "2026-12-31")]
    public void An_N_day_plan_is_valid_from_its_first_day_through_day_N(string start, int days, string expected)
    {
        Assert.Equal(D(expected), SubscriptionRules.CalculateEndDate(D(start), days));
    }

    [Theory]
    [InlineData("2026-01-31", 1, "2026-01-31")] // month end, 1 day
    [InlineData("2026-01-31", 2, "2026-02-01")] // across the month end
    [InlineData("2026-01-31", 30, "2026-03-01")] // no clamping: 28 days of February
    [InlineData("2026-04-30", 31, "2026-05-30")]
    [InlineData("2026-12-25", 10, "2027-01-03")] // across the year end
    public void Month_and_year_ends_are_plain_day_counts(string start, int days, string expected)
    {
        Assert.Equal(D(expected), SubscriptionRules.CalculateEndDate(D(start), days));
    }

    [Theory]
    [InlineData("2028-02-28", 2, "2028-02-29")] // leap day included
    [InlineData("2028-02-29", 1, "2028-02-29")] // starts on the leap day
    [InlineData("2028-02-29", 30, "2028-03-29")]
    [InlineData("2028-02-01", 30, "2028-03-01")] // February 2028 has 29 days
    [InlineData("2027-02-01", 30, "2027-03-02")] // February 2027 has 28
    [InlineData("2028-01-01", 365, "2028-12-30")] // 2028 has 366 days
    [InlineData("2027-01-01", 365, "2027-12-31")]
    public void Leap_years_count_their_29th_of_February(string start, int days, string expected)
    {
        Assert.Equal(D(expected), SubscriptionRules.CalculateEndDate(D(start), days));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Less_than_one_day_is_rejected(int days)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SubscriptionRules.CalculateEndDate(D("2026-01-01"), days));
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(3, 90)]
    [InlineData(6, 180)]
    [InlineData(12, 365)] // a year is 365 days, not 360
    [InlineData(2, 60)]
    [InlineData(5, 150)]
    [InlineData(18, 540)]
    [InlineData(24, 730)]
    [InlineData(120, 3650)]
    public void Plans_sold_in_months_become_days(int months, int days)
    {
        Assert.Equal(days, SubscriptionRules.DaysForMonths(months));
        Assert.True(days <= SubscriptionRules.MaxPlanDays);
    }

    [Theory]
    [InlineData("2026-01-31", 1, "2026-02-28")] // the service keeps calendar months (clamped)
    [InlineData("2028-01-31", 1, "2028-02-29")]
    [InlineData("2026-11-26", 1, "2026-12-26")]
    [InlineData("2026-11-26", 12, "2027-11-26")]
    public void The_private_training_service_keeps_its_calendar_months(string start, int months, string expected)
    {
        Assert.Equal(D(expected), PrivateTrainingRules.CalculateEndDate(D(start), months));
        Assert.Equal(D(expected), Subscription.EndDateOf(SubscriptionKind.PrivateTraining, D(start), months));
    }

    [Theory]
    [InlineData(30, 1)]
    [InlineData(90, 3)]
    [InlineData(180, 6)]
    [InlineData(365, 12)]
    [InlineData(730, 24)]
    [InlineData(1, 1)] // at least 1 month
    [InlineData(7, 1)]
    [InlineData(15, 1)]
    [InlineData(45, 2)]
    [InlineData(60, 2)]
    [InlineData(3650, 36)] // at most 36 months
    public void A_new_private_trainer_pays_the_service_for_the_plan_length_in_months(int days, int months)
    {
        Assert.Equal(months, PrivateTrainingRules.MonthsForPlanDays(days));
    }
}
