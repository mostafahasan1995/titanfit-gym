namespace Gym.Contracts;

// Staff attendance (H1): punches at the kiosk, the computed days and months, manual corrections, overtime, leave and
// absences. Times are UTC; days are the gym's local days; minutes are whole minutes.

/// <summary>
/// A scan at the staff attendance kiosk: give one of the staff card <see cref="Code"/> (<see cref="StaffCardCode"/>),
/// the <see cref="NationalNo"/> read from the ID card, or the <see cref="FingerprintId"/> the PC matched. A punch
/// toggles in / out; a second scan within <see cref="HrDefaults.SamePunchWindow"/> is the same punch.
/// </summary>
public sealed record PunchRequest(string Station, string? Code = null, string? NationalNo = null, long? FingerprintId = null);

/// <summary>
/// One punch. <see cref="Direction"/> is computed (the day's punches alternate in, out). A manual punch (or a moved one)
/// carries the manager's note.
/// </summary>
public sealed record PunchDto(
    long Id,
    int StaffId,
    string StaffName,
    DateTime At,
    PunchDirection Direction,
    PunchMethod Method,
    string Station,
    bool IsManual = false,
    string? Note = null,
    string? EnteredBy = null)
{
    /// <summary>The station database that made the punch (offline), so a station knows its own punches among the live events.</summary>
    public string? StationId { get; init; }
}

/// <summary>
/// The kiosk's answer: the punch (recorded, or the same punch again), who it is, his shift today and today's figures so
/// far. Nothing is recorded for <see cref="PunchOutcome.UnknownCard"/> and <see cref="PunchOutcome.StaffInactive"/>.
/// </summary>
public sealed record PunchResultDto(
    PunchOutcome Outcome,
    PunchDto? Punch,
    int? StaffId,
    string? StaffName,
    string? PositionNameEn,
    string? PositionNameAr,
    TimeOnly? ShiftStart,
    TimeOnly? ShiftEnd,
    int LateMinutes = 0,
    int EarlyLeaveMinutes = 0,
    int OvertimeMinutes = 0,
    int WorkedMinutesToday = 0);

/// <summary>Today at the kiosk: who is in now (punched in, not out) and all of today's punches, newest first.</summary>
public sealed record AttendanceTodayDto(DateOnly Date, int PresentCount, IReadOnlyList<PunchDto> Recent);

/// <summary>
/// A staff member's day: the planned shift, the punches, the minutes worked, late (first in after the shift start), early
/// leave (last out before the shift end), overtime (every minute worked outside the shift; all of them on a day off), a
/// missing "out", the leave, and for an absence whether it was justified. Computed and shown only: nothing is deducted
/// for late or early minutes.
/// </summary>
public sealed record AttendanceDayDto(
    int StaffId,
    string StaffName,
    DateOnly Date,
    AttendanceDayStatus Status,
    int? ShiftId,
    TimeOnly? ShiftStart,
    TimeOnly? ShiftEnd,
    int ScheduledMinutes,
    DateTime? FirstIn,
    DateTime? LastOut,
    int WorkedMinutes,
    int LateMinutes,
    int EarlyLeaveMinutes,
    int OvertimeMinutes,
    bool MissingOut,
    LeaveType? Leave,
    bool? AbsenceJustified,
    IReadOnlyList<PunchDto> Punches,
    int? LeaveTypeId = null,
    bool? LeavePaid = null);

/// <summary>
/// A staff member's month. <see cref="TargetMinutes"/>: the position's monthly hours, prorated for the days employed,
/// less the planned minutes of leave and absence days. Fewer minutes worked only give a notice (no deduction).
/// </summary>
public sealed record AttendanceMonthRowDto(
    int StaffId,
    string StaffName,
    string? PositionNameEn,
    string? PositionNameAr,
    int TargetMinutes,
    int WorkedMinutes,
    int LateMinutes,
    int EarlyLeaveMinutes,
    int OvertimeMinutes,
    int PaidOvertimeMinutes,
    int DaysWorked,
    int Absences,
    int UnjustifiedAbsences,
    int LeaveDays,
    int MissingOuts)
{
    public int ShortMinutes => Math.Max(0, TargetMinutes - WorkedMinutes);
}

/// <summary>Every employee's month (the 1st to the last day).</summary>
public sealed record AttendanceMonthDto(int Year, int Month, DateOnly From, DateOnly To, IReadOnlyList<AttendanceMonthRowDto> Rows);

/// <summary>A punch the manager adds (e.g. the missing "out"), with a note. Audited.</summary>
public sealed record ManualPunchRequest(int StaffId, DateTime At, string Note);

/// <summary>Moves a punch to another time, with a note. Audited.</summary>
public sealed record MovePunchRequest(DateTime At, string Note);

/// <summary>Removes a punch (a wrong scan), with a note. The row is kept for the audit.</summary>
public sealed record VoidPunchRequest(string Note);

/// <summary>One manual correction: what was done to which punch, the times before and after, the note, who and when.</summary>
public sealed record PunchCorrectionDto(
    long Id,
    long PunchId,
    int StaffId,
    string StaffName,
    PunchCorrectionAction Action,
    DateTime? OldAt,
    DateTime? NewAt,
    string Note,
    string By,
    DateTime At);

