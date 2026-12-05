namespace Gym.Infrastructure.Services;

/// <summary>
/// The gym's input currency (<see cref="GymSettings.InputCurrency"/>: US dollars or Syrian pounds). A change converts the
/// plan prices, the private training fee, the cafeteria prices and the opening cash of open shifts at one rate, in one
/// transaction; payments, sales and closed shifts stay as they were recorded. Also gives the reports their
/// <see cref="MoneyConverter"/>, so a period that spans a change still adds up in today's currency.
/// </summary>
public sealed class CurrencyService(GymDbContext db, GymClock clock)
{
    public const int MaxHistory = 200;

    /// <summary>
    /// Switches the input currency. To US dollars <see cref="ChangeCurrencyRequest.SypPerUsd"/> is required
    /// (<c>exchange_rate_required</c>); to Syrian pounds the rate given, else the newest one, is used (none at all:
    /// <c>exchange_rate_required</c>). A rate given is saved as today's rate, entered by <paramref name="staffId"/>.
    /// The same currency again: <c>currency_unchanged</c>.
    /// </summary>
    public async Task<CurrencyChangeResultDto> ChangeAsync(ChangeCurrencyRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var to = Guard.Defined(request.InputCurrency, "Currency");
        await using var transaction = await Transactions.BeginAsync(db, ct);

        // The settings row stays locked until the end: one change at a time, and the prices are all old or all new.
        var settings = (await db.Settings.FromSql($"SELECT * FROM settings WHERE id = {GymSettings.SingletonId} FOR UPDATE").ToListAsync(ct))
            .SingleOrDefault();
        if (settings is null)
        {
            settings = new GymSettings();
            db.Settings.Add(settings);
        }

        var from = settings.InputCurrency;
        if (from == to)
        {
            throw new DomainException("currency_unchanged", $"The prices are already in {to}.");
        }

        var now = clock.UtcNow;
        decimal rate;
        if (request.SypPerUsd is { } typed)
        {
            var entered = ExchangeRate.Create(typed, clock.Today, staffId, now);
            db.ExchangeRates.Add(entered);
            rate = entered.SypPerUsd;
        }
        else if (to == Currency.Usd)
        {
            throw new DomainException("exchange_rate_required", "Enter today's exchange rate to switch to US dollars.");
        }
        else
        {
            rate = await db.ExchangeRates.AsNoTracking()
                .OrderByDescending(r => r.EnteredAt).ThenByDescending(r => r.Id)
                .Select(r => (decimal?)r.SypPerUsd)
                .FirstOrDefaultAsync(ct)
                ?? throw new DomainException("exchange_rate_required", "Enter an exchange rate to convert the prices to Syrian pounds.");
        }

        var step = settings.SypRoundingStep;
        settings.ChangeInputCurrency(to, rate, now);

        var plans = await db.Plans.Where(p => p.PriceCurrency != to).ToListAsync(ct);
        foreach (var plan in plans)
        {
            plan.Price = CurrencyRules.ConvertPrice(plan.Price, plan.PriceCurrency, to, rate, step);
            plan.PriceCurrency = to;
        }

        var products = await db.Products.Where(p => p.PriceCurrency != to).ToListAsync(ct);
        foreach (var product in products)
        {
            product.Price = CurrencyRules.ConvertPrice(product.Price, product.PriceCurrency, to, rate, step);
            product.PriceCurrency = to;
            product.UpdatedAt = now;
        }

        var openShifts = await db.Shifts.Where(s => s.ClosedAt == null && s.CashCurrency != to).ToListAsync(ct);
        foreach (var shift in openShifts)
        {
            shift.ConvertCash(to, rate, step);
        }

        // H1: the pay terms in effect now and later, and the employees' allowances, like the prices (paid months and
        // recorded amounts keep their currency).
        var month = PayrollRules.MonthOf(clock.Today);
        var terms = await db.PositionTerms.ToListAsync(ct);
        var inUse = terms.GroupBy(t => t.PositionId).Select(g => PayrollRules.TermsFor(g, month)?.Id).OfType<int>().ToHashSet();
        foreach (var t in terms.Where(t => t.Currency != to && (t.EffectiveMonth > month || inUse.Contains(t.Id))))
        {
            t.MonthlySalary = CurrencyRules.ConvertPrice(t.MonthlySalary, t.Currency, to, rate, step);
            t.Currency = to;
        }

        foreach (var pay in await db.StaffPay.Where(p => p.Currency != to).ToListAsync(ct))
        {
            pay.MonthlyAllowance = CurrencyRules.ConvertPrice(pay.MonthlyAllowance, pay.Currency, to, rate, step);
            pay.Currency = to;
        }

        // H2: the recurring pay rules with an amount that still apply (this month or later), like the allowances.
        foreach (var rule in await db.PayRules.Where(r => r.Amount != null && r.Currency != to && (r.ToMonth == null || r.ToMonth >= month)).ToListAsync(ct))
        {
            var converted = CurrencyRules.ConvertPrice(rule.Amount!.Value, rule.Currency, to, rate, step);
            rule.Amount = converted > 0 ? converted : to == Currency.Usd ? 0.01m : 1m; // a rule amount stays above 0
            rule.Currency = to;
        }

        var change = new CurrencyChange
        {
            FromCurrency = from,
            ToCurrency = to,
            SypPerUsd = rate,
            ChangedById = staffId,
            ChangedAt = now,
            PlansConverted = plans.Count,
            ProductsConverted = products.Count,
        };
        db.CurrencyChanges.Add(change);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var dto = await Project(db.CurrencyChanges.AsNoTracking().Where(c => c.Id == change.Id)).SingleAsync(ct);
        return new CurrencyChangeResultDto(SettingsService.ToDto(settings), dto);
    }

    /// <summary>The changes of the input currency, newest first.</summary>
    public async Task<IReadOnlyList<CurrencyChangeDto>> ListAsync(CancellationToken ct = default) =>
        await Project(db.CurrencyChanges.AsNoTracking().OrderByDescending(c => c.ChangedAt).ThenByDescending(c => c.Id))
            .Take(MaxHistory)
            .ToListAsync(ct);

    /// <summary>The converter for totals in <paramref name="target"/>: every currency change and the newest rate.</summary>
    public async Task<MoneyConverter> ConverterAsync(Currency target, CancellationToken ct = default)
    {
        var changes = await db.CurrencyChanges.AsNoTracking().Select(c => new { c.ChangedAt, c.SypPerUsd }).ToListAsync(ct);
        var newest = await db.ExchangeRates.AsNoTracking()
            .OrderByDescending(r => r.EnteredAt).ThenByDescending(r => r.Id)
            .Select(r => (decimal?)r.SypPerUsd)
            .FirstOrDefaultAsync(ct);
        return new MoneyConverter(target, changes.Select(c => (c.ChangedAt, c.SypPerUsd)), newest);
    }

    private static IQueryable<CurrencyChangeDto> Project(IQueryable<CurrencyChange> query) =>
        query.Select(c => new CurrencyChangeDto(
            c.Id, c.FromCurrency, c.ToCurrency, c.SypPerUsd, c.ChangedById, c.ChangedBy!.FullName, c.ChangedAt, c.PlansConverted, c.ProductsConverted));
}
