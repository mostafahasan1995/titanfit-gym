namespace Gym.Infrastructure.Services;

/// <summary>
/// The staff, their schedule, punches, leave, absence reviews and overtime of a range of days, loaded once, and the days
/// computed from them with <see cref="AttendanceRules"/> (the attendance pages, the overtime, the absences, the payroll and
/// the kiosk). On a station only the synced tables exist: no leave, reviews, overtime or pay terms there.
/// </summary>
internal sealed class HrCalendar
{
    private readonly GymClock clock;
    private readonly Dictionary<int, StaffMember> staff;
    private readonly Dictionary<int, WorkShift> shifts;
    private readonly Dictionary<(int StaffId, DateOnly Date), ScheduleDay> changes;
    private readonly Dictionary<(int StaffId, DateOnly Date), List<AttendancePunch>> punches;
    private readonly List<Leave> leaves;
    private readonly Dictionary<(int StaffId, DateOnly Date), AbsenceReview> reviews;
    private readonly Dictionary<(int StaffId, DateOnly Date), List<OvertimeRequest>> requests;
    private readonly Dictionary<(int StaffId, DateOnly Date), OvertimeApproval> approvals;
    private readonly List<PositionTerms> terms;
    private readonly Dictionary<int, LeaveTypeEntry> leaveTypes;

    private HrCalendar(
        GymClock clock,
        Dictionary<int, StaffMember> staff,
        Dictionary<int, WorkShift> shifts,
        Dictionary<(int, DateOnly), ScheduleDay> changes,
        Dictionary<(int, DateOnly), List<AttendancePunch>> punches,
        List<Leave> leaves,
        Dictionary<(int, DateOnly), AbsenceReview> reviews,
        Dictionary<(int, DateOnly), List<OvertimeRequest>> requests,
        Dictionary<(int, DateOnly), OvertimeApproval> approvals,
        List<PositionTerms> terms,
        Dictionary<int, LeaveTypeEntry> leaveTypes)
    {
        this.clock = clock;
        this.staff = staff;
        this.shifts = shifts;
        this.changes = changes;
        this.punches = punches;
        this.leaves = leaves;
        this.reviews = reviews;
        this.requests = requests;
        this.approvals = approvals;
        this.terms = terms;
        this.leaveTypes = leaveTypes;
    }

    public DateOnly Today => clock.Today;

    public IReadOnlyCollection<StaffMember> AllStaff => staff.Values;

    /// <param name="withPunches">False when only the schedule matters (leave days, balances).</param>
    public static async Task<HrCalendar> LoadAsync(GymDbContext db, GymClock clock, DateOnly from, DateOnly to, CancellationToken ct, bool withPunches = true)
    {
        var people = await db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, ct);
        var shifts = await db.WorkShifts.AsNoTracking().ToDictionaryAsync(s => s.Id, ct);
        var changes = (await db.ScheduleDays.AsNoTracking().Where(d => d.Date >= from && d.Date <= to).ToListAsync(ct))
            .ToDictionary(d => (d.StaffId, d.Date));
        var punches = new Dictionary<(int, DateOnly), List<AttendancePunch>>();
        if (withPunches)
        {
            var (start, end) = clock.UtcRange(from, to);
            var rows = await db.AttendancePunches.AsNoTracking().Where(p => !p.IsVoided && p.At >= start && p.At < end).ToListAsync(ct);
            punches = rows.GroupBy(p => (p.StaffId, clock.ToLocalDate(p.At)))
                .ToDictionary(g => g.Key, g => AttendanceRules.InOrder(g, p => p.At, p => p.Id));
        }

