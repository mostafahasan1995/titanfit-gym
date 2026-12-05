namespace Gym.Contracts;

// Penalties, one-off bonuses and deductions, and the monthly payroll (H1). Admin only; never synced to the stations.

/// <summary>
/// One step of the penalties ladder. A deduction has an amount or a number of days (<see cref="DeductionValue"/>: what it
/// takes off the payroll of the month of <see cref="Date"/>, days × the day's pay).
/// </summary>
public sealed record PenaltyDto(
    int Id,
    int StaffId,
    string StaffName,
    PenaltyStep Step,
    DateOnly Date,
    string Reason,
    decimal? DeductionAmount,
    decimal? DeductionDays,
    decimal DeductionValue,
    Currency Currency,
    string CreatedBy,
    DateTime CreatedAt);

/// <summary>
/// Records a step the manager decided (any step; the suggestion is only a suggestion). A deduction needs an amount (in
/// the input currency) or days. A dismissal ends the employment: inactive, end date = <see cref="Date"/>, login removed.
/// </summary>
public sealed record CreatePenaltyRequest(
    int StaffId,
    PenaltyStep Step,
    DateOnly Date,
    string Reason,
    decimal? DeductionAmount = null,
    decimal? DeductionDays = null);

/// <summary>Something the manager is reminded of on the penalties page (e.g. an unjustified absence on that day).</summary>
public sealed record PenaltyNoticeDto(PenaltyNoticeKind Kind, DateOnly Date, string? Detail = null);

/// <summary>
/// A staff member on the penalties page: his last step, the suggested next step (the one after it; null after a
/// dismissal) and the notices since his last step. Nothing happens by itself.
/// </summary>
public sealed record PenaltyStatusDto(
    int StaffId,
    string StaffName,
    string? PositionNameEn,
    string? PositionNameAr,
    bool IsActive,
    PenaltyStep? LastStep,
    DateOnly? LastStepDate,
    PenaltyStep? SuggestedStep,
    IReadOnlyList<PenaltyNoticeDto> Notices);

/// <summary>A one-off bonus or deduction in a month's payroll (H2: of a pay item type, or none).</summary>
public sealed record PayAdjustmentDto(
    int Id,
    int StaffId,
    string StaffName,
    int Year,
    int Month,
    PayAdjustmentKind Kind,
    decimal Amount,
    Currency Currency,
    string Reason,
    string CreatedBy,
    DateTime CreatedAt,
    int? TypeId = null,
    string? TypeNameEn = null,
    string? TypeNameAr = null);

/// <summary>
/// A one-off bonus or deduction (in the input currency, more than 0) for a month that is not paid yet. With a
/// <see cref="TypeId"/> (H2) the kind is the type's (an allowance type is a bonus).
/// </summary>
public sealed record SavePayAdjustmentRequest(int StaffId, int Year, int Month, PayAdjustmentKind Kind, decimal Amount, string Reason, int? TypeId = null);

/// <summary>
/// One employee's line of a month's payroll, in the payroll's currency. Base salary = the position's monthly salary for
/// that month, prorated by the days employed; allowance = his monthly allowance; overtime = the paid minutes × hourly
/// rate × multiplier; bonuses and deductions = the month's one-off amounts; penalty deductions; unjustified absences and
/// unpaid leave days = hourly rate × that day's planned hours. Notices are shown, never block.
/// </summary>
public sealed record PayrollLineDto(
    int StaffId,
    string StaffName,
    int? PositionId,
    string? PositionNameEn,
    string? PositionNameAr,
    decimal MonthlySalary,
    int MonthlyHours,
    decimal OvertimeMultiplier,
    int EmployedDays,
    int DaysInMonth,
    decimal BaseSalary,
    decimal Allowance,
    int OvertimeMinutes,
    decimal OvertimePay,
    decimal Bonuses,
    decimal Deductions,
    decimal PenaltyDeductions,
    int AbsenceDays,
    decimal AbsenceDeduction,
    int UnpaidLeaveDays,
    decimal UnpaidLeaveDeduction,
    int TargetMinutes,
    int WorkedMinutes,
    IReadOnlyList<PayrollNotice> Notices,
    IReadOnlyList<PayrollItemDto>? Items = null,
    decimal RuleAllowances = 0,
    decimal RuleDeductions = 0)
{
    public decimal HourlyRate => MonthlyHours > 0 ? MonthlySalary / MonthlyHours : 0m;

    /// <summary>Base + allowance + overtime + bonuses + the recurring allowances (H2 pay rules, <see cref="Items"/>).</summary>
    public decimal Gross => BaseSalary + Allowance + OvertimePay + Bonuses + RuleAllowances;

    /// <summary>Deductions + penalties + absences + unpaid leave + the recurring deductions (H2 pay rules).</summary>
    public decimal TotalDeductions => Deductions + PenaltyDeductions + AbsenceDeduction + UnpaidLeaveDeduction + RuleDeductions;

    public decimal Net => Gross - TotalDeductions;
}

/// <summary>
/// A month's payroll (the 1st to the last day). A draft is computed from the data each time it is read; "Paid" freezes
/// it and records it as one Salaries expense (<see cref="ExpenseId"/>).
/// </summary>
public sealed record PayrollDto(
    int Year,
    int Month,
    DateOnly From,
    DateOnly To,
    PayrollStatus Status,
    Currency Currency,
    IReadOnlyList<PayrollLineDto> Lines,
    DateTime? PaidAt = null,
    string? PaidBy = null,
    DateOnly? PaidOn = null,
    long? ExpenseId = null,
    string? Note = null)
{
    public decimal TotalGross => Lines.Sum(l => l.Gross);

    public decimal TotalDeductions => Lines.Sum(l => l.TotalDeductions);

    public decimal TotalNet => Lines.Sum(l => l.Net);
}

/// <summary>A month in the payroll list (paid ones and the drafts), newest first.</summary>
public sealed record PayrollSummaryDto(
    int Year,
    int Month,
    PayrollStatus Status,
    Currency Currency,
    int StaffCount,
    decimal TotalNet,
    DateTime? PaidAt = null,
    string? PaidBy = null);

/// <summary>Marks a month's payroll as paid (<see cref="PaidOn"/>: the expense's day, default today). 409 <c>payroll_paid</c> when it already is.</summary>
public sealed record PayPayrollRequest(DateOnly? PaidOn = null, string? Note = null);

/// <summary>One employee's payslip: his payroll line and what it was made of, for printing.</summary>
public sealed record PayslipDto(
    int Year,
    int Month,
    DateOnly From,
    DateOnly To,
    PayrollStatus Status,
    Currency Currency,
    PayrollLineDto Line,
    IReadOnlyList<OvertimeDayDto> Overtime,
    IReadOnlyList<PayAdjustmentDto> Adjustments,
    IReadOnlyList<PenaltyDto> Penalties,
    IReadOnlyList<AbsenceDto> Absences,
    IReadOnlyList<LeaveDto> Leaves,
    DateTime? PaidAt = null,
    DateOnly? PaidOn = null);
