namespace Gym.Infrastructure.Services;

/// <summary>
/// Expenses and the profit report (H1, Admin only). An expense is in the input currency of its time; a paid payroll adds
/// one Salaries expense that changes only through the payroll. Profit = subscriptions + private training + cafeteria −
/// expenses, in today's input currency (older amounts converted like the other reports).
/// </summary>
public sealed class FinanceService(GymDbContext db, GymClock clock, SettingsService settings, CurrencyService currencies)
{
    public const int MaxReportDays = 3700;

    public async Task<IReadOnlyList<ExpenseCategoryDto>> CategoriesAsync(bool includeInactive, CancellationToken ct = default) =>
        (await db.ExpenseCategories.AsNoTracking().Where(c => includeInactive || c.IsActive).OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToListAsync(ct))
            .Select(ToDto)
            .ToList();

    public async Task<ExpenseCategoryDto> CreateCategoryAsync(SaveExpenseCategoryRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var category = new ExpenseCategory();
        Apply(category, request);
        db.ExpenseCategories.Add(category);
        await db.SaveChangesAsync(ct);
        return ToDto(category);
    }

    public async Task<ExpenseCategoryDto> UpdateCategoryAsync(int id, SaveExpenseCategoryRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var category = await db.ExpenseCategories.FindAsync([id], ct) ?? throw CategoryNotFound(id);
        Apply(category, request);
        await db.SaveChangesAsync(ct);
        return ToDto(category);
    }

    public async Task<IReadOnlyList<ExpenseDto>> ExpensesAsync(DateOnly from, DateOnly to, int? categoryId, CancellationToken ct = default)
    {
        HrService.CheckRange(from, to, MaxReportDays);
        var rows = await Project(db.Expenses.AsNoTracking()
                .Where(x => x.Date >= from && x.Date <= to && (categoryId == null || x.CategoryId == categoryId))
                .OrderByDescending(x => x.Date).ThenByDescending(x => x.Id))
            .Take(5000)
            .ToListAsync(ct);
        return await WithPayrollMonthsAsync(rows, ct);
    }

    public async Task<ExpenseDto> CreateExpenseAsync(SaveExpenseRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var expense = new Expense { CreatedById = byId, CreatedAt = clock.UtcNow };
        await ApplyAsync(expense, request, ct);
        db.Expenses.Add(expense);
        await db.SaveChangesAsync(ct);
        return await GetAsync(expense.Id, ct);
    }

