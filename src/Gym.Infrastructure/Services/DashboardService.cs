namespace Gym.Infrastructure.Services;

/// <summary>
/// The admin dashboard: today's check-ins, member counts, revenue (in the input currency, see
/// <see cref="MoneyConverter"/>), low stock and who expires soon.
/// </summary>
public sealed class DashboardService(GymDbContext db, GymClock clock, SettingsService settings, StockService stock, CurrencyService currencies)
{
    public const int ExpiringListSize = 50;

    public async Task<DashboardDto> GetAsync(CancellationToken ct = default)
    {
        var today = clock.Today;
        var current = await settings.GetAsync(ct);
        var threshold = current.ExpiringSoonDays;
        var money = await currencies.ConverterAsync(current.InputCurrency, ct);
        var (start, end) = clock.UtcRange(today, today);

        // Today's check-ins count people (different members let in), not entries; per hour too.
        var checkIns = await db.CheckIns.AsNoTracking()
            .Where(c => c.At >= start && c.At < end)
            .Select(c => new CheckInEntry(c.Id, c.MemberId, c.At, c.Result))
            .ToListAsync(ct);
        var admitted = checkIns.Where(c => CheckInRules.IsAdmitted(c.Result)).ToList();
        var perHour = admitted.GroupBy(c => clock.ToLocal(c.At).Hour).ToDictionary(g => g.Key, g => CheckInRules.People(g));
        var byHour = Enumerable.Range(0, 24).Select(h => new HourCount(h, perHour.GetValueOrDefault(h))).ToList();
        var people = CheckInRules.People(admitted);

        // H2: deleted members are not counted (their payments and check-ins above still are).
        var members = db.Members.AsNoTracking().Where(m => m.DeletedAt == null);
        var active = await members.WhereMembershipStatus(SubscriptionStatus.Active, today, threshold).CountAsync(ct);
        var expiring = await members.WhereMembershipStatus(SubscriptionStatus.ExpiringSoon, today, threshold).CountAsync(ct);
        var expired = await members.WhereMembershipStatus(SubscriptionStatus.Expired, today, threshold).CountAsync(ct);

        var payments = (await db.Subscriptions.AsNoTracking()
            .Where(s => s.CreatedAt >= start && s.CreatedAt < end)
            .Select(s => new { s.Kind, s.PricePaid, s.PriceCurrency, s.Currency, s.PaidAmount, s.ExchangeRate, s.CreatedAt })
            .ToListAsync(ct))
            .Select(s => (s.Kind, Value: money.Payment(s.PriceCurrency, s.PricePaid, s.Currency, s.PaidAmount, s.ExchangeRate, s.CreatedAt)))
            .ToList();
        var revenueSubscriptions = payments.Where(p => p.Kind == SubscriptionKind.Membership).Sum(p => p.Value);
        var revenuePrivateTraining = payments.Where(p => p.Kind == SubscriptionKind.PrivateTraining).Sum(p => p.Value);
        var revenueCafeteria = (await db.Sales.AsNoTracking()
            .Where(s => s.At >= start && s.At < end)
            .Select(s => new { s.Total, s.PriceCurrency, s.Currency, s.PaidAmount, s.ExchangeRate, s.At })
            .ToListAsync(ct))
            .Sum(s => money.Payment(s.PriceCurrency, s.Total, s.Currency, s.PaidAmount, s.ExchangeRate, s.At));

        var lowStock = await stock.GetLevelsAsync(null, lowOnly: true, ct);
        var expiringList = await members
            .WhereMembershipStatus(SubscriptionStatus.ExpiringSoon, today, threshold)
            .OrderBy(m => m.Subscriptions.Where(s => s.Kind == SubscriptionKind.Membership).Max(s => (DateOnly?)s.EndDate))
            .ThenBy(m => m.MemberNo)
            .Take(ExpiringListSize)
            .ToSummariesAsync(today, threshold, ct);

        return new DashboardDto(
            today,
            people,
            checkIns.Count - admitted.Count,
            byHour,
            active,
            expiring,
            expired,
            revenueSubscriptions,
            revenuePrivateTraining,
            revenueCafeteria,
            revenueSubscriptions + revenuePrivateTraining + revenueCafeteria,
            lowStock,
            expiringList,
            money.Target,
            admitted.Count - people);
    }
}
