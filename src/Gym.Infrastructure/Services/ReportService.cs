namespace Gym.Infrastructure.Services;

/// <summary>
/// Reports over a date range (local days, both ends included). Money totals are in the gym's input currency today
/// (<see cref="SubscriptionReportDto.Currency"/>); payments recorded in the other currency, before a change of the input
/// currency, are converted (<see cref="MoneyConverter"/>), so a period that spans a change still adds up.
/// </summary>
public sealed class ReportService(GymDbContext db, GymClock clock, SettingsService settings, CurrencyService currencies)
{
    public async Task<SubscriptionReportDto> SubscriptionsAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var (start, end) = clock.UtcRange(from, to);
        var money = await currencies.ConverterAsync(await settings.GetInputCurrencyAsync(ct), ct);
        var rows = (await db.Subscriptions.AsNoTracking()
            .Where(s => s.CreatedAt >= start && s.CreatedAt < end)
            .Select(s => new
            {
                s.Kind,
                s.Months,
                s.Days,
                s.PricePaid,
                s.PriceCurrency,
                s.Currency,
                s.PaidAmount,
                s.ExchangeRate,
                s.CreatedAt,
                s.CreatedById,
                StaffName = s.CreatedBy!.FullName,
            })
            .ToListAsync(ct))
            .Select(s => new
            {
                s.Kind,

                // v0.8: a membership by its days (one paid before v0.8 has its months in days too), the service by months.
                Months = s.Kind == SubscriptionKind.PrivateTraining ? s.Months : 0,
                Days = s.Kind == SubscriptionKind.PrivateTraining ? 0 : s.Days > 0 ? s.Days : SubscriptionRules.DaysForMonths(Math.Max(1, s.Months)),
                s.Currency,
                s.PaidAmount,
                s.CreatedAt,
                s.CreatedById,
                s.StaffName,
                Value = money.Payment(s.PriceCurrency, s.PricePaid, s.Currency, s.PaidAmount, s.ExchangeRate, s.CreatedAt),
            })
            .ToList();

        return new SubscriptionReportDto(
            from,
            to,
            rows.Count,
            rows.Sum(r => r.Value),
            rows.GroupBy(r => (r.Kind, r.Months, r.Days))
                .OrderBy(g => g.Key.Kind).ThenBy(g => g.Key.Days).ThenBy(g => g.Key.Months)
                .Select(g => new SubscriptionReportRow(g.Key.Kind, g.Key.Months, g.Count(), g.Sum(r => r.Value), g.Key.Days))
                .ToList(),
            rows.GroupBy(r => clock.ToLocalDate(r.CreatedAt))
                .OrderBy(g => g.Key)
                .Select(g => new DayAmount(g.Key, g.Count(), g.Sum(r => r.Value)))
                .ToList(),
            rows.GroupBy(r => (r.CreatedById, r.StaffName))
                .Select(g => new StaffAmount(g.Key.CreatedById, g.Key.StaffName, g.Count(), g.Sum(r => r.Value)))
                .OrderByDescending(s => s.Total).ThenBy(s => s.StaffName)
                .ToList(),
            CurrencyTotals.Of(rows.Select(r => (r.Currency, r.PaidAmount, r.Value))),
            money.Target);
    }

    public async Task<AttendanceReportDto> AttendanceAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var (start, end) = clock.UtcRange(from, to);
        var rows = await db.CheckIns.AsNoTracking()
            .Where(c => c.At >= start && c.At < end)
            .Select(c => new CheckInEntry(c.Id, c.MemberId, c.At, c.Result))
            .ToListAsync(ct);
        var admitted = rows.Where(r => CheckInRules.IsAdmitted(r.Result)).ToList();

        // People per day (different members) and per hour (a member once in an hour of a day); the rest are repeats.
        var byDay = admitted.GroupBy(r => clock.ToLocalDate(r.At))
            .OrderBy(g => g.Key)
            .Select(g => new DayCount(g.Key, CheckInRules.People(g), g.Count() - CheckInRules.People(g)))
            .ToList();
        var perHour = admitted.GroupBy(r => clock.ToLocal(r.At).Hour)
            .ToDictionary(g => g.Key, g => g.Select(r => (r.MemberId, clock.ToLocalDate(r.At))).Distinct().Count());

        return new AttendanceReportDto(
            from,
            to,
            rows.Count,
            admitted.Count,
            rows.Count - admitted.Count,
            CheckInRules.People(admitted),
            byDay,
            Enumerable.Range(0, 24).Select(h => new HourCount(h, perHour.GetValueOrDefault(h))).ToList(),
            byDay.Sum(d => d.Repeats));
    }

    public async Task<SalesReportDto> SalesAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var (start, end) = clock.UtcRange(from, to);
        var money = await currencies.ConverterAsync(await settings.GetInputCurrencyAsync(ct), ct);
        var sales = await db.Sales.AsNoTracking()
            .Where(s => s.At >= start && s.At < end)
            .Select(s => new { s.Id, s.At, s.Total, s.PriceCurrency, s.Currency, s.PaidAmount, s.ExchangeRate, s.CashierId, CashierName = s.Cashier!.FullName })
            .ToListAsync(ct);
        var lines = await db.SaleLines.AsNoTracking()
            .Where(l => l.Sale!.At >= start && l.Sale.At < end)
            .Select(l => new { l.SaleId, l.ProductId, l.Product!.NameEn, l.Product.NameAr, l.Quantity, l.LineTotal })
            .ToListAsync(ct);
        var values = sales.ToDictionary(s => s.Id, s => money.Payment(s.PriceCurrency, s.Total, s.Currency, s.PaidAmount, s.ExchangeRate, s.At));
        var byId = sales.ToDictionary(s => s.Id);

        return new SalesReportDto(
            from,
            to,
            sales.Count,
            values.Values.Sum(),
            sales.GroupBy(s => clock.ToLocalDate(s.At))
                .OrderBy(g => g.Key)
                .Select(g => new DayAmount(g.Key, g.Count(), g.Sum(s => values[s.Id])))
                .ToList(),
            lines.Where(l => byId.ContainsKey(l.SaleId))
                .GroupBy(l => l.ProductId)
                .Select(g => new ProductSalesDto(
                    g.Key,
                    g.First().NameEn,
                    g.First().NameAr,
                    g.Sum(l => l.Quantity),
                    g.Sum(l =>
                    {
                        var sale = byId[l.SaleId];
                        return money.Amount(sale.PriceCurrency, l.LineTotal, sale.ExchangeRate, sale.At);
                    })))
                .OrderByDescending(p => p.Total).ThenBy(p => p.NameEn)
                .ToList(),
            sales.GroupBy(s => (s.CashierId, s.CashierName))
                .Select(g => new StaffAmount(g.Key.CashierId, g.Key.CashierName, g.Count(), g.Sum(s => values[s.Id])))
                .OrderByDescending(s => s.Total).ThenBy(s => s.StaffName)
                .ToList(),
            CurrencyTotals.Of(sales.Select(s => (s.Currency, s.PaidAmount, values[s.Id]))),
            money.Target);
    }
}
