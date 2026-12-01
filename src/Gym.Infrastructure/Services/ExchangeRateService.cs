namespace Gym.Infrastructure.Services;

/// <summary>
/// The daily exchange rate (Syrian pounds for 1 US dollar), entered by hand by the manager (or kept: the same value
/// again for today). Every entry is kept; the newest one is used, also on a later day (with a warning in the Admin app
/// and the daily reminder). Needed only while prices are in US dollars.
/// </summary>
public sealed class ExchangeRateService(GymDbContext db, GymClock clock, SettingsService settings)
{
    public const int MaxHistory = 1000;

    /// <summary>The newest rate and its state for today, the rounding step and the input currency.</summary>
    public async Task<ExchangeRateStatusDto> GetStatusAsync(CancellationToken ct = default)
    {
        var rate = await Project(Newest(db.ExchangeRates.AsNoTracking())).FirstOrDefaultAsync(ct);
        var current = await settings.GetAsync(ct);
        var today = clock.Today;
        return new ExchangeRateStatusDto(today, rate, CurrencyRules.GetState(rate?.Date, today), current.SypRoundingStep, current.InputCurrency);
    }

    /// <summary>
    /// "Keep same rate": today's entry with the value of the rate in use, marked as kept (<c>no_exchange_rate</c> when
    /// there is none). Afterwards today's rate counts as entered.
    /// </summary>
    public async Task<ExchangeRateDto> KeepAsync(int staffId, CancellationToken ct = default)
    {
        var last = await Newest(db.ExchangeRates.AsNoTracking()).FirstOrDefaultAsync(ct);
        var rate = ExchangeRate.Keep(last, clock.Today, staffId, clock.UtcNow);
        db.ExchangeRates.Add(rate);
        await db.SaveChangesAsync(ct);
        return await Project(db.ExchangeRates.AsNoTracking().Where(r => r.Id == rate.Id)).SingleAsync(ct);
    }

    /// <summary>The newest rate (pounds for 1 dollar), or null.</summary>
    public async Task<decimal?> GetNewestRateAsync(CancellationToken ct = default) =>
        await Newest(db.ExchangeRates.AsNoTracking()).Select(r => (decimal?)r.SypPerUsd).FirstOrDefaultAsync(ct);

    /// <summary>Saves today's rate (a second entry on the same day replaces it as the one in use; both stay in the history).</summary>
    public async Task<ExchangeRateDto> SetAsync(SetExchangeRateRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var rate = ExchangeRate.Create(request.SypPerUsd, clock.Today, staffId, clock.UtcNow);
        db.ExchangeRates.Add(rate);
        await db.SaveChangesAsync(ct);
        return await Project(db.ExchangeRates.AsNoTracking().Where(r => r.Id == rate.Id)).SingleAsync(ct);
    }

    /// <summary>The history, newest first (local days, both ends included; no range = everything).</summary>
    public async Task<IReadOnlyList<ExchangeRateDto>> ListAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var query = db.ExchangeRates.AsNoTracking();
        if (from is { } start)
        {
            query = query.Where(r => r.Date >= start);
        }

        if (to is { } end)
        {
            query = query.Where(r => r.Date <= end);
        }

        return await Project(Newest(query)).Take(MaxHistory).ToListAsync(ct);
    }

    /// <summary>
    /// The amount the customer pays for a price of <paramref name="usd"/> in <paramref name="priceCurrency"/>. A price
    /// in pounds is paid in pounds as it is (no rate). A price in dollars: the rate is the one the station showed
    /// (<see cref="PaymentRequest.ExchangeRateId"/>) or else the newest; pounds need a rate (<c>no_exchange_rate</c>).
    /// </summary>
    public async Task<PaymentAmount> GetDueAsync(decimal usd, Currency priceCurrency, PaymentRequest? payment, CancellationToken ct = default)
    {
        if (priceCurrency == Currency.Syp)
        {
            return CurrencyRules.Due(usd, Currency.Syp, null, CurrencyRules.DefaultSypRoundingStep, Currency.Syp);
        }

        var currency = payment?.Currency ?? Currency.Usd;
        decimal? rate;
        if (payment?.ExchangeRateId is { } id)
        {
            rate = await db.ExchangeRates.AsNoTracking().Where(r => r.Id == id).Select(r => (decimal?)r.SypPerUsd).FirstOrDefaultAsync(ct)
                ?? throw new NotFoundException("exchange_rate_not_found", $"Exchange rate {id} does not exist.");
        }
        else
        {
            rate = await Newest(db.ExchangeRates.AsNoTracking()).Select(r => (decimal?)r.SypPerUsd).FirstOrDefaultAsync(ct);
        }

        var step = (await settings.GetAsync(ct)).SypRoundingStep;
        return CurrencyRules.Due(usd, currency, rate, step, Currency.Usd);
    }

    private static IQueryable<ExchangeRate> Newest(IQueryable<ExchangeRate> query) =>
        query.OrderByDescending(r => r.EnteredAt).ThenByDescending(r => r.Id);

    private static IQueryable<ExchangeRateDto> Project(IQueryable<ExchangeRate> query) =>
        query.Select(r => new ExchangeRateDto(r.Id, r.Date, r.SypPerUsd, r.EnteredById, r.EnteredBy!.FullName, r.EnteredAt, r.Kept));
}
