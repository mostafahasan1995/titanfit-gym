namespace Gym.Infrastructure.Services;

/// <summary>
/// Staff attendance (H1): the kiosk scan (QR card, ID card or fingerprint; a punch toggles in / out, a second scan within
/// 2 minutes is the same punch), today at the kiosk, the punches, days and months, the manager's corrections (audited),
/// overtime (requests beforehand, approvals afterwards) and absences. The punch and today run on the server and, offline,
/// on the Reception PCs (the same service, at the time of the scan); the rest is the server's.
/// </summary>
public sealed class AttendanceService(GymDbContext db, GymClock clock)
{
    public const int MaxRangeDays = 93;

    /// <summary>A scan at the kiosk at the clock's time. Nothing is recorded for an unknown card or an inactive staff member.</summary>
    public async Task<PunchResultDto> PunchAsync(PunchRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var station = Guard.Required(request.Station, "Station", AttendancePunch.StationMaxLength);
        PunchMethod method;
        int? staffId;
        if (request.FingerprintId is { } fingerprintId)
        {
            method = PunchMethod.Fingerprint;
            staffId = await db.Fingerprints.AsNoTracking().Where(f => f.Id == fingerprintId && f.StaffId != null).Select(f => f.StaffId).FirstOrDefaultAsync(ct);
        }
        else if (!string.IsNullOrWhiteSpace(request.NationalNo))
        {
            method = PunchMethod.IdCard;
            string? nationalNo;
            try
            {
                nationalNo = HrService.NormalizeNationalNo(request.NationalNo);
            }
            catch (DomainException)
            {
                nationalNo = null;
            }

            staffId = nationalNo is null ? null : await db.StaffCards.AsNoTracking().Where(c => c.NationalNo == nationalNo).Select(c => (int?)c.Id).FirstOrDefaultAsync(ct);
        }
        else if (!string.IsNullOrWhiteSpace(request.Code))
        {
            method = PunchMethod.QrCard;
            var code = StaffCardCode.Normalize(request.Code);
            staffId = await db.StaffCards.AsNoTracking().Where(c => c.CardCode == code).Select(c => (int?)c.Id).FirstOrDefaultAsync(ct);
        }
        else
        {
            throw new DomainException("validation", "Scan a staff card, an ID card or a finger.");
        }

        if (staffId is not { } id || await db.Staff.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct) is not { } staff)
        {
            return new PunchResultDto(PunchOutcome.UnknownCard, null, null, null, null, null, null, null);
        }

