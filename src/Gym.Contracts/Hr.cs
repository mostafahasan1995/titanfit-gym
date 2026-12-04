namespace Gym.Contracts;

// HR (H1, docs/PLAN.md "HR, attendance and finance (H1)"): positions with their pay terms, work shifts, the gym hours,
// the employees' HR data and the schedule. Money is in the input currency of its time (Currency says which).

/// <summary>
/// The seeded positions. The four old staff types map onto the first four (Admin → Administrator, Reception →
/// Receptionist, Cashier → Cashier, ClubTrainer → Trainer); the other seven are new (owner, 2026-12-04). A position the
/// manager adds has no code.
/// </summary>
public static class PositionCodes
{
    public const string Administrator = "administrator";
    public const string Receptionist = "receptionist";
    public const string Cashier = "cashier";
    public const string Trainer = "trainer";
    public const string HeadTrainer = "head_trainer";
    public const string Supervisor = "supervisor";
    public const string Cleaning = "cleaning";
    public const string Bar = "bar";
    public const string Chef = "chef";
    public const string Barista = "barista";
    public const string Waiter = "waiter";

    public static IReadOnlyList<string> All { get; } =
        [Administrator, Receptionist, Cashier, Trainer, HeadTrainer, Supervisor, Cleaning, Bar, Chef, Barista, Waiter];

    /// <summary>The position of an existing staff member by his old type (the migration).</summary>
    public static string ForStaffType(StaffType type) => type switch
    {
        StaffType.Admin => Administrator,
        StaffType.Reception => Receptionist,
        StaffType.Cashier => Cashier,
        StaffType.ClubTrainer => Trainer,
        _ => Supervisor,
    };
}

/// <summary>
/// A position's pay terms from <see cref="EffectiveMonth"/> (the 1st of a month) until the next terms: the fixed monthly
/// salary and monthly hours (hourly rate = salary ÷ hours), the overtime multiplier and the paid annual leave days. A
/// change applies to all the position's staff from the month the manager picks; paid months never change.
/// </summary>
public sealed record PositionTermsDto(
    int Id,
    int PositionId,
    DateOnly EffectiveMonth,
    decimal MonthlySalary,
    Currency Currency,
    int MonthlyHours,
    decimal OvertimeMultiplier,
    int AnnualLeaveDays,
    string SetBy,
    DateTime SetAt)
{
    /// <summary>Salary ÷ monthly hours (unrounded; the payroll rounds the amounts).</summary>
    public decimal HourlyRate => MonthlyHours > 0 ? MonthlySalary / MonthlyHours : 0m;

    /// <summary>The salary is still 0 (seeded positions start so: the owner gives the amounts).</summary>
    public bool SalaryNotSet => MonthlySalary <= 0;
}

/// <summary>
/// A position (job). <see cref="StaffType"/> is the type its staff get (login role defaults, club trainer ratings);
/// <see cref="ShiftGroup"/> the shifts it works. <see cref="Terms"/> are the terms in effect this month (null: none set
/// yet), <see cref="UpcomingTerms"/> a change set for a later month.
/// </summary>
public sealed record PositionDto(
    int Id,
    string? Code,
    string NameEn,
    string NameAr,
    StaffType StaffType,
    ShiftGroup ShiftGroup,
    int SortOrder,
    bool IsActive,
    int StaffCount,
    PositionTermsDto? Terms,
    PositionTermsDto? UpcomingTerms = null)
{
    public bool SalaryNotSet => Terms is null || Terms.SalaryNotSet;
}

public sealed record SavePositionRequest(
    string NameEn,
    string NameAr,
    StaffType StaffType = StaffType.Other,
    ShiftGroup ShiftGroup = ShiftGroup.Staff,
    int SortOrder = 0,
    bool IsActive = true);

/// <summary>
/// New pay terms of a position from <see cref="EffectiveMonth"/> (any day of that month; the 1st is kept). The salary is
/// in the input currency. Terms for the same month replace the earlier ones of that month.
/// </summary>
public sealed record SetPositionTermsRequest(
    DateOnly EffectiveMonth,
    decimal MonthlySalary,
    int MonthlyHours,
    decimal OvertimeMultiplier = HrDefaults.OvertimeMultiplier,
    int AnnualLeaveDays = HrDefaults.AnnualLeaveDays);

