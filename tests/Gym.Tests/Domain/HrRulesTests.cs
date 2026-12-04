using Gym.Contracts;
using Gym.Domain;

namespace Gym.Tests.Domain;

/// <summary>
/// The H1 rules (docs/PLAN.md "HR, attendance and finance (H1)"): punches, days, overtime, absences, leave, penalties and
/// the payroll parts. Times are UTC; a shift on 2026-12-01 runs 07:00-15:00.
/// </summary>
public sealed class HrRulesTests
{
    private static readonly ShiftWindow Morning = new(At(7, 0), At(15, 0));

    private static DateTime At(int hour, int minute, int second = 0) => new(2026, 12, 1, hour, minute, second, DateTimeKind.Utc);

    [Fact]
    public void Punches_alternate_in_and_out_and_a_second_scan_within_two_minutes_is_the_same_punch()
    {
        Assert.Equal(
            new[] { PunchDirection.In, PunchDirection.Out, PunchDirection.In, PunchDirection.Out },
            Enumerable.Range(0, 4).Select(AttendanceRules.DirectionAt));
        var punches = new[] { new Punch(1, At(7, 0)), new Punch(2, At(15, 0)) };

        Assert.Equal(1, AttendanceRules.SamePunch(punches, p => p.At, At(7, 2))?.Id);
        Assert.Equal(1, AttendanceRules.SamePunch(punches, p => p.At, At(6, 58))?.Id);
        Assert.Null(AttendanceRules.SamePunch(punches, p => p.At, At(7, 2, 1)));
        Assert.Equal(2, AttendanceRules.SamePunch(punches, p => p.At, At(14, 59))?.Id);

        // An offline punch that arrives late still takes its place by time (then id).
        var ordered = AttendanceRules.InOrder(new[] { new Punch(9, At(15, 0)), new Punch(3, At(7, 0)), new Punch(4, At(7, 0)) }, p => p.At, p => p.Id);
        Assert.Equal(new[] { 3L, 4L, 9L }, ordered.Select(p => p.Id));
    }

    [Fact]
    public void A_day_counts_whole_minutes_late_arrival_early_leave_and_every_minute_outside_the_shift()
    {
        // In 07:25 (late 25), out 14:40 (early 20): 435 minutes, no overtime.
        var shortDay = AttendanceRules.Figures([At(7, 25), At(14, 40)], Morning, dayIsOver: true);
        Assert.Equal((435, 25, 20, 0, false), (shortDay.WorkedMinutes, shortDay.LateMinutes, shortDay.EarlyLeaveMinutes, shortDay.OvertimeMinutes, shortDay.MissingOut));

        // In 06:40 and out 17:05: 20 + 125 minutes outside the shift; seconds are dropped.
        var longDay = AttendanceRules.Figures([At(6, 40, 30), At(17, 5, 50)], Morning, dayIsOver: true);
        Assert.Equal((625, 0, 0, 145), (longDay.WorkedMinutes, longDay.LateMinutes, longDay.EarlyLeaveMinutes, longDay.OvertimeMinutes));

        // A break in the middle: two pairs; the last out is the second pair's.
        var split = AttendanceRules.Figures([At(7, 0), At(11, 0), At(12, 0), At(15, 0)], Morning, dayIsOver: true);
        Assert.Equal((420, (DateTime?)At(15, 0)), (split.WorkedMinutes, split.LastOut));

        // Without a shift (a day off) every minute is overtime.
        Assert.Equal(300, AttendanceRules.Figures([At(7, 0), At(12, 0)], null, dayIsOver: true).OvertimeMinutes);
    }

    [Fact]
    public void A_missing_out_is_flagged_only_once_the_day_is_over()
    {
        var open = AttendanceRules.Figures([At(7, 0)], Morning, dayIsOver: false);
        var past = AttendanceRules.Figures([At(7, 0)], Morning, dayIsOver: true);

        Assert.False(open.MissingOut);
        Assert.True(past.MissingOut);
        Assert.Equal(0, past.WorkedMinutes);
        Assert.Equal(0, past.EarlyLeaveMinutes);
        Assert.Null(past.LastOut);
    }