    /// <summary>Edits an expense (not a payroll's: <c>expense_from_payroll</c>).</summary>
    public async Task<ExpenseDto> UpdateExpenseAsync(long id, SaveExpenseRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var expense = await ManualAsync(id, ct);
        await ApplyAsync(expense, request, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteExpenseAsync(long id, CancellationToken ct = default)
    {
        db.Expenses.Remove(await ManualAsync(id, ct));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Revenue − expenses over local days (both included), with the expenses by category and each month.</summary>
    public async Task<ProfitReportDto> ProfitAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        HrService.CheckRange(from, to, MaxReportDays);
        var target = await settings.GetInputCurrencyAsync(ct);
        var money = await currencies.ConverterAsync(target, ct);
        var (start, end) = clock.UtcRange(from, to);
        var payments = (await db.Subscriptions.AsNoTracking()
                .Where(s => s.CreatedAt >= start && s.CreatedAt < end)
                .Select(s => new { s.Kind, s.PricePaid, s.PriceCurrency, s.Currency, s.PaidAmount, s.ExchangeRate, s.CreatedAt })
                .ToListAsync(ct))
            .Select(s => (s.Kind, Day: clock.ToLocalDate(s.CreatedAt), Value: money.Payment(s.PriceCurrency, s.PricePaid, s.Currency, s.PaidAmount, s.ExchangeRate, s.CreatedAt)))
            .ToList();
        var sales = (await db.Sales.AsNoTracking()
                .Where(s => s.At >= start && s.At < end)
                .Select(s => new { s.Total, s.PriceCurrency, s.Currency, s.PaidAmount, s.ExchangeRate, s.At })
                .ToListAsync(ct))
            .Select(s => (Day: clock.ToLocalDate(s.At), Value: money.Payment(s.PriceCurrency, s.Total, s.Currency, s.PaidAmount, s.ExchangeRate, s.At)))
            .ToList();
        var categories = await db.ExpenseCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, ct);
        var spent = (await db.Expenses.AsNoTracking().Where(x => x.Date >= from && x.Date <= to).ToListAsync(ct))
            .Select(x => (x.CategoryId, x.Date, Value: money.Amount(x.Currency, x.Amount, null, x.CreatedAt)))
            .ToList();

        decimal Paid(SubscriptionKind kind, DateOnly a, DateOnly b) => payments.Where(p => p.Kind == kind && p.Day >= a && p.Day <= b).Sum(p => p.Value);
        decimal CafeteriaIn(DateOnly a, DateOnly b) => sales.Where(s => s.Day >= a && s.Day <= b).Sum(s => s.Value);
        var byCategory = spent
            .GroupBy(x => x.CategoryId)
            .Select(g => (Category: categories[g.Key], Count: g.Count(), Total: g.Sum(x => x.Value)))
            .OrderBy(g => g.Category.SortOrder).ThenBy(g => g.Category.Id)
            .Select(g => new ExpenseCategoryTotalDto(g.Category.Id, g.Category.NameEn, g.Category.NameAr, g.Count, g.Total))
            .ToList();
        var months = new List<ProfitMonthDto>();
        for (var month = PayrollRules.MonthOf(from); month <= to; month = month.AddMonths(1))
        {
            var a = month < from ? from : month;
            var monthEnd = month.AddMonths(1).AddDays(-1);
            var b = monthEnd > to ? to : monthEnd;
            months.Add(new ProfitMonthDto(
                month.Year, month.Month, Paid(SubscriptionKind.Membership, a, b), Paid(SubscriptionKind.PrivateTraining, a, b), CafeteriaIn(a, b),
                spent.Where(x => x.Date >= a && x.Date <= b).Sum(x => x.Value)));
        }

        return new ProfitReportDto(
            from, to, target, Paid(SubscriptionKind.Membership, from, to), Paid(SubscriptionKind.PrivateTraining, from, to), CafeteriaIn(from, to), byCategory, months);
    }

    private async Task ApplyAsync(Expense expense, SaveExpenseRequest request, CancellationToken ct)
    {
        if (!await db.ExpenseCategories.AnyAsync(c => c.Id == request.CategoryId, ct))
        {
            throw CategoryNotFound(request.CategoryId);
        }

        var currency = await settings.GetInputCurrencyAsync(ct);
        if (request.Amount <= 0 || request.Amount > CurrencyRules.MaxAmount(currency))
        {
            throw new DomainException("invalid_amount", "The amount must be above 0.");
        }

        expense.CategoryId = request.CategoryId;
        expense.Date = request.Date;
        expense.Amount = CurrencyRules.Round(request.Amount, currency);
        expense.Currency = currency;
        expense.Note = Guard.Optional(request.Note, "Note", Expense.NoteMaxLength);
        expense.PaymentMethodId = await ListService.PaymentMethodOfAsync(db, new PaymentRequest(PaymentMethodId: request.PaymentMethodId), ct);
    }

    private async Task<Expense> ManualAsync(long id, CancellationToken ct)
    {
        var expense = await db.Expenses.FindAsync([id], ct) ?? throw new NotFoundException("expense_not_found", $"Expense {id} does not exist.");
        return expense.PayrollRunId is not null
            ? throw new ConflictException("expense_from_payroll", "This expense comes from a paid payroll: it changes only through the payroll.")
            : expense;
    }

    private async Task<ExpenseDto> GetAsync(long id, CancellationToken ct) =>
        (await WithPayrollMonthsAsync(await Project(db.Expenses.AsNoTracking().Where(x => x.Id == id)).ToListAsync(ct), ct))[0];

    private static IQueryable<ExpenseRow> Project(IQueryable<Expense> query) =>
        query.Select(x => new ExpenseRow(
            x.Id, x.CategoryId, x.Category!.NameEn, x.Category!.NameAr, x.Date, x.Amount, x.Currency, x.Note, x.CreatedById, x.CreatedAt, x.PayrollRunId, x.PaymentMethodId));

    private async Task<List<ExpenseDto>> WithPayrollMonthsAsync(List<ExpenseRow> rows, CancellationToken ct)
    {
        var runIds = rows.Where(r => r.PayrollRunId is not null).Select(r => r.PayrollRunId!.Value).Distinct().ToList();
        var runs = runIds.Count == 0
            ? new Dictionary<int, (int Year, int Month)>()
            : await db.PayrollRuns.AsNoTracking().Where(r => runIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => (r.Year, r.Month), ct);
        var names = await db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
        return rows.Select(r =>
        {
            (int Year, int Month)? run = r.PayrollRunId is { } id && runs.TryGetValue(id, out var m) ? m : null;
            return new ExpenseDto(
                r.Id, r.CategoryId, r.NameEn, r.NameAr, r.Date, r.Amount, r.Currency, r.Note, names.GetValueOrDefault(r.CreatedById, ""), r.CreatedAt,
                run?.Year, run?.Month, r.PaymentMethodId);
        }).ToList();
    }

    private static void Apply(ExpenseCategory category, SaveExpenseCategoryRequest request)
    {
        category.NameEn = Guard.Required(request.NameEn, "English name", ExpenseCategory.NameMaxLength);
        category.NameAr = Guard.Required(request.NameAr, "Arabic name", ExpenseCategory.NameMaxLength);
        category.SortOrder = request.SortOrder;
        category.IsActive = request.IsActive;
    }

    private static ExpenseCategoryDto ToDto(ExpenseCategory c) => new(c.Id, c.Code, c.NameEn, c.NameAr, c.SortOrder, c.IsActive);

    private static NotFoundException CategoryNotFound(int id) => new("expense_category_not_found", $"Expense category {id} does not exist.");

    private sealed record ExpenseRow(
        long Id, int CategoryId, string NameEn, string NameAr, DateOnly Date, decimal Amount, Currency Currency, string? Note, int CreatedById,
        DateTime CreatedAt, int? PayrollRunId, int? PaymentMethodId);
}
