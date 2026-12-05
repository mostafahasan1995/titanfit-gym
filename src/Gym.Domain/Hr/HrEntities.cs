namespace Gym.Domain;

// HR records (H1, docs/PLAN.md "HR, attendance and finance (H1)"). Synced to the stations: Position, WorkShift, StaffCard,
// ScheduleDay, AttendancePunch, RolePermission, Fingerprint (no money in them). Server only: everything with money or
// HR decisions (terms, pay, corrections, overtime, leave, absences, penalties, payroll, expenses).

/// <summary>A job. Its staff get its <see cref="StaffType"/>; it works the shifts of its <see cref="ShiftGroup"/>.</summary>
public class Position
{
    public const int NameMaxLength = 64;
    public const int CodeMaxLength = 32;

    public int Id { get; set; }

    /// <summary>The seeded positions' key (<c>PositionCodes</c>); null for one the manager added.</summary>
    public string? Code { get; set; }

    public string NameEn { get; set; } = "";

    public string NameAr { get; set; } = "";

    public StaffType StaffType { get; set; } = StaffType.Other;

    public ShiftGroup ShiftGroup { get; set; } = ShiftGroup.Staff;

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>The 11 seeded positions (the 4 old staff types and the 7 new jobs).</summary>
    public static IReadOnlyList<Position> Defaults() =>
    [
        New("administrator", "Administrator", "إداري", StaffType.Admin, ShiftGroup.Staff, 1),
        New("receptionist", "Receptionist", "موظف استقبال", StaffType.Reception, ShiftGroup.Staff, 2),
        New("cashier", "Cashier", "كاشير", StaffType.Cashier, ShiftGroup.Staff, 3),
        New("trainer", "Trainer", "مدرب", StaffType.ClubTrainer, ShiftGroup.Trainers, 4),
        New("head_trainer", "Head trainer", "مدرب رئيسي", StaffType.ClubTrainer, ShiftGroup.Trainers, 5),
        New("supervisor", "Supervisor", "مشرف", StaffType.Other, ShiftGroup.Staff, 6),
        New("cleaning", "Cleaning", "عامل نظافة", StaffType.Other, ShiftGroup.Staff, 7),
        New("bar", "Bar", "بار", StaffType.Other, ShiftGroup.Staff, 8),
        New("chef", "Chef", "شيف", StaffType.Other, ShiftGroup.Staff, 9),
        New("barista", "Barista", "باريستا", StaffType.Other, ShiftGroup.Staff, 10),
        New("waiter", "Waiter", "نادل", StaffType.Other, ShiftGroup.Staff, 11),
    ];

    private static Position New(string code, string en, string ar, StaffType type, ShiftGroup group, int sort) =>
        new() { Code = code, NameEn = en, NameAr = ar, StaffType = type, ShiftGroup = group, SortOrder = sort };
}

/// <summary>
/// A position's pay terms from <see cref="EffectiveMonth"/> (the 1st) until the next ones: salary, monthly hours (hourly
/// rate = salary ÷ hours), the overtime multiplier and the paid annual leave days. Server only.
/// </summary>
public class PositionTerms
{
    public int Id { get; set; }

    public int PositionId { get; set; }

    public Position? Position { get; set; }

    public DateOnly EffectiveMonth { get; set; }

    public decimal MonthlySalary { get; set; }

    public Currency Currency { get; set; } = Currency.Usd;

    public int MonthlyHours { get; set; }

    public decimal OvertimeMultiplier { get; set; } = HrDefaults.OvertimeMultiplier;

    public int AnnualLeaveDays { get; set; } = HrDefaults.AnnualLeaveDays;

    public int? SetById { get; set; }

    public StaffMember? SetBy { get; set; }

    public DateTime SetAt { get; set; }
}

/// <summary>A work shift (local times, ending the same day).</summary>
public class WorkShift
{
    public const int NameMaxLength = 64;

    public int Id { get; set; }

    public string NameEn { get; set; } = "";

    public string NameAr { get; set; } = "";

    public ShiftGroup Group { get; set; }

    public TimeOnly Start { get; set; }