    [Theory]
    [InlineData(true, 2, false, false, false, true, true, AttendanceDayStatus.Present)]
    [InlineData(true, 1, true, false, false, true, true, AttendanceDayStatus.MissingOut)]
    [InlineData(true, 0, false, true, false, true, true, AttendanceDayStatus.Leave)]
    [InlineData(true, 0, false, false, true, false, true, AttendanceDayStatus.DayOff)]
    [InlineData(true, 0, false, false, false, false, true, AttendanceDayStatus.NotScheduled)]
    [InlineData(true, 0, false, false, false, true, false, AttendanceDayStatus.Upcoming)]
    [InlineData(true, 0, false, false, false, true, true, AttendanceDayStatus.Absent)]
    [InlineData(false, 0, false, false, false, true, true, AttendanceDayStatus.NotEmployed)]
    [InlineData(true, 2, false, false, true, false, true, AttendanceDayStatus.Present)]
    public void A_planned_working_day_in_the_past_without_a_punch_or_leave_is_an_absence(
        bool employed, int punches, bool missingOut, bool onLeave, bool dayOff, bool hasShift, bool past, AttendanceDayStatus expected) =>
        Assert.Equal(expected, AttendanceRules.Status(employed, punches, missingOut, onLeave, dayOff, hasShift, past));

    [Fact]
    public void The_planned_day_is_the_change_for_that_day_else_the_weekly_shift_and_day_off()
    {
        var friday = new DateOnly(2026, 12, 4);
        Assert.Equal(((int?)null, true), AttendanceRules.Plan(4, DayOfWeek.Friday, friday, null));
        Assert.Equal(((int?)4, false), AttendanceRules.Plan(4, DayOfWeek.Friday, friday.AddDays(1), null));
        Assert.Equal(((int?)5, false), AttendanceRules.Plan(4, DayOfWeek.Friday, friday, (5, false)));
        Assert.Equal(((int?)null, true), AttendanceRules.Plan(4, DayOfWeek.Friday, friday.AddDays(1), (5, true)));
        Assert.True(AttendanceRules.IsEmployed(null, null, friday));
        Assert.False(AttendanceRules.IsEmployed(friday.AddDays(1), null, friday));
        Assert.True(AttendanceRules.IsEmployed(friday, friday, friday));
        Assert.False(AttendanceRules.IsEmployed(null, friday.AddDays(-1), friday));
    }

    [Fact]
    public void Overtime_is_paid_inside_a_request_or_when_approved_afterwards_never_more_than_recorded()
    {
        // Stayed until 17:05; asked for 15:00-17:00 beforehand: 120 of the 125 minutes are covered.
        var punches = new[] { At(7, 0), At(17, 5) };
        var requested = AttendanceRules.RequestedMinutes(punches, Morning, [(At(15, 0), At(17, 0))]);
        Assert.Equal(120, requested);

        // A request window that overlaps the shift only counts the part outside it.
        Assert.Equal(60, AttendanceRules.RequestedMinutes(punches, Morning, [(At(14, 0), At(16, 0))]));

        // Overlapping requests count once: 15:00-16:30 and 16:00-17:00 cover 120 minutes, not 150.
        var overlapping = new[] { (At(15, 0), At(16, 30)), (At(16, 0), At(17, 0)), (At(15, 30), At(15, 45)) };
        Assert.Equal(120, AttendanceRules.RequestedMinutes(punches, Morning, overlapping));
        Assert.Equal(new[] { (At(15, 0), At(17, 0)) }, AttendanceRules.Union(overlapping));
        Assert.Equal(2, AttendanceRules.Union([(At(15, 0), At(16, 0)), (At(16, 30), At(17, 0))]).Count);

        Assert.Equal(120, AttendanceRules.PaidOvertime(125, requested, 0));
        Assert.Equal(125, AttendanceRules.PaidOvertime(125, requested, 30));
        Assert.Equal(45, AttendanceRules.PaidOvertime(45, 0, 45));
        Assert.Equal(0, AttendanceRules.PaidOvertime(40, 0, 0));
        Assert.Equal(20, AttendanceRules.PaidOvertime(20, 0, 999));
    }

