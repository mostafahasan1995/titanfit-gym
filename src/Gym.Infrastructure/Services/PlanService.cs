namespace Gym.Infrastructure.Services;

/// <summary>Plans and their prices, in the gym's input currency.</summary>
public sealed class PlanService(GymDbContext db, SettingsService settings)
{
    public const int MaxMonths = 120;

    public async Task<IReadOnlyList<PlanDto>> ListAsync(bool includeInactive, CancellationToken ct = default) =>
        await db.Plans.AsNoTracking()
            .Where(p => includeInactive || p.IsActive)
            .OrderBy(p => p.Months).ThenBy(p => p.Id)
            .Select(p => new PlanDto(p.Id, p.Months, p.Price, p.IsActive, p.PriceCurrency))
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

    /// <summary>The price is read in the input currency (cents for dollars, whole pounds).</summary>
    private static void Apply(Plan plan, SavePlanRequest request, Currency currency)
    {
        plan.Months = Guard.Range(request.Months, "Months", 1, MaxMonths);
        plan.Price = CurrencyRules.CheckAmount(request.Price, currency, "Price");
        plan.PriceCurrency = currency;
        plan.IsActive = request.IsActive;
    }

    private static PlanDto ToDto(Plan p) => new(p.Id, p.Months, p.Price, p.IsActive, p.PriceCurrency);
}
