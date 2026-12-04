using System.Net;
using Gym.Client;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// H1 on the real API and PostgreSQL: the seeded positions, the kiosk, a month of attendance into a payroll that is paid
/// as a Salaries expense, corrections, leave, penalties, permissions, fingerprints and profit (docs/PLAN.md "HR, attendance
/// and finance (H1)"). The business clock is UTC.
/// </summary>
public sealed class HrFlowTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    private static DateTimeOffset At(int month, int day, int hour, int minute = 0) => new(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_owners_positions_shifts_and_expense_categories_are_seeded()
    {
        var admin = await fx.AdminAsync();

        var positions = await admin.GetPositionsAsync();
        Assert.Equal(PositionCodes.All.Order(), positions.Select(p => p.Code!).Order());
        Assert.True(positions.Single(p => p.Code == PositionCodes.HeadTrainer).SalaryNotSet);
        Assert.True(positions.Single(p => p.Code == PositionCodes.Waiter).Terms!.SalaryNotSet);
        Assert.Equal(143, positions.Single(p => p.Code == PositionCodes.Trainer).Terms!.MonthlyHours);
        Assert.Equal(208, positions.Single(p => p.Code == PositionCodes.Cleaning).Terms!.MonthlyHours);
        var shifts = await admin.GetWorkShiftsAsync();
        Assert.Equal(3, shifts.Count(s => s.Group == ShiftGroup.Trainers));
        Assert.Equal(2, shifts.Count(s => s.Group == ShiftGroup.Staff));
        Assert.Equal(ExpenseCategoryCodes.All.Order(), (await admin.GetExpenseCategoriesAsync()).Where(c => c.Code is not null).Select(c => c.Code!).Order());
        Assert.Equal(new HrSettingsDto(new TimeOnly(7, 0), new TimeOnly(23, 0)), await admin.GetHrSettingsAsync());

        // Staff made without a position get their type's position.
        var owner = (await admin.GetEmployeesAsync()).Single(e => e.Staff.Username == ApiFactory.AdminUsername);
        Assert.Equal(positions.Single(p => p.Code == PositionCodes.Administrator).Id, owner.PositionId);
        var trainer = await admin.CreateStaffAsync(new CreateStaffRequest("Trainer " + Guid.NewGuid().ToString("N")[..6], StaffType.ClubTrainer));
        Assert.Equal(positions.Single(p => p.Code == PositionCodes.Trainer).Id, trainer.PositionId);
    }

    [Fact]
    public async Task A_kiosk_scan_toggles_in_and_out_the_same_punch_within_two_minutes_and_refuses_nobody()
    {
        var admin = await fx.AdminAsync();
        var (staffId, code) = await NewEmployeeAsync(admin, PositionCodes.Bar, "Kiosk", nationalNo: "02020202021");
        fx.Time.Set(At(11, 19, 7, 1));

        var first = await fx.Anonymous().KioskPunchAsync(new PunchRequest("Admin desk", Code: code));
        fx.Time.Set(At(11, 19, 7, 2));
        var again = await fx.Anonymous().KioskPunchAsync(new PunchRequest("Admin desk", Code: code.ToLowerInvariant()));
        fx.Time.Set(At(11, 19, 15, 5));
        var leaving = await admin.PunchAsync(new PunchRequest("Reception 1", NationalNo: "٠٢٠٢٠٢٠٢٠٢١"));

        Assert.Equal((PunchOutcome.Recorded, PunchDirection.In, PunchMethod.QrCard), (first.Outcome, first.Punch!.Direction, first.Punch.Method));
        Assert.Equal((PunchOutcome.SamePunch, first.Punch.Id), (again.Outcome, again.Punch!.Id));
        Assert.Equal((PunchOutcome.Recorded, PunchDirection.Out, PunchMethod.IdCard), (leaving.Outcome, leaving.Punch!.Direction, leaving.Punch.Method));
        Assert.Equal((1, 5), (first.LateMinutes, leaving.OvertimeMinutes));
        Assert.Equal(PunchOutcome.UnknownCard, (await admin.PunchAsync(new PunchRequest("Reception 1", Code: StaffCardCode.Generate()))).Outcome);
        Assert.Equal(2, (await admin.GetPunchesAsync(new DateOnly(2026, 11, 19), new DateOnly(2026, 11, 19), staffId)).Count);

        var today = await fx.Anonymous().GetKioskTodayAsync();
        Assert.Equal(new DateOnly(2026, 11, 19), today.Date);
        Assert.Contains(today.Recent, p => p.StaffId == staffId);

        // An inactive staff member's card records nothing.
        var person = await admin.GetStaffMemberAsync(staffId);
        await admin.UpdateStaffAsync(staffId, new UpdateStaffRequest(person.FullName, person.Type, IsActive: false));
        Assert.Equal(PunchOutcome.StaffInactive, (await admin.PunchAsync(new PunchRequest("Reception 1", Code: code))).Outcome);
    }

    [Fact]
    public async Task The_kiosks_today_list_has_every_punch_of_the_day()
    {
        var admin = await fx.AdminAsync();
        var (staffId, code) = await NewEmployeeAsync(admin, PositionCodes.Waiter, "Busy day");

        // 25 scans 3 minutes apart (more than any short list): in, out, ... in.
        for (var i = 0; i < 25; i++)
        {
            await PunchAtAsync(admin, code, At(11, 25, 8).AddMinutes(3 * i));
        }

        var kiosk = await fx.Anonymous().GetKioskTodayAsync();
        var reception = await admin.GetAttendanceTodayAsync();

        Assert.Equal(new DateOnly(2026, 11, 25), kiosk.Date);
        Assert.Equal(25, kiosk.Recent.Count(p => p.StaffId == staffId));
        Assert.Equal(kiosk.Recent.Count, reception.Recent.Count);
        var latest = kiosk.Recent.First(p => p.StaffId == staffId);
        Assert.Equal((PunchDirection.In, At(11, 25, 9, 12).UtcDateTime), (latest.Direction, latest.At));
        Assert.True(kiosk.PresentCount >= 1);
    }

    [Fact]
    public async Task A_month_of_attendance_becomes_a_payroll_that_is_paid_once_as_a_salaries_expense()
    {
        var admin = await fx.AdminAsync();
        var cleaning = (await admin.GetPositionsAsync()).Single(p => p.Code == PositionCodes.Cleaning);
        // $208 for 208 hours: $1 an hour, from November.
        await admin.SetPositionTermsAsync(cleaning.Id, new SetPositionTermsRequest(new DateOnly(2026, 11, 5), 208m, 208));
        var (staffId, code) = await NewEmployeeAsync(admin, PositionCodes.Cleaning, "Payroll");
        var person = await admin.GetEmployeeAsync(staffId);
        await admin.UpdateEmploymentAsync(staffId, new UpdateEmploymentRequest(
            person.PositionId, person.ShiftId, DayOfWeek.Friday, HiredOn: new DateOnly(2026, 11, 11), EndedOn: new DateOnly(2026, 11, 15)));

        // Wed 11: a full day. Thu 12: 20 minutes late, an hour after the shift (approved). Fri 13: day off.
        // Sat 14: absent. Sun 15: unpaid leave.
        await PunchAtAsync(admin, code, At(11, 11, 7, 0));
        await PunchAtAsync(admin, code, At(11, 11, 15, 0));
        await PunchAtAsync(admin, code, At(11, 12, 7, 20));
        await PunchAtAsync(admin, code, At(11, 12, 16, 0));
        fx.Time.Set(At(12, 3, 9));
        await admin.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Unpaid, new DateOnly(2026, 11, 15), new DateOnly(2026, 11, 15), "Family"));
        var overtime = await admin.ApproveOvertimeAsync(staffId, new DateOnly(2026, 11, 12), new ApproveOvertimeRequest(Note: "Asked to stay"));
        Assert.Equal((60, 60, 0), (overtime.RecordedMinutes, overtime.PaidMinutes, overtime.UnpaidMinutes));
        await admin.CreatePayAdjustmentAsync(new SavePayAdjustmentRequest(staffId, 2026, 11, PayAdjustmentKind.Bonus, 10m, "Extra cleaning"));
        await admin.CreatePenaltyAsync(new CreatePenaltyRequest(staffId, PenaltyStep.Deduction, new DateOnly(2026, 11, 14), "Absent", DeductionAmount: 3m));

        var days = await admin.GetAttendanceDaysAsync(new DateOnly(2026, 11, 11), new DateOnly(2026, 11, 15), staffId);
        Assert.Equal(
            new[] { AttendanceDayStatus.Present, AttendanceDayStatus.Present, AttendanceDayStatus.DayOff, AttendanceDayStatus.Absent, AttendanceDayStatus.Leave },
            days.Select(d => d.Status));
        Assert.Equal((20, 60), (days[1].LateMinutes, days[1].OvertimeMinutes));
        var absence = Assert.Single(await admin.GetAbsencesAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), staffId));
        Assert.Equal((new DateOnly(2026, 11, 14), 8m, false), (absence.Date, absence.Deduction, absence.IsReviewed));

        var draft = await admin.GetPayrollAsync(2026, 11);
        var line = draft.Lines.Single(l => l.StaffId == staffId);
        Assert.Equal(PayrollStatus.Draft, draft.Status);
        Assert.Equal((5, 30, 34.67m), (line.EmployedDays, line.DaysInMonth, line.BaseSalary));
        Assert.Equal((60, 1m, 10m, 3m), (line.OvertimeMinutes, line.OvertimePay, line.Bonuses, line.PenaltyDeductions));
        Assert.Equal((1, 8m, 1, 8m), (line.AbsenceDays, line.AbsenceDeduction, line.UnpaidLeaveDays, line.UnpaidLeaveDeduction));
        Assert.Equal(34.67m + 1m + 10m - 3m - 8m - 8m, line.Net);
        Assert.Equal((1000, 2080 - 960), (line.WorkedMinutes, line.TargetMinutes));
        foreach (var notice in new[] { PayrollNotice.FewerHours, PayrollNotice.AbsenceNotReviewed, PayrollNotice.StartedMidMonth, PayrollNotice.EndedMidMonth })
        {
            Assert.Contains(notice, line.Notices);
        }

        // Justified: the absence costs nothing.
        await admin.SetAbsenceJustificationAsync(staffId, new DateOnly(2026, 11, 14), new JustifyAbsenceRequest(true, "Doctor"));
        line = (await admin.GetPayrollAsync(2026, 11)).Lines.Single(l => l.StaffId == staffId);
        Assert.Equal((0, 0m), (line.AbsenceDays, line.AbsenceDeduction));

        var paid = await admin.PayPayrollAsync(2026, 11, new PayPayrollRequest(new DateOnly(2026, 12, 1)));
        Assert.Equal(PayrollStatus.Paid, paid.Status);
        var expense = Assert.Single(await admin.GetExpensesAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1)), x => x.IsFromPayroll);
        Assert.Equal((paid.ExpenseId, paid.TotalNet, (int?)2026, (int?)11), ((long?)expense.Id, expense.Amount, expense.PayrollYear, expense.PayrollMonth));
        Assert.Equal(ExpenseCategoryCodes.Salaries, (await admin.GetExpenseCategoriesAsync()).Single(c => c.Id == expense.CategoryId).Code);

        // A paid month never changes.
        var twice = await Assert.ThrowsAsync<GymApiException>(() => admin.PayPayrollAsync(2026, 11, new PayPayrollRequest()));
        Assert.Equal((HttpStatusCode.Conflict, "payroll_paid"), (twice.StatusCode, twice.Code));
        var late = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.CreatePayAdjustmentAsync(new SavePayAdjustmentRequest(staffId, 2026, 11, PayAdjustmentKind.Bonus, 5m, "Late")));
        Assert.Equal("payroll_paid", late.Code);
        await admin.SetPositionTermsAsync(cleaning.Id, new SetPositionTermsRequest(new DateOnly(2026, 11, 1), 400m, 208));
        Assert.Equal(line.Net, (await admin.GetPayrollAsync(2026, 11)).Lines.Single(l => l.StaffId == staffId).Net);
        var fromPayroll = await Assert.ThrowsAsync<GymApiException>(() => admin.DeleteExpenseAsync(expense.Id));
        Assert.Equal("expense_from_payroll", fromPayroll.Code);

        var payslip = await admin.GetPayslipAsync(2026, 11, staffId);
        Assert.Equal((PayrollStatus.Paid, line.Net), (payslip.Status, payslip.Line.Net));
        Assert.Single(payslip.Overtime);
        Assert.Single(payslip.Leaves);
        Assert.Contains(await admin.GetPayrollsAsync(), p => p.Year == 2026 && p.Month == 11 && p.Status == PayrollStatus.Paid);
    }

    [Fact]
    public async Task Corrections_add_move_and_remove_punches_with_a_note_and_are_audited()
    {
        var admin = await fx.AdminAsync();
        var (staffId, code) = await NewEmployeeAsync(admin, PositionCodes.Chef, "Corrected");
        await PunchAtAsync(admin, code, At(11, 18, 7, 0));
        fx.Time.Set(At(11, 19, 9));

        var issues = await admin.GetAttendanceDaysAsync(new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 18), staffId, issuesOnly: true);
        Assert.Equal(AttendanceDayStatus.MissingOut, Assert.Single(issues).Status);

        var added = await admin.AddManualPunchAsync(new ManualPunchRequest(staffId, At(11, 18, 15, 0).UtcDateTime, "Forgot to scan out"));
        Assert.Equal((PunchDirection.Out, PunchMethod.Manual, true), (added.Direction, added.Method, added.IsManual));
        var inPunch = (await admin.GetPunchesAsync(new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 18), staffId)).Single(p => p.Direction == PunchDirection.In);
        var moved = await admin.MovePunchAsync(inPunch.Id, new MovePunchRequest(At(11, 18, 6, 55).UtcDateTime, "Reader was down"));
        Assert.Equal(At(11, 18, 6, 55).UtcDateTime, moved.At);
        Assert.Empty(await admin.GetAttendanceDaysAsync(new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 18), staffId, issuesOnly: true));

        await admin.VoidPunchAsync(added.Id, new VoidPunchRequest("Wrong day"));
        var noNote = await Assert.ThrowsAsync<GymApiException>(() => admin.VoidPunchAsync(inPunch.Id, new VoidPunchRequest(" ")));
        Assert.Equal("validation", noNote.Code);

        var audit = await admin.GetPunchCorrectionsAsync(staffId: staffId);
        Assert.Equal(
            new[] { PunchCorrectionAction.Removed, PunchCorrectionAction.Moved, PunchCorrectionAction.Added },
            audit.Select(c => c.Action));
        Assert.All(audit, c => Assert.Equal("Owner", c.By));
    }

    [Fact]
    public async Task Leave_counts_working_days_and_the_balance_may_go_below_zero()
    {
        var admin = await fx.AdminAsync();
        var (staffId, _) = await NewEmployeeAsync(admin, PositionCodes.Waiter, "Leave");
        await admin.SetStaffPayAsync(staffId, new SaveStaffPayRequest(ExtraLeaveDays: 2));

        // Mon 2 to Sun 22 November with the Friday off: 18 working days.
        var leave = await admin.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Annual, new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 22)));
        Assert.Equal(18, leave.Days);
        var sick = await admin.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Sick, new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 25), "Flu"));
        await admin.UploadLeaveAttachmentAsync(sick.Id, TestData.TinyJpeg, "image/jpeg");
        Assert.Equal(TestData.TinyJpeg, await admin.GetLeaveAttachmentAsync(sick.Id));
        Assert.Null(await admin.GetLeaveAttachmentAsync(leave.Id));

        var balance = Assert.Single(await admin.GetLeaveBalancesAsync(2026, staffId));
        Assert.Equal((14, 2, 18, -2, 1), (balance.PositionDays, balance.ExtraDays, balance.AnnualUsed, balance.AnnualLeft, balance.SickDays));
    }

    [Fact]
    public async Task Penalties_suggest_the_next_step_and_a_dismissal_ends_the_employment_and_the_login()
    {
        var admin = await fx.AdminAsync();
        var (reception, staff) = await fx.StaffAsync(StaffRole.Reception);
        Assert.Equal(PenaltyStep.Warning, (await admin.GetPenaltyOverviewAsync()).Single(s => s.StaffId == staff.Id).SuggestedStep);

        await admin.CreatePenaltyAsync(new CreatePenaltyRequest(staff.Id, PenaltyStep.Warning, new DateOnly(2026, 11, 2), "Late"));
        Assert.Equal(PenaltyStep.SecondWarning, (await admin.GetPenaltyOverviewAsync()).Single(s => s.StaffId == staff.Id).SuggestedStep);
        var noAmount = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.CreatePenaltyAsync(new CreatePenaltyRequest(staff.Id, PenaltyStep.Deduction, new DateOnly(2026, 11, 3), "Cash")));
        Assert.Equal("deduction_required", noAmount.Code);

        await admin.CreatePenaltyAsync(new CreatePenaltyRequest(staff.Id, PenaltyStep.Dismissal, new DateOnly(2026, 11, 4), "Theft"));
        var ended = await admin.GetEmployeeAsync(staff.Id);
        Assert.Equal((false, (DateOnly?)new DateOnly(2026, 11, 4), (string?)null), (ended.Staff.IsActive, ended.EndedOn, ended.Staff.Username));
        Assert.Null((await admin.GetPenaltyOverviewAsync()).Single(s => s.StaffId == staff.Id).SuggestedStep);
        var revoked = await Assert.ThrowsAsync<GymApiException>(() => reception.GetMeAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    [Fact]
    public async Task The_server_enforces_the_reception_permissions_and_finance_can_never_be_granted()
    {
        var admin = await fx.AdminAsync();
        var reception = await fx.ReceptionAsync();
        var (_, code) = await NewEmployeeAsync(admin, PositionCodes.Barista, "Allowed");
        Assert.All(await reception.GetPermissionsAsync(), p => Assert.True(p.Allowed));
        Assert.Equal(PunchOutcome.Recorded, (await reception.PunchAsync(new PunchRequest("Reception 1", Code: code))).Outcome);

        await admin.SetPermissionsAsync(new SetPermissionsRequest(StaffRole.Reception,
            [new PermissionSetting(PermissionNames.StaffAttendance, false), new PermissionSetting(PermissionNames.MembersCreate, false)]));
        try
        {
            var punch = await Assert.ThrowsAsync<GymApiException>(() => reception.PunchAsync(new PunchRequest("Reception 1", Code: code)));
            Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (punch.StatusCode, punch.Code));
            var create = await Assert.ThrowsAsync<GymApiException>(() => reception.NewMemberAsync());
            Assert.Equal("not_allowed", create.Code);
            Assert.False((await reception.GetPermissionsAsync()).Single(p => p.Name == PermissionNames.StaffAttendance).Allowed);

            // The admin is never limited.
            fx.Time.Advance(TimeSpan.FromMinutes(5));
            Assert.Equal(PunchOutcome.Recorded, (await admin.PunchAsync(new PunchRequest("Admin desk", Code: code))).Outcome);
            await admin.NewMemberAsync();
        }
        finally
        {
            await admin.SetPermissionsAsync(new SetPermissionsRequest(StaffRole.Reception,
                [new PermissionSetting(PermissionNames.StaffAttendance, true), new PermissionSetting(PermissionNames.MembersCreate, true)]));
        }

        var finance = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.SetPermissionsAsync(new SetPermissionsRequest(StaffRole.Reception, [new PermissionSetting("payroll", true)])));
        Assert.Equal("invalid_permission", finance.Code);
        var payroll = await Assert.ThrowsAsync<GymApiException>(() => reception.GetPayrollAsync(2026, 11));
        Assert.Equal(HttpStatusCode.Forbidden, payroll.StatusCode);
        Assert.Equal(PunchOutcome.SamePunch, (await reception.PunchAsync(new PunchRequest("Reception 1", Code: code))).Outcome);
    }

    [Fact]
    public async Task Fingerprints_identify_staff_at_the_kiosk_and_members_at_check_in()
    {
        var admin = await fx.AdminAsync();
        var reception = await fx.ReceptionAsync();
        var (staffId, _) = await NewEmployeeAsync(admin, PositionCodes.Supervisor, "Finger");
        var staffFinger = await admin.EnrollStaffFingerprintAsync(staffId, new EnrollFingerprintRequest(FingerPosition.RightIndex, "zkfinger10", [1, 2, 3], "ZK9500"));
        var again = await admin.EnrollStaffFingerprintAsync(staffId, new EnrollFingerprintRequest(FingerPosition.RightIndex, "zkfinger10", [4, 5, 6]));
        Assert.Equal(staffFinger.Id, again.Id);
        Assert.Equal(1, (await admin.GetEmployeeAsync(staffId)).FingerprintCount);
        Assert.Contains(await fx.Anonymous().GetKioskFingerprintsAsync(), t => t.Id == staffFinger.Id && t.Template.SequenceEqual(new byte[] { 4, 5, 6 }));

        var punch = await reception.PunchAsync(new PunchRequest("Reception 1", FingerprintId: staffFinger.Id));
        Assert.Equal((PunchOutcome.Recorded, PunchMethod.Fingerprint, staffId), (punch.Outcome, punch.Punch!.Method, punch.StaffId));

        var member = await reception.NewMemberAsync();
        var memberFinger = await reception.EnrollMemberFingerprintAsync(member.Id, new EnrollFingerprintRequest(FingerPosition.LeftThumb, "zkfinger10", [7, 8]));
        Assert.Equal(1, (await reception.GetMemberAsync(member.Id)).FingerprintCount);
        var door = await reception.CheckInAsync(new CheckInRequest("Reception 1", FingerprintId: memberFinger.Id));
        Assert.Equal((CheckInMethod.Fingerprint, member.Id, CheckInResult.Active), (door.Method, door.MemberId, door.Result));

        var notMine = await Assert.ThrowsAsync<GymApiException>(() => reception.DeleteFingerprintAsync(staffFinger.Id));
        Assert.Equal(HttpStatusCode.Forbidden, notMine.StatusCode);
        await reception.DeleteFingerprintAsync(memberFinger.Id);
        Assert.Empty(await reception.GetMemberFingerprintsAsync(member.Id));
        var tooBig = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.EnrollStaffFingerprintAsync(staffId, new EnrollFingerprintRequest(FingerPosition.LeftIndex, "zkfinger10", new byte[9000])));
        Assert.Equal("invalid_template", tooBig.Code);
    }

    [Fact]
    public async Task Profit_is_revenue_minus_expenses_by_month()
    {
        var admin = await fx.AdminAsync();
        // A month no other test uses.
        fx.Time.Set(new DateTimeOffset(2025, 6, 10, 9, 0, 0, TimeSpan.Zero));
        await admin.NewMemberAsync(planMonths: 1); // $20
        var rent = (await admin.GetExpenseCategoriesAsync()).Single(c => c.Code == ExpenseCategoryCodes.Rent);
        await admin.CreateExpenseAsync(new SaveExpenseRequest(rent.Id, new DateOnly(2025, 6, 1), 100m, "June rent"));
        var other = await admin.CreateExpenseCategoryAsync(new SaveExpenseCategoryRequest("Laundry", "غسيل", 8));
        var towels = await admin.CreateExpenseAsync(new SaveExpenseRequest(other.Id, new DateOnly(2025, 6, 12), 15m));
        await admin.UpdateExpenseAsync(towels.Id, new SaveExpenseRequest(other.Id, new DateOnly(2025, 6, 12), 12.5m, "Towels"));

        var report = await admin.GetProfitReportAsync(new DateOnly(2025, 6, 1), new DateOnly(2025, 6, 30));
        fx.Time.Set(TestTimeProvider.DefaultStart);

        Assert.Equal((20m, 112.5m, 20m - 112.5m), (report.Revenue, report.Expenses, report.Profit));
        Assert.Equal(new[] { "Rent", "Laundry" }, report.ExpensesByCategory.Select(c => c.NameEn));
        var october = Assert.Single(report.ByMonth);
        Assert.Equal((2025, 6, report.Profit), (october.Year, october.Month, october.Profit));
    }

    private async Task<(int StaffId, string Code)> NewEmployeeAsync(GymApiClient admin, string positionCode, string name, string? nationalNo = null)
    {
        var position = (await admin.GetPositionsAsync()).Single(p => p.Code == positionCode);
        var shift = (await admin.GetWorkShiftsAsync()).First(s => s.Group == position.ShiftGroup);
        var staff = await admin.CreateStaffAsync(new CreateStaffRequest(name + " " + Guid.NewGuid().ToString("N")[..6], StaffType.Other, PositionId: position.Id));
        Assert.Equal(position.StaffType, staff.Type);
        await admin.UpdateEmploymentAsync(staff.Id, new UpdateEmploymentRequest(position.Id, shift.Id, DayOfWeek.Friday, nationalNo, HiredOn: new DateOnly(2026, 1, 1)));
        var card = await admin.IssueAttendanceCardAsync(staff.Id);
        Assert.Equal(card.Code, (await admin.GetAttendanceCardAsync(staff.Id))!.Code);
        return (staff.Id, card.Code);
    }

    private async Task PunchAtAsync(GymApiClient client, string code, DateTimeOffset at)
    {
        fx.Time.Set(at);
        Assert.Equal(PunchOutcome.Recorded, (await client.PunchAsync(new PunchRequest("Reception 1", Code: code))).Outcome);
    }
}
