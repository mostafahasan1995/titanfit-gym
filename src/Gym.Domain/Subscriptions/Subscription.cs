namespace Gym.Domain;

/// <summary>One paid period: a membership, or a private trainer's private training service.</summary>
public class Subscription
{
    public int Id { get; set; }

    public Guid MemberId { get; set; }

    public Member? Member { get; set; }

    public SubscriptionKind Kind { get; set; }

    /// <summary>The plan used for a membership. Null for the private training service (priced from settings).</summary>
    public int? PlanId { get; set; }

    public Plan? Plan { get; set; }

    /// <summary>
    /// The private training service's length in months (its own rule, <see cref="PrivateTrainingRules.CalculateEndDate"/>).
    /// 0 for a membership since v0.8; a membership paid before v0.8 keeps the months it was sold with.
    /// </summary>
    public int Months { get; set; }

    /// <summary>
    /// A membership's length in days (v0.8): the plan's days when it was paid. A membership paid before v0.8 got its months
    /// in days (migration <c>PlansInDays</c>, <see cref="SubscriptionRules.DaysForMonths"/>); its dates were not touched.
    /// 0 for the private training service.
    /// </summary>
    public int Days { get; set; }

    public DateOnly StartDate { get; set; }

    /// <summary>Inclusive: the member can still enter on this day.</summary>
    public DateOnly EndDate { get; set; }

    /// <summary>
    /// The price in <see cref="PriceCurrency"/>, copied at the time of payment (later price changes do not touch it). The
    /// payment's value: dollars, or pounds when the gym worked in pounds.
    /// </summary>
    public decimal PricePaid { get; set; }

    /// <summary>The currency of <see cref="PricePaid"/>: the gym's input currency at the time of payment.</summary>
    public Currency PriceCurrency { get; set; } = Currency.Usd;

    /// <summary>The currency the customer paid in.</summary>
    public Currency Currency { get; set; } = Currency.Usd;

    /// <summary>The amount paid in <see cref="Currency"/>: the dollars, or the pounds (rounded) at <see cref="ExchangeRate"/>.</summary>
    public decimal PaidAmount { get; set; }

    /// <summary>The rate used (pounds for 1 dollar); null when no rate existed yet, or for a price in pounds.</summary>
    public decimal? ExchangeRate { get; set; }

    /// <summary>How the customer paid (H2, <c>payment_methods</c>); null: cash.</summary>
    public int? PaymentMethodId { get; set; }

    public int CreatedById { get; set; }

    public StaffMember? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }

    public SubscriptionState GetStatus(DateOnly today, int expiringSoonDays = SubscriptionRules.DefaultExpiringSoonDays) =>
        SubscriptionRules.GetStatus(EndDate, today, expiringSoonDays);

    /// <summary>
    /// Creates a new period that follows <paramref name="currentEndDate"/> (see
    /// <see cref="SubscriptionRules.GetRenewalStartDate"/>), for a first subscription as well as a renewal.
    /// </summary>
    /// <param name="length">A membership: the plan's days; the private training service: months.</param>
    public static Subscription Start(
        Guid memberId,
        SubscriptionKind kind,
        int length,
        decimal price,
        DateOnly? currentEndDate,
        DateOnly today,
        int createdById,
        DateTime createdAtUtc,
        int? planId = null,
        PaymentAmount? payment = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(price);

        var start = SubscriptionRules.GetRenewalStartDate(currentEndDate, today);
        var inMonths = kind == SubscriptionKind.PrivateTraining;
        return new Subscription
        {
            MemberId = memberId,
            Kind = kind,
            PlanId = planId,
            Months = inMonths ? length : 0,
            Days = inMonths ? 0 : length,
            StartDate = start,
            EndDate = EndDateOf(kind, start, length),
            PricePaid = price,
            PriceCurrency = payment?.PriceCurrency ?? Currency.Usd,
            Currency = payment?.Currency ?? Currency.Usd,
            PaidAmount = payment?.Amount ?? price,
            ExchangeRate = payment?.SypPerUsd,
            CreatedById = createdById,
            CreatedAt = createdAtUtc,
        };
    }

    /// <summary>
    /// The last valid day of a new period: a membership by its plan's days (<see cref="SubscriptionRules.CalculateEndDate"/>),
    /// the private training service by calendar months (<see cref="PrivateTrainingRules.CalculateEndDate"/>).
    /// </summary>
    /// <param name="length">A membership: days; the private training service: months.</param>
    public static DateOnly EndDateOf(SubscriptionKind kind, DateOnly start, int length) =>
        kind == SubscriptionKind.PrivateTraining
            ? PrivateTrainingRules.CalculateEndDate(start, length)
            : SubscriptionRules.CalculateEndDate(start, length);
}