/// <summary>A work shift (local times; a shift ends the same day). <see cref="StaffCount"/>: staff with it as their shift.</summary>
public sealed record WorkShiftDto(
    int Id,
    string NameEn,
    string NameAr,
    ShiftGroup Group,
    TimeOnly Start,
    TimeOnly End,
    int SortOrder,
    bool IsActive,
    int StaffCount = 0)
{
    public int Minutes => (int)(End - Start).TotalMinutes;
}

public sealed record SaveWorkShiftRequest(
    string NameEn,
    string NameAr,
    ShiftGroup Group,
    TimeOnly Start,
    TimeOnly End,
    int SortOrder = 0,
    bool IsActive = true);

/// <summary>The gym hours (a setting; default 07:00-23:00).</summary>
public sealed record HrSettingsDto(TimeOnly GymOpensAt, TimeOnly GymClosesAt);

/// <summary>
/// The employee's own pay extras (never the salary: that comes from the position): a fixed monthly allowance (in
/// <see cref="Currency"/>), his own overtime multiplier (null: the position's) and extra annual leave days.
/// </summary>
public sealed record StaffPayDto(
    decimal MonthlyAllowance,
    Currency Currency,
    decimal? OvertimeMultiplier,
    int ExtraLeaveDays,
    string? Note = null,
    string? UpdatedBy = null,
    DateTime? UpdatedAt = null);

/// <summary>
/// A staff member with his HR data: position, fixed shift and weekly day off, national number (for the ID card scan at
/// the kiosk), employment dates, whether he has an attendance QR card, his enrolled fingerprints and his pay extras.
/// </summary>
public sealed record EmployeeDto(
    StaffDto Staff,
    int? PositionId,
    string? PositionNameEn,
    string? PositionNameAr,
    int? ShiftId,
    string? ShiftNameEn,
    string? ShiftNameAr,
    TimeOnly? ShiftStart,
    TimeOnly? ShiftEnd,
    DayOfWeek? DayOff,
    string? NationalNo,
    DateOnly? HiredOn,
    DateOnly? EndedOn,
    bool HasAttendanceCard,
    int FingerprintCount,
    StaffPayDto Pay);

/// <summary>
/// The employee's HR data. A position also sets his staff type. <see cref="ShiftId"/> and <see cref="DayOff"/> are the
/// weekly schedule (a single day is changed with the schedule). <see cref="NationalNo"/>: 11 digits, unique among staff
/// (<c>duplicate_national_no</c>).
/// </summary>
public sealed record UpdateEmploymentRequest(
    int? PositionId,
    int? ShiftId,
    DayOfWeek? DayOff,
    string? NationalNo = null,
    DateOnly? HiredOn = null,
    DateOnly? EndedOn = null);

/// <summary>The employee's pay extras (in the input currency). Null <see cref="OvertimeMultiplier"/>: the position's.</summary>
public sealed record SaveStaffPayRequest(
    decimal MonthlyAllowance = 0,
    decimal? OvertimeMultiplier = null,
    int ExtraLeaveDays = 0,
    string? Note = null);

/// <summary>A staff member's attendance QR card (<see cref="StaffCardCode"/>), for printing.</summary>
public sealed record AttendanceCardDto(int StaffId, string StaffName, string Code);

/// <summary>
/// A staff member's planned day: his shift (or day off), from the weekly schedule or a change for that day
/// (<see cref="IsOverride"/>, with the manager's note), and his leave that day.
/// </summary>
public sealed record ScheduleDayDto(
    int StaffId,
    string StaffName,
    DateOnly Date,
    int? ShiftId,
    string? ShiftNameEn,
    string? ShiftNameAr,
    TimeOnly? Start,
    TimeOnly? End,
    bool IsDayOff,
    bool IsOverride,
    string? Note = null,
    LeaveType? Leave = null);

/// <summary>Changes one day of a staff member's schedule: another shift, or a day off.</summary>
public sealed record SetScheduleDayRequest(int? ShiftId, bool IsDayOff = false, string? Note = null);
