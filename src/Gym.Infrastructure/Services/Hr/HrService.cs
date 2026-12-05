using System.Text;

namespace Gym.Infrastructure.Services;

/// <summary>
/// HR set-up (H1): the gym hours, the positions and their pay terms by month, the work shifts, the employees' HR data
/// (position, weekly shift and day off, national number, employment dates, pay extras, attendance QR card) and the
/// schedule. A position's staff type applies to all its staff; its terms apply from the month the manager picks.
/// </summary>
public sealed class HrService(GymDbContext db, GymClock clock, SettingsService settings)
{
    // Gym hours

    public async Task<HrSettingsDto> GetSettingsAsync(CancellationToken ct = default)
    {
        var row = await settings.GetAsync(ct);
        return new HrSettingsDto(row.GymOpensAt, row.GymClosesAt);
    }

    public async Task<HrSettingsDto> UpdateSettingsAsync(HrSettingsDto request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var row = await db.Settings.FirstOrDefaultAsync(s => s.Id == GymSettings.SingletonId, ct);
        if (row is null)
        {
            row = new GymSettings();
            db.Settings.Add(row);
        }

        row.SetGymHours(request.GymOpensAt, request.GymClosesAt, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return new HrSettingsDto(row.GymOpensAt, row.GymClosesAt);
    }

    // Positions and their pay terms

    public async Task<IReadOnlyList<PositionDto>> ListPositionsAsync(bool includeInactive, CancellationToken ct = default)
    {
        var positions = await db.Positions.AsNoTracking().Where(p => includeInactive || p.IsActive).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(ct);
        var counts = await StaffCountsAsync(s => s.PositionId, ct);
        var terms = await TermsAsync(ct);
        return positions.Select(p => ToDto(p, counts, terms)).ToList();
    }

    public async Task<PositionDto> CreatePositionAsync(SavePositionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var position = new Position();
        Apply(position, request);
        db.Positions.Add(position);
        await db.SaveChangesOrConflictAsync(ct);
        return await PositionAsync(position.Id, ct);
    }

    /// <summary>Edits a position; its staff type is given to all its staff.</summary>
    public async Task<PositionDto> UpdatePositionAsync(int id, SavePositionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var position = await FindPositionAsync(id, ct);
        Apply(position, request);
        var staff = await db.Staff.Where(s => s.PositionId == id && s.Type != position.StaffType).ToListAsync(ct);
        staff.ForEach(s => s.Type = position.StaffType);
        await db.SaveChangesOrConflictAsync(ct);
        return await PositionAsync(id, ct);
    }

    public async Task<IReadOnlyList<PositionTermsDto>> ListTermsAsync(int positionId, CancellationToken ct = default)
    {
        await FindPositionAsync(positionId, ct);
        var names = await NamesAsync(ct);
        return (await db.PositionTerms.AsNoTracking().Where(t => t.PositionId == positionId).OrderByDescending(t => t.EffectiveMonth).ThenByDescending(t => t.Id).ToListAsync(ct))
            .Select(t => ToDto(t, names))
            .ToList();
    }

    /// <summary>New terms from a month on (the 1st is kept); terms of the same month are replaced. In the input currency.</summary>
    public async Task<PositionTermsDto> SetTermsAsync(int positionId, SetPositionTermsRequest request, int staffId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await FindPositionAsync(positionId, ct);
        var currency = await settings.GetInputCurrencyAsync(ct);
        PayrollRules.CheckTerms(request.MonthlySalary, currency, request.MonthlyHours, request.OvertimeMultiplier, request.AnnualLeaveDays);
        var month = PayrollRules.MonthOf(request.EffectiveMonth);
        if (await db.PayrollRuns.AnyAsync(r => r.Year == month.Year && r.Month == month.Month, ct))
        {
            throw new ConflictException("payroll_paid", "That month's payroll is paid: new terms can start from a later month.");
        }

        var terms = await db.PositionTerms.FirstOrDefaultAsync(t => t.PositionId == positionId && t.EffectiveMonth == month, ct);
        if (terms is null)
        {
            terms = new PositionTerms { PositionId = positionId, EffectiveMonth = month };
            db.PositionTerms.Add(terms);
        }

        terms.MonthlySalary = CurrencyRules.Round(request.MonthlySalary, currency);
        terms.Currency = currency;
        terms.MonthlyHours = request.MonthlyHours;
        terms.OvertimeMultiplier = Math.Round(request.OvertimeMultiplier, 2, MidpointRounding.AwayFromZero);
        terms.AnnualLeaveDays = request.AnnualLeaveDays;
        terms.SetById = staffId;
        terms.SetAt = clock.UtcNow;
        await db.SaveChangesOrConflictAsync(ct);
        return ToDto(terms, await NamesAsync(ct));
    }

    // Work shifts

    public async Task<IReadOnlyList<WorkShiftDto>> ListShiftsAsync(bool includeInactive, CancellationToken ct = default)
    {
        var shifts = await db.WorkShifts.AsNoTracking().Where(s => includeInactive || s.IsActive).ToListAsync(ct);
        var counts = await StaffCountsAsync(s => s.ShiftId, ct);
        return shifts.OrderBy(s => s.Group).ThenBy(s => s.SortOrder).ThenBy(s => s.Start).Select(s => ToDto(s, counts)).ToList();
    }

    public async Task<WorkShiftDto> CreateShiftAsync(SaveWorkShiftRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var shift = new WorkShift();
        Apply(shift, request);
        db.WorkShifts.Add(shift);
        await db.SaveChangesAsync(ct);
        return ToDto(shift, await StaffCountsAsync(s => s.ShiftId, ct));
    }

    public async Task<WorkShiftDto> UpdateShiftAsync(int id, SaveWorkShiftRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var shift = await db.WorkShifts.FindAsync([id], ct) ?? throw new NotFoundException("work_shift_not_found", $"Shift {id} does not exist.");
        Apply(shift, request);
        await db.SaveChangesAsync(ct);
        return ToDto(shift, await StaffCountsAsync(s => s.ShiftId, ct));
    }

    // Employees

    public async Task<IReadOnlyList<EmployeeDto>> ListEmployeesAsync(bool includeInactive, CancellationToken ct = default)
    {
        var staff = await db.Staff.AsNoTracking().Where(s => (includeInactive || s.IsActive) && s.DeletedAt == null).OrderBy(s => s.FullName).ThenBy(s => s.Id).ToListAsync(ct);
        var context = await EmployeeContextAsync(ct);
        return staff.Select(s => context.ToDto(s)).ToList();
    }

    public async Task<EmployeeDto> GetEmployeeAsync(int staffId, CancellationToken ct = default)
    {
        var staff = await db.Staff.AsNoTracking().FirstOrDefaultAsync(s => s.Id == staffId, ct) ?? throw StaffNotFound(staffId);
        return (await EmployeeContextAsync(ct)).ToDto(staff);
    }

    /// <summary>Position (it also sets the staff type), weekly shift and day off, national number, employment dates.</summary>
    public async Task<EmployeeDto> UpdateEmploymentAsync(int staffId, UpdateEmploymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var staff = await db.Staff.FindAsync([staffId], ct) ?? throw StaffNotFound(staffId);
        if (request.PositionId is { } positionId)
        {
            staff.Type = (await FindPositionAsync(positionId, ct)).StaffType;
        }

        if (request.ShiftId is { } shiftId && !await db.WorkShifts.AnyAsync(s => s.Id == shiftId, ct))
        {
            throw new NotFoundException("work_shift_not_found", $"Shift {shiftId} does not exist.");
        }

        if (request.DayOff is { } dayOff)
        {
            Guard.Defined(dayOff, "Day off");
        }

        if (request.HiredOn is { } hired && request.EndedOn is { } ended && ended < hired)
        {
            throw new DomainException("invalid_dates", "The last day cannot be before the first day.");
        }

        var oldPositionId = staff.PositionId;
        staff.PositionId = request.PositionId;
        if (oldPositionId != staff.PositionId)
        {
            // H2: the role follows the Administrator position (the last admin login cannot leave it).
            await StaffService.FollowPositionAsync(db, staff, oldPositionId, ct);
        }

        staff.ShiftId = request.ShiftId;
        staff.DayOff = request.DayOff;
        staff.HiredOn = request.HiredOn;
        staff.EndedOn = request.EndedOn;

        var nationalNo = NormalizeNationalNo(request.NationalNo);
        var card = await db.StaffCards.FindAsync([staffId], ct);
        if (card is null && nationalNo is not null)
        {
            card = new StaffCard { Id = staffId };
            db.StaffCards.Add(card);
        }

        if (card is not null && card.NationalNo != nationalNo)
        {
            if (nationalNo is not null && await db.StaffCards.AnyAsync(c => c.NationalNo == nationalNo && c.Id != staffId, ct))
            {
                throw DbErrors.ToConflict("ux_staff_cards_national_no");
            }

            card.NationalNo = nationalNo;
        }

        await db.SaveChangesOrConflictAsync(ct);
        return await GetEmployeeAsync(staffId, ct);
    }

    /// <summary>The employee's own allowance, overtime multiplier (null: the position's) and extra leave days, in the input currency.</summary>
    public async Task<EmployeeDto> SetPayAsync(int staffId, SaveStaffPayRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await db.Staff.AnyAsync(s => s.Id == staffId, ct))
        {
            throw StaffNotFound(staffId);
        }

        var currency = await settings.GetInputCurrencyAsync(ct);
        if (request.MonthlyAllowance < 0 || request.MonthlyAllowance > CurrencyRules.MaxAmount(currency)
            || request.OvertimeMultiplier is <= 0m or > PayrollRules.MaxOvertimeMultiplier || request.ExtraLeaveDays is < 0 or > PayrollRules.MaxLeaveDays)
        {
            throw new DomainException("invalid_pay", "Check the allowance, the overtime multiplier and the extra leave days.");
        }

        var pay = await db.StaffPay.FindAsync([staffId], ct);
        if (pay is null)
        {
            pay = new StaffPay { Id = staffId };
            db.StaffPay.Add(pay);
        }

        pay.MonthlyAllowance = CurrencyRules.Round(request.MonthlyAllowance, currency);
        pay.Currency = currency;
        pay.OvertimeMultiplier = request.OvertimeMultiplier is { } m ? Math.Round(m, 2, MidpointRounding.AwayFromZero) : null;
        pay.ExtraLeaveDays = request.ExtraLeaveDays;
        pay.Note = Guard.Optional(request.Note, "Note", StaffPay.NoteMaxLength);
        pay.UpdatedById = byId;
        pay.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return await GetEmployeeAsync(staffId, ct);
    }