    [Fact]
    public void Minutes_recorded_after_an_approval_wait_for_a_decision_and_a_partial_approval_stays_decided()
    {
        var approvedAt = At(18, 0);
        OvertimeDayDto Day(int recorded, int approved, int? whenApproved, DateTime? at) =>
            new(1, "Sami", new DateOnly(2026, 12, 1), new TimeOnly(7, 0), new TimeOnly(15, 0), recorded, 0, approved, [], "Owner", at, null, whenApproved);

        Assert.True(Day(30, 0, null, null).AwaitsDecision);                 // never decided
        Assert.False(Day(30, 30, 30, approvedAt).AwaitsDecision);           // all approved
        Assert.False(Day(30, 10, 30, approvedAt).AwaitsDecision);           // 10 of 30 approved on purpose
        Assert.True(Day(60, 30, 30, approvedAt).AwaitsDecision);            // 30 more recorded after the approval
        Assert.False(Day(20, 30, 30, approvedAt).AwaitsDecision);           // fewer now: nothing unpaid
        Assert.Equal((30, 30), (Day(60, 30, 30, approvedAt).PaidMinutes, Day(60, 30, 30, approvedAt).UnpaidMinutes));
    }

    [Fact]
    public void Pay_terms_apply_from_their_month_and_earlier_months_keep_theirs()
    {
        PositionTerms[] history =
        [
            new() { Id = 1, EffectiveMonth = new DateOnly(2026, 1, 1), MonthlySalary = 180m },
            new() { Id = 2, EffectiveMonth = new DateOnly(2026, 12, 1), MonthlySalary = 200m },
            new() { Id = 3, EffectiveMonth = new DateOnly(2027, 2, 1), MonthlySalary = 220m },
        ];

        Assert.Null(PayrollRules.TermsFor(history, new DateOnly(2025, 12, 31)));
        Assert.Equal(180m, PayrollRules.TermsFor(history, new DateOnly(2026, 11, 30))!.MonthlySalary);
        Assert.Equal(200m, PayrollRules.TermsFor(history, new DateOnly(2026, 12, 15))!.MonthlySalary);
        Assert.Equal(200m, PayrollRules.TermsFor(history, new DateOnly(2027, 1, 31))!.MonthlySalary);
        Assert.Equal(220m, PayrollRules.TermsFor(history, new DateOnly(2027, 2, 1))!.MonthlySalary);
        Assert.Equal((new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28)), PayrollRules.Month(2027, 2));
        Assert.Equal("invalid_month", Assert.Throws<DomainException>(() => PayrollRules.Month(2026, 13)).Code);
        Assert.Equal("invalid_terms", Assert.Throws<DomainException>(() => PayrollRules.CheckTerms(100m, Currency.Usd, 0, 1m, 14)).Code);
        Assert.Equal("invalid_terms", Assert.Throws<DomainException>(() => PayrollRules.CheckTerms(100m, Currency.Usd, 208, 0m, 14)).Code);
        PayrollRules.CheckTerms(0m, Currency.Syp, 208, 1.5m, 14);
    }

    [Fact]
    public void A_payroll_line_prorates_the_salary_and_adds_and_deducts_every_part()
    {
        // $208 for 208 hours: $1 an hour. Started on the 11th of a 30-day month: 20 days employed.
        var figures = PayrollRules.Compute(new PayrollInput(
            MonthlySalary: 208m, MonthlyHours: 208, OvertimeMultiplier: 1.5m, EmployedDays: 20, DaysInMonth: 30,
            Allowance: 30m, PaidOvertimeMinutes: 90, Bonuses: 25m, Deductions: 5m, PenaltyDeductions: 10m,
            AbsenceMinutes: [480], UnpaidLeaveMinutes: [480, 300], Currency: Currency.Usd));

        Assert.Equal(138.67m, figures.BaseSalary);
        Assert.Equal(2.25m, figures.OvertimePay);
        Assert.Equal(8m, figures.AbsenceDeduction);
        Assert.Equal(13m, figures.UnpaidLeaveDeduction);
        Assert.Equal(138.67m + 30m + 2.25m + 25m, figures.Gross);
        Assert.Equal(5m + 10m + 8m + 13m, figures.TotalDeductions);
        Assert.Equal(figures.Gross - figures.TotalDeductions, figures.Net);
    }

    [Fact]
    public void Pounds_are_whole_and_a_missing_salary_pays_nothing()
    {
        var pounds = PayrollRules.Compute(new PayrollInput(
            2_000_000m, 208, 1m, 31, 31, 0m, 61, 0m, 0m, 0m, [], [], Currency.Syp));
        Assert.Equal(2_000_000m, pounds.BaseSalary);
        Assert.Equal(9_776m, pounds.OvertimePay); // 2,000,000 / 208 × 61 / 60 = 9,775.64…

        var notSet = PayrollRules.Compute(new PayrollInput(0m, 0, 1m, 31, 31, 0m, 120, 0m, 0m, 0m, [480], [], Currency.Usd));
        Assert.Equal((0m, 0m, 0m), (notSet.BaseSalary, notSet.OvertimePay, notSet.AbsenceDeduction));
    }

    [Fact]
    public void The_target_is_prorated_and_leaves_out_leave_and_absence_days()
    {
        Assert.Equal(208 * 60, PayrollRules.TargetMinutes(208, 31, 31, 0));
        Assert.Equal((208 * 60 * 20 / 30) - 960, PayrollRules.TargetMinutes(208, 20, 30, 960));
        Assert.Equal(0, PayrollRules.TargetMinutes(0, 31, 31, 480));
    }

    [Fact]
    public void A_day_and_a_penalty_are_worth_the_days_planned_hours()
    {
        Assert.Equal(8m, PayrollRules.DayValue(1m, 480, Currency.Usd));
        Assert.Equal(5.5m, PayrollRules.DayValue(1m, 330, Currency.Usd));
        Assert.Equal(20m, PayrollRules.PenaltyValue(20m, 3m, 8m, Currency.Usd));
        Assert.Equal(12m, PayrollRules.PenaltyValue(null, 1.5m, 8m, Currency.Usd));
        Assert.Equal(0m, PayrollRules.PenaltyValue(null, null, 8m, Currency.Usd));
    }

    [Fact]
    public void The_ladder_suggests_the_next_step_and_nothing_after_a_dismissal()
    {
        Assert.Equal(PenaltyStep.Warning, PayrollRules.NextStep(null));
        Assert.Equal(PenaltyStep.SecondWarning, PayrollRules.NextStep(PenaltyStep.Warning));
        Assert.Equal(PenaltyStep.Deduction, PayrollRules.NextStep(PenaltyStep.SecondWarning));
        Assert.Equal(PenaltyStep.FinalWarning, PayrollRules.NextStep(PenaltyStep.Deduction));
        Assert.Equal(PenaltyStep.Dismissal, PayrollRules.NextStep(PenaltyStep.FinalWarning));
        Assert.Null(PayrollRules.NextStep(PenaltyStep.Dismissal));
    }

    [Fact]
    public void The_annual_balance_may_go_below_zero()
    {
        Assert.Equal(17, PayrollRules.LeaveLeft(14, 3, 0));
        Assert.Equal(-2, PayrollRules.LeaveLeft(14, 0, 16));
    }

    [Fact]
    public void A_currency_switch_converts_a_salary_like_a_price()
    {
        Assert.Equal(2_300_000m, CurrencyRules.ConvertPrice(200m, Currency.Usd, Currency.Syp, 11_500m, 1));
        Assert.Equal(200m, CurrencyRules.ConvertPrice(2_300_000m, Currency.Syp, Currency.Usd, 11_500m, 1));
        Assert.Equal(2_300_000m, CurrencyRules.ConvertPrice(200m, Currency.Usd, Currency.Syp, 11_500m, 1_000));
    }

    [Fact]
    public void Staff_card_codes_are_random_and_not_member_codes()
    {
        var code = StaffCardCode.Generate();
        Assert.True(StaffCardCode.IsWellFormed(code));
        Assert.False(MemberQrCode.IsWellFormed(code));
        Assert.False(StaffCardCode.IsWellFormed(MemberQrCode.Generate()));
        Assert.Equal(code, StaffCardCode.Normalize(" " + code.ToLowerInvariant() + " "));
        Assert.NotEqual(code, StaffCardCode.Generate());
    }

    [Fact]
    public void The_seeded_positions_and_shifts_are_the_owners()
    {
        var positions = Position.Defaults();
        Assert.Equal(11, positions.Count);
        Assert.Equal(2, positions.Count(p => p.ShiftGroup == ShiftGroup.Trainers));
        var shifts = WorkShift.Defaults();
        Assert.Equal(new[] { 300, 330, 330 }, shifts.Where(s => s.Group == ShiftGroup.Trainers).Select(s => s.Minutes));
        Assert.Equal(new[] { 480, 480 }, shifts.Where(s => s.Group == ShiftGroup.Staff).Select(s => s.Minutes));
        Assert.Equal(7, ExpenseCategory.Defaults().Count);
    }

    private sealed record Punch(long Id, DateTime At);
}
