namespace Gym.Domain;

/// <summary>
/// A membership plan: its length in days (v0.8, owner 2026-12-09: 1, 7, 15, 30, … typed by the admin) and its price.
/// Prices are edited by the admin.
/// </summary>
public class Plan
{
    public int Id { get; set; }

    /// <summary>
    /// How many days the plan is valid: from the first day through day N inclusive (<see cref="SubscriptionRules.CalculateEndDate"/>).
    /// Plans of 1 / 3 / 6 / 12 months became 30 / 90 / 180 / 365 days (migration <c>PlansInDays</c>, <see cref="SubscriptionRules.DaysForMonths"/>).
    /// </summary>
    public int Days { get; set; }

    /// <summary>In <see cref="PriceCurrency"/> (the gym's input currency).</summary>
    public decimal Price { get; set; }

    /// <summary>The currency of <see cref="Price"/>: the input currency when it was set (converted when it changes).</summary>
    public Currency PriceCurrency { get; set; } = Currency.Usd;

    /// <summary>Inactive plans are hidden from reception but kept for old subscriptions.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>The default plans with the sample prices from the plan; the admin edits them.</summary>
    public static IReadOnlyList<Plan> Defaults() =>
    [
        new() { Days = 30, Price = 20m },
        new() { Days = 90, Price = 55m },
        new() { Days = 180, Price = 100m },
        new() { Days = 365, Price = 180m },
    ];
}
