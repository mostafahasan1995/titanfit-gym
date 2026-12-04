namespace Gym.Domain;

/// <summary>What one employee's payroll line is made of, in the payroll's currency (before rounding).</summary>
/// <param name="AbsenceMinutes">The planned minutes of each unjustified absence day.</param>
/// <param name="UnpaidLeaveMinutes">The planned minutes of each unpaid leave day.</param>
public sealed record PayrollInput(
    decimal MonthlySalary,
    int MonthlyHours,
    decimal OvertimeMultiplier,
    int EmployedDays,
    int DaysInMonth,
    decimal Allowance,
    int PaidOvertimeMinutes,
    decimal Bonuses,
    decimal Deductions,
    decimal PenaltyDeductions,
    IReadOnlyList<int> AbsenceMinutes,
    IReadOnlyList<int> UnpaidLeaveMinutes,
    Currency Currency);

/// <summary>The rounded parts of a payroll line.</summary>
public sealed record PayrollFigures(
    decimal BaseSalary,
    decimal Allowance,
    decimal OvertimePay,
    decimal Bonuses,
    decimal Deductions,
    decimal PenaltyDeductions,
    decimal AbsenceDeduction,
    decimal UnpaidLeaveDeduction)
{
    public decimal Gross => BaseSalary + Allowance + OvertimePay + Bonuses;

    public decimal TotalDeductions => Deductions + PenaltyDeductions + AbsenceDeduction + UnpaidLeaveDeduction;

    public decimal Net => Gross - TotalDeductions;
}

/// <summary>
/// The pay rules (H1, docs/PLAN.md "HR, attendance and finance (H1)"): salary and hours from the position's terms of the
/// month, prorated by the days employed; overtime at the hourly rate × the multiplier; an unjustified absence or an unpaid
/// leave day costs the hourly rate × that day's planned hours; each part rounded in the payroll's currency (cents, or whole
/// pounds). The system computes and suggests; the manager decides.
/// </summary>
public static class PayrollRules
{
    public const int MaxMonthlyHours = 744;
    public const decimal MaxOvertimeMultiplier = 10m;
    public const int MaxLeaveDays = 366;

    /// <summary>The 1st of the month of <paramref name="day"/>.</summary>
    public static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);

    /// <summary>A month's first and last day (<c>invalid_month</c> for a month that does not exist).</summary>
    public static (DateOnly From, DateOnly To) Month(int year, int month)
    {
        if (month is < 1 or > 12 || year is < 2000 or > 2200)
        {
            throw new DomainException("invalid_month", "No such month.");
        }

        var from = new DateOnly(year, month, 1);
        return (from, from.AddMonths(1).AddDays(-1));
    }

    /// <summary>The terms in effect in <paramref name="month"/>: the newest ones from that month or before (null: none yet).</summary>
    public static PositionTerms? TermsFor(IEnumerable<PositionTerms> terms, DateOnly month)
    {
        ArgumentNullException.ThrowIfNull(terms);
        var first = MonthOf(month);
        return terms.Where(t => t.EffectiveMonth <= first).OrderByDescending(t => t.EffectiveMonth).ThenByDescending(t => t.Id).FirstOrDefault();
    }

    /// <summary>Checks new terms (<c>invalid_terms</c>): salary not negative, 1-744 hours, multiplier above 0 and up to 10, 0-366 leave days.</summary>
    public static void CheckTerms(decimal salary, Currency currency, int monthlyHours, decimal multiplier, int leaveDays)
    {
        if (salary < 0 || salary > CurrencyRules.MaxAmount(currency) || monthlyHours is < 1 or > MaxMonthlyHours
            || multiplier <= 0 || multiplier > MaxOvertimeMultiplier || leaveDays is < 0 or > MaxLeaveDays)
        {
            throw new DomainException(
                "invalid_terms",
                $"The salary cannot be negative, the hours must be 1 to {MaxMonthlyHours}, the multiplier above 0 and up to {MaxOvertimeMultiplier}, the leave days 0 to {MaxLeaveDays}.");
        }
    }

    public static decimal HourlyRate(decimal monthlySalary, int monthlyHours) => monthlyHours > 0 ? monthlySalary / monthlyHours : 0m;

    /// <summary>The value of a day's planned minutes at the hourly rate (an absence, an unpaid leave day, a penalty day).</summary>
    public static decimal DayValue(decimal hourlyRate, int plannedMinutes, Currency currency) =>
        CurrencyRules.Round(hourlyRate * plannedMinutes / 60m, currency);

    /// <summary>The month's target: monthly hours prorated by the days employed, less the planned minutes of leave and absence days.</summary>
    public static int TargetMinutes(int monthlyHours, int employedDays, int daysInMonth, int awayMinutes) =>
        daysInMonth <= 0 ? 0 : Math.Max(0, (monthlyHours * 60 * employedDays / daysInMonth) - awayMinutes);

    /// <summary>A penalty deduction: the amount, else days × the day's pay.</summary>
    public static decimal PenaltyValue(decimal? amount, decimal? days, decimal dayPay, Currency currency) =>
        amount is { } a && a > 0 ? CurrencyRules.Round(a, currency)
        : days is { } d && d > 0 ? CurrencyRules.Round(d * dayPay, currency)
        : 0m;

    /// <summary>The suggested next step of the ladder: the one after the last (a warning when none; none after a dismissal).</summary>
    public static PenaltyStep? NextStep(PenaltyStep? last) => last switch
    {
        null => PenaltyStep.Warning,
        PenaltyStep.Dismissal => null,
        { } step => step + 1,
    };

    /// <summary>A line's parts: prorated base, allowance, overtime pay, bonuses, deductions, penalties, absences, unpaid leave.</summary>
    public static PayrollFigures Compute(PayrollInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var currency = input.Currency;
        decimal Round(decimal amount) => CurrencyRules.Round(amount, currency);
        var hourly = HourlyRate(input.MonthlySalary, input.MonthlyHours);
        var baseSalary = input.DaysInMonth > 0 ? Round(input.MonthlySalary * input.EmployedDays / input.DaysInMonth) : 0m;
        return new PayrollFigures(
            baseSalary,
            Round(input.Allowance),
            Round(hourly * input.OvertimeMultiplier * input.PaidOvertimeMinutes / 60m),
            Round(input.Bonuses),
            Round(input.Deductions),
            Round(input.PenaltyDeductions),
            input.AbsenceMinutes.Sum(m => DayValue(hourly, m, currency)),
            input.UnpaidLeaveMinutes.Sum(m => DayValue(hourly, m, currency)));
    }

    /// <summary>Annual leave of a year: the position's days + the employee's extra days − the days used (may go below 0).</summary>
    public static int LeaveLeft(int positionDays, int extraDays, int used) => positionDays + extraDays - used;
}
