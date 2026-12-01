namespace Gym.Contracts;

/// <summary>A plan; <see cref="Price"/> is in <see cref="PriceCurrency"/> (the gym's input currency).</summary>
public sealed record PlanDto(int Id, int Months, decimal Price, bool IsActive, Currency PriceCurrency = Currency.Usd);

public sealed record SavePlanRequest(int Months, decimal Price, bool IsActive = true);
