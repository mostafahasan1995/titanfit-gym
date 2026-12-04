using System.Net;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Tests.Foundation;

/// <summary>
/// The HR and finance sample data (H1) has every state the new screens need, and follows the rules written in
/// docs/PLAN.md "HR, attendance and finance (H1)".
/// </summary>
public sealed class SampleHrTests
{
    private readonly SampleGymApi api = new();

    private DateOnly LastMonth => new DateOnly(api.Today.Year, api.Today.Month, 1).AddMonths(-1);

    private DateOnly LastMonthEnd => LastMonth.AddMonths(1).AddDays(-1);

    [Fact]
    public async Task Positions_have_the_owners_jobs_and_their_pay_terms()
    {
        var positions = await api.GetPositionsAsync();

        Assert.Equal(PositionCodes.All.Order(), positions.Select(p => p.Code!).Order());
        Assert.Contains(positions, p => p.SalaryNotSet);
        Assert.Contains(positions, p => p.UpcomingTerms is not null);
        Assert.All(positions.Where(p => !p.SalaryNotSet), p => Assert.True(p.Terms!.HourlyRate > 0));
        var receptionist = positions.Single(p => p.Code == PositionCodes.Receptionist);
        Assert.True((await api.GetPositionTermsAsync(receptionist.Id)).Count >= 2);
    }

    [Fact]
    public async Task Trainers_work_three_shifts_and_the_other_staff_two()
    {
        var shifts = await api.GetWorkShiftsAsync();

        Assert.Equal(3, shifts.Count(s => s.Group == ShiftGroup.Trainers));
        Assert.Equal(2, shifts.Count(s => s.Group == ShiftGroup.Staff));
        Assert.All(shifts, s => Assert.True(s.StaffCount > 0, s.NameEn));
        var employees = await api.GetEmployeesAsync();
        Assert.True(employees.Count >= 17);
        Assert.All(employees.Where(e => e.Staff.IsActive), e => Assert.NotNull(e.ShiftId));
    }

    [Fact]
    public async Task Last_month_has_late_arrivals_overtime_missing_outs_absences_and_leave()
    {
        var days = await api.GetAttendanceDaysAsync(LastMonth, LastMonthEnd);
        var overtime = await api.GetOvertimeAsync(LastMonth, LastMonthEnd);

        Assert.Contains(days, d => d.LateMinutes >= 15);
        Assert.Contains(days, d => d.EarlyLeaveMinutes > 0);
        Assert.Contains(days, d => d.Status == AttendanceDayStatus.MissingOut);
        Assert.Contains(days, d => d.Status == AttendanceDayStatus.Absent && d.AbsenceJustified == true);
        Assert.Contains(days, d => d.Status == AttendanceDayStatus.Absent && d.AbsenceJustified == false);
        foreach (var type in Enum.GetValues<LeaveType>())
        {
            Assert.Contains(days, d => d.Status == AttendanceDayStatus.Leave && d.Leave == type);
        }

        Assert.Contains(overtime, o => o.Requests.Count > 0 && o.PaidMinutes > 0);
        Assert.Contains(overtime, o => o.ApprovedAt is not null && o.PaidMinutes > 0);
        Assert.Contains(overtime, o => o.AwaitsDecision);
        Assert.All(days.Where(d => d.Status == AttendanceDayStatus.Present), d =>
            Assert.Equal(new[] { PunchDirection.In, PunchDirection.Out }, d.Punches.Take(2).Select(p => p.Direction)));
        Assert.NotEmpty(await api.GetPunchCorrectionsAsync(LastMonth, LastMonthEnd));
    }

    [Fact]
    public async Task A_kiosk_scan_toggles_in_and_out_and_a_second_scan_within_two_minutes_is_the_same_punch()
    {
        var card = await api.GetAttendanceCardAsync(12);
        Assert.NotNull(card);
        Assert.True(StaffCardCode.IsWellFormed(card.Code));
        var at = api.Today.AddDays(10).ToDateTime(new TimeOnly(7, 0), DateTimeKind.Local).ToUniversalTime();

        var first = await api.PunchAtAsync(new PunchRequest("Reception 1", Code: card.Code), at);
        var again = await api.PunchAtAsync(new PunchRequest("Reception 1", Code: card.Code), at.AddMinutes(1));
        var leaving = await api.PunchAtAsync(new PunchRequest("Reception 1", Code: card.Code), at.AddHours(8));

        Assert.Equal((PunchOutcome.Recorded, PunchDirection.In), (first.Outcome, first.Punch!.Direction));
        Assert.Equal((PunchOutcome.SamePunch, first.Punch.Id), (again.Outcome, again.Punch!.Id));
        Assert.Equal((PunchOutcome.Recorded, PunchDirection.Out), (leaving.Outcome, leaving.Punch!.Direction));
        Assert.Equal(PunchOutcome.UnknownCard, (await api.PunchAsync(new PunchRequest("Reception 1", Code: "TFS-NOBODY"))).Outcome);
        var dismissed = (await api.GetEmployeeAsync(9)).NationalNo;
        Assert.Equal(PunchOutcome.StaffInactive, (await api.PunchAsync(new PunchRequest("Reception 1", NationalNo: dismissed))).Outcome);
    }

