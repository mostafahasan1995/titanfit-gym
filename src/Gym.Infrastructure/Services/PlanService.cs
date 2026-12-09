namespace Gym.Infrastructure.Services;

/// <summary>Plans (their length in days, v0.8) and their prices, in the gym's input currency.</summary>
public sealed class PlanService(GymDbContext db, SettingsService settings)
{
    /// <summary>The longest plan: 3,650 days.</summary>
    public const int MaxDays = SubscriptionRules.MaxPlanDays;

    public async Task<IReadOnlyList<PlanDto>> ListAsync(bool includeInactive, CancellationToken ct = default) =>
        await db.Plans.AsNoTracking()
            .Where(p => includeInactive || p.IsActive)
            .OrderBy(p => p.Days).ThenBy(p => p.Id)
            .Select(p => new PlanDto(p.Id, p.Days, p.Price, p.IsActive, p.PriceCurrency))
            .ToListAsync(ct);

    public async Task<PlanDto> CreateAsync(SavePlanRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var plan = new Plan();
        Apply(plan, request, await settings.GetInputCurrencyAsync(ct));
        db.Plans.Add(plan);
        await db.SaveChangesAsync(ct);
        return ToDto(plan);
    }

    public async Task<PlanDto> UpdateAsync(int id, SavePlanRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var plan = await db.Plans.FindAsync([id], ct) ?? throw new NotFoundException("plan_not_found", $"Plan {id} does not exist.");
        Apply(plan, request, await settings.GetInputCurrencyAsync(ct));
        await db.SaveChangesAsync(ct);
        return ToDto(plan);
    }

    /// <summary>The days from 1 to 3,650; the price is read in the input currency (cents for dollars, whole pounds).</summary>
    private static void Apply(Plan plan, SavePlanRequest request, Currency currency)
    {
        plan.Days = Guard.Range(request.Days, "Days", 1, MaxDays);
        plan.Price = CurrencyRules.CheckAmount(request.Price, currency, "Price");
        plan.PriceCurrency = currency;
        plan.IsActive = request.IsActive;
    }

    private static PlanDto ToDto(Plan p) => new(p.Id, p.Days, p.Price, p.IsActive, p.PriceCurrency);
}
