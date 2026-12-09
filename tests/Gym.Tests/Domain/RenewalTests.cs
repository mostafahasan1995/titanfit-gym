using Gym.Domain;
using static Gym.Tests.Domain.Dates;

namespace Gym.Tests.Domain;

public sealed class RenewalTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void First_subscription_starts_today()
    {
        Assert.Equal(D("2026-11-26"), SubscriptionRules.GetRenewalStartDate(null, D("2026-11-26")));
    }

    [Fact]
    public void Early_renewal_starts_the_day_after_the_old_end_date()
    {
        Assert.Equal(D("2026-12-11"), SubscriptionRules.GetRenewalStartDate(D("2026-12-10"), D("2026-11-26")));
    }

    [Fact]
    public void Renewal_on_the_last_valid_day_starts_tomorrow()
    {
        Assert.Equal(D("2026-11-27"), SubscriptionRules.GetRenewalStartDate(D("2026-11-26"), D("2026-11-26")));
    }

    [Theory]
    [InlineData("2026-11-25")] // expired yesterday
    [InlineData("2026-01-01")] // expired long ago
    public void Renewal_after_expiry_starts_today(string oldEnd)
    {
        Assert.Equal(D("2026-11-26"), SubscriptionRules.GetRenewalStartDate(D(oldEnd), D("2026-11-26")));
    }

    [Fact]
    public void Early_renewal_loses_no_day_and_counts_none_twice()
    {
        // 30 days bought on 26 Nov: valid up to and including 25 Dec. Renewed on 20 Dec for 30 days: 26 Dec to 24 Jan.
        var first = Subscription.Start(Guid.NewGuid(), SubscriptionKind.Membership, 30, 20m, null, D("2026-11-26"), 1, Now);
        var renewal = Subscription.Start(first.MemberId, SubscriptionKind.Membership, 30, 20m, first.EndDate, D("2026-12-20"), 1, Now);

        Assert.Equal(D("2026-11-26"), first.StartDate);
        Assert.Equal(D("2026-12-25"), first.EndDate);
        Assert.Equal(first.EndDate.AddDays(1), renewal.StartDate); // contiguous: no gap, no overlap
        Assert.Equal(D("2027-01-24"), renewal.EndDate);
        Assert.Equal(60, renewal.EndDate.DayNumber - first.StartDate.DayNumber + 1); // 30 + 30 paid days
    }

    [Fact]
    public void Renewal_after_expiry_starts_today_with_the_new_days()
    {
        // Renewed only on 5 Jan (the 30 days ended on 25 Dec): 5 Jan to 3 Feb.
        var renewal = Subscription.Start(Guid.NewGuid(), SubscriptionKind.Membership, 30, 20m, D("2026-12-25"), D("2027-01-05"), 1, Now);

        Assert.Equal((D("2027-01-05"), D("2027-02-03")), (renewal.StartDate, renewal.EndDate));
    }

    [Fact]
    public void One_day_plans_chain_day_after_day()
    {
        var today = Subscription.Start(Guid.NewGuid(), SubscriptionKind.Membership, 1, 3m, null, D("2026-12-09"), 1, Now);
        var again = Subscription.Start(today.MemberId, SubscriptionKind.Membership, 1, 3m, today.EndDate, D("2026-12-09"), 1, Now);
        var week = Subscription.Start(today.MemberId, SubscriptionKind.Membership, 7, 12m, again.EndDate, D("2026-12-09"), 1, Now);

        Assert.Equal((D("2026-12-09"), D("2026-12-09")), (today.StartDate, today.EndDate)); // today only
        Assert.Equal((D("2026-12-10"), D("2026-12-10")), (again.StartDate, again.EndDate)); // bought on the same day: tomorrow
        Assert.Equal((D("2026-12-11"), D("2026-12-17")), (week.StartDate, week.EndDate));
        Assert.Equal(SubscriptionStatus.ExpiringSoon, today.GetStatus(D("2026-12-09")).Status); // still valid today
        Assert.Equal(SubscriptionStatus.Expired, today.GetStatus(D("2026-12-10")).Status);
    }

    [Fact]
    public void A_renewal_across_a_leap_day_counts_it()
    {
        // Old period ends 31 Jan 2028; the new 30 days start 1 Feb and include 29 Feb: up to 1 Mar.
        var renewal = Subscription.Start(Guid.NewGuid(), SubscriptionKind.Membership, 30, 20m, D("2028-01-31"), D("2028-01-20"), 1, Now);

        Assert.Equal(D("2028-02-01"), renewal.StartDate);
        Assert.Equal(D("2028-03-01"), renewal.EndDate);
    }

    [Fact]
    public void Start_copies_price_plan_days_and_author()
    {
        var memberId = Guid.NewGuid();

        var subscription = Subscription.Start(memberId, SubscriptionKind.Membership, 90, 55m, null, D("2026-11-26"), 7, Now, planId: 2);

        Assert.Equal(memberId, subscription.MemberId);
        Assert.Equal(SubscriptionKind.Membership, subscription.Kind);
        Assert.Equal(2, subscription.PlanId);
        Assert.Equal((90, 0), (subscription.Days, subscription.Months));
        Assert.Equal(55m, subscription.PricePaid);
        Assert.Equal((Currency.Usd, 55m, (decimal?)null), (subscription.Currency, subscription.PaidAmount, subscription.ExchangeRate));
        Assert.Equal(7, subscription.CreatedById);
        Assert.Equal(Now, subscription.CreatedAt);
        Assert.Equal(D("2027-02-23"), subscription.EndDate);
    }

    [Fact]
    public void The_private_training_service_starts_in_months_and_chains_the_same_way()
    {
        var service = Subscription.Start(Guid.NewGuid(), SubscriptionKind.PrivateTraining, 1, 25m, null, D("2026-11-26"), 7, Now);
        var renewal = Subscription.Start(service.MemberId, SubscriptionKind.PrivateTraining, 3, 75m, service.EndDate, D("2026-12-20"), 7, Now);

        Assert.Equal((1, 0, D("2026-12-26")), (service.Months, service.Days, service.EndDate));
        Assert.Equal((D("2026-12-27"), D("2027-03-27")), (renewal.StartDate, renewal.EndDate));
    }

    [Fact]
    public void Start_rejects_zero_days_and_negative_price()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Subscription.Start(Guid.NewGuid(), SubscriptionKind.Membership, 0, 1, null, D("2026-11-26"), 1, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Subscription.Start(Guid.NewGuid(), SubscriptionKind.Membership, 1, -1, null, D("2026-11-26"), 1, Now));
    }
}
