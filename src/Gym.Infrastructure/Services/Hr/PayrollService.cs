using System.Text.Json;

namespace Gym.Infrastructure.Services;

/// <summary>
/// Penalties, one-off bonuses and deductions, and the monthly payroll (H1). A month's draft is computed from the data each
/// time it is read; "Paid" freezes its lines and records one Salaries expense; a paid month never changes. The system
/// suggests the next penalty step and reminds; the manager records every step. A deduction by days is worth the days ×
/// the day's pay of that month's payroll (valued with the draft, kept when the month is paid); a paid month refuses
/// deductions dated in it. Server only, Admin only.
/// </summary>
public sealed class PayrollService(GymDbContext db, GymClock clock, SettingsService settings, CurrencyService currencies, StaffService staffService)
{
    public const int ReminderMonths = 2;

    // Penalties

    public async Task<IReadOnlyList<PenaltyDto>> PenaltiesAsync(int? staffId, CancellationToken ct = default)
    {
        var query = db.Penalties.AsNoTracking();
        if (staffId is { } id)
        {
            query = query.Where(p => p.StaffId == id);
        }

        var rows = await query.OrderByDescending(p => p.Date).ThenByDescending(p => p.Id).Take(1000).ToListAsync(ct);
        var names = await NamesAsync(ct);
        var paid = (await db.PayrollRuns.AsNoTracking().Select(r => new { r.Year, r.Month }).ToListAsync(ct)).Select(r => (r.Year, r.Month)).ToHashSet();
        var live = rows.Where(p => ByDays(p) && !paid.Contains((p.Date.Year, p.Date.Month))).ToList();
        if (live.Count == 0)
        {
            return rows.Select(p => ToDto(p, names)).ToList();
        }

        var calendar = await HrCalendar.LoadAsync(db, clock, live.Min(p => p.Date), live.Max(p => p.Date), ct, withPunches: false);
        var money = await currencies.ConverterAsync(await settings.GetInputCurrencyAsync(ct), ct);
        return rows.Select(p => live.Contains(p) ? Valued(p, names, calendar, money) : ToDto(p, names)).ToList();
    }

