namespace Gym.Contracts;

/// <summary>
/// A plan: its length in <see cref="Days"/> (v0.8: any whole number from 1, e.g. 1, 7, 15, 30, 90) and its price;
/// <see cref="Price"/> is in <see cref="PriceCurrency"/> (the gym's input currency).
/// </summary>
public sealed record PlanDto(int Id, int Days, decimal Price, bool IsActive, Currency PriceCurrency = Currency.Usd);

/// <summary>Adds or edits a plan: <see cref="Days"/> from 1 to 3,650, the price in the input currency.</summary>
public sealed record SavePlanRequest(int Days, decimal Price, bool IsActive = true);