        var at = clock.UtcNow;
        var day = clock.ToLocalDate(at);
        var position = staff.PositionId is { } positionId ? await db.Positions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == positionId, ct) : null;
        if (staff.IsDeleted)
        {
            // H2: a deleted staff member's scans are not recorded.
            return new PunchResultDto(PunchOutcome.StaffDeleted, null, staff.Id, staff.FullName, position?.NameEn, position?.NameAr, null, null);
        }

        if (!staff.IsActive)
        {
            var calendarOff = await HrCalendar.LoadAsync(db, clock, day, day, ct, withPunches: false);
            var plan = calendarOff.PlanOn(staff, day).Shift;
            return new PunchResultDto(PunchOutcome.StaffInactive, null, staff.Id, staff.FullName, position?.NameEn, position?.NameAr, plan?.Start, plan?.End);
        }

        // One scan of a staff member at a time (two kiosks, a double read): the 2-minute check and the insert are one step.
        // The server also takes writes one at a time (WriteGate); the row lock keeps it right without that too.
        var window = HrDefaults.SamePunchWindow;
        AttendancePunch? same;
        long? punchId;
        await using (var transaction = await Transactions.BeginAsync(db, ct))
        {
            if (Locks.IsPostgres(db))
            {
                await db.Database.ExecuteSqlAsync($"SELECT id FROM staff WHERE id = {id} FOR UPDATE", ct);
            }

            var near = await db.AttendancePunches.AsNoTracking()
                .Where(p => p.StaffId == id && !p.IsVoided && p.At >= at - window && p.At <= at + window)
                .ToListAsync(ct);
            same = AttendanceRules.SamePunch(near, p => p.At, at);
            punchId = same?.Id;
            if (same is null)
            {
                var punch = new AttendancePunch { StaffId = id, At = at, Method = method, Station = station };
                db.AttendancePunches.Add(punch);
                await db.SaveChangesAsync(ct);
                punchId = punch.Id;
            }

            await transaction.CommitAsync(ct);
        }

        var punchDay = clock.ToLocalDate(same?.At ?? at);
        var calendar = await HrCalendar.LoadAsync(db, clock, punchDay, punchDay, ct);
        var figures = calendar.Day(id, punchDay);
        return new PunchResultDto(
            same is null ? PunchOutcome.Recorded : PunchOutcome.SamePunch, figures.Punches.FirstOrDefault(p => p.Id == punchId), staff.Id, staff.FullName,
            position?.NameEn, position?.NameAr, figures.ShiftStart, figures.ShiftEnd, figures.LateMinutes, figures.EarlyLeaveMinutes, figures.OvertimeMinutes,
            figures.WorkedMinutes);
    }

    /// <summary>
    /// Who is in now (an odd number of punches today) and every punch of today, newest first (no cap: the kiosk lists
    /// everyone who is in, also the ones who came in first thing in the morning; a day has a few dozen punches).
    /// </summary>
    public async Task<AttendanceTodayDto> TodayAsync(CancellationToken ct = default)
    {
        var today = clock.Today;
        var calendar = await HrCalendar.LoadAsync(db, clock, today, today, ct);
        var punches = calendar.AllPunches().ToList();
        var present = punches.GroupBy(p => p.StaffId).Count(g => g.Count() % 2 == 1);
        return new AttendanceTodayDto(today, present, punches.OrderByDescending(p => p.At).ThenByDescending(p => p.Id).ToList());
    }

    public async Task<IReadOnlyList<PunchDto>> PunchesAsync(DateOnly from, DateOnly to, int? staffId, CancellationToken ct = default)
    {
        HrService.CheckRange(from, to, MaxRangeDays);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to, ct);
        return calendar.AllPunches()
            .Where(p => staffId is null || p.StaffId == staffId)
            .OrderByDescending(p => p.At).ThenByDescending(p => p.Id)
            .ToList();
    }

    /// <summary>Each staff member's days (employed ones); <paramref name="issuesOnly"/>: missing outs and absences.</summary>
    public async Task<IReadOnlyList<AttendanceDayDto>> DaysAsync(DateOnly from, DateOnly to, int? staffId, bool issuesOnly, CancellationToken ct = default)
    {
        HrService.CheckRange(from, to, MaxRangeDays);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to, ct);
        var people = staffId is { } id ? new List<StaffMember> { calendar.Staff(id) } : calendar.PeopleOf(from, to).ToList();
        var days = new List<AttendanceDayDto>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            days.AddRange(people.Select(p => calendar.Day(p.Id, day)).Where(d => d.Status != AttendanceDayStatus.NotEmployed));
        }

        return days
            .Where(d => !issuesOnly || d.Status is AttendanceDayStatus.MissingOut or AttendanceDayStatus.Absent)
            .OrderBy(d => d.Date).ThenBy(d => d.StaffName, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Every employee's month: hours against the target, late and early minutes, overtime, absences, leave.</summary>
    public async Task<AttendanceMonthDto> MonthAsync(int year, int month, CancellationToken ct = default)
    {
        var (from, to) = PayrollRules.Month(year, month);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to, ct);
        var positions = await db.Positions.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var rows = calendar.PeopleOf(from, to).Select(person =>
        {
            var facts = calendar.MonthOf(person, from, to);
            var position = person.PositionId is { } id ? positions.GetValueOrDefault(id) : null;
            return new AttendanceMonthRowDto(
                person.Id, person.FullName, position?.NameEn, position?.NameAr, facts.TargetMinutes, facts.Days.Sum(d => d.WorkedMinutes),
                facts.Days.Sum(d => d.LateMinutes), facts.Days.Sum(d => d.EarlyLeaveMinutes), facts.Days.Sum(d => d.OvertimeMinutes),
                facts.Overtime.Sum(o => o.PaidMinutes),
                facts.Days.Count(d => d.Status is AttendanceDayStatus.Present or AttendanceDayStatus.MissingOut),
                facts.Days.Count(d => d.Status == AttendanceDayStatus.Absent),
                facts.Days.Count(d => d.Status == AttendanceDayStatus.Absent && d.AbsenceJustified != true),
                facts.Days.Count(d => d.Status == AttendanceDayStatus.Leave && d.ScheduledMinutes > 0),
                facts.Days.Count(d => d.MissingOut));
        }).ToList();
        return new AttendanceMonthDto(year, month, from, to, rows);
    }

    // Corrections (audited)

    public async Task<PunchDto> AddManualAsync(ManualPunchRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var note = Guard.Required(request.Note, "Note", AttendancePunch.NoteMaxLength);
        if (!await db.Staff.AnyAsync(s => s.Id == request.StaffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {request.StaffId} does not exist.");
        }

        var at = DateTime.SpecifyKind(request.At, DateTimeKind.Utc);
        var punch = new AttendancePunch
        {
            StaffId = request.StaffId, At = at, Method = PunchMethod.Manual, Station = "Admin", IsManual = true, Note = note, EnteredById = byId,
        };
        db.AttendancePunches.Add(punch);
        await db.SaveChangesAsync(ct);
        db.PunchCorrections.Add(new PunchCorrection
        {
            PunchId = punch.Id, StaffId = punch.StaffId, Action = PunchCorrectionAction.Added, NewAt = at, Note = note, ById = byId, At = clock.UtcNow,
        });
        await db.SaveChangesAsync(ct);
        return await PunchDtoAsync(punch, ct);
    }

    public async Task<PunchDto> MoveAsync(long id, MovePunchRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var note = Guard.Required(request.Note, "Note", AttendancePunch.NoteMaxLength);
        var punch = await FindPunchAsync(id, ct);
        var old = punch.At;
        punch.At = DateTime.SpecifyKind(request.At, DateTimeKind.Utc);
        punch.Note = note;
        punch.EnteredById = byId;
        db.PunchCorrections.Add(new PunchCorrection
        {
            PunchId = punch.Id, StaffId = punch.StaffId, Action = PunchCorrectionAction.Moved, OldAt = old, NewAt = punch.At, Note = note, ById = byId, At = clock.UtcNow,
        });
        await db.SaveChangesAsync(ct);
        return await PunchDtoAsync(punch, ct);
    }

    public async Task VoidAsync(long id, VoidPunchRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var note = Guard.Required(request.Note, "Note", AttendancePunch.NoteMaxLength);
        var punch = await FindPunchAsync(id, ct);
        punch.IsVoided = true;
        db.PunchCorrections.Add(new PunchCorrection
        {
            PunchId = punch.Id, StaffId = punch.StaffId, Action = PunchCorrectionAction.Removed, OldAt = punch.At, Note = note, ById = byId, At = clock.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PunchCorrectionDto>> CorrectionsAsync(DateOnly? from, DateOnly? to, int? staffId, CancellationToken ct = default)
    {
        var query = db.PunchCorrections.AsNoTracking();
        if (from is { } f)
        {
            var start = clock.StartOfDayUtc(f);
            query = query.Where(c => c.At >= start);
        }

        if (to is { } t)
        {
            var end = clock.StartOfDayUtc(t.AddDays(1));
            query = query.Where(c => c.At < end);
        }

        if (staffId is { } id)
        {
            query = query.Where(c => c.StaffId == id);
        }

        var rows = await query.OrderByDescending(c => c.At).ThenByDescending(c => c.Id).Take(1000).ToListAsync(ct);
        var names = await db.Staff.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
        return rows.Select(c => new PunchCorrectionDto(
            c.Id, c.PunchId, c.StaffId, names.GetValueOrDefault(c.StaffId, ""), c.Action, c.OldAt, c.NewAt, c.Note, names.GetValueOrDefault(c.ById, ""), c.At)).ToList();
    }

    // Overtime

    /// <summary>The days with overtime recorded, requested or approved, newest first.</summary>
    public async Task<IReadOnlyList<OvertimeDayDto>> OvertimeAsync(DateOnly from, DateOnly to, int? staffId, CancellationToken ct = default)
    {
        HrService.CheckRange(from, to, MaxRangeDays);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to, ct);
        var people = staffId is { } id ? new List<StaffMember> { calendar.Staff(id) } : calendar.PeopleOf(from, to).ToList();
        var days = new List<OvertimeDayDto>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            days.AddRange(people.Select(p => calendar.Overtime(p.Id, day)).OfType<OvertimeDayDto>());
        }

        return days.OrderByDescending(o => o.Date).ThenBy(o => o.StaffName, StringComparer.Ordinal).ToList();
    }

    public async Task<OvertimeRequestDto> RequestOvertimeAsync(CreateOvertimeRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await db.Staff.AnyAsync(s => s.Id == request.StaffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {request.StaffId} does not exist.");
        }

        if (request.To <= request.From)
        {
            throw new DomainException("invalid_time", "The overtime must end after it starts.");
        }

        var row = new OvertimeRequest
        {
            StaffId = request.StaffId, Date = request.Date, From = request.From, To = request.To,
            Note = Guard.Optional(request.Note, "Note", OvertimeRequest.NoteMaxLength), RequestedById = byId, RequestedAt = clock.UtcNow,
        };
        db.OvertimeRequests.Add(row);
        await db.SaveChangesAsync(ct);
        var calendar = await HrCalendar.LoadAsync(db, clock, row.Date, row.Date, ct, withPunches: false);
        return calendar.RequestToDto(row);
    }

    public async Task DeleteOvertimeRequestAsync(int id, CancellationToken ct = default)
    {
        var row = await db.OvertimeRequests.FindAsync([id], ct) ?? throw new NotFoundException("overtime_request_not_found", "No such overtime request.");
        db.OvertimeRequests.Remove(row);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Approves a day's overtime afterwards: the minutes given, or all the minutes recorded that day.</summary>
    public async Task<OvertimeDayDto> ApproveOvertimeAsync(int staffId, DateOnly date, ApproveOvertimeRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Minutes is < 0)
        {
            throw new DomainException("invalid_minutes", "The minutes cannot be negative.");
        }

        var calendar = await HrCalendar.LoadAsync(db, clock, date, date, ct);
        var recorded = calendar.Day(staffId, date).OvertimeMinutes;
        var approval = await db.OvertimeApprovals.FirstOrDefaultAsync(a => a.StaffId == staffId && a.Date == date, ct);
        if (approval is null)
        {
            approval = new OvertimeApproval { StaffId = staffId, Date = date };
            db.OvertimeApprovals.Add(approval);
        }

        approval.Minutes = request.Minutes ?? recorded;
        approval.RecordedMinutes = recorded;
        approval.Note = Guard.Optional(request.Note, "Note", OvertimeRequest.NoteMaxLength);
        approval.ApprovedById = byId;
        approval.ApprovedAt = clock.UtcNow;
        await db.SaveChangesOrConflictAsync(ct);
        calendar = await HrCalendar.LoadAsync(db, clock, date, date, ct);
        return calendar.Overtime(staffId, date)!;
    }

    public async Task RemoveApprovalAsync(int staffId, DateOnly date, CancellationToken ct = default)
    {
        var approval = await db.OvertimeApprovals.FirstOrDefaultAsync(a => a.StaffId == staffId && a.Date == date, ct);
        if (approval is not null)
        {
            db.OvertimeApprovals.Remove(approval);
            await db.SaveChangesAsync(ct);
        }
    }

    // Absences

    /// <summary>The absences (planned working days in the past with no punch and no leave), newest first.</summary>
    public async Task<IReadOnlyList<AbsenceDto>> AbsencesAsync(DateOnly from, DateOnly to, int? staffId, CancellationToken ct = default)
    {
        HrService.CheckRange(from, to, MaxRangeDays);
        var calendar = await HrCalendar.LoadAsync(db, clock, from, to, ct);
        var money = await MoneyAsync(ct);
        var people = staffId is { } id ? new List<StaffMember> { calendar.Staff(id) } : calendar.PeopleOf(from, to).ToList();
        var absences = new List<AbsenceDto>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            absences.AddRange(people.Select(p => calendar.Day(p.Id, day)).Where(d => d.Status == AttendanceDayStatus.Absent).Select(d => calendar.Absence(d, money)));
        }

        return absences.OrderByDescending(a => a.Date).ThenBy(a => a.StaffName, StringComparer.Ordinal).ToList();
    }

    /// <summary>The manager's decision: justified (no deduction) or not (one day deducted).</summary>
    public async Task<AbsenceDto> JustifyAsync(int staffId, DateOnly date, JustifyAbsenceRequest request, int byId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var calendar = await HrCalendar.LoadAsync(db, clock, date, date, ct);
        if (calendar.Day(staffId, date).Status != AttendanceDayStatus.Absent)
        {
            throw new DomainException("not_absent", "The staff member was not absent that day.");
        }

        var review = await db.AbsenceReviews.FirstOrDefaultAsync(r => r.StaffId == staffId && r.Date == date, ct);
        if (review is null)
        {
            review = new AbsenceReview { StaffId = staffId, Date = date };
            db.AbsenceReviews.Add(review);
        }

        review.Justified = request.Justified;
        review.Justification = Guard.Optional(request.Justification, "Justification", AbsenceReview.JustificationMaxLength);
        review.ReviewedById = byId;
        review.ReviewedAt = clock.UtcNow;
        await db.SaveChangesOrConflictAsync(ct);
        calendar = await HrCalendar.LoadAsync(db, clock, date, date, ct);
        return calendar.Absence(calendar.Day(staffId, date), await MoneyAsync(ct));
    }

    private async Task<MoneyConverter> MoneyAsync(CancellationToken ct) =>
        await new CurrencyService(db, clock).ConverterAsync(await new SettingsService(db, clock).GetInputCurrencyAsync(ct), ct);

    private async Task<AttendancePunch> FindPunchAsync(long id, CancellationToken ct) =>
        await db.AttendancePunches.FirstOrDefaultAsync(p => p.Id == id && !p.IsVoided, ct)
        ?? throw new NotFoundException("punch_not_found", "No such punch.");

    private async Task<PunchDto> PunchDtoAsync(AttendancePunch punch, CancellationToken ct)
    {
        var day = clock.ToLocalDate(punch.At);
        var calendar = await HrCalendar.LoadAsync(db, clock, day, day, ct);
        return calendar.Day(punch.StaffId, day).Punches.First(p => p.Id == punch.Id);
    }
}