    /// <summary>Each staff member's last step, the suggested next step and the unjustified absences since the last step.</summary>
    public async Task<IReadOnlyList<PenaltyStatusDto>> OverviewAsync(CancellationToken ct = default)
    {
        var today = clock.Today;
        var from = today.AddMonths(-ReminderMonths);
        var to = today.AddDays(-1);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to < from ? from : to, ct);
        var lastSteps = (await db.Penalties.AsNoTracking().ToListAsync(ct))
            .GroupBy(p => p.StaffId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.Date).ThenByDescending(p => p.Id).First());
        var positions = await db.Positions.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var list = new List<PenaltyStatusDto>();
        foreach (var person in calendar.AllStaff.Where(s => !s.IsDeleted))
        {
            var last = lastSteps.GetValueOrDefault(person.Id);
            if (!person.IsActive && last is null)
            {
                continue;
            }

            var notices = new List<PenaltyNoticeDto>();
            if (person.IsActive)
            {
                var since = last is not null && last.Date >= from ? last.Date.AddDays(1) : from;
                for (var day = since; day <= to; day = day.AddDays(1))
                {
                    var attendance = calendar.Day(person.Id, day);
                    if (attendance.Status == AttendanceDayStatus.Absent && attendance.AbsenceJustified != true)
                    {
                        notices.Add(new PenaltyNoticeDto(PenaltyNoticeKind.UnjustifiedAbsence, day));
                    }
                }
            }

            var position = person.PositionId is { } id ? positions.GetValueOrDefault(id) : null;
            list.Add(new PenaltyStatusDto(
                person.Id, person.FullName, position?.NameEn, position?.NameAr, person.IsActive, last?.Step, last?.Date, PayrollRules.NextStep(last?.Step), notices));
        }

        return list.OrderByDescending(s => s.Notices.Count).ThenByDescending(s => s.LastStepDate).ThenBy(s => s.StaffName, StringComparer.Ordinal).ToList();
    }

    /// <summary>Records a step the manager decided. A dismissal ends the employment (inactive, end date, login removed).</summary>
    public async Task<PenaltyDto> CreatePenaltyAsync(CreatePenaltyRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var step = Guard.Defined(request.Step, "Step");
        var reason = Guard.Required(request.Reason, "Reason", Penalty.ReasonMaxLength);
        var currency = await settings.GetInputCurrencyAsync(ct);
        if (request.DeductionAmount is < 0m || request.DeductionAmount > CurrencyRules.MaxAmount(currency) || request.DeductionDays is < 0m or > 31m)
        {
            throw new DomainException("invalid_amount", "The amount or the days are not valid.");
        }

        if (step == PenaltyStep.Deduction && request.DeductionAmount is not > 0m && request.DeductionDays is not > 0m)
        {
            throw new DomainException("deduction_required", "Give the amount or the days to deduct.");
        }

        if (step == PenaltyStep.Deduction)
        {
            // A paid month never changes: a deduction dated in it would never be deducted.
            await EnsureNotPaidAsync(request.Date.Year, request.Date.Month, ct);
        }

        var calendar = await HrCalendar.LoadAsync(db, clock, request.Date, request.Date, ct, withPunches: false);
        var person = calendar.Staff(request.StaffId);
        var value = 0m;
        if (step == PenaltyStep.Deduction)
        {
            var money = await currencies.ConverterAsync(currency, ct);
            var dayPay = PayrollRules.DayValue(calendar.HourlyRate(person, request.Date, money), calendar.DayMinutes(person, request.Date), currency);
            value = PayrollRules.PenaltyValue(request.DeductionAmount, request.DeductionDays, dayPay, currency);
        }

        await using var transaction = await Transactions.BeginAsync(db, ct);
        var penalty = new Penalty
        {
            StaffId = person.Id,
            Step = step,
            Date = request.Date,
            Reason = reason,
            DeductionAmount = step == PenaltyStep.Deduction && request.DeductionAmount is > 0m ? CurrencyRules.Round(request.DeductionAmount.Value, currency) : null,
            DeductionDays = step == PenaltyStep.Deduction ? request.DeductionDays : null,
            DeductionValue = value,
            Currency = currency,
            CreatedById = byId,
            CreatedAt = clock.UtcNow,
        };
        db.Penalties.Add(penalty);
        await db.SaveChangesAsync(ct);
        if (step == PenaltyStep.Dismissal)
        {
            await staffService.DismissAsync(person.Id, request.Date, ct);
        }

        await transaction.CommitAsync(ct);
        return ToDto(penalty, await NamesAsync(ct));
    }

    /// <summary>
    /// Removes a recorded step (a dismissal's end of employment stays: reactivate in Staff). A deduction of a paid month
    /// stays (<c>payroll_paid</c>): the paid payslip keeps it.
    /// </summary>
    public async Task DeletePenaltyAsync(int id, CancellationToken ct = default)
    {
        var penalty = await db.Penalties.FindAsync([id], ct) ?? throw new NotFoundException("penalty_not_found", "No such penalty.");
        if (penalty.Step == PenaltyStep.Deduction)
        {
            await EnsureNotPaidAsync(penalty.Date.Year, penalty.Date.Month, ct);
        }

        db.Penalties.Remove(penalty);
        await db.SaveChangesAsync(ct);
    }

    // One-off bonuses and deductions

    public async Task<IReadOnlyList<PayAdjustmentDto>> AdjustmentsAsync(int year, int month, int? staffId, CancellationToken ct = default)
    {
        PayrollRules.Month(year, month);
        var rows = await db.PayAdjustments.AsNoTracking()
            .Where(a => a.Year == year && a.Month == month && (staffId == null || a.StaffId == staffId))
            .ToListAsync(ct);
        var names = await NamesAsync(ct);
        var types = await TypesAsync(ct);
        return rows.Select(a => ToDto(a, names, types)).OrderBy(a => a.StaffName, StringComparer.Ordinal).ThenBy(a => a.Id).ToList();
    }

    public async Task<PayAdjustmentDto> CreateAdjustmentAsync(SavePayAdjustmentRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        PayrollRules.Month(request.Year, request.Month);
        if (!await db.Staff.AnyAsync(s => s.Id == request.StaffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {request.StaffId} does not exist.");
        }

        await EnsureNotPaidAsync(request.Year, request.Month, ct);
        var currency = await settings.GetInputCurrencyAsync(ct);
        if (request.Amount <= 0 || request.Amount > CurrencyRules.MaxAmount(currency))
        {
            throw new DomainException("invalid_amount", "The amount must be above 0.");
        }

        // H2: a typed bonus or deduction takes its kind from the type (an allowance type is a bonus).
        PayItemType? type = null;
        if (request.TypeId is { } typeId)
        {
            type = await db.PayItemTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == typeId, ct)
                ?? throw new NotFoundException("pay_item_type_not_found", $"Pay item type {typeId} does not exist.");
        }

        var adjustment = new PayAdjustment
        {
            StaffId = request.StaffId,
            Year = request.Year,
            Month = request.Month,
            TypeId = type?.Id,
            Kind = type is null ? Guard.Defined(request.Kind, "Kind") : type.Kind == PayItemKind.Allowance ? PayAdjustmentKind.Bonus : PayAdjustmentKind.Deduction,
            Amount = CurrencyRules.Round(request.Amount, currency),
            Currency = currency,
            Reason = Guard.Required(request.Reason, "Reason", PayAdjustment.ReasonMaxLength),
            CreatedById = byId,
            CreatedAt = clock.UtcNow,
        };
        db.PayAdjustments.Add(adjustment);
        await db.SaveChangesAsync(ct);
        return ToDto(adjustment, await NamesAsync(ct), await TypesAsync(ct));
    }

    public async Task DeleteAdjustmentAsync(int id, CancellationToken ct = default)
    {
        var adjustment = await db.PayAdjustments.FindAsync([id], ct) ?? throw new NotFoundException("pay_adjustment_not_found", "No such bonus or deduction.");
        await EnsureNotPaidAsync(adjustment.Year, adjustment.Month, ct);
        db.PayAdjustments.Remove(adjustment);
        await db.SaveChangesAsync(ct);
    }

    // Payroll

    /// <summary>The paid months and the drafts of the last 3 months, newest first.</summary>
    public async Task<IReadOnlyList<PayrollSummaryDto>> ListAsync(CancellationToken ct = default)
    {
        var runs = await db.PayrollRuns.AsNoTracking().Include(r => r.Lines).ToListAsync(ct);
        var names = await NamesAsync(ct);
        var summaries = runs.Select(r => ToDto(r, names)).Select(Summary).ToList();
        for (var back = 0; back < 3; back++)
        {
            var month = clock.Today.AddMonths(-back);
            if (!runs.Any(r => r.Year == month.Year && r.Month == month.Month))
            {
                summaries.Add(Summary(await DraftAsync(month.Year, month.Month, ct)));
            }
        }

        return summaries.OrderByDescending(s => s.Year).ThenByDescending(s => s.Month).ToList();
    }

    /// <summary>A month's payroll: the frozen paid one, or the draft computed now.</summary>
    public async Task<PayrollDto> GetAsync(int year, int month, CancellationToken ct = default)
    {
        PayrollRules.Month(year, month);
        var run = await db.PayrollRuns.AsNoTracking().Include(r => r.Lines).FirstOrDefaultAsync(r => r.Year == year && r.Month == month, ct);
        return run is not null ? ToDto(run, await NamesAsync(ct)) : await DraftAsync(year, month, ct);
    }

    /// <summary>"Paid": freezes the month's lines and records them as one Salaries expense (409 <c>payroll_paid</c> when already paid).</summary>
    public async Task<PayrollDto> PayAsync(int year, int month, PayPayrollRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var transaction = await Transactions.BeginAsync(db, ct);
        await EnsureNotPaidAsync(year, month, ct);
        var draft = await DraftAsync(year, month, ct);
        var details = await DetailsAsync(year, month, draft.Currency, draft.Lines.Select(l => l.StaffId).ToList(), ct);
        var paidOn = request.PaidOn ?? clock.Today;
        var run = new PayrollRun
        {
            Year = year,
            Month = month,
            Currency = draft.Currency,
            PaidOn = paidOn,
            PaidAt = clock.UtcNow,
            PaidById = byId,
            Note = Guard.Optional(request.Note, "Note", PayrollRun.NoteMaxLength),
            Lines = draft.Lines.Select(l => ToEntity(l, JsonSerializer.Serialize(details[l.StaffId] with { Items = l.Items }, GymJson.Options))).ToList(),
        };
        db.PayrollRuns.Add(run);

        // The deductions by days keep the value they had in this payroll.
        var (from, to) = PayrollRules.Month(year, month);
        foreach (var penalty in await db.Penalties
            .Where(p => p.Step == PenaltyStep.Deduction && p.Date >= from && p.Date <= to && (p.DeductionAmount == null || p.DeductionAmount <= 0))
            .ToListAsync(ct))
        {
            if (details.TryGetValue(penalty.StaffId, out var own) && own.Penalties.FirstOrDefault(p => p.Id == penalty.Id) is { } frozen)
            {
                penalty.DeductionValue = frozen.DeductionValue;
                penalty.Currency = frozen.Currency;
            }
        }

        await db.SaveChangesOrConflictAsync(ct);

        var salaries = await db.ExpenseCategories.FirstOrDefaultAsync(c => c.Code == ExpenseCategoryCodes.Salaries, ct);
        if (salaries is null)
        {
            salaries = ExpenseCategory.Defaults()[0];
            db.ExpenseCategories.Add(salaries);
            await db.SaveChangesAsync(ct);
        }

        var expense = new Expense
        {
            CategoryId = salaries.Id,
            Date = paidOn,
            Amount = Math.Max(0m, draft.TotalNet),
            Currency = draft.Currency,
            Note = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Payroll {month:D2}/{year}"),
            PayrollRunId = run.Id,
            CreatedById = byId,
            CreatedAt = clock.UtcNow,
        };
        db.Expenses.Add(expense);
        await db.SaveChangesAsync(ct);
        run.ExpenseId = expense.Id;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(year, month, ct);
    }

    /// <summary>One employee's payslip: a paid month reads only what was frozen when it was paid; a draft is computed now.</summary>
    public async Task<PayslipDto> PayslipAsync(int year, int month, int staffId, CancellationToken ct = default)
    {
        var payroll = await GetAsync(year, month, ct);
        var line = payroll.Lines.FirstOrDefault(l => l.StaffId == staffId)
            ?? throw new NotFoundException("payslip_not_found", "This staff member is not in that month's payroll.");
        PayslipDetails? details = null;
        if (payroll.Status == PayrollStatus.Paid)
        {
            var stored = await db.PayrollLines.AsNoTracking()
                .Where(l => l.StaffId == staffId && db.PayrollRuns.Any(r => r.Id == l.RunId && r.Year == year && r.Month == month))
                .Select(l => l.Details)
                .FirstOrDefaultAsync(ct);
            details = stored is null ? null : JsonSerializer.Deserialize<PayslipDetails>(stored, GymJson.Options);
        }

        details ??= (await DetailsAsync(year, month, payroll.Currency, [staffId], ct))[staffId];
        return new PayslipDto(
            year, month, payroll.From, payroll.To, payroll.Status, payroll.Currency, line, details.Overtime, details.Adjustments, details.Penalties,
            details.Absences, details.Leaves, payroll.PaidAt, payroll.PaidOn);
    }

    /// <summary>What each employee's payslip lists for a month (computed now), in <paramref name="currency"/>.</summary>
    private async Task<Dictionary<int, PayslipDetails>> DetailsAsync(int year, int month, Currency currency, IReadOnlyCollection<int> staffIds, CancellationToken ct)
    {
        var (from, to) = PayrollRules.Month(year, month);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to, ct);
        var money = await currencies.ConverterAsync(currency, ct);
        var names = await NamesAsync(ct);
        var adjustments = await db.PayAdjustments.AsNoTracking().Where(a => a.Year == year && a.Month == month).ToListAsync(ct);
        var types = await TypesAsync(ct);
        var penalties = await db.Penalties.AsNoTracking().Where(p => p.Date >= from && p.Date <= to).OrderBy(p => p.Date).ThenBy(p => p.Id).ToListAsync(ct);
        var leaves = await LeaveService.ToDtosAsync(
            db, clock, await db.Leaves.AsNoTracking().Where(l => l.To >= from && l.From <= to).OrderBy(l => l.From).ToListAsync(ct), ct);
        var result = new Dictionary<int, PayslipDetails>();
        foreach (var id in staffIds)
        {
            var person = calendar.Staff(id);
            var facts = calendar.MonthOf(person, from, to);
            result[id] = new PayslipDetails(
                facts.Overtime,
                adjustments.Where(a => a.StaffId == id).Select(a => ToDto(a, names, types)).ToList(),
                penalties.Where(p => p.StaffId == id).Select(p => p.Step == PenaltyStep.Deduction ? Valued(p, names, calendar, money) : ToDto(p, names)).ToList(),
                facts.Days.Where(d => d.Status == AttendanceDayStatus.Absent).Select(d => calendar.Absence(d, money)).ToList(),
                leaves.Where(l => l.StaffId == id).ToList());
        }

        return result;
    }

    /// <summary>The month's draft: one line per employee employed some day of it.</summary>
    private async Task<PayrollDto> DraftAsync(int year, int month, CancellationToken ct)
    {
        var (from, to) = PayrollRules.Month(year, month);
        var currency = await settings.GetInputCurrencyAsync(ct);
        var money = await currencies.ConverterAsync(currency, ct);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to, ct);
        var positions = await db.Positions.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var pay = await db.StaffPay.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var adjustments = await db.PayAdjustments.AsNoTracking().Where(a => a.Year == year && a.Month == month).ToListAsync(ct);
        var penalties = await db.Penalties.AsNoTracking()
            .Where(p => p.Step == PenaltyStep.Deduction && p.Date >= from && p.Date <= to)
            .ToListAsync(ct);
        var rules = await db.PayRules.AsNoTracking().Include(r => r.Type).Where(r => r.IsActive).OrderBy(r => r.Id).ToListAsync(ct);
        var lines = calendar.PeopleOf(from, to)
            .Select(person => Line(calendar, person, from, to, currency, money, positions, pay.GetValueOrDefault(person.Id), adjustments, penalties, rules))
            .ToList();
        return new PayrollDto(year, month, from, to, PayrollStatus.Draft, currency, lines);
    }

    private PayrollLineDto Line(
        HrCalendar calendar, StaffMember person, DateOnly from, DateOnly to, Currency currency, MoneyConverter money,
        Dictionary<int, Position> positions, StaffPay? pay, List<PayAdjustment> adjustments, List<Penalty> penalties, List<PayRule> rules)
    {
        var facts = calendar.MonthOf(person, from, to);
        var position = person.PositionId is { } id ? positions.GetValueOrDefault(id) : null;
        var terms = facts.Terms;
        var salary = terms is null ? 0m : money.Amount(terms.Currency, terms.MonthlySalary, null, terms.SetAt);
        var hours = terms?.MonthlyHours ?? 0;
        var multiplier = pay?.OvertimeMultiplier ?? terms?.OvertimeMultiplier ?? HrDefaults.OvertimeMultiplier;
        var own = adjustments.Where(a => a.StaffId == person.Id).ToList();
        var absences = facts.Days.Where(d => d.Status == AttendanceDayStatus.Absent && d.AbsenceJustified != true).ToList();
        var unpaid = facts.Days.Where(d => d.Status == AttendanceDayStatus.Leave && d.LeavePaid == false && d.ScheduledMinutes > 0).ToList();
        var figures = PayrollRules.Compute(new PayrollInput(
            salary,
            hours,
            multiplier,
            facts.EmployedDays,
            facts.DaysInMonth,
            pay is null ? 0m : money.Amount(pay.Currency, pay.MonthlyAllowance, null, pay.UpdatedAt ?? clock.UtcNow),
            facts.Overtime.Sum(o => o.PaidMinutes),
            own.Where(a => a.Kind == PayAdjustmentKind.Bonus).Sum(a => money.Amount(a.Currency, a.Amount, null, a.CreatedAt)),
            own.Where(a => a.Kind == PayAdjustmentKind.Deduction).Sum(a => money.Amount(a.Currency, a.Amount, null, a.CreatedAt)),
            penalties.Where(p => p.StaffId == person.Id).Sum(p => ValueOf(p, calendar, money)),
            absences.Select(d => d.ScheduledMinutes).ToList(),
            unpaid.Select(d => d.ScheduledMinutes).ToList(),
            currency));
        var worked = facts.Days.Sum(d => d.WorkedMinutes);

        // H2: the recurring pay rules of the month, each its own line (a percent of the prorated base salary, or the amount).
        var items = rules
            .Where(r => r.Type is not null && ListRules.Applies(r, from, person.Id, person.PositionId))
            .OrderBy(r => r.Type!.Kind).ThenBy(r => r.Type!.SortOrder).ThenBy(r => r.Id)
            .Select(r => new PayrollItemDto(
                r.Id, r.TypeId, r.Type!.NameEn, r.Type.NameAr, r.Type.Kind,
                ListRules.Value(r, figures.BaseSalary, r.Amount is { } amount ? money.Amount(r.Currency, amount, null, r.UpdatedAt ?? r.CreatedAt) : 0m, currency),
                r.Percent))
            .ToList();

        var notices = new List<PayrollNotice>();
        if (position is null)
        {
            notices.Add(PayrollNotice.NoPosition);
        }
        else if (salary <= 0)
        {
            notices.Add(PayrollNotice.SalaryNotSet);
        }

        if (to < clock.Today && worked < facts.TargetMinutes)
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

        if (absences.Any(d => calendar.ReviewOf(person.Id, d.Date) is null))
        {
            notices.Add(PayrollNotice.AbsenceNotReviewed);
        }

        if (person.HiredOn > from)
        {
            notices.Add(PayrollNotice.StartedMidMonth);
        }

        if (person.EndedOn < to)
        {
            notices.Add(PayrollNotice.EndedMidMonth);
        }

        return new PayrollLineDto(
            person.Id, person.FullName, position?.Id, position?.NameEn, position?.NameAr, salary, hours, multiplier, facts.EmployedDays, facts.DaysInMonth,
            figures.BaseSalary, figures.Allowance, facts.Overtime.Sum(o => o.PaidMinutes), figures.OvertimePay, figures.Bonuses, figures.Deductions,
            figures.PenaltyDeductions, absences.Count, figures.AbsenceDeduction, unpaid.Count, figures.UnpaidLeaveDeduction, facts.TargetMinutes, worked, notices,
            items, items.Where(i => i.Kind == PayItemKind.Allowance).Sum(i => i.Amount), items.Where(i => i.Kind == PayItemKind.Deduction).Sum(i => i.Amount));
    }

    private async Task EnsureNotPaidAsync(int year, int month, CancellationToken ct)
    {
        if (await db.PayrollRuns.AnyAsync(r => r.Year == year && r.Month == month, ct))
        {
            throw new ConflictException("payroll_paid", "This month's payroll is paid: it does not change any more.");
        }
    }

    private Task<Dictionary<int, string>> NamesAsync(CancellationToken ct) => db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct);

    private Task<Dictionary<int, PayItemType>> TypesAsync(CancellationToken ct) => db.PayItemTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, ct);

    private static PayrollSummaryDto Summary(PayrollDto p) =>
        new(p.Year, p.Month, p.Status, p.Currency, p.Lines.Count, p.TotalNet, p.PaidAt, p.PaidBy);

    private static PayrollDto ToDto(PayrollRun run, Dictionary<int, string> names)
    {
        var (from, to) = PayrollRules.Month(run.Year, run.Month);
        return new PayrollDto(
            run.Year, run.Month, from, to, PayrollStatus.Paid, run.Currency,
            run.Lines.OrderBy(l => l.StaffName, StringComparer.Ordinal).Select(LineToDto).ToList(),
            run.PaidAt, names.GetValueOrDefault(run.PaidById), run.PaidOn, run.ExpenseId, run.Note);
    }

    private static PayrollLineDto LineToDto(PayrollLine l) => new(
        l.StaffId, l.StaffName, l.PositionId, l.PositionNameEn, l.PositionNameAr, l.MonthlySalary, l.MonthlyHours, l.OvertimeMultiplier, l.EmployedDays,
        l.DaysInMonth, l.BaseSalary, l.Allowance, l.OvertimeMinutes, l.OvertimePay, l.Bonuses, l.Deductions, l.PenaltyDeductions, l.AbsenceDays,
        l.AbsenceDeduction, l.UnpaidLeaveDays, l.UnpaidLeaveDeduction, l.TargetMinutes, l.WorkedMinutes,
        l.Notices.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(n => Enum.TryParse<PayrollNotice>(n, out var notice) ? (PayrollNotice?)notice : null)
            .OfType<PayrollNotice>()
            .ToList(),
        FrozenItems(l.Details),
        l.RuleAllowances,
        l.RuleDeductions);

    /// <summary>The pay rule lines a paid line was paid with (in its frozen details).</summary>
    private static IReadOnlyList<PayrollItemDto>? FrozenItems(string? details)
    {
        if (string.IsNullOrEmpty(details))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<PayslipDetails>(details, GymJson.Options)?.Items;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// A deduction's value in the payroll's currency: the amount, or (by days) the days × that day's pay with the month's
    /// terms, computed now (a paid month's penalties keep the value they were paid with).
    /// </summary>
    private static decimal ValueOf(Penalty p, HrCalendar calendar, MoneyConverter money)
    {
        if (p.Step != PenaltyStep.Deduction)
        {
            return 0m;
        }

        if (!ByDays(p))
        {
            return CurrencyRules.Round(money.Amount(p.Currency, p.DeductionValue, null, p.CreatedAt), money.Target);
        }

        var person = calendar.Staff(p.StaffId);
        var dayPay = PayrollRules.DayValue(calendar.HourlyRate(person, p.Date, money), calendar.DayMinutes(person, p.Date), money.Target);
        return PayrollRules.PenaltyValue(null, p.DeductionDays, dayPay, money.Target);
    }

    private static bool ByDays(Penalty p) => p.Step == PenaltyStep.Deduction && p.DeductionAmount is not > 0m && p.DeductionDays is > 0m;

    private static PenaltyDto Valued(Penalty p, Dictionary<int, string> names, HrCalendar calendar, MoneyConverter money) =>
        ToDto(p, names) with { DeductionValue = ValueOf(p, calendar, money), Currency = money.Target };

    private static PayrollLine ToEntity(PayrollLineDto l, string details) => new()
    {
        Details = details,
        StaffId = l.StaffId,
        StaffName = l.StaffName,
        PositionId = l.PositionId,
        PositionNameEn = l.PositionNameEn,
        PositionNameAr = l.PositionNameAr,
        MonthlySalary = l.MonthlySalary,
        MonthlyHours = l.MonthlyHours,
        OvertimeMultiplier = l.OvertimeMultiplier,
        EmployedDays = l.EmployedDays,
        DaysInMonth = l.DaysInMonth,
        BaseSalary = l.BaseSalary,
        Allowance = l.Allowance,
        OvertimeMinutes = l.OvertimeMinutes,
        OvertimePay = l.OvertimePay,
        Bonuses = l.Bonuses,
        Deductions = l.Deductions,
        PenaltyDeductions = l.PenaltyDeductions,
        AbsenceDays = l.AbsenceDays,
        AbsenceDeduction = l.AbsenceDeduction,
        UnpaidLeaveDays = l.UnpaidLeaveDays,
        UnpaidLeaveDeduction = l.UnpaidLeaveDeduction,
        RuleAllowances = l.RuleAllowances,
        RuleDeductions = l.RuleDeductions,
        TargetMinutes = l.TargetMinutes,
        WorkedMinutes = l.WorkedMinutes,
        Notices = string.Join(',', l.Notices),
    };

    private static PenaltyDto ToDto(Penalty p, Dictionary<int, string> names) => new(
        p.Id, p.StaffId, names.GetValueOrDefault(p.StaffId, ""), p.Step, p.Date, p.Reason, p.DeductionAmount, p.DeductionDays, p.DeductionValue, p.Currency,
        names.GetValueOrDefault(p.CreatedById, ""), p.CreatedAt);

    private static PayAdjustmentDto ToDto(PayAdjustment a, Dictionary<int, string> names, Dictionary<int, PayItemType> types)
    {
        var type = a.TypeId is { } id ? types.GetValueOrDefault(id) : null;
        return new(
            a.Id, a.StaffId, names.GetValueOrDefault(a.StaffId, ""), a.Year, a.Month, a.Kind, a.Amount, a.Currency, a.Reason,
            names.GetValueOrDefault(a.CreatedById, ""), a.CreatedAt, type?.Id, type?.NameEn, type?.NameAr);
    }
}

/// <summary>What a payslip lists besides its line; frozen as JSON with the line when the month is paid.</summary>
internal sealed record PayslipDetails(
    IReadOnlyList<OvertimeDayDto> Overtime,
    IReadOnlyList<PayAdjustmentDto> Adjustments,
    IReadOnlyList<PenaltyDto> Penalties,
    IReadOnlyList<AbsenceDto> Absences,
    IReadOnlyList<LeaveDto> Leaves,
    IReadOnlyList<PayrollItemDto>? Items = null);