    public TimeOnly End { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public int Minutes => (int)(End - Start).TotalMinutes;

    /// <summary>The owner's shifts: trainers in 3, everyone else in 2 (gym 07:00-23:00).</summary>
    public static IReadOnlyList<WorkShift> Defaults() =>
    [
        New("Trainers – morning", "المدربون – صباحي", ShiftGroup.Trainers, new(7, 0), new(12, 0), 1),
        New("Trainers – midday", "المدربون – ظهري", ShiftGroup.Trainers, new(12, 0), new(17, 30), 2),
        New("Trainers – evening", "المدربون – مسائي", ShiftGroup.Trainers, new(17, 30), new(23, 0), 3),
        New("Staff – morning", "الموظفون – صباحي", ShiftGroup.Staff, new(7, 0), new(15, 0), 4),
        New("Staff – evening", "الموظفون – مسائي", ShiftGroup.Staff, new(15, 0), new(23, 0), 5),
    ];

    private static WorkShift New(string en, string ar, ShiftGroup group, TimeOnly start, TimeOnly end, int sort) =>
        new() { NameEn = en, NameAr = ar, Group = group, Start = start, End = end, SortOrder = sort };
}

/// <summary>
/// How a staff member is recognised at the attendance kiosk: his QR card code and his national number (ID card scan). Its
/// key is the staff id. Synced to the Reception PCs only (not to the cafeteria).
/// </summary>
public class StaffCard
{
    public const int NationalNoMaxLength = 20;

    /// <summary>The staff member's id.</summary>
    public int Id { get; set; }

    public string? CardCode { get; set; }

    public string? NationalNo { get; set; }
}

/// <summary>The employee's own pay extras (never the salary). Key = the staff id. Server only.</summary>
public class StaffPay
{
    public const int NoteMaxLength = 200;

    public int Id { get; set; }

    public decimal MonthlyAllowance { get; set; }

    public Currency Currency { get; set; } = Currency.Usd;

    public decimal? OvertimeMultiplier { get; set; }

    public int ExtraLeaveDays { get; set; }

    public string? Note { get; set; }

