using System.Net;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// HR and staff attendance in the sample (H1): 11 positions with pay terms (one salary not set, a raise this month, a
/// change next month), the 5 work shifts, 17 staff with their schedule, attendance QR cards, national numbers and a few
/// fingerprints, three months of punches (late arrivals, early leave, overtime requested / approved / waiting, missing
/// outs, manual corrections), leave of every type, absences (justified, unjustified, not reviewed) and the reception
/// permissions. The rules are the server's (docs/PLAN.md "HR, attendance and finance (H1)"), computed here from the rows.
/// </summary>
public sealed partial class SampleGymApi
{
    private readonly List<PositionRow> positions = [];
    private readonly List<PositionTermsDto> positionTerms = [];
    private readonly List<WorkShiftDto> workShifts = [];
    private readonly Dictionary<int, EmployeeRow> employees = [];
    private readonly Dictionary<(int StaffId, DateOnly Date), ScheduleOverride> scheduleOverrides = [];
    private readonly List<PunchRow> punches = [];
    private readonly List<PunchCorrectionDto> punchCorrections = [];
    private readonly List<OvertimeRequestDto> overtimeRequests = [];
    private readonly Dictionary<(int StaffId, DateOnly Date), OvertimeApproval> overtimeApprovals = [];
    private readonly List<LeaveDto> leaves = [];
    private readonly Dictionary<int, byte[]> leaveAttachments = [];
    private readonly Dictionary<(int StaffId, DateOnly Date), AbsenceReview> absenceReviews = [];
    private readonly List<PermissionDto> permissions = [];
    private readonly List<FingerprintRow> fingerprints = [];
    private HrSettingsDto hrSettings = new(HrDefaults.GymOpensAt, HrDefaults.GymClosesAt);
    private Dictionary<(int StaffId, DateOnly Day), List<PunchRow>>? punchIndex;

    // Gym hours, positions, work shifts

    public Task<HrSettingsDto> GetHrSettingsAsync(CancellationToken ct = default) => Task.FromResult(hrSettings);

    public Task<HrSettingsDto> UpdateHrSettingsAsync(HrSettingsDto settings, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.GymOpensAt >= settings.GymClosesAt)
        {
            throw Bad("invalid_gym_hours", "The gym must open before it closes.");
        }