    public async Task<AttendanceCardDto> GetCardAsync(int staffId, CancellationToken ct = default)
    {
        var staff = await db.Staff.AsNoTracking().FirstOrDefaultAsync(s => s.Id == staffId, ct) ?? throw StaffNotFound(staffId);
        var code = await db.StaffCards.AsNoTracking().Where(c => c.Id == staffId).Select(c => c.CardCode).FirstOrDefaultAsync(ct);
        return code is null
            ? throw new NotFoundException("no_attendance_card", "This staff member has no attendance card yet.")
            : new AttendanceCardDto(staffId, staff.FullName, code);
    }

    /// <summary>A new random QR card code; the old card stops working.</summary>
    public async Task<AttendanceCardDto> IssueCardAsync(int staffId, CancellationToken ct = default)
    {
        var staff = await db.Staff.AsNoTracking().FirstOrDefaultAsync(s => s.Id == staffId, ct) ?? throw StaffNotFound(staffId);
        var card = await db.StaffCards.FindAsync([staffId], ct);
        if (card is null)
        {
            card = new StaffCard { Id = staffId };
            db.StaffCards.Add(card);
        }

        string code;
        do
        {
            code = StaffCardCode.Generate();
        }
        while (await db.StaffCards.AnyAsync(c => c.CardCode == code, ct));

        card.CardCode = code;
        await db.SaveChangesOrConflictAsync(ct);
        return new AttendanceCardDto(staffId, staff.FullName, code);
    }

