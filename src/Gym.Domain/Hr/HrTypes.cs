namespace Gym.Domain;

// HR, attendance and finance (H1, docs/PLAN.md "HR, attendance and finance (H1)"). Enums are stored by name.

/// <summary>Which set of shifts a position works: the trainers' 3 shifts or the other staff's 2 shifts.</summary>
public enum ShiftGroup
{
    /// <summary>Trainers and the head trainer: 07:00-12:00, 12:00-17:30, 17:30-23:00 (manager edits).</summary>
    Trainers = 0,

    /// <summary>Everyone else: 07:00-15:00, 15:00-23:00 (manager edits).</summary>
    Staff = 1,
}

/// <summary>How a staff member was identified at the attendance kiosk.</summary>
public enum PunchMethod
{
    /// <summary>The staff QR card (a random <see cref="StaffCardCode"/>, printed from Admin).</summary>
    QrCard = 0,

    /// <summary>The ID card scan: the national number matched to the staff record.</summary>
    IdCard = 1,

    /// <summary>An enrolled fingerprint, matched on the PC.</summary>
    Fingerprint = 2,

    /// <summary>Added by the manager (a correction with a note).</summary>
    Manual = 3,
}

/// <summary>
/// In or out. Not stored: a staff member's punches of a local day alternate in, out, in, out by time (computed from the
/// rows, like the repeat check-in marks, so an offline punch that arrives late still gets the right direction).
/// </summary>
public enum PunchDirection
{
    In = 0,
    Out = 1,
}

/// <summary>What the kiosk made of a scan.</summary>
public enum PunchOutcome
{
    /// <summary>A new punch was recorded.</summary>
    Recorded = 0,

    /// <summary>A second scan within <see cref="HrDefaults.SamePunchWindow"/> of a punch: that punch, nothing new.</summary>
    SamePunch = 1,

    /// <summary>No staff member has this card, national number or fingerprint. Nothing is recorded.</summary>
    UnknownCard = 2,

    /// <summary>The staff member is inactive (dismissed or left). Nothing is recorded.</summary>
    StaffInactive = 3,

    /// <summary>The staff member was deleted (H2). Nothing is recorded.</summary>
    StaffDeleted = 4,
}

/// <summary>A manual correction of the punches (audited, always with a note).</summary>
public enum PunchCorrectionAction
{
    Added = 0,
    Moved = 1,
    Removed = 2,
}

/// <summary>A staff member's day as computed from the schedule, the punches and the leave.</summary>
public enum AttendanceDayStatus
{
    /// <summary>Worked (in and out).</summary>
    Present = 0,

    /// <summary>Came in, no "out" at the end of a past day: flagged for the manager to fix.</summary>
    MissingOut = 1,

    /// <summary>A scheduled working day with no punch and no leave.</summary>
    Absent = 2,

    /// <summary>On leave (annual, sick or unpaid).</summary>
    Leave = 3,

    /// <summary>The weekly day off (or a day off set by the manager), no punch.</summary>
    DayOff = 4,

    /// <summary>No shift set for this staff member, no punch.</summary>
    NotScheduled = 5,

    /// <summary>Today before any punch, or a future day.</summary>
    Upcoming = 6,

    /// <summary>Not employed that day (before the start or after the end of employment).</summary>
    NotEmployed = 7,
}

public enum LeaveType
{
    /// <summary>Paid, from the yearly balance (position days + the employee's extra days).</summary>
    Annual = 0,

    /// <summary>Paid, not from the balance; a reason or a photo of the medical report.</summary>
    Sick = 1,

    /// <summary>Not paid: the day's pay is deducted.</summary>
    Unpaid = 2,
}

/// <summary>
/// The penalties ladder. The system suggests the next step; the manager decides every step and may pick any one.
/// A dismissal ends the employment (inactive, end date, login removed).
/// </summary>
public enum PenaltyStep
{
    Warning = 0,
    SecondWarning = 1,

    /// <summary>A deduction of an amount or of days (days × the day's pay).</summary>
    Deduction = 2,

    FinalWarning = 3,
    Dismissal = 4,
}

/// <summary>Why the penalties page reminds the manager about a staff member.</summary>
public enum PenaltyNoticeKind
{
    /// <summary>An absence without a justification (one day deducted in the payroll).</summary>
    UnjustifiedAbsence = 0,
}

/// <summary>A one-off amount in a month's payroll.</summary>
public enum PayAdjustmentKind
{
    Bonus = 0,
    Deduction = 1,
}

public enum PayrollStatus
{
    /// <summary>Computed live from the data; changes with every correction until it is paid.</summary>
    Draft = 0,

    /// <summary>Frozen; recorded as a Salaries expense. Never changes again.</summary>
    Paid = 1,
}

/// <summary>What the manager should look at on a payroll line before paying (shown, never blocks).</summary>
public enum PayrollNotice
{
    /// <summary>The staff member has no position.</summary>
    NoPosition = 0,

    /// <summary>The position's salary is 0 (not set yet).</summary>
    SalaryNotSet = 1,

    /// <summary>Worked fewer hours than the month's target (no automatic deduction).</summary>
    FewerHours = 2,

    /// <summary>Overtime recorded but neither requested nor approved yet (not paid until approved).</summary>
    OvertimeAwaitsDecision = 3,

    /// <summary>A day without an "out" punch.</summary>
    MissingOut = 4,

    /// <summary>An absence the manager has not reviewed (counted as unjustified until justified).</summary>
    AbsenceNotReviewed = 5,

    /// <summary>Started after the 1st: the base salary is prorated.</summary>
    StartedMidMonth = 6,

    /// <summary>Left before the month's last day: the base salary is prorated.</summary>
    EndedMidMonth = 7,
}

public enum FingerprintOwner
{
    Staff = 0,
    Member = 1,
}

/// <summary>The finger of an enrolled fingerprint (ISO/IEC 19794-2 finger positions 1-10).</summary>
public enum FingerPosition
{
    RightThumb = 1,
    RightIndex = 2,
    RightMiddle = 3,
    RightRing = 4,
    RightLittle = 5,
    LeftThumb = 6,
    LeftIndex = 7,
    LeftMiddle = 8,
    LeftRing = 9,
    LeftLittle = 10,
}

/// <summary>The owner's HR defaults (H1). The manager edits the values per position, shift and employee.</summary>
public static class HrDefaults
{
    /// <summary>Gym hours (a setting): opens 07:00, closes 23:00.</summary>
    public static readonly TimeOnly GymOpensAt = new(7, 0);

    public static readonly TimeOnly GymClosesAt = new(23, 0);

    /// <summary>Paid annual leave per year, per position.</summary>
    public const int AnnualLeaveDays = 14;

    /// <summary>Overtime pays the hourly rate × this (per position; per employee when set).</summary>
    public const decimal OvertimeMultiplier = 1m;

    /// <summary>Monthly hours seeded for the 8-hour shifts (26 working days).</summary>
    public const int MonthlyHoursStaff = 208;

    /// <summary>Monthly hours seeded for the trainers' 5.5-hour shifts (26 working days).</summary>
    public const int MonthlyHoursTrainers = 143;

    /// <summary>A second scan of the same staff member within this time of a punch is that punch (like check-in).</summary>
    public static readonly TimeSpan SamePunchWindow = TimeSpan.FromMinutes(2);
}