        hrSettings = settings;
        return Task.FromResult(hrSettings);
    }

    public Task<IReadOnlyList<PositionDto>> GetPositionsAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ListOf(positions.Where(p => includeInactive || p.IsActive).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(ToPositionDto));

    public Task<PositionDto> CreatePositionAsync(SavePositionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckNames(request.NameEn, request.NameAr);
        var row = new PositionRow(
            positions.Count == 0 ? 1 : positions.Max(p => p.Id) + 1, null, request.NameEn.Trim(), request.NameAr.Trim(), request.StaffType,
            request.ShiftGroup, request.SortOrder, request.IsActive);
        positions.Add(row);
        return Task.FromResult(ToPositionDto(row));
    }

    public Task<PositionDto> UpdatePositionAsync(int id, SavePositionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckNames(request.NameEn, request.NameAr);
        var old = Position(id);
        var row = old with
        {
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            StaffType = request.StaffType,
            ShiftGroup = request.ShiftGroup,
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
        };
        positions[positions.IndexOf(old)] = row;

        // The position's staff type applies to all its staff.
        foreach (var e in employees.Values.Where(e => e.PositionId == id))
        {
            var person = Staff(e.StaffId);
            staff[staff.IndexOf(person)] = person with { Type = row.StaffType };
        }

        return Task.FromResult(ToPositionDto(row));
    }

    public Task<IReadOnlyList<PositionTermsDto>> GetPositionTermsAsync(int positionId, CancellationToken ct = default)
    {
        _ = Position(positionId);
        return ListOf(positionTerms.Where(t => t.PositionId == positionId).OrderByDescending(t => t.EffectiveMonth).ThenByDescending(t => t.Id));
    }

    public Task<PositionTermsDto> SetPositionTermsAsync(int positionId, SetPositionTermsRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = Position(positionId);
        if (request.MonthlySalary < 0 || request.MonthlyHours is < 1 or > 744 || request.OvertimeMultiplier is <= 0m or > 10m || request.AnnualLeaveDays is < 0 or > 366)
        {
            throw Bad("invalid_terms", "Check the salary, the monthly hours, the overtime multiplier and the leave days.");
        }

        var month = FirstOfMonth(request.EffectiveMonth);
        positionTerms.RemoveAll(t => t.PositionId == positionId && t.EffectiveMonth == month);
        var terms = new PositionTermsDto(
            NextId(), positionId, month, CurrencyRules.Round(request.MonthlySalary, settings.InputCurrency), settings.InputCurrency, request.MonthlyHours,
            request.OvertimeMultiplier, request.AnnualLeaveDays, Me.FullName, DateTime.UtcNow);
        positionTerms.Add(terms);
        return Task.FromResult(terms);
    }

    public Task<IReadOnlyList<WorkShiftDto>> GetWorkShiftsAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ListOf(workShifts.Where(s => includeInactive || s.IsActive).OrderBy(s => s.Group).ThenBy(s => s.SortOrder).ThenBy(s => s.Start).Select(WithStaffCount));

    public Task<WorkShiftDto> CreateWorkShiftAsync(SaveWorkShiftRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckShift(request);
        var shift = new WorkShiftDto(
            workShifts.Count == 0 ? 1 : workShifts.Max(s => s.Id) + 1, request.NameEn.Trim(), request.NameAr.Trim(), request.Group, request.Start, request.End,
            request.SortOrder, request.IsActive);
        workShifts.Add(shift);
        return Task.FromResult(WithStaffCount(shift));
    }

    public Task<WorkShiftDto> UpdateWorkShiftAsync(int id, SaveWorkShiftRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckShift(request);
        var old = WorkShift(id);
        var shift = old with
        {
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            Group = request.Group,
            Start = request.Start,
            End = request.End,
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
        };
        workShifts[workShifts.IndexOf(old)] = shift;
        return Task.FromResult(WithStaffCount(shift));
    }

    // Employees, cards, schedule

    public Task<IReadOnlyList<EmployeeDto>> GetEmployeesAsync(bool includeInactive = true, CancellationToken ct = default) =>
        ListOf(staff.Where(s => includeInactive || s.IsActive).OrderBy(s => s.Id).Select(s => ToEmployee(Employee(s.Id))));

    public Task<EmployeeDto> GetEmployeeAsync(int staffId, CancellationToken ct = default) => Task.FromResult(ToEmployee(Employee(staffId)));

    public Task<EmployeeDto> UpdateEmploymentAsync(int staffId, UpdateEmploymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var e = Employee(staffId);
        var nationalNo = string.IsNullOrWhiteSpace(request.NationalNo) ? null : request.NationalNo.Trim();
        if (nationalNo is not null && employees.Values.Any(x => x.StaffId != staffId && x.NationalNo == nationalNo))
        {
            throw new GymApiException(HttpStatusCode.Conflict, "duplicate_national_no", "Another staff member has this national number.");
        }

        if (request.ShiftId is { } shiftId)
        {
            _ = WorkShift(shiftId);
        }

        if (request.PositionId is { } positionId)
        {
            SetPosition(e, Position(positionId));
        }
        else
        {
            e.PositionId = null;
            var person = Staff(staffId);
            staff[staff.IndexOf(person)] = person with { PositionId = null };
        }

        e.ShiftId = request.ShiftId;
        e.DayOff = request.DayOff;
        e.NationalNo = nationalNo;
        e.HiredOn = request.HiredOn;
        e.EndedOn = request.EndedOn;
        return Task.FromResult(ToEmployee(e));
    }

    public Task<EmployeeDto> SetStaffPayAsync(int staffId, SaveStaffPayRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.MonthlyAllowance < 0 || request.OvertimeMultiplier is <= 0m or > 10m || request.ExtraLeaveDays is < 0 or > 366)
        {
            throw Bad("invalid_pay", "Check the allowance, the overtime multiplier and the extra leave days.");
        }

        var e = Employee(staffId);
        e.Allowance = CurrencyRules.Round(request.MonthlyAllowance, settings.InputCurrency);
        e.AllowanceCurrency = settings.InputCurrency;
        e.OvertimeMultiplier = request.OvertimeMultiplier;
        e.ExtraLeaveDays = request.ExtraLeaveDays;
        e.PayNote = request.Note;
        e.PayUpdatedBy = Me.FullName;
        e.PayUpdatedAt = DateTime.UtcNow;
        return Task.FromResult(ToEmployee(e));
    }

    public Task<AttendanceCardDto?> GetAttendanceCardAsync(int staffId, CancellationToken ct = default)
    {
        var e = Employee(staffId);
        return Task.FromResult(e.CardCode is { } code ? new AttendanceCardDto(staffId, StaffName(staffId), code) : null);
    }

    public Task<AttendanceCardDto> IssueAttendanceCardAsync(int staffId, CancellationToken ct = default)
    {
        var code = StaffCardCode.Generate();
        Employee(staffId).CardCode = code;
        return Task.FromResult(new AttendanceCardDto(staffId, StaffName(staffId), code));
    }

    public Task<IReadOnlyList<ScheduleDayDto>> GetScheduleAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default)
    {
        var people = staffId is { } id ? new List<EmployeeRow> { Employee(id) } : employees.Values.Where(e => Staff(e.StaffId).IsActive).ToList();
        return ListOf(Days(from, to)
            .SelectMany(day => people.Where(e => IsEmployed(e, day)).Select(e => ScheduleDay(e, day)))
            .OrderBy(d => d.Date).ThenBy(d => d.StaffName, StringComparer.Ordinal));
    }

    public Task<ScheduleDayDto> SetScheduleDayAsync(int staffId, DateOnly date, SetScheduleDayRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var e = Employee(staffId);
        if (!request.IsDayOff && request.ShiftId is { } shiftId)
        {
            _ = WorkShift(shiftId);
        }

        scheduleOverrides[(staffId, date)] = new ScheduleOverride(request.IsDayOff ? null : request.ShiftId, request.IsDayOff, request.Note);
        return Task.FromResult(ScheduleDay(e, date));
    }

    public Task ClearScheduleDayAsync(int staffId, DateOnly date, CancellationToken ct = default)
    {
        _ = Employee(staffId);
        scheduleOverrides.Remove((staffId, date));
        return Task.CompletedTask;
    }

    // Attendance

    public Task<PunchResultDto> PunchAsync(PunchRequest request, CancellationToken ct = default) => Task.FromResult(Punch(request, DateTime.UtcNow));

    /// <summary>A punch made at <paramref name="utc"/> (smoke screenshots: the kiosk card of an earlier scan).</summary>
    public Task<PunchResultDto> PunchAtAsync(PunchRequest request, DateTime utc) => Task.FromResult(Punch(request, DateTime.SpecifyKind(utc, DateTimeKind.Utc)));

    public Task<AttendanceTodayDto> GetAttendanceTodayAsync(CancellationToken ct = default)
    {
        var today = punches.Where(p => !p.Voided && LocalDay(p.At) == Today).ToList();
        var present = today.GroupBy(p => p.StaffId).Count(g => g.Count() % 2 == 1);
        return Task.FromResult(new AttendanceTodayDto(
            Today, present, today.OrderByDescending(p => p.At).ThenByDescending(p => p.Id).Select(ToPunch).ToList()));
    }

    public Task<IReadOnlyList<PunchDto>> GetPunchesAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default) =>
        ListOf(punches
            .Where(p => !p.Voided && (staffId is null || p.StaffId == staffId) && InRange(p.At, from, to))
            .OrderByDescending(p => p.At).ThenByDescending(p => p.Id)
            .Select(ToPunch));

    public Task<IReadOnlyList<AttendanceDayDto>> GetAttendanceDaysAsync(
        DateOnly from, DateOnly to, int? staffId = null, bool issuesOnly = false, CancellationToken ct = default)
    {
        var people = staffId is { } id ? new List<EmployeeRow> { Employee(id) } : employees.Values.Where(e => Staff(e.StaffId).IsActive).ToList();
        return ListOf(Days(from, to)
            .SelectMany(day => people.Select(e => DayOf(e, day)))
            .Where(d => d.Status != AttendanceDayStatus.NotEmployed)
            .Where(d => !issuesOnly || d.Status is AttendanceDayStatus.MissingOut or AttendanceDayStatus.Absent)
            .OrderBy(d => d.Date).ThenBy(d => d.StaffName, StringComparer.Ordinal));
    }

    public Task<AttendanceMonthDto> GetAttendanceMonthAsync(int year, int month, CancellationToken ct = default)
    {
        var (from, to) = MonthRange(year, month);
        var rows = new List<AttendanceMonthRowDto>();
        foreach (var e in PayrollPeople(from, to))
        {
            var facts = MonthOf(e, from, to);
            var position = PositionOrNull(e.PositionId);
            rows.Add(new AttendanceMonthRowDto(
                e.StaffId, StaffName(e.StaffId), position?.NameEn, position?.NameAr, facts.TargetMinutes, facts.Days.Sum(d => d.WorkedMinutes),
                facts.Days.Sum(d => d.LateMinutes), facts.Days.Sum(d => d.EarlyLeaveMinutes), facts.Days.Sum(d => d.OvertimeMinutes),
                facts.Overtime.Sum(o => o.PaidMinutes), facts.Days.Count(d => d.Status is AttendanceDayStatus.Present or AttendanceDayStatus.MissingOut),
                facts.Days.Count(d => d.Status == AttendanceDayStatus.Absent), facts.Days.Count(d => d.Status == AttendanceDayStatus.Absent && d.AbsenceJustified != true),
                facts.Days.Count(d => d.Status == AttendanceDayStatus.Leave && d.ScheduledMinutes > 0), facts.Days.Count(d => d.MissingOut)));
        }

        return Task.FromResult(new AttendanceMonthDto(year, month, from, to, rows.OrderBy(r => r.StaffName, StringComparer.Ordinal).ToList()));
    }

    public Task<PunchDto> AddManualPunchAsync(ManualPunchRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = Employee(request.StaffId);
        RequireNote(request.Note);
        var note = request.Note.Trim();
        var row = new PunchRow
        {
            Id = NextId(),
            StaffId = request.StaffId,
            At = DateTime.SpecifyKind(request.At, DateTimeKind.Utc),
            Method = PunchMethod.Manual,
            Station = "Admin",
            IsManual = true,
            Note = note,
            EnteredBy = Me.FullName,
        };
        AddPunch(row);
        punchCorrections.Add(new PunchCorrectionDto(
            NextId(), row.Id, row.StaffId, StaffName(row.StaffId), PunchCorrectionAction.Added, null, row.At, note, Me.FullName, DateTime.UtcNow));
        return Task.FromResult(ToPunch(row));
    }

    public Task<PunchDto> MovePunchAsync(long id, MovePunchRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequireNote(request.Note);
        var row = PunchRowOf(id);
        var old = row.At;
        var note = request.Note.Trim();
        row.At = DateTime.SpecifyKind(request.At, DateTimeKind.Utc);
        row.Note = note;
        row.EnteredBy = Me.FullName;
        punchIndex = null;
        punchCorrections.Add(new PunchCorrectionDto(
            NextId(), row.Id, row.StaffId, StaffName(row.StaffId), PunchCorrectionAction.Moved, old, row.At, note, Me.FullName, DateTime.UtcNow));
        return Task.FromResult(ToPunch(row));
    }

    public Task VoidPunchAsync(long id, VoidPunchRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequireNote(request.Note);
        var row = PunchRowOf(id);
        row.Voided = true;
        punchIndex = null;
        punchCorrections.Add(new PunchCorrectionDto(
            NextId(), row.Id, row.StaffId, StaffName(row.StaffId), PunchCorrectionAction.Removed, row.At, null, request.Note.Trim(), Me.FullName, DateTime.UtcNow));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<PunchCorrectionDto>> GetPunchCorrectionsAsync(
        DateOnly? from = null, DateOnly? to = null, int? staffId = null, CancellationToken ct = default) =>
        ListOf(punchCorrections
            .Where(c => (staffId is null || c.StaffId == staffId) && InRange(c.NewAt ?? c.OldAt ?? c.At, from, to))
            .OrderByDescending(c => c.At).ThenByDescending(c => c.Id));

    public Task<PunchResultDto> KioskPunchAsync(PunchRequest request, CancellationToken ct = default) => PunchAsync(request, ct);

    public Task<AttendanceTodayDto> GetKioskTodayAsync(CancellationToken ct = default) => GetAttendanceTodayAsync(ct);

    public Task<IReadOnlyList<FingerprintTemplateDto>> GetKioskFingerprintsAsync(CancellationToken ct = default) =>
        GetFingerprintTemplatesAsync(FingerprintOwner.Staff, ct);

    // Overtime

    public Task<IReadOnlyList<OvertimeDayDto>> GetOvertimeAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default)
    {
        var people = staffId is { } id ? new List<EmployeeRow> { Employee(id) } : employees.Values.ToList();
        return ListOf(Days(from, to)
            .SelectMany(day => people.Select(e => OvertimeOf(e, day)))
            .OfType<OvertimeDayDto>()
            .OrderByDescending(o => o.Date).ThenBy(o => o.StaffName, StringComparer.Ordinal));
    }

    public Task<OvertimeRequestDto> CreateOvertimeRequestAsync(CreateOvertimeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        _ = Employee(request.StaffId);
        if (request.To <= request.From)
        {
            throw Bad("invalid_time", "The overtime must end after it starts.");
        }

        var created = new OvertimeRequestDto(
            NextId(), request.StaffId, StaffName(request.StaffId), request.Date, request.From, request.To, request.Note, Me.FullName, DateTime.UtcNow);
        overtimeRequests.Add(created);
        return Task.FromResult(created);
    }

    public Task DeleteOvertimeRequestAsync(int id, CancellationToken ct = default)
    {
        if (overtimeRequests.RemoveAll(r => r.Id == id) == 0)
        {
            throw NotFound("overtime_request_not_found", "No such overtime request.");
        }

        return Task.CompletedTask;
    }

    public Task<OvertimeDayDto> ApproveOvertimeAsync(int staffId, DateOnly date, ApproveOvertimeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var e = Employee(staffId);
        var recorded = DayOf(e, date).OvertimeMinutes;
        if (request.Minutes is < 0)
        {
            throw Bad("invalid_minutes", "The minutes cannot be negative.");
        }

        overtimeApprovals[(staffId, date)] = new OvertimeApproval(request.Minutes ?? recorded, request.Note, Me.FullName, DateTime.UtcNow);
        return Task.FromResult(OvertimeOf(e, date) ?? throw Bad("no_overtime", "No overtime was recorded that day."));
    }

    public Task RemoveOvertimeApprovalAsync(int staffId, DateOnly date, CancellationToken ct = default)
    {
        _ = Employee(staffId);
        overtimeApprovals.Remove((staffId, date));
        return Task.CompletedTask;
    }

    // Leave and absences

    public Task<IReadOnlyList<LeaveDto>> GetLeavesAsync(DateOnly? from = null, DateOnly? to = null, int? staffId = null, CancellationToken ct = default) =>
        ListOf(leaves
            .Where(l => (staffId is null || l.StaffId == staffId) && (from is null || l.To >= from) && (to is null || l.From <= to))
            .OrderByDescending(l => l.From).ThenByDescending(l => l.Id));

    public Task<LeaveDto> CreateLeaveAsync(SaveLeaveRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var leave = NewLeave(NextId(), request, Me.FullName, DateTime.UtcNow);
        leaves.Add(leave);
        return Task.FromResult(leave);
    }

    public Task<LeaveDto> UpdateLeaveAsync(int id, SaveLeaveRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var old = Leave(id);
        var leave = NewLeave(id, request, old.CreatedBy, old.CreatedAt);
        leaves[leaves.IndexOf(old)] = leave;
        return Task.FromResult(leave);
    }

    public Task DeleteLeaveAsync(int id, CancellationToken ct = default)
    {
        leaves.Remove(Leave(id));
        leaveAttachments.Remove(id);
        return Task.CompletedTask;
    }

    public Task UploadLeaveAttachmentAsync(int id, byte[] image, string contentType, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        var old = Leave(id);
        leaveAttachments[id] = image;
        leaves[leaves.IndexOf(old)] = old with { HasAttachment = true };
        return Task.CompletedTask;
    }

    public Task<byte[]?> GetLeaveAttachmentAsync(int id, CancellationToken ct = default)
    {
        var leave = Leave(id);
        if (!leave.HasAttachment)
        {
            return Task.FromResult<byte[]?>(null);
        }

        if (!leaveAttachments.TryGetValue(id, out var image))
        {
            image = PlaceholderPhoto.Create(id, 480);
            leaveAttachments[id] = image;
        }

        return Task.FromResult<byte[]?>(image);
    }

    public Task<IReadOnlyList<LeaveBalanceDto>> GetLeaveBalancesAsync(int year, int? staffId = null, CancellationToken ct = default)
    {
        var people = staffId is { } id ? new List<EmployeeRow> { Employee(id) } : employees.Values.Where(e => Staff(e.StaffId).IsActive).ToList();
        var yearFrom = new DateOnly(year, 1, 1);
        var yearTo = new DateOnly(year, 12, 31);
        var termsMonth = FirstOfMonth(Today) < FirstOfMonth(yearTo) ? FirstOfMonth(Today) : FirstOfMonth(yearTo);
        // H2: the balance counts every type "from the annual balance", the unpaid days every unpaid type (like the server).
        int Taken(EmployeeRow e, Func<LeaveDto, bool> which) => leaves
            .Where(l => l.StaffId == e.StaffId && which(l) && l.To >= yearFrom && l.From <= yearTo)
            .Sum(l => WorkingDays(e, l.From < yearFrom ? yearFrom : l.From, l.To > yearTo ? yearTo : l.To));
        IReadOnlyList<LeaveTypeDaysDto> ByType(EmployeeRow e) => leaveTypes
            .OrderBy(t => t.SortOrder)
            .Select(t => new LeaveTypeDaysDto(t.Id, t.NameEn, t.NameAr, t.Paid, t.FromAnnualBalance, Taken(e, l => l.LeaveTypeId == t.Id)))
            .Where(d => d.Days > 0)
            .ToList();
        return ListOf(people
            .Select(e => new LeaveBalanceDto(
                e.StaffId, StaffName(e.StaffId), year,
                e.PositionId is { } p ? TermsFor(p, termsMonth)?.AnnualLeaveDays ?? HrDefaults.AnnualLeaveDays : HrDefaults.AnnualLeaveDays,
                e.ExtraLeaveDays, Taken(e, l => l.FromAnnualBalance), Taken(e, l => l.LeaveTypeId is { } t ? leaveTypes.FirstOrDefault(x => x.Id == t)?.Code == LeaveTypeCodes.Sick : l.Type == LeaveType.Sick),
                Taken(e, l => !l.Paid), ByType(e)))
            .OrderBy(b => b.StaffName, StringComparer.Ordinal));
    }

    public Task<IReadOnlyList<AbsenceDto>> GetAbsencesAsync(DateOnly from, DateOnly to, int? staffId = null, CancellationToken ct = default)
    {
        var people = staffId is { } id ? new List<EmployeeRow> { Employee(id) } : employees.Values.ToList();
        return ListOf(Days(from, to)
            .SelectMany(day => people.Select(e => DayOf(e, day)).Where(d => d.Status == AttendanceDayStatus.Absent).Select(d => ToAbsence(Employee(d.StaffId), d)))
            .OrderByDescending(a => a.Date).ThenBy(a => a.StaffName, StringComparer.Ordinal));
    }

    public Task<AbsenceDto> SetAbsenceJustificationAsync(int staffId, DateOnly date, JustifyAbsenceRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var e = Employee(staffId);
        var day = DayOf(e, date);
        if (day.Status != AttendanceDayStatus.Absent)
        {
            throw Bad("not_absent", "The staff member was not absent that day.");
        }

        absenceReviews[(staffId, date)] = new AbsenceReview(request.Justified, request.Justification, Me.FullName, DateTime.UtcNow);
        return Task.FromResult(ToAbsence(e, DayOf(e, date)));
    }

    // Permissions

    public Task<IReadOnlyList<PermissionDto>> GetPermissionsAsync(CancellationToken ct = default) =>
        ListOf(PermissionNames.Reception.Select(name =>
            permissions.FirstOrDefault(p => p.Role == StaffRole.Reception && p.Name == name) ?? new PermissionDto(StaffRole.Reception, name, true)));

    public Task<IReadOnlyList<PermissionDto>> SetPermissionsAsync(SetPermissionsRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Permissions.FirstOrDefault(p => !PermissionNames.IsGrantable(request.Role, p.Name)) is { } wrong)
        {
            throw Bad("invalid_permission", $"'{wrong.Name}' cannot be set for {request.Role}.");
        }

        foreach (var setting in request.Permissions)
        {
            permissions.RemoveAll(p => p.Role == request.Role && p.Name == setting.Name);
            permissions.Add(new PermissionDto(request.Role, setting.Name, setting.Allowed, Me.FullName, DateTime.UtcNow));
        }

        return GetPermissionsAsync(ct);
    }

    // Fingerprints

    public Task<IReadOnlyList<FingerprintDto>> GetStaffFingerprintsAsync(int staffId, CancellationToken ct = default)
    {
        _ = Staff(staffId);
        return ListOf(fingerprints.Where(f => f.StaffId == staffId).OrderBy(f => f.Finger).Select(ToFingerprint));
    }

    public Task<FingerprintDto> EnrollStaffFingerprintAsync(int staffId, EnrollFingerprintRequest request, CancellationToken ct = default)
    {
        _ = Staff(staffId);
        return Task.FromResult(ToFingerprint(Enroll(FingerprintOwner.Staff, staffId, null, request)));
    }

    public Task<IReadOnlyList<FingerprintDto>> GetMemberFingerprintsAsync(Guid memberId, CancellationToken ct = default)
    {
        _ = Member(memberId);
        return ListOf(fingerprints.Where(f => f.MemberId == memberId).OrderBy(f => f.Finger).Select(ToFingerprint));
    }

    public Task<FingerprintDto> EnrollMemberFingerprintAsync(Guid memberId, EnrollFingerprintRequest request, CancellationToken ct = default)
    {
        _ = Member(memberId);
        var row = Enroll(FingerprintOwner.Member, null, memberId, request);
        Live.PublishMemberChanged(new MemberChangedEvent(memberId, MemberChangeKind.Updated));
        return Task.FromResult(ToFingerprint(row));
    }

    public Task DeleteFingerprintAsync(long id, CancellationToken ct = default)
    {
        if (fingerprints.RemoveAll(f => f.Id == id) == 0)
        {
            throw NotFound("fingerprint_not_found", "No such fingerprint.");
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<FingerprintTemplateDto>> GetFingerprintTemplatesAsync(FingerprintOwner owner, CancellationToken ct = default) =>
        ListOf(fingerprints
            .Where(f => f.Owner == owner && (f.StaffId is not { } s || Staff(s).IsActive))
            .Select(f => new FingerprintTemplateDto(f.Id, f.Owner, f.StaffId, f.MemberId, f.Finger, f.Format, f.Template)));

    // The rules (the server's, see docs/PLAN.md), computed from the rows.

    private StaffDto Me => current ?? staff.First(s => s.Role == StaffRole.Admin);

    private PunchResultDto Punch(PunchRequest request, DateTime at)
    {
        ArgumentNullException.ThrowIfNull(request);
        EmployeeRow? e;
        PunchMethod method;
        if (request.FingerprintId is { } fingerprintId)
        {
            method = PunchMethod.Fingerprint;
            e = fingerprints.FirstOrDefault(f => f.Id == fingerprintId)?.StaffId is { } owner ? employees.GetValueOrDefault(owner) : null;
        }
        else if (!string.IsNullOrWhiteSpace(request.NationalNo))
        {
            method = PunchMethod.IdCard;
            var nationalNo = request.NationalNo.Trim();
            e = employees.Values.FirstOrDefault(x => x.NationalNo == nationalNo);
        }
        else
        {
            method = PunchMethod.QrCard;
            var code = StaffCardCode.Normalize(request.Code);
            e = code.Length == 0 ? null : employees.Values.FirstOrDefault(x => x.CardCode == code);
        }

        if (e is null)
        {
            return new PunchResultDto(PunchOutcome.UnknownCard, null, null, null, null, null, null, null);
        }

        var person = Staff(e.StaffId);
        var position = PositionOrNull(e.PositionId);
        var day = LocalDay(at);
        if (!person.IsActive)
        {
            var plan = PlanOn(e, day);
            return new PunchResultDto(PunchOutcome.StaffInactive, null, person.Id, person.FullName, position?.NameEn, position?.NameAr, plan.Shift?.Start, plan.Shift?.End);
        }

        var same = punches
            .Where(p => !p.Voided && p.StaffId == e.StaffId && (p.At - at).Duration() <= HrDefaults.SamePunchWindow)
            .MinBy(p => (p.At - at).Duration());
        var row = same ?? new PunchRow { Id = NextId(), StaffId = e.StaffId, At = at, Method = method, Station = request.Station };
        if (same is null)
        {
            AddPunch(row);
        }

        var punch = ToPunch(row);
        if (same is null)
        {
            Live.PublishStaffPunched(punch);
        }

        var today = DayOf(e, day);
        return new PunchResultDto(
            same is null ? PunchOutcome.Recorded : PunchOutcome.SamePunch, punch, person.Id, person.FullName, position?.NameEn, position?.NameAr,
            today.ShiftStart, today.ShiftEnd, today.LateMinutes, today.EarlyLeaveMinutes, today.OvertimeMinutes, today.WorkedMinutes);
    }

    /// <summary>The planned shift of a day: the manager's change for that day, else the weekly shift and day off.</summary>
    private (WorkShiftDto? Shift, bool DayOff, bool IsOverride, string? Note) PlanOn(EmployeeRow e, DateOnly day)
    {
        if (scheduleOverrides.TryGetValue((e.StaffId, day), out var change))
        {
            return (change.DayOff ? null : WorkShiftOrNull(change.ShiftId), change.DayOff, true, change.Note);
        }

        var off = e.DayOff == day.DayOfWeek;
        return (off ? null : WorkShiftOrNull(e.ShiftId), off, false, null);
    }

    private ScheduleDayDto ScheduleDay(EmployeeRow e, DateOnly day)
    {
        var plan = PlanOn(e, day);
        return new ScheduleDayDto(
            e.StaffId, StaffName(e.StaffId), day, plan.Shift?.Id, plan.Shift?.NameEn, plan.Shift?.NameAr, plan.Shift?.Start, plan.Shift?.End,
            plan.DayOff, plan.IsOverride, plan.Note, LeaveOn(e.StaffId, day)?.Type);
    }

    /// <summary>A staff member's day: punches in pairs (in, out), minutes worked, late, early leave, overtime, status.</summary>
    private AttendanceDayDto DayOf(EmployeeRow e, DateOnly day)
    {
        var plan = PlanOn(e, day);
        var rows = PunchRowsOn(e.StaffId, day);
        var shift = plan.Shift;
        DateTime? start = shift is null ? null : AtTime(day, shift.Start);
        DateTime? end = shift is null ? null : AtTime(day, shift.End);
        int worked = 0, overtime = 0;
        for (var i = 0; i + 1 < rows.Count; i += 2)
        {
            var minutes = Minutes(rows[i].At, rows[i + 1].At);
            worked += minutes;
            overtime += minutes - (start is { } s && end is { } en ? Overlap(rows[i].At, rows[i + 1].At, s, en) : 0);
        }

        var missingOut = rows.Count % 2 == 1 && day < Today;
        var late = start is { } st && rows.Count > 0 && rows[0].At > st ? Minutes(st, rows[0].At) : 0;
        var early = end is { } finish && rows.Count >= 2 && rows.Count % 2 == 0 && rows[^1].At < finish ? Minutes(rows[^1].At, finish) : 0;
        var leave = LeaveOn(e.StaffId, day);
        var status =
            !IsEmployed(e, day) ? AttendanceDayStatus.NotEmployed
            : rows.Count > 0 ? (missingOut ? AttendanceDayStatus.MissingOut : AttendanceDayStatus.Present)
            : leave is not null ? AttendanceDayStatus.Leave
            : plan.DayOff ? AttendanceDayStatus.DayOff
            : shift is null ? AttendanceDayStatus.NotScheduled
            : day >= Today ? AttendanceDayStatus.Upcoming
            : AttendanceDayStatus.Absent;
        bool? justified = status == AttendanceDayStatus.Absent ? absenceReviews.GetValueOrDefault((e.StaffId, day))?.Justified == true : null;
        return new AttendanceDayDto(
            e.StaffId, StaffName(e.StaffId), day, status, shift?.Id, shift?.Start, shift?.End, shift?.Minutes ?? 0,
            rows.Count > 0 ? (DateTime?)rows[0].At : null,
            rows.Count >= 2 ? (DateTime?)rows[(rows.Count / 2 * 2) - 1].At : null,
            worked, late, early, overtime, missingOut, leave?.Type, justified,
            rows.Select(ToPunchAt).ToList(),
            leave?.LeaveTypeId,
            leave?.Paid);
    }

    /// <summary>The day's overtime: recorded minutes, the part inside the requests made beforehand, the approval afterwards.</summary>
    private OvertimeDayDto? OvertimeOf(EmployeeRow e, DateOnly day)
    {
        var requests = overtimeRequests.Where(r => r.StaffId == e.StaffId && r.Date == day).OrderBy(r => r.From).ToList();
        var attendance = DayOf(e, day);
        if (attendance.OvertimeMinutes == 0 && requests.Count == 0)
        {
            return null;
        }

        var rows = PunchRowsOn(e.StaffId, day);
        DateTime? start = attendance.ShiftStart is { } a ? AtTime(day, a) : null;
        DateTime? end = attendance.ShiftEnd is { } b ? AtTime(day, b) : null;
        var requested = 0;
        for (var i = 0; i + 1 < rows.Count; i += 2)
        {
            foreach (var request in requests)
            {
                var from = AtTime(day, request.From);
                var to = AtTime(day, request.To);
                var inWindow = Overlap(rows[i].At, rows[i + 1].At, from, to);
                var alsoInShift = start is { } s && end is { } en
                    ? Overlap(Max(rows[i].At, from), Min(rows[i + 1].At, to), s, en)
                    : 0;
                requested += inWindow - alsoInShift;
            }
        }

        var approval = overtimeApprovals.GetValueOrDefault((e.StaffId, day));
        return new OvertimeDayDto(
            e.StaffId, StaffName(e.StaffId), day, attendance.ShiftStart, attendance.ShiftEnd, attendance.OvertimeMinutes,
            Math.Min(attendance.OvertimeMinutes, requested), approval?.Minutes ?? 0, requests, approval?.By, approval?.At, approval?.Note);
    }

    private AbsenceDto ToAbsence(EmployeeRow e, AttendanceDayDto day)
    {
        var review = absenceReviews.GetValueOrDefault((e.StaffId, day.Date));
        var justified = review?.Justified == true;
        var currency = settings.InputCurrency;
        var deduction = justified ? 0m : CurrencyRules.Round(HourlyRate(e, day.Date, currency) * day.ScheduledMinutes / 60m, currency);
        return new AbsenceDto(
            e.StaffId, day.StaffName, day.Date, day.ShiftId, day.ScheduledMinutes, justified, review?.Text, deduction, currency, review?.By, review?.At);
    }

    /// <summary>The hourly rate of the employee's position in the month of <paramref name="day"/>, in <paramref name="currency"/>.</summary>
    private decimal HourlyRate(EmployeeRow e, DateOnly day, Currency currency)
    {
        var terms = e.PositionId is { } positionId ? TermsFor(positionId, FirstOfMonth(day)) : null;
        return terms is { MonthlyHours: > 0 } ? In(currency, terms.MonthlySalary, terms.Currency, terms.SetAt) / terms.MonthlyHours : 0m;
    }

    private PositionTermsDto? TermsFor(int positionId, DateOnly month) =>
        positionTerms.Where(t => t.PositionId == positionId && t.EffectiveMonth <= month).OrderByDescending(t => t.EffectiveMonth).ThenByDescending(t => t.Id).FirstOrDefault();

    private bool IsEmployed(EmployeeRow e, DateOnly day) => (e.HiredOn is not { } hired || day >= hired) && (e.EndedOn is not { } ended || day <= ended);

    private LeaveDto? LeaveOn(int staffId, DateOnly day) => leaves.FirstOrDefault(l => l.StaffId == staffId && l.From <= day && day <= l.To);

    /// <summary>The planned working days (not a day off, a shift set, employed) from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private int WorkingDays(EmployeeRow e, DateOnly from, DateOnly to) =>
        Days(from, to).Count(day =>
        {
            var plan = PlanOn(e, day);
            return IsEmployed(e, day) && !plan.DayOff && plan.Shift is not null;
        });

    private LeaveDto NewLeave(int id, SaveLeaveRequest request, string createdBy, DateTime createdAt)
    {
        var e = Employee(request.StaffId);
        if (request.To < request.From)
        {
            throw Bad("invalid_dates", "The leave must end on or after its first day.");
        }

        var type = LeaveTypeFor(request);
        return new LeaveDto(
            id, request.StaffId, StaffName(request.StaffId), type?.BuiltIn ?? type?.Kind ?? request.Type, request.From, request.To, WorkingDays(e, request.From, request.To),
            string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(), leaveAttachments.ContainsKey(id), createdBy, createdAt,
            type?.Id, type?.NameEn, type?.NameAr, type?.Paid ?? request.Type != LeaveType.Unpaid, type?.FromAnnualBalance ?? request.Type == LeaveType.Annual);
    }

    private List<PunchRow> PunchRowsOn(int staffId, DateOnly day)
    {
        punchIndex ??= punches.Where(p => !p.Voided)
            .GroupBy(p => (p.StaffId, LocalDay(p.At)))
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.At).ThenBy(p => p.Id).ToList());
        return punchIndex.TryGetValue((staffId, day), out var list) ? list : [];
    }

    private void AddPunch(PunchRow row)
    {
        punches.Add(row);
        punchIndex = null;
    }

    private PunchRow PunchRowOf(long id) => punches.FirstOrDefault(p => p.Id == id && !p.Voided) ?? throw NotFound("punch_not_found", "No such punch.");

    private PunchDto ToPunch(PunchRow p) => ToPunchAt(p, PunchRowsOn(p.StaffId, LocalDay(p.At)).IndexOf(p));

    /// <summary>A punch with its direction: the <paramref name="index"/>-th of its day (in, out, in, out).</summary>
    private PunchDto ToPunchAt(PunchRow p, int index) => new(
        p.Id, p.StaffId, StaffName(p.StaffId), p.At, index % 2 == 0 ? PunchDirection.In : PunchDirection.Out, p.Method, p.Station, p.IsManual, p.Note, p.EnteredBy);

    private EmployeeDto ToEmployee(EmployeeRow e)
    {
        var position = PositionOrNull(e.PositionId);
        var shift = WorkShiftOrNull(e.ShiftId);
        return new EmployeeDto(
            Staff(e.StaffId), position?.Id, position?.NameEn, position?.NameAr, shift?.Id, shift?.NameEn, shift?.NameAr, shift?.Start, shift?.End, e.DayOff,
            e.NationalNo, e.HiredOn, e.EndedOn, e.CardCode is not null, fingerprints.Count(f => f.StaffId == e.StaffId),
            new StaffPayDto(e.Allowance, e.AllowanceCurrency, e.OvertimeMultiplier, e.ExtraLeaveDays, e.PayNote, e.PayUpdatedBy, e.PayUpdatedAt));
    }

    private PositionDto ToPositionDto(PositionRow p)
    {
        var month = FirstOfMonth(Today);
        var upcoming = positionTerms.Where(t => t.PositionId == p.Id && t.EffectiveMonth > month).OrderBy(t => t.EffectiveMonth).FirstOrDefault();
        var count = employees.Values.Count(e => e.PositionId == p.Id && Staff(e.StaffId).IsActive);
        return new PositionDto(p.Id, p.Code, p.NameEn, p.NameAr, p.StaffType, p.ShiftGroup, p.SortOrder, p.IsActive, count, TermsFor(p.Id, month), upcoming);
    }

    private WorkShiftDto WithStaffCount(WorkShiftDto shift) =>
        shift with { StaffCount = employees.Values.Count(e => e.ShiftId == shift.Id && Staff(e.StaffId).IsActive) };

    private FingerprintDto ToFingerprint(FingerprintRow f) =>
        new(f.Id, f.Owner, f.StaffId, f.MemberId, f.Finger, f.Format, f.Device, f.EnrolledAt, f.EnrolledBy);

    private FingerprintRow Enroll(FingerprintOwner owner, int? staffId, Guid? memberId, EnrollFingerprintRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Template is not { Length: > 0 and <= 8192 } || string.IsNullOrWhiteSpace(request.Format))
        {
            throw Bad("invalid_template", "The fingerprint template is empty or too large.");
        }

        fingerprints.RemoveAll(f => f.StaffId == staffId && f.MemberId == memberId && f.Finger == request.Finger);
        var row = new FingerprintRow
        {
            Id = NextId(),
            Owner = owner,
            StaffId = staffId,
            MemberId = memberId,
            Finger = request.Finger,
            Format = request.Format,
            Template = request.Template,
            Device = request.Device,
            EnrolledAt = DateTime.UtcNow,
            EnrolledBy = Me.FullName,
        };
        fingerprints.Add(row);
        return row;
    }

    private void SetPosition(EmployeeRow e, PositionRow position)
    {
        e.PositionId = position.Id;
        var person = Staff(e.StaffId);
        staff[staff.IndexOf(person)] = person with { Type = position.StaffType, PositionId = position.Id };
    }

    /// <summary>A currency switch converts the pay terms and allowances like the prices; recorded amounts and paid payrolls stay.</summary>
    private void ConvertHrPrices(Currency to, Func<decimal, Currency, decimal> convert)
    {
        for (var i = 0; i < positionTerms.Count; i++)
        {
            if (positionTerms[i].Currency != to)
            {
                positionTerms[i] = positionTerms[i] with { MonthlySalary = convert(positionTerms[i].MonthlySalary, positionTerms[i].Currency), Currency = to };
            }
        }

        foreach (var e in employees.Values.Where(e => e.AllowanceCurrency != to))
        {
            e.Allowance = convert(e.Allowance, e.AllowanceCurrency);
            e.AllowanceCurrency = to;
        }
    }

    /// <summary>An amount recorded in <paramref name="currency"/> at <paramref name="at"/>, in <paramref name="target"/> (like the reports).</summary>
    private decimal In(Currency target, decimal amount, Currency currency, DateTime at) =>
        currency == target ? amount : Converter(target).Amount(currency, amount, null, at);

    private EmployeeRow Employee(int staffId)
    {
        _ = Staff(staffId);
        if (!employees.TryGetValue(staffId, out var e))
        {
            e = new EmployeeRow { StaffId = staffId };
            employees[staffId] = e;
        }

        return e;
    }

    private string StaffName(int staffId) => staff.FirstOrDefault(s => s.Id == staffId)?.FullName ?? "?";

    private PositionRow Position(int id) => positions.FirstOrDefault(p => p.Id == id) ?? throw NotFound("position_not_found", "No such position.");

    private PositionRow? PositionOrNull(int? id) => id is { } x ? positions.FirstOrDefault(p => p.Id == x) : null;

    private WorkShiftDto WorkShift(int id) => workShifts.FirstOrDefault(s => s.Id == id) ?? throw NotFound("work_shift_not_found", "No such shift.");

    private WorkShiftDto? WorkShiftOrNull(int? id) => id is { } x ? workShifts.FirstOrDefault(s => s.Id == x) : null;

    private LeaveDto Leave(int id) => leaves.FirstOrDefault(l => l.Id == id) ?? throw NotFound("leave_not_found", "No such leave.");

    private static void CheckNames(string nameEn, string nameAr)
    {
        if (string.IsNullOrWhiteSpace(nameEn) || string.IsNullOrWhiteSpace(nameAr))
        {
            throw Bad("validation", "Both names are required.");
        }
    }

    private static void CheckShift(SaveWorkShiftRequest request)
    {
        CheckNames(request.NameEn, request.NameAr);
        if (request.End <= request.Start)
        {
            throw Bad("invalid_time", "The shift must end after it starts (the same day).");
        }
    }

    private static void RequireNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            throw Bad("note_required", "Write a note for the correction.");
        }
    }

    private static DateOnly FirstOfMonth(DateOnly day) => new(day.Year, day.Month, 1);

    private static (DateOnly From, DateOnly To) MonthRange(int year, int month)
    {
        if (month is < 1 or > 12 || year is < 2000 or > 2200)
        {
            throw Bad("invalid_month", "No such month.");
        }

        var from = new DateOnly(year, month, 1);
        return (from, from.AddMonths(1).AddDays(-1));
    }

    private static DateTime AtTime(DateOnly day, TimeOnly time) => day.ToDateTime(time, DateTimeKind.Local).ToUniversalTime();

    private static int Minutes(DateTime from, DateTime to) => to > from ? (int)(to - from).TotalMinutes : 0;

    private static int Overlap(DateTime aFrom, DateTime aTo, DateTime bFrom, DateTime bTo) => Minutes(Max(aFrom, bFrom), Min(aTo, bTo));

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

    private sealed record PositionRow(int Id, string? Code, string NameEn, string NameAr, StaffType StaffType, ShiftGroup ShiftGroup, int SortOrder, bool IsActive);

    private sealed record ScheduleOverride(int? ShiftId, bool DayOff, string? Note);

    private sealed record OvertimeApproval(int Minutes, string? Note, string By, DateTime At);

    private sealed record AbsenceReview(bool Justified, string? Text, string By, DateTime At);

    private sealed class EmployeeRow
    {
        public int StaffId { get; init; }

        public int? PositionId { get; set; }

        public int? ShiftId { get; set; }

        public DayOfWeek? DayOff { get; set; }

        public string? NationalNo { get; set; }

        public DateOnly? HiredOn { get; set; }

        public DateOnly? EndedOn { get; set; }

        public string? CardCode { get; set; }

        public decimal Allowance { get; set; }

        public Currency AllowanceCurrency { get; set; } = Currency.Usd;

        public decimal? OvertimeMultiplier { get; set; }

        public int ExtraLeaveDays { get; set; }

        public string? PayNote { get; set; }

        public string? PayUpdatedBy { get; set; }

        public DateTime? PayUpdatedAt { get; set; }
    }

    private sealed class PunchRow
    {
        public long Id { get; init; }

        public int StaffId { get; init; }

        public DateTime At { get; set; }

        public PunchMethod Method { get; init; }

        public string Station { get; init; } = "";

        public bool IsManual { get; init; }

        public string? Note { get; set; }

        public string? EnteredBy { get; set; }

        public bool Voided { get; set; }
    }

    private sealed class FingerprintRow
    {
        public long Id { get; init; }

        public FingerprintOwner Owner { get; init; }

        public int? StaffId { get; init; }

        public Guid? MemberId { get; init; }

        public FingerPosition Finger { get; init; }

        public string Format { get; init; } = "";

        public byte[] Template { get; init; } = [];

        public string? Device { get; init; }

        public DateTime EnrolledAt { get; init; }

        public string EnrolledBy { get; init; } = "";
    }
}