    // Schedule

    /// <summary>Each staff member's planned days (active staff, employed that day), by day then name.</summary>
    public async Task<IReadOnlyList<ScheduleDayDto>> ScheduleAsync(DateOnly from, DateOnly to, int? staffId, CancellationToken ct = default)
    {
        CheckRange(from, to, 400);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to, ct, withPunches: false);
        var people = staffId is { } id ? new List<StaffMember> { calendar.Staff(id) } : calendar.AllStaff.Where(s => s.IsActive).ToList();
        var days = new List<ScheduleDayDto>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            days.AddRange(people.Where(p => calendar.IsEmployed(p, day)).Select(p => ToScheduleDto(calendar, p, day)));
        }

        return days.OrderBy(d => d.Date).ThenBy(d => d.StaffName, StringComparer.Ordinal).ToList();
    }

    public async Task<ScheduleDayDto> SetScheduleDayAsync(int staffId, DateOnly date, SetScheduleDayRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await db.Staff.AnyAsync(s => s.Id == staffId, ct))
        {
            throw StaffNotFound(staffId);
        }

        var shiftId = request.IsDayOff ? null : request.ShiftId;
        if (shiftId is { } id && !await db.WorkShifts.AnyAsync(s => s.Id == id, ct))
        {
            throw new NotFoundException("work_shift_not_found", $"Shift {id} does not exist.");
        }

        var change = await db.ScheduleDays.FirstOrDefaultAsync(d => d.StaffId == staffId && d.Date == date, ct);
        if (change is null)
        {
            change = new ScheduleDay { StaffId = staffId, Date = date };
            db.ScheduleDays.Add(change);
        }

        change.ShiftId = shiftId;
        change.IsDayOff = request.IsDayOff;
        change.Note = Guard.Optional(request.Note, "Note", ScheduleDay.NoteMaxLength);
        change.SetById = byId;
        change.SetAt = clock.UtcNow;
        await db.SaveChangesOrConflictAsync(ct);
        var calendar = await HrCalendar.LoadAsync(db, clock, date, date, ct, withPunches: false);
        return ToScheduleDto(calendar, calendar.Staff(staffId), date);
    }

    public async Task ClearScheduleDayAsync(int staffId, DateOnly date, CancellationToken ct = default)
    {
        var change = await db.ScheduleDays.FirstOrDefaultAsync(d => d.StaffId == staffId && d.Date == date, ct);
        if (change is not null)
        {
            db.ScheduleDays.Remove(change);
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// A national number as stored: its digits (Arabic-Indic digits read too), or null when empty. 6 to 20 digits
    /// (<c>invalid_national_no</c>).
    /// </summary>
    public static string? NormalizeNationalNo(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var digits = new StringBuilder();
        foreach (var c in text)
        {
            if (c is >= '0' and <= '9')
            {
                digits.Append(c);
            }
            else if (c is >= '٠' and <= '٩')
            {
                digits.Append((char)('0' + (c - '٠')));
            }
            else if (c is >= '۰' and <= '۹')
            {
                digits.Append((char)('0' + (c - '۰')));
            }
        }

        return digits.Length is >= 6 and <= StaffCard.NationalNoMaxLength
            ? digits.ToString()
            : throw new DomainException("invalid_national_no", "The national number must have 6 to 20 digits.");
    }

    internal static void CheckRange(DateOnly from, DateOnly to, int maxDays)
    {
        if (to < from)
        {
            throw new DomainException("invalid_range", "The end date is before the start date.");
        }

        if (to.DayNumber - from.DayNumber >= maxDays)
        {
            throw new DomainException("invalid_range", $"Choose at most {maxDays} days.");
        }
    }

    private static ScheduleDayDto ToScheduleDto(HrCalendar calendar, StaffMember person, DateOnly day)
    {
        var (shift, dayOff, change) = calendar.PlanOn(person, day);
        return new ScheduleDayDto(
            person.Id, person.FullName, day, shift?.Id, shift?.NameEn, shift?.NameAr, shift?.Start, shift?.End, dayOff, change is not null, change?.Note,
            calendar.LeaveOn(person.Id, day)?.Type);
    }

    private static void Apply(Position position, SavePositionRequest request)
    {
        position.NameEn = Guard.Required(request.NameEn, "English name", Position.NameMaxLength);
        position.NameAr = Guard.Required(request.NameAr, "Arabic name", Position.NameMaxLength);
        position.StaffType = Guard.Defined(request.StaffType, "Staff type");
        position.ShiftGroup = Guard.Defined(request.ShiftGroup, "Shift group");
        position.SortOrder = request.SortOrder;
        position.IsActive = request.IsActive;
    }

    private static void Apply(WorkShift shift, SaveWorkShiftRequest request)
    {
        if (request.End <= request.Start)
        {
            throw new DomainException("invalid_time", "The shift must end after it starts (the same day).");
        }

        shift.NameEn = Guard.Required(request.NameEn, "English name", WorkShift.NameMaxLength);
        shift.NameAr = Guard.Required(request.NameAr, "Arabic name", WorkShift.NameMaxLength);
        shift.Group = Guard.Defined(request.Group, "Shift group");
        shift.Start = request.Start;
        shift.End = request.End;
        shift.SortOrder = request.SortOrder;
        shift.IsActive = request.IsActive;
    }

    private async Task<PositionDto> PositionAsync(int id, CancellationToken ct)
    {
        var position = await db.Positions.AsNoTracking().FirstAsync(p => p.Id == id, ct);
        return ToDto(position, await StaffCountsAsync(s => s.PositionId, ct), await TermsAsync(ct));
    }

    private async Task<Position> FindPositionAsync(int id, CancellationToken ct) =>
        await db.Positions.FindAsync([id], ct) ?? throw new NotFoundException("position_not_found", $"Position {id} does not exist.");

    private async Task<Dictionary<int, int>> StaffCountsAsync(System.Linq.Expressions.Expression<Func<StaffMember, int?>> key, CancellationToken ct) =>
        (await db.Staff.AsNoTracking().Where(s => s.IsActive).Select(key).ToListAsync(ct))
            .Where(id => id is not null)
            .GroupBy(id => id!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

    private async Task<(List<PositionTerms> Terms, Dictionary<int, string> Names)> TermsAsync(CancellationToken ct) =>
        (await db.PositionTerms.AsNoTracking().ToListAsync(ct), await NamesAsync(ct));

    private Task<Dictionary<int, string>> NamesAsync(CancellationToken ct) => db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct);

    private PositionDto ToDto(Position p, Dictionary<int, int> counts, (List<PositionTerms> Terms, Dictionary<int, string> Names) terms)
    {
        var month = PayrollRules.MonthOf(clock.Today);
        var own = terms.Terms.Where(t => t.PositionId == p.Id).ToList();
        var current = PayrollRules.TermsFor(own, month);
        var upcoming = own.Where(t => t.EffectiveMonth > month).OrderBy(t => t.EffectiveMonth).FirstOrDefault();
        return new PositionDto(
            p.Id, p.Code, p.NameEn, p.NameAr, p.StaffType, p.ShiftGroup, p.SortOrder, p.IsActive, counts.GetValueOrDefault(p.Id),
            current is null ? null : ToDto(current, terms.Names), upcoming is null ? null : ToDto(upcoming, terms.Names));
    }

    private static PositionTermsDto ToDto(PositionTerms t, Dictionary<int, string> names) => new(
        t.Id, t.PositionId, t.EffectiveMonth, t.MonthlySalary, t.Currency, t.MonthlyHours, t.OvertimeMultiplier, t.AnnualLeaveDays,
        t.SetById is { } by ? names.GetValueOrDefault(by, "") : "", t.SetAt);

    private static WorkShiftDto ToDto(WorkShift s, Dictionary<int, int> counts) =>
        new(s.Id, s.NameEn, s.NameAr, s.Group, s.Start, s.End, s.SortOrder, s.IsActive, counts.GetValueOrDefault(s.Id));

    private async Task<EmployeeContext> EmployeeContextAsync(CancellationToken ct) => new(
        await db.Positions.AsNoTracking().ToDictionaryAsync(p => p.Id, ct),
        await db.WorkShifts.AsNoTracking().ToDictionaryAsync(s => s.Id, ct),
        await db.StaffCards.AsNoTracking().ToDictionaryAsync(c => c.Id, ct),
        await db.StaffPay.AsNoTracking().ToDictionaryAsync(p => p.Id, ct),
        (await db.Fingerprints.AsNoTracking().Where(f => f.StaffId != null).Select(f => f.StaffId!.Value).ToListAsync(ct))
            .GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count()),
        await NamesAsync(ct),
        await settings.GetInputCurrencyAsync(ct));

    private static NotFoundException StaffNotFound(int id) => new("staff_not_found", $"Staff member {id} does not exist.");

    private sealed record EmployeeContext(
        Dictionary<int, Position> Positions,
        Dictionary<int, WorkShift> Shifts,
        Dictionary<int, StaffCard> Cards,
        Dictionary<int, StaffPay> Pay,
        Dictionary<int, int> Fingerprints,
        Dictionary<int, string> Names,
        Currency Currency)
    {
        public EmployeeDto ToDto(StaffMember s)
        {
            var position = s.PositionId is { } p ? Positions.GetValueOrDefault(p) : null;
            var shift = s.ShiftId is { } w ? Shifts.GetValueOrDefault(w) : null;
            var card = Cards.GetValueOrDefault(s.Id);
            var pay = Pay.GetValueOrDefault(s.Id);
            return new EmployeeDto(
                StaffService.ToDto(s), position?.Id, position?.NameEn, position?.NameAr, shift?.Id, shift?.NameEn, shift?.NameAr, shift?.Start, shift?.End,
                s.DayOff, card?.NationalNo, s.HiredOn, s.EndedOn, card?.CardCode is not null, Fingerprints.GetValueOrDefault(s.Id),
                pay is null
                    ? new StaffPayDto(0m, Currency, null, 0)
                    : new StaffPayDto(pay.MonthlyAllowance, pay.Currency, pay.OvertimeMultiplier, pay.ExtraLeaveDays, pay.Note,
                        pay.UpdatedById is { } by ? Names.GetValueOrDefault(by) : null, pay.UpdatedAt));
        }
    }
}
