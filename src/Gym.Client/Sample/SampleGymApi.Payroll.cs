using System.Net;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// Penalties, one-off bonuses and deductions, the monthly payroll, expenses and the profit report in the sample (H1):
/// the month before last is paid (and its Salaries expense recorded), last month and this month are drafts; expenses in
/// every category over three months.
/// </summary>
public sealed partial class SampleGymApi
{
    private readonly List<PenaltyDto> penalties = [];
    private readonly List<PayAdjustmentDto> payAdjustments = [];
    private readonly Dictionary<(int Year, int Month), PayrollDto> paidPayrolls = [];
    private readonly List<ExpenseCategoryDto> expenseCategories = [];
    private readonly List<ExpenseDto> expenses = [];

    // Penalties

    public Task<IReadOnlyList<PenaltyDto>> GetPenaltiesAsync(int? staffId = null, CancellationToken ct = default) =>
        ListOf(penalties.Where(p => staffId is null || p.StaffId == staffId).OrderByDescending(p => p.Date).ThenByDescending(p => p.Id));

    public Task<IReadOnlyList<PenaltyStatusDto>> GetPenaltyOverviewAsync(CancellationToken ct = default)
    {
        var list = new List<PenaltyStatusDto>();
        foreach (var e in employees.Values)
        {
            var person = Staff(e.StaffId);
            var last = penalties.Where(p => p.StaffId == e.StaffId).OrderByDescending(p => p.Date).ThenByDescending(p => p.Id).FirstOrDefault();
            if (!person.IsActive && last is null)
            {
                continue;
            }

            // Reminders: the absences without a justification since the last step (within the last two months).
            var since = Today.AddMonths(-2);
            if (last is not null && last.Date >= since)
            {
                since = last.Date.AddDays(1);
            }

            var notices = person.IsActive
                ? Days(since, Today.AddDays(-1))
                    .Select(day => DayOf(e, day))
                    .Where(d => d.Status == AttendanceDayStatus.Absent && d.AbsenceJustified != true)
                    .Select(d => new PenaltyNoticeDto(PenaltyNoticeKind.UnjustifiedAbsence, d.Date))
                    .ToList()
                : new List<PenaltyNoticeDto>();
            var position = PositionOrNull(e.PositionId);
            list.Add(new PenaltyStatusDto(
                e.StaffId, person.FullName, position?.NameEn, position?.NameAr, person.IsActive, last?.Step, last?.Date, NextStep(last?.Step), notices));
        }

        return ListOf(list.OrderByDescending(s => s.Notices.Count).ThenByDescending(s => s.LastStepDate).ThenBy(s => s.StaffName, StringComparer.Ordinal));
    }

    public Task<PenaltyDto> CreatePenaltyAsync(CreatePenaltyRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var e = Employee(request.StaffId);
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw Bad("reason_required", "Write the reason.");
        }

        if (request.Step == PenaltyStep.Deduction && request.DeductionAmount is not > 0m && request.DeductionDays is not > 0m)
        {
            throw Bad("deduction_required", "Give the amount or the days to deduct.");
        }

        var penalty = NewPenalty(e, request, Me.FullName, DateTime.UtcNow);
        penalties.Add(penalty);
        if (request.Step == PenaltyStep.Dismissal)
        {
            // A dismissal ends the employment: inactive, end date, login removed.
            var person = Staff(e.StaffId);
            staff[staff.IndexOf(person)] = person with { IsActive = false, Username = null, Role = null, CanLogIn = false };
            e.EndedOn = request.Date;
        }