    [Fact]
    public async Task Last_months_payroll_is_a_draft_with_every_part_and_paying_it_records_the_salaries()
    {
        var draft = await api.GetPayrollAsync(LastMonth.Year, LastMonth.Month);

        Assert.Equal(PayrollStatus.Draft, draft.Status);
        Assert.Contains(draft.Lines, l => l.OvertimePay > 0);
        Assert.Contains(draft.Lines, l => l.Allowance > 0);
        Assert.Contains(draft.Lines, l => l.Bonuses > 0);
        Assert.Contains(draft.Lines, l => l.Deductions > 0);
        Assert.Contains(draft.Lines, l => l.AbsenceDeduction > 0);
        Assert.Contains(draft.Lines, l => l.UnpaidLeaveDeduction > 0);
        Assert.Contains(draft.Lines, l => l.EmployedDays < l.DaysInMonth);
        foreach (var notice in new[]
        {
            PayrollNotice.SalaryNotSet, PayrollNotice.StartedMidMonth, PayrollNotice.AbsenceNotReviewed, PayrollNotice.OvertimeAwaitsDecision,
            PayrollNotice.MissingOut,
        })
        {
            Assert.Contains(draft.Lines, l => l.Notices.Contains(notice));
        }

        var payslip = await api.GetPayslipAsync(LastMonth.Year, LastMonth.Month, draft.Lines[0].StaffId);
        Assert.Equal((draft.Lines[0].StaffId, draft.Lines[0].Net), (payslip.Line.StaffId, payslip.Line.Net));

        var paid = await api.PayPayrollAsync(LastMonth.Year, LastMonth.Month, new PayPayrollRequest());
        Assert.Equal(PayrollStatus.Paid, paid.Status);
        var salaries = await api.GetExpensesAsync(api.Today, api.Today);
        Assert.Contains(salaries, x => x.Id == paid.ExpenseId && x.Amount == paid.TotalNet && x.IsFromPayroll);
        var twice = await Assert.ThrowsAsync<GymApiException>(() => api.PayPayrollAsync(LastMonth.Year, LastMonth.Month, new PayPayrollRequest()));
        Assert.Equal((HttpStatusCode.Conflict, "payroll_paid"), (twice.StatusCode, twice.Code));
        Assert.Equal(2, (await api.GetPayrollsAsync()).Count(p => p.Status == PayrollStatus.Paid));
    }

    [Fact]
    public async Task Profit_is_revenue_minus_expenses_and_the_months_add_up()
    {
        var from = LastMonth.AddMonths(-1);

        var report = await api.GetProfitReportAsync(from, api.Today);

        Assert.True(report.ExpensesByCategory.Count >= 5);
        Assert.Contains(report.ExpensesByCategory, c => c.NameEn == "Salaries");
        Assert.True(report.Revenue > 0);
        Assert.Equal(report.Revenue - report.Expenses, report.Profit);
        Assert.Equal(report.Revenue, report.ByMonth.Sum(m => m.Revenue));
        Assert.Equal(report.Expenses, report.ByMonth.Sum(m => m.Expenses));
        Assert.Equal(7, (await api.GetExpenseCategoriesAsync()).Count);
    }

    [Fact]
    public async Task Penalties_suggest_the_next_step_and_a_dismissal_ends_the_employment()
    {
        var overview = await api.GetPenaltyOverviewAsync();

        var reminded = overview.Single(s => s.StaffId == 12);
        Assert.Equal((PenaltyStep.SecondWarning, PenaltyStep.Deduction), (reminded.LastStep, reminded.SuggestedStep));
        Assert.NotEmpty(reminded.Notices);
        var dismissed = overview.Single(s => s.StaffId == 9);
        Assert.Equal(PenaltyStep.Dismissal, dismissed.LastStep);
        Assert.Null(dismissed.SuggestedStep);

        await api.CreatePenaltyAsync(new CreatePenaltyRequest(17, PenaltyStep.Dismissal, api.Today, "Test"));
        var ended = await api.GetEmployeeAsync(17);
        Assert.False(ended.Staff.IsActive);
        Assert.Equal(api.Today, ended.EndedOn);
    }

    [Fact]
    public async Task Reception_may_do_everything_by_default_and_finance_cannot_be_granted()
    {
        var permissions = await api.GetPermissionsAsync();

        Assert.Equal(PermissionNames.Reception, permissions.Select(p => p.Name));
        Assert.All(permissions, p => Assert.True(p.Allowed));
        Assert.True(PermissionNames.Allows(StaffRole.Reception, permissions, PermissionNames.StaffAttendance));
        Assert.False(PermissionNames.Allows(StaffRole.Cashier, permissions, PermissionNames.CheckIn));
        var finance = await Assert.ThrowsAsync<GymApiException>(() =>
            api.SetPermissionsAsync(new SetPermissionsRequest(StaffRole.Reception, [new PermissionSetting("payroll", true)])));
        Assert.Equal("invalid_permission", finance.Code);

        var changed = await api.SetPermissionsAsync(new SetPermissionsRequest(StaffRole.Reception, [new PermissionSetting(PermissionNames.MembersQr, false)]));
        Assert.False(PermissionNames.Allows(StaffRole.Reception, changed, PermissionNames.MembersQr));
        Assert.True(PermissionNames.Allows(StaffRole.Admin, changed, PermissionNames.MembersQr));
    }
}