    public int? UpdatedById { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

/// <summary>A change of one day of a staff member's schedule: another shift, or a day off.</summary>
public class ScheduleDay
{
    public const int NoteMaxLength = 200;

    public int Id { get; set; }

    public int StaffId { get; set; }

    public DateOnly Date { get; set; }

    public int? ShiftId { get; set; }

    public bool IsDayOff { get; set; }

    public string? Note { get; set; }

    public int? SetById { get; set; }

    public DateTime SetAt { get; set; }
}

/// <summary>
/// One scan at the attendance kiosk (or a punch the manager added). The direction is computed (the day's punches
/// alternate in, out). A removed punch (<see cref="IsVoided"/>) is kept for the audit.
/// </summary>
public class AttendancePunch
{
    public const int StationMaxLength = 64;
    public const int NoteMaxLength = 200;

    public long Id { get; set; }

    public int StaffId { get; set; }

    public DateTime At { get; set; }

    public PunchMethod Method { get; set; }

    public string Station { get; set; } = "";

    public bool IsManual { get; set; }

    public string? Note { get; set; }

    public int? EnteredById { get; set; }

    public bool IsVoided { get; set; }
}

/// <summary>A manual correction of the punches, with its note (the audit). Server only.</summary>
public class PunchCorrection
{
    public long Id { get; set; }

    public long PunchId { get; set; }

    public int StaffId { get; set; }

    public PunchCorrectionAction Action { get; set; }

    public DateTime? OldAt { get; set; }

    public DateTime? NewAt { get; set; }

    public string Note { get; set; } = "";

    public int ById { get; set; }

    public DateTime At { get; set; }
}

/// <summary>Overtime asked for beforehand: that day between two local times. Server only.</summary>
public class OvertimeRequest
{
    public const int NoteMaxLength = 200;

    public int Id { get; set; }

    public int StaffId { get; set; }

    public DateOnly Date { get; set; }

    public TimeOnly From { get; set; }

    public TimeOnly To { get; set; }

    public string? Note { get; set; }

    public int RequestedById { get; set; }

    public DateTime RequestedAt { get; set; }
}

/// <summary>Overtime of a day approved afterwards (some minutes). One per staff member and day. Server only.</summary>
public class OvertimeApproval
{
    public int Id { get; set; }

    public int StaffId { get; set; }

    public DateOnly Date { get; set; }

    public int Minutes { get; set; }

    /// <summary>The minutes recorded that day when it was approved: more recorded later (a late out, a correction) waits for a decision again.</summary>
    public int? RecordedMinutes { get; set; }

    public string? Note { get; set; }

    public int ApprovedById { get; set; }

    public DateTime ApprovedAt { get; set; }
}

/// <summary>A leave from one day to another (both included). Server only.</summary>
public class Leave
{
    public const int ReasonMaxLength = 300;

    public int Id { get; set; }

    public int StaffId { get; set; }

    /// <summary>The built-in kind (H1); for a type the manager added, the nearest one (see <see cref="LeaveTypeEntry.Kind"/>).</summary>
    public LeaveType Type { get; set; }

    /// <summary>Its leave type (H2, <c>leave_types</c>); null on rows from before H2: the built-in type of <see cref="Type"/>.</summary>
    public int? LeaveTypeId { get; set; }

    public DateOnly From { get; set; }

    public DateOnly To { get; set; }

    public string? Reason { get; set; }

    /// <summary>The photo of the medical report (a file in the photos folder), or null.</summary>
    public string? AttachmentFile { get; set; }

    public int CreatedById { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>The manager's decision on an absence (justified or not). One per staff member and day. Server only.</summary>
public class AbsenceReview
{
    public const int JustificationMaxLength = 300;

    public int Id { get; set; }

    public int StaffId { get; set; }

    public DateOnly Date { get; set; }

    public bool Justified { get; set; }

    public string? Justification { get; set; }

    public int ReviewedById { get; set; }

    public DateTime ReviewedAt { get; set; }
}

/// <summary>A step of the penalties ladder the manager recorded. Server only.</summary>
public class Penalty
{
    public const int ReasonMaxLength = 300;

    public int Id { get; set; }

    public int StaffId { get; set; }

    public PenaltyStep Step { get; set; }

    public DateOnly Date { get; set; }

    public string Reason { get; set; } = "";

    public decimal? DeductionAmount { get; set; }

    public decimal? DeductionDays { get; set; }

    /// <summary>
    /// What it takes off the payroll of its month: the amount, or days × the day's pay in that month's payroll (computed
    /// with the draft, kept here when the month is paid).
    /// </summary>
    public decimal DeductionValue { get; set; }

    public Currency Currency { get; set; } = Currency.Usd;

    public int CreatedById { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>A one-off bonus or deduction in a month's payroll. Server only.</summary>
public class PayAdjustment
{
    public const int ReasonMaxLength = 300;

    public int Id { get; set; }

    public int StaffId { get; set; }

    public int Year { get; set; }

    public int Month { get; set; }

    public PayAdjustmentKind Kind { get; set; }

    /// <summary>Its type (H2, <c>pay_item_types</c>), or null: a plain bonus or deduction.</summary>
    public int? TypeId { get; set; }

    public decimal Amount { get; set; }

    public Currency Currency { get; set; } = Currency.Usd;

    public string Reason { get; set; } = "";

    public int CreatedById { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>A paid month: its frozen lines and the Salaries expense. One per month. Server only.</summary>
public class PayrollRun
{
    public const int NoteMaxLength = 300;

    public int Id { get; set; }

    public int Year { get; set; }

    public int Month { get; set; }

    public Currency Currency { get; set; } = Currency.Usd;

    public DateOnly PaidOn { get; set; }

    public DateTime PaidAt { get; set; }

    public int PaidById { get; set; }

    public string? Note { get; set; }

    public long? ExpenseId { get; set; }

    public List<PayrollLine> Lines { get; set; } = [];
}

/// <summary>One employee's frozen line of a paid month (the figures as computed when it was paid).</summary>
public class PayrollLine
{
    public int Id { get; set; }

    public int RunId { get; set; }

    public int StaffId { get; set; }

    public string StaffName { get; set; } = "";

    public int? PositionId { get; set; }

    public string? PositionNameEn { get; set; }

    public string? PositionNameAr { get; set; }

    public decimal MonthlySalary { get; set; }

    public int MonthlyHours { get; set; }

    public decimal OvertimeMultiplier { get; set; }

    public int EmployedDays { get; set; }

    public int DaysInMonth { get; set; }

    public decimal BaseSalary { get; set; }

    public decimal Allowance { get; set; }

    public int OvertimeMinutes { get; set; }

    public decimal OvertimePay { get; set; }

    public decimal Bonuses { get; set; }

    public decimal Deductions { get; set; }

    public decimal PenaltyDeductions { get; set; }

    public int AbsenceDays { get; set; }

    public decimal AbsenceDeduction { get; set; }

    public int UnpaidLeaveDays { get; set; }

    public decimal UnpaidLeaveDeduction { get; set; }

    /// <summary>The recurring allowances of the month (H2 pay rules), frozen when paid; the lines are in <see cref="Details"/>.</summary>
    public decimal RuleAllowances { get; set; }

    /// <summary>The recurring deductions of the month (H2 pay rules), frozen when paid.</summary>
    public decimal RuleDeductions { get; set; }

    public int TargetMinutes { get; set; }

    public int WorkedMinutes { get; set; }

    /// <summary>The notices, by name, comma separated.</summary>
    public string Notices { get; set; } = "";

    /// <summary>The payslip's details when the month was paid (JSON: overtime, bonuses and deductions, penalties, absences, leave).</summary>
    public string? Details { get; set; }
}

/// <summary>An expense category. Salaries is filled by the payroll. Server only.</summary>
public class ExpenseCategory
{
    public const int NameMaxLength = 64;

    public int Id { get; set; }

    public string? Code { get; set; }

    public string NameEn { get; set; } = "";

    public string NameAr { get; set; } = "";

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public static IReadOnlyList<ExpenseCategory> Defaults() =>
    [
        New("salaries", "Salaries", "رواتب", 1),
        New("wages", "Wages", "أجور", 2),
        New("maintenance", "Maintenance", "صيانة", 3),
        New("raw_materials", "Raw materials", "مواد أولية", 4),
        New("rent", "Rent", "إيجار", 5),
        New("electricity_fuel", "Electricity & fuel", "كهرباء ومحروقات", 6),
        New("other", "Other", "أخرى", 7),
    ];

    private static ExpenseCategory New(string code, string en, string ar, int sort) => new() { Code = code, NameEn = en, NameAr = ar, SortOrder = sort };
}

/// <summary>An expense on a day, in the input currency of its time. Server only.</summary>
public class Expense
{
    public const int NoteMaxLength = 300;

    public long Id { get; set; }

    public int CategoryId { get; set; }

    public ExpenseCategory? Category { get; set; }

    public DateOnly Date { get; set; }

    public decimal Amount { get; set; }

    public Currency Currency { get; set; } = Currency.Usd;

    public string? Note { get; set; }

    /// <summary>How it was paid (H2, <c>payment_methods</c>); null: cash.</summary>
    public int? PaymentMethodId { get; set; }

    /// <summary>The paid payroll this Salaries expense comes from, or null.</summary>
    public int? PayrollRunId { get; set; }

    public int CreatedById { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>Whether a role may do something (missing row: allowed). Synced to the Reception PCs.</summary>
public class RolePermission
{
    public const int NameMaxLength = 64;

    public int Id { get; set; }

    public StaffRole Role { get; set; }

    public string Name { get; set; } = "";

    public bool Allowed { get; set; } = true;

    public int? UpdatedById { get; set; }

    public DateTime UpdatedAt { get; set; }
}

/// <summary>An enrolled finger of a staff member or a member (the template as the reader's SDK gives it). Synced to the Reception PCs.</summary>
public class Fingerprint
{
    public const int MaxTemplateBytes = 8192;
    public const int FormatMaxLength = 32;
    public const int DeviceMaxLength = 64;

    public long Id { get; set; }

    public FingerprintOwner Owner { get; set; }

    public int? StaffId { get; set; }

    public Guid? MemberId { get; set; }

    public FingerPosition Finger { get; set; }

    public string Format { get; set; } = "";

    public byte[] Template { get; set; } = [];

    public string? Device { get; set; }

    public int EnrolledById { get; set; }

    public DateTime EnrolledAt { get; set; }
}