        var leaves = new List<Leave>();
        var reviews = new Dictionary<(int, DateOnly), AbsenceReview>();
        var requests = new Dictionary<(int, DateOnly), List<OvertimeRequest>>();
        var approvals = new Dictionary<(int, DateOnly), OvertimeApproval>();
        var terms = new List<PositionTerms>();
        var leaveTypes = new Dictionary<int, LeaveTypeEntry>();
        if (!db.IsSqlite)
        {
            // The server's own tables (HR decisions and pay): never on a station.
            leaves = await db.Leaves.AsNoTracking().Where(l => l.To >= from && l.From <= to).ToListAsync(ct);
            reviews = (await db.AbsenceReviews.AsNoTracking().Where(r => r.Date >= from && r.Date <= to).ToListAsync(ct))
                .ToDictionary(r => (r.StaffId, r.Date));
            requests = (await db.OvertimeRequests.AsNoTracking().Where(r => r.Date >= from && r.Date <= to).ToListAsync(ct))
                .GroupBy(r => (r.StaffId, r.Date))
                .ToDictionary(g => g.Key, g => g.OrderBy(r => r.From).ToList());
            approvals = (await db.OvertimeApprovals.AsNoTracking().Where(a => a.Date >= from && a.Date <= to).ToListAsync(ct))
                .ToDictionary(a => (a.StaffId, a.Date));
            terms = await db.PositionTerms.AsNoTracking().ToListAsync(ct);
            leaveTypes = await db.LeaveTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, ct);
        }

        return new HrCalendar(clock, people, shifts, changes, punches, leaves, reviews, requests, approvals, terms, leaveTypes);
    }

    public StaffMember Staff(int id) =>
        staff.TryGetValue(id, out var person) ? person : throw new NotFoundException("staff_not_found", $"Staff member {id} does not exist.");

    public string NameOf(int? id) => id is { } x && staff.TryGetValue(x, out var person) ? person.FullName : "";

    public bool IsEmployed(StaffMember person, DateOnly day) => AttendanceRules.IsEmployed(person.HiredOn, person.EndedOn, day);

    /// <summary>
    /// The staff of a period: everyone employed some day of it, active or not (a staff member made inactive keeps the
    /// days he worked; his last day is set when he is made inactive).
    /// </summary>
    public IEnumerable<StaffMember> PeopleOf(DateOnly from, DateOnly to) =>
        staff.Values.Where(s => EmployedDays(s, from, to) > 0)
            .OrderBy(s => s.FullName, StringComparer.Ordinal).ThenBy(s => s.Id);

    public int EmployedDays(StaffMember person, DateOnly from, DateOnly to)
    {
        var count = 0;
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (IsEmployed(person, day))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>The planned shift of a day (null on a day off or without a shift), and whether it is a day off / a change.</summary>
    public (WorkShift? Shift, bool DayOff, ScheduleDay? Change) PlanOn(StaffMember person, DateOnly day)
    {
        var change = changes.GetValueOrDefault((person.Id, day));
        var (shiftId, dayOff) = AttendanceRules.Plan(person.ShiftId, person.DayOff, day, change is null ? null : (change.ShiftId, change.IsDayOff));
        return (shiftId is { } id ? shifts.GetValueOrDefault(id) : null, dayOff, change);
    }

    /// <summary>The planned minutes of a day: that day's shift, else his weekly shift, else 8 hours (a penalty day's value).</summary>
    public int DayMinutes(StaffMember person, DateOnly day) =>
        PlanOn(person, day).Shift?.Minutes ?? (person.ShiftId is { } id && shifts.TryGetValue(id, out var weekly) ? weekly.Minutes : 8 * 60);

    public Leave? LeaveOn(int staffId, DateOnly day) => leaves.FirstOrDefault(l => l.StaffId == staffId && l.From <= day && day <= l.To);

    /// <summary>A leave's type (H2), or null for a row of a built-in kind without one.</summary>
    public LeaveTypeEntry? TypeOf(Leave leave) =>
        leave.LeaveTypeId is { } id ? leaveTypes.GetValueOrDefault(id) : leaveTypes.Values.FirstOrDefault(t => t.BuiltIn == leave.Type);

    /// <summary>Whether a leave is paid and counts against the annual balance: its type's flags (the built-in kind's without one).</summary>
    public (bool Paid, bool FromAnnualBalance) FlagsOf(Leave leave) =>
        TypeOf(leave) is { } type ? (type.Paid, type.FromAnnualBalance) : LeaveTypeCodes.FlagsOf(leave.Type);

    /// <summary>The planned working days from <paramref name="from"/> to <paramref name="to"/> (employed, a shift, not a day off).</summary>
    public int WorkingDays(StaffMember person, DateOnly from, DateOnly to)
    {
        var count = 0;
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            var (shift, dayOff, _) = PlanOn(person, day);
            if (IsEmployed(person, day) && !dayOff && shift is not null)
            {
                count++;
            }
        }

        return count;
    }

    public ShiftWindow? Window(WorkShift? shift, DateOnly day) =>
        shift is null ? null : new ShiftWindow(clock.LocalToUtc(day.ToDateTime(shift.Start)), clock.LocalToUtc(day.ToDateTime(shift.End)));

    public IReadOnlyList<AttendancePunch> PunchesOn(int staffId, DateOnly day) => punches.TryGetValue((staffId, day), out var list) ? list : [];

    public PunchDto PunchToDto(AttendancePunch punch, int index) => new(
        punch.Id, punch.StaffId, NameOf(punch.StaffId), punch.At, AttendanceRules.DirectionAt(index), punch.Method, punch.Station, punch.IsManual,
        punch.Note, punch.EnteredById is null ? null : NameOf(punch.EnteredById));

    /// <summary>A staff member's day: planned shift, punches with their direction, minutes, status.</summary>
    public AttendanceDayDto Day(int staffId, DateOnly day)
    {
        var person = Staff(staffId);
        var (shift, dayOff, _) = PlanOn(person, day);
        var rows = PunchesOn(staffId, day);
        var window = Window(shift, day);
        var figures = AttendanceRules.Figures(rows.Select(p => p.At).ToList(), window, day < Today);
        var leave = LeaveOn(staffId, day);
        var status = AttendanceRules.Status(IsEmployed(person, day), rows.Count, figures.MissingOut, leave is not null, dayOff, shift is not null, day < Today);
        bool? justified = status == AttendanceDayStatus.Absent ? reviews.GetValueOrDefault((staffId, day))?.Justified == true : null;
        return new AttendanceDayDto(
            staffId, person.FullName, day, status, shift?.Id, shift?.Start, shift?.End, shift?.Minutes ?? 0, figures.FirstIn, figures.LastOut,
            figures.WorkedMinutes, figures.LateMinutes, figures.EarlyLeaveMinutes, figures.OvertimeMinutes, figures.MissingOut, leave?.Type, justified,
            rows.Select((p, i) => PunchToDto(p, i)).ToList(),
            leave is null ? null : TypeOf(leave)?.Id,
            leave is null ? null : FlagsOf(leave).Paid);
    }

    /// <summary>The day's overtime (null without recorded minutes, a request or an approval).</summary>
    public OvertimeDayDto? Overtime(int staffId, DateOnly day)
    {
        var asked = requests.GetValueOrDefault((staffId, day)) ?? [];
        var approval = approvals.GetValueOrDefault((staffId, day));
        var attendance = Day(staffId, day);
        if (attendance.OvertimeMinutes == 0 && asked.Count == 0 && approval is null)
        {
            return null;
        }

        var person = Staff(staffId);
        var window = Window(PlanOn(person, day).Shift, day);
        var requested = AttendanceRules.RequestedMinutes(
            PunchesOn(staffId, day).Select(p => p.At).ToList(),
            window,
            asked.Select(r => (clock.LocalToUtc(day.ToDateTime(r.From)), clock.LocalToUtc(day.ToDateTime(r.To)))));
        return new OvertimeDayDto(
            staffId, person.FullName, day, attendance.ShiftStart, attendance.ShiftEnd, attendance.OvertimeMinutes,
            Math.Min(attendance.OvertimeMinutes, requested), approval?.Minutes ?? 0,
            asked.Select(RequestToDto).ToList(),
            approval is null ? null : NameOf(approval.ApprovedById), approval?.ApprovedAt, approval?.Note, approval?.RecordedMinutes);
    }

    public OvertimeRequestDto RequestToDto(OvertimeRequest r) =>
        new(r.Id, r.StaffId, NameOf(r.StaffId), r.Date, r.From, r.To, r.Note, NameOf(r.RequestedById), r.RequestedAt);

    public AbsenceReview? ReviewOf(int staffId, DateOnly day) => reviews.GetValueOrDefault((staffId, day));

    /// <summary>The position's terms in the month of <paramref name="day"/> (server only).</summary>
    public PositionTerms? TermsOn(StaffMember person, DateOnly day) =>
        person.PositionId is { } positionId ? PayrollRules.TermsFor(terms.Where(t => t.PositionId == positionId), day) : null;

    /// <summary>The hourly rate of the staff member's position in the month of <paramref name="day"/>, in <paramref name="money"/>'s currency.</summary>
    public decimal HourlyRate(StaffMember person, DateOnly day, MoneyConverter money)
    {
        var t = TermsOn(person, day);
        return t is null ? 0m : PayrollRules.HourlyRate(money.Amount(t.Currency, t.MonthlySalary, null, t.SetAt), t.MonthlyHours);
    }

    /// <summary>Every punch loaded, with its direction (its place among the staff member's punches of that day).</summary>
    public IEnumerable<PunchDto> AllPunches() =>
        punches.Values.SelectMany(list => list.Select((p, i) => PunchToDto(p, i)));

    /// <summary>A staff member's month: the days employed, their figures, the overtime days and the target minutes.</summary>
    public MonthFacts MonthOf(StaffMember person, DateOnly from, DateOnly to)
    {
        var days = new List<AttendanceDayDto>();
        var overtime = new List<OvertimeDayDto>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (!IsEmployed(person, day))
            {
                continue;
            }

            days.Add(Day(person.Id, day));
            if (Overtime(person.Id, day) is { } extra)
            {
                overtime.Add(extra);
            }
        }

        var terms = TermsOn(person, from);
        var daysInMonth = to.DayNumber - from.DayNumber + 1;
        var away = days.Where(d => d.Status is AttendanceDayStatus.Leave or AttendanceDayStatus.Absent).Sum(d => d.ScheduledMinutes);
        return new MonthFacts(terms, days.Count, daysInMonth, days, overtime, PayrollRules.TargetMinutes(terms?.MonthlyHours ?? 0, days.Count, daysInMonth, away));
    }

    /// <summary>An absence: not justified (also not reviewed yet) costs the hourly rate × the day's planned hours.</summary>
    public AbsenceDto Absence(AttendanceDayDto day, MoneyConverter money)
    {
        var review = ReviewOf(day.StaffId, day.Date);
        var justified = review?.Justified == true;
        var deduction = justified ? 0m : PayrollRules.DayValue(HourlyRate(Staff(day.StaffId), day.Date, money), day.ScheduledMinutes, money.Target);
        return new AbsenceDto(
            day.StaffId, day.StaffName, day.Date, day.ShiftId, day.ScheduledMinutes, justified, review?.Justification, deduction, money.Target,
            review is null ? null : NameOf(review.ReviewedById), review?.ReviewedAt);
    }
}

/// <summary>A staff member's month (see <see cref="HrCalendar.MonthOf"/>).</summary>
internal sealed record MonthFacts(
    PositionTerms? Terms,
    int EmployedDays,
    int DaysInMonth,
    List<AttendanceDayDto> Days,
    List<OvertimeDayDto> Overtime,
    int TargetMinutes);