/// <summary>Overtime the manager asked for beforehand: that day between <see cref="From"/> and <see cref="To"/> (local).</summary>
public sealed record OvertimeRequestDto(
    int Id,
    int StaffId,
    string StaffName,
    DateOnly Date,
    TimeOnly From,
    TimeOnly To,
    string? Note,
    string RequestedBy,
    DateTime RequestedAt);

public sealed record CreateOvertimeRequest(int StaffId, DateOnly Date, TimeOnly From, TimeOnly To, string? Note = null);

/// <summary>Approves overtime afterwards: <see cref="Minutes"/> of it (null: all the minutes recorded that day).</summary>
public sealed record ApproveOvertimeRequest(int? Minutes = null, string? Note = null);

/// <summary>
/// A staff member's overtime on a day. Every minute outside the shift is recorded (<see cref="RecordedMinutes"/>); it is
/// paid when it falls inside a request made beforehand (<see cref="RequestedMinutes"/>) or the manager approved it
/// afterwards (<see cref="ApprovedMinutes"/>).
/// </summary>
public sealed record OvertimeDayDto(
    int StaffId,
    string StaffName,
    DateOnly Date,
    TimeOnly? ShiftStart,
    TimeOnly? ShiftEnd,
    int RecordedMinutes,
    int RequestedMinutes,
    int ApprovedMinutes,
    IReadOnlyList<OvertimeRequestDto> Requests,
    string? ApprovedBy = null,
    DateTime? ApprovedAt = null,
    string? ApprovalNote = null,
    int? RecordedWhenApproved = null)
{
    public int PaidMinutes => Math.Min(RecordedMinutes, RequestedMinutes + ApprovedMinutes);

    public int UnpaidMinutes => RecordedMinutes - PaidMinutes;

    /// <summary>
    /// Recorded minutes not covered by a request and not decided yet: never approved, or more minutes were recorded after
    /// the approval (<see cref="RecordedWhenApproved"/>: a late "out" arrived, a punch was corrected). A deliberate partial
    /// approval of what was recorded then stays decided.
    /// </summary>
    public bool AwaitsDecision => UnpaidMinutes > 0 && (ApprovedAt is null || RecordedMinutes > (RecordedWhenApproved ?? RecordedMinutes));
}

/// <summary>
/// A leave. <see cref="Days"/>: the planned working days it covers (days off do not count). Annual leave over the balance
/// is allowed (the balance goes below 0). A sick leave may carry a photo of the medical report. H2: its leave type
/// (<see cref="LeaveTypeId"/>, names, flags); <see cref="Type"/> is the built-in kind, or the nearest one for the manager's
/// own types (unpaid, else annual, else sick).
/// </summary>
public sealed record LeaveDto(
    int Id,
    int StaffId,
    string StaffName,
    LeaveType Type,
    DateOnly From,
    DateOnly To,
    int Days,
    string? Reason,
    bool HasAttachment,
    string CreatedBy,
    DateTime CreatedAt,
    int? LeaveTypeId = null,
    string? LeaveTypeNameEn = null,
    string? LeaveTypeNameAr = null,
    bool Paid = true,
    bool FromAnnualBalance = false);

/// <summary>
/// A leave from <see cref="From"/> to <see cref="To"/> (both included); the reason is optional. <see cref="LeaveTypeId"/>
/// (H2) chooses a leave type of the list (it wins over <see cref="Type"/>); without it, the built-in type of <see cref="Type"/>.
/// </summary>
public sealed record SaveLeaveRequest(int StaffId, LeaveType Type, DateOnly From, DateOnly To, string? Reason = null, int? LeaveTypeId = null);

/// <summary>A staff member's annual leave in a year: the position's days + his extra days, used, left; sick and unpaid days taken.</summary>
public sealed record LeaveBalanceDto(
    int StaffId,
    string StaffName,
    int Year,
    int PositionDays,
    int ExtraDays,
    int AnnualUsed,
    int SickDays,
    int UnpaidDays,
    IReadOnlyList<LeaveTypeDaysDto>? ByType = null)
{
    public int Entitled => PositionDays + ExtraDays;

    public int AnnualLeft => Entitled - AnnualUsed;
}

/// <summary>
/// An absence: a planned working day with no punch and no leave. Not justified (also not reviewed yet): one day is
/// deducted (<see cref="Deduction"/> = hourly rate × the day's planned hours) and the penalties page shows a notice.
/// Justified: nothing is deducted.
/// </summary>
public sealed record AbsenceDto(
    int StaffId,
    string StaffName,
    DateOnly Date,
    int? ShiftId,
    int ScheduledMinutes,
    bool IsJustified,
    string? Justification,
    decimal Deduction,
    Currency Currency,
    string? ReviewedBy = null,
    DateTime? ReviewedAt = null)
{
    public bool IsReviewed => ReviewedAt is not null;
}

/// <summary>The manager's decision on an absence, with an optional text.</summary>
public sealed record JustifyAbsenceRequest(bool Justified, string? Justification = null);