        return Task.FromResult(penalty);
    }

    public Task DeletePenaltyAsync(int id, CancellationToken ct = default)
    {
        if (penalties.RemoveAll(p => p.Id == id) == 0)
        {
            throw NotFound("penalty_not_found", "No such penalty.");
        }

        return Task.CompletedTask;
    }

    // One-off bonuses and deductions

    public Task<IReadOnlyList<PayAdjustmentDto>> GetPayAdjustmentsAsync(int year, int month, int? staffId = null, CancellationToken ct = default) =>
        ListOf(payAdjustments
            .Where(a => a.Year == year && a.Month == month && (staffId is null || a.StaffId == staffId))
            .OrderBy(a => a.StaffName, StringComparer.Ordinal).ThenBy(a => a.Id));

    public Task<PayAdjustmentDto> CreatePayAdjustmentAsync(SavePayAdjustmentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = Employee(request.StaffId);
        _ = MonthRange(request.Year, request.Month);
        if (paidPayrolls.ContainsKey((request.Year, request.Month)))
        {
            throw new GymApiException(HttpStatusCode.Conflict, "payroll_paid", "This month's payroll is paid: it does not change any more.");
        }

        if (request.Amount <= 0 || string.IsNullOrWhiteSpace(request.Reason))
        {
            throw Bad("invalid_amount", "Give an amount above 0 and the reason.");
        }

        var type = request.TypeId is { } typeId ? PayItemType(typeId) : null;
        var kind = type is null ? request.Kind : type.Kind == PayItemKind.Allowance ? PayAdjustmentKind.Bonus : PayAdjustmentKind.Deduction;
        var adjustment = new PayAdjustmentDto(
            NextId(), request.StaffId, StaffName(request.StaffId), request.Year, request.Month, kind,
            CurrencyRules.Round(request.Amount, settings.InputCurrency), settings.InputCurrency, request.Reason.Trim(), Me.FullName, DateTime.UtcNow,
            type?.Id, type?.NameEn, type?.NameAr);
        payAdjustments.Add(adjustment);
        return Task.FromResult(adjustment);
    }

    public Task DeletePayAdjustmentAsync(int id, CancellationToken ct = default)
    {
        var adjustment = payAdjustments.FirstOrDefault(a => a.Id == id) ?? throw NotFound("pay_adjustment_not_found", "No such bonus or deduction.");
        if (paidPayrolls.ContainsKey((adjustment.Year, adjustment.Month)))
        {
            throw new GymApiException(HttpStatusCode.Conflict, "payroll_paid", "This month's payroll is paid: it does not change any more.");
        }

        payAdjustments.Remove(adjustment);
        return Task.CompletedTask;
    }

    // Payroll

    public Task<IReadOnlyList<PayrollSummaryDto>> GetPayrollsAsync(CancellationToken ct = default)
    {
        var months = paidPayrolls.Keys.ToHashSet();
        for (var back = 0; back <= 2; back++)
        {
            var month = Today.AddMonths(-back);
            months.Add((month.Year, month.Month));
        }

        return ListOf(months
            .OrderByDescending(m => m.Year).ThenByDescending(m => m.Month)
            .Select(m => Payroll(m.Year, m.Month))
            .Select(p => new PayrollSummaryDto(p.Year, p.Month, p.Status, p.Currency, p.Lines.Count, p.TotalNet, p.PaidAt, p.PaidBy)));
    }

    public Task<PayrollDto> GetPayrollAsync(int year, int month, CancellationToken ct = default) => Task.FromResult(Payroll(year, month));

    public Task<PayrollDto> PayPayrollAsync(int year, int month, PayPayrollRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (paidPayrolls.ContainsKey((year, month)))
        {
            throw new GymApiException(HttpStatusCode.Conflict, "payroll_paid", "This month's payroll is already paid.");
        }

        return Task.FromResult(PayMonth(year, month, request.PaidOn ?? Today, request.Note, Me.FullName, DateTime.UtcNow));
    }

    public Task<PayslipDto> GetPayslipAsync(int year, int month, int staffId, CancellationToken ct = default)
    {
        var payroll = Payroll(year, month);
        var line = payroll.Lines.FirstOrDefault(l => l.StaffId == staffId) ?? throw NotFound("payslip_not_found", "This staff member is not in that month's payroll.");
        var e = Employee(staffId);
        var (from, to) = (payroll.From, payroll.To);
        return Task.FromResult(new PayslipDto(
            year, month, from, to, payroll.Status, payroll.Currency, line,
            Days(from, to).Select(day => OvertimeOf(e, day)).OfType<OvertimeDayDto>().ToList(),
            payAdjustments.Where(a => a.StaffId == staffId && a.Year == year && a.Month == month).ToList(),
            penalties.Where(p => p.StaffId == staffId && p.Date >= from && p.Date <= to).OrderBy(p => p.Date).ToList(),
            Days(from, to).Select(day => DayOf(e, day)).Where(d => d.Status == AttendanceDayStatus.Absent).Select(d => ToAbsence(e, d)).ToList(),
            leaves.Where(l => l.StaffId == staffId && l.To >= from && l.From <= to).OrderBy(l => l.From).ToList(),
            payroll.PaidAt,
            payroll.PaidOn));
    }

    // Expenses and profit

    public Task<IReadOnlyList<ExpenseCategoryDto>> GetExpenseCategoriesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ListOf(expenseCategories.Where(c => includeInactive || c.IsActive).OrderBy(c => c.SortOrder).ThenBy(c => c.Id));

    public Task<ExpenseCategoryDto> CreateExpenseCategoryAsync(SaveExpenseCategoryRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckNames(request.NameEn, request.NameAr);
        var category = new ExpenseCategoryDto(
            expenseCategories.Count == 0 ? 1 : expenseCategories.Max(c => c.Id) + 1, null, request.NameEn.Trim(), request.NameAr.Trim(), request.SortOrder, request.IsActive);
        expenseCategories.Add(category);
        return Task.FromResult(category);
    }

    public Task<ExpenseCategoryDto> UpdateExpenseCategoryAsync(int id, SaveExpenseCategoryRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckNames(request.NameEn, request.NameAr);
        var old = ExpenseCategory(id);
        var category = old with { NameEn = request.NameEn.Trim(), NameAr = request.NameAr.Trim(), SortOrder = request.SortOrder, IsActive = request.IsActive };
        expenseCategories[expenseCategories.IndexOf(old)] = category;
        return Task.FromResult(category);
    }

    public Task<IReadOnlyList<ExpenseDto>> GetExpensesAsync(DateOnly from, DateOnly to, int? categoryId = null, CancellationToken ct = default) =>
        ListOf(expenses
            .Where(x => x.Date >= from && x.Date <= to && (categoryId is null || x.CategoryId == categoryId))
            .OrderByDescending(x => x.Date).ThenByDescending(x => x.Id));

    public Task<ExpenseDto> CreateExpenseAsync(SaveExpenseRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var expense = NewExpense(NextId(), request, Me.FullName, DateTime.UtcNow);
        expenses.Add(expense);
        return Task.FromResult(expense);
    }

    public Task<ExpenseDto> UpdateExpenseAsync(long id, SaveExpenseRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var old = ManualExpense(id);
        var expense = NewExpense(id, request, old.CreatedBy, old.CreatedAt);
        expenses[expenses.IndexOf(old)] = expense;
        return Task.FromResult(expense);
    }

    public Task DeleteExpenseAsync(long id, CancellationToken ct = default)
    {
        expenses.Remove(ManualExpense(id));
        return Task.CompletedTask;
    }

    public Task<ProfitReportDto> GetProfitReportAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var target = settings.InputCurrency;
        var money = Converter(target);
        decimal Paid(SubscriptionKind kind, DateOnly a, DateOnly b) =>
            subscriptions.Where(s => s.Kind == kind && InRange(s.CreatedAt, a, b)).Sum(s => ValueOf(s, money));
        decimal CafeteriaIn(DateOnly a, DateOnly b) => sales.Where(s => InRange(s.At, a, b)).Sum(s => ValueOf(s, money));
        decimal Spent(ExpenseDto x) => In(target, x.Amount, x.Currency, x.CreatedAt);
        var inRange = expenses.Where(x => x.Date >= from && x.Date <= to).ToList();
        var byCategory = inRange
            .GroupBy(x => x.CategoryId)
            .Select(g => (Category: ExpenseCategory(g.Key), Items: g.ToList()))
            .OrderBy(g => g.Category.SortOrder)
            .Select(g => new ExpenseCategoryTotalDto(g.Category.Id, g.Category.NameEn, g.Category.NameAr, g.Items.Count, g.Items.Sum(Spent)))
            .ToList();
        var months = new List<ProfitMonthDto>();
        for (var month = FirstOfMonth(from); month <= to; month = month.AddMonths(1))
        {
            var a = month < from ? from : month;
            var end = month.AddMonths(1).AddDays(-1);
            var b = end > to ? to : end;
            months.Add(new ProfitMonthDto(
                month.Year, month.Month, Paid(SubscriptionKind.Membership, a, b), Paid(SubscriptionKind.PrivateTraining, a, b), CafeteriaIn(a, b),
                inRange.Where(x => x.Date >= a && x.Date <= b).Sum(Spent)));
        }

        return Task.FromResult(new ProfitReportDto(
            from, to, target, Paid(SubscriptionKind.Membership, from, to), Paid(SubscriptionKind.PrivateTraining, from, to), CafeteriaIn(from, to),
            byCategory, months));
    }

    // The payroll rules (the server's), computed from the sample's rows.

    /// <summary>A month's payroll: the frozen paid one, or the draft computed now.</summary>
    private PayrollDto Payroll(int year, int month)
    {
        if (paidPayrolls.TryGetValue((year, month), out var paid))
        {
            return paid;
        }

        var (from, to) = MonthRange(year, month);
        var currency = settings.InputCurrency;
        var lines = PayrollPeople(from, to).Select(e => PayrollLine(e, from, to, currency)).OrderBy(l => l.StaffName, StringComparer.Ordinal).ToList();
        return new PayrollDto(year, month, from, to, PayrollStatus.Draft, currency, lines);
    }

    /// <summary>Freezes a month's payroll and records it as one Salaries expense.</summary>
    private PayrollDto PayMonth(int year, int month, DateOnly paidOn, string? note, string by, DateTime at)
    {
        var draft = Payroll(year, month);
        var salaries = expenseCategories.First(c => c.Code == ExpenseCategoryCodes.Salaries);
        var expense = new ExpenseDto(
            NextId(), salaries.Id, salaries.NameEn, salaries.NameAr, paidOn, draft.TotalNet, draft.Currency,
            FormattableString.Invariant($"Payroll {month:D2}/{year}"), by, at, year, month);
        expenses.Add(expense);
        var paid = draft with { Status = PayrollStatus.Paid, PaidAt = at, PaidBy = by, PaidOn = paidOn, ExpenseId = expense.Id, Note = note };
        paidPayrolls[(year, month)] = paid;
        return paid;
    }

    /// <summary>The staff in a month's payroll: employed some day of it, active or left during or after it.</summary>
    private List<EmployeeRow> PayrollPeople(DateOnly from, DateOnly to) =>
        employees.Values
            .Where(e => Days(from, to).Any(day => IsEmployed(e, day)) && (Staff(e.StaffId).IsActive || e.EndedOn >= from))
            .ToList();

    /// <summary>A staff member's days of a month, the overtime days and the target minutes (attendance month and payroll).</summary>
    private MonthFacts MonthOf(EmployeeRow e, DateOnly from, DateOnly to)
    {
        var employed = Days(from, to).Where(day => IsEmployed(e, day)).ToList();
        var days = employed.Select(day => DayOf(e, day)).ToList();
        var overtime = employed.Select(day => OvertimeOf(e, day)).OfType<OvertimeDayDto>().ToList();
        var terms = e.PositionId is { } positionId ? TermsFor(positionId, from) : null;
        var daysInMonth = to.Day;
        var away = days.Where(d => d.Status is AttendanceDayStatus.Leave or AttendanceDayStatus.Absent).Sum(d => d.ScheduledMinutes);
        var target = (terms?.MonthlyHours ?? 0) * 60 * employed.Count / daysInMonth - away;
        return new MonthFacts(terms, employed.Count, daysInMonth, days, overtime, Math.Max(0, target));
    }

    private PayrollLineDto PayrollLine(EmployeeRow e, DateOnly from, DateOnly to, Currency currency)
    {
        var facts = MonthOf(e, from, to);
        var position = PositionOrNull(e.PositionId);
        var terms = facts.Terms;
        var salary = terms is null ? 0m : In(currency, terms.MonthlySalary, terms.Currency, terms.SetAt);
        var hours = terms?.MonthlyHours ?? 0;
        var hourly = hours > 0 ? salary / hours : 0m;
        var multiplier = e.OvertimeMultiplier ?? terms?.OvertimeMultiplier ?? HrDefaults.OvertimeMultiplier;
        decimal Round(decimal amount) => CurrencyRules.Round(amount, currency);
        decimal DayPay(AttendanceDayDto d) => Round(hourly * d.ScheduledMinutes / 60m);

        var overtimeMinutes = facts.Overtime.Sum(o => o.PaidMinutes);
        var adjustments = payAdjustments.Where(a => a.StaffId == e.StaffId && a.Year == from.Year && a.Month == from.Month).ToList();
        var absences = facts.Days.Where(d => d.Status == AttendanceDayStatus.Absent && d.AbsenceJustified != true).ToList();
        var unpaid = facts.Days.Where(d => d.Status == AttendanceDayStatus.Leave && d.LeavePaid == false && d.ScheduledMinutes > 0).ToList();
        var worked = facts.Days.Sum(d => d.WorkedMinutes);

        var notices = new List<PayrollNotice>();
        if (position is null)
        {
            notices.Add(PayrollNotice.NoPosition);
        }
        else if (salary <= 0)
        {
            notices.Add(PayrollNotice.SalaryNotSet);
        }

        if (to < Today && worked < facts.TargetMinutes)
        {
            notices.Add(PayrollNotice.FewerHours);
        }

        if (facts.Overtime.Any(o => o.AwaitsDecision))
        {
            notices.Add(PayrollNotice.OvertimeAwaitsDecision);
        }

        if (facts.Days.Any(d => d.MissingOut))
        {
            notices.Add(PayrollNotice.MissingOut);
        }

        if (absences.Any(d => !absenceReviews.ContainsKey((e.StaffId, d.Date))))
        {
            notices.Add(PayrollNotice.AbsenceNotReviewed);
        }

        if (e.HiredOn > from)
        {
            notices.Add(PayrollNotice.StartedMidMonth);
        }

        if (e.EndedOn < to)
        {
            notices.Add(PayrollNotice.EndedMidMonth);
        }

        var baseSalary = Round(salary * facts.EmployedDays / facts.DaysInMonth);
        var items = RuleItems(e.StaffId, e.PositionId, from, baseSalary, currency);
        return new PayrollLineDto(
            e.StaffId, StaffName(e.StaffId), position?.Id, position?.NameEn, position?.NameAr, salary, hours, multiplier,
            facts.EmployedDays, facts.DaysInMonth, baseSalary,
            Round(In(currency, e.Allowance, e.AllowanceCurrency, DateTime.UtcNow)),
            overtimeMinutes, Round(hourly * multiplier * overtimeMinutes / 60m),
            adjustments.Where(a => a.Kind == PayAdjustmentKind.Bonus).Sum(a => In(currency, a.Amount, a.Currency, a.CreatedAt)),
            adjustments.Where(a => a.Kind == PayAdjustmentKind.Deduction).Sum(a => In(currency, a.Amount, a.Currency, a.CreatedAt)),
            penalties.Where(p => p.StaffId == e.StaffId && p.Step == PenaltyStep.Deduction && p.Date >= from && p.Date <= to)
                .Sum(p => In(currency, p.DeductionValue, p.Currency, p.CreatedAt)),
            absences.Count, absences.Sum(DayPay),
            unpaid.Count, unpaid.Sum(DayPay),
            facts.TargetMinutes, worked, notices,
            items, items.Where(i => i.Kind == PayItemKind.Allowance).Sum(i => i.Amount), items.Where(i => i.Kind == PayItemKind.Deduction).Sum(i => i.Amount));
    }

    private PenaltyDto NewPenalty(EmployeeRow e, CreatePenaltyRequest request, string by, DateTime at)
    {
        var currency = settings.InputCurrency;
        decimal value = 0;
        if (request.Step == PenaltyStep.Deduction)
        {
            var shiftMinutes = WorkShiftOrNull(e.ShiftId)?.Minutes ?? 480;
            value = request.DeductionAmount is { } amount && amount > 0m
                ? CurrencyRules.Round(amount, currency)
                : CurrencyRules.Round((request.DeductionDays ?? 0) * HourlyRate(e, request.Date, currency) * shiftMinutes / 60m, currency);
        }

        return new PenaltyDto(
            NextId(), e.StaffId, StaffName(e.StaffId), request.Step, request.Date, request.Reason.Trim(), request.DeductionAmount, request.DeductionDays,
            value, currency, by, at);
    }

    private static PenaltyStep? NextStep(PenaltyStep? last) => last switch
    {
        null => PenaltyStep.Warning,
        PenaltyStep.Dismissal => null,
        { } step => step + 1,
    };

    private ExpenseDto NewExpense(long id, SaveExpenseRequest request, string createdBy, DateTime createdAt)
    {
        var category = ExpenseCategory(request.CategoryId);
        if (request.Amount <= 0)
        {
            throw Bad("invalid_amount", "The amount must be above 0.");
        }

        return new ExpenseDto(
            id, category.Id, category.NameEn, category.NameAr, request.Date, CurrencyRules.Round(request.Amount, settings.InputCurrency), settings.InputCurrency,
            string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(), createdBy, createdAt,
            PaymentMethodId: MethodOf(new PaymentRequest(PaymentMethodId: request.PaymentMethodId)));
    }

    private ExpenseDto ManualExpense(long id)
    {
        var expense = expenses.FirstOrDefault(x => x.Id == id) ?? throw NotFound("expense_not_found", "No such expense.");
        return expense.IsFromPayroll
            ? throw new GymApiException(HttpStatusCode.Conflict, "expense_from_payroll", "This expense comes from a paid payroll.")
            : expense;
    }

    private ExpenseCategoryDto ExpenseCategory(int id) =>
        expenseCategories.FirstOrDefault(c => c.Id == id) ?? throw NotFound("expense_category_not_found", "No such expense category.");

    private sealed record MonthFacts(
        PositionTermsDto? Terms,
        int EmployedDays,
        int DaysInMonth,
        List<AttendanceDayDto> Days,
        List<OvertimeDayDto> Overtime,
        int TargetMinutes);
}
