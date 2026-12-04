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
        var terms = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.SetPositionTermsAsync(cleaning.Id, new SetPositionTermsRequest(new DateOnly(2026, 11, 1), 400m, 208)));
        Assert.Equal((HttpStatusCode.Conflict, "payroll_paid"), (terms.StatusCode, terms.Code));
        await admin.SetPositionTermsAsync(cleaning.Id, new SetPositionTermsRequest(new DateOnly(2026, 12, 1), 400m, 208)); // a later month is fine
        Assert.Equal(line.Net, (await admin.GetPayrollAsync(2026, 11)).Lines.Single(l => l.StaffId == staffId).Net);
        var fromPayroll = await Assert.ThrowsAsync<GymApiException>(() => admin.DeleteExpenseAsync(expense.Id));
        Assert.Equal("expense_from_payroll", fromPayroll.Code);

        // A deduction dated in the paid month would never be deducted, and removing one would change a paid payslip.
        var deduction = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.CreatePenaltyAsync(new CreatePenaltyRequest(staffId, PenaltyStep.Deduction, new DateOnly(2026, 11, 20), "Late", DeductionAmount: 2m)));
        Assert.Equal("payroll_paid", deduction.Code);
        var paidPenalty = (await admin.GetPenaltiesAsync(staffId)).Single(p => p.Step == PenaltyStep.Deduction);
        Assert.Equal("payroll_paid", (await Assert.ThrowsAsync<GymApiException>(() => admin.DeletePenaltyAsync(paidPenalty.Id))).Code);
        await admin.CreatePenaltyAsync(new CreatePenaltyRequest(staffId, PenaltyStep.Warning, new DateOnly(2026, 11, 20), "A warning is fine"));

        // The paid payslip keeps what it was paid with, also when the overtime approval is taken back later.
        await admin.RemoveOvertimeApprovalAsync(staffId, new DateOnly(2026, 11, 12));
        var payslip = await admin.GetPayslipAsync(2026, 11, staffId);
        Assert.Equal((PayrollStatus.Paid, line.Net), (payslip.Status, payslip.Line.Net));
        Assert.Equal(60, Assert.Single(payslip.Overtime).PaidMinutes);
        Assert.Equal(3m, Assert.Single(payslip.Penalties).DeductionValue);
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

        // A day is on one leave only.
        var overlap = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Unpaid, new DateOnly(2026, 11, 22), new DateOnly(2026, 11, 23))));
        Assert.Equal((HttpStatusCode.Conflict, "overlapping_leave"), (overlap.StatusCode, overlap.Code));
        await admin.UpdateLeaveAsync(leave.Id, new SaveLeaveRequest(staffId, LeaveType.Annual, new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 22), "Edited"));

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

    [Fact]
    public async Task A_staff_member_made_inactive_keeps_the_days_he_worked_and_his_employment_ends_that_day()
    {
        var admin = await fx.AdminAsync();
        var (staffId, code) = await NewEmployeeAsync(admin, PositionCodes.Waiter, "Leaving");
        await PunchAtAsync(admin, code, At(11, 23, 7, 0));
        await PunchAtAsync(admin, code, At(11, 23, 15, 0));
        fx.Time.Set(At(11, 24, 10));
        var person = await admin.GetStaffMemberAsync(staffId);
        await admin.UpdateStaffAsync(staffId, new UpdateStaffRequest(person.FullName, person.Type, IsActive: false));

        Assert.Equal(new DateOnly(2026, 11, 24), (await admin.GetEmployeeAsync(staffId)).EndedOn);
        var worked = (await admin.GetAttendanceDaysAsync(new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 25))).Where(d => d.StaffId == staffId).ToList();
        Assert.Equal(new[] { (new DateOnly(2026, 11, 23), AttendanceDayStatus.Present, 480), (new DateOnly(2026, 11, 24), AttendanceDayStatus.Upcoming, 0) },
            worked.Select(d => (d.Date, d.Status, d.WorkedMinutes)));
        var month = await admin.GetAttendanceMonthAsync(2026, 11);
        Assert.Equal(480, month.Rows.Single(r => r.StaffId == staffId).WorkedMinutes);

        // A last day set before stays when he is made inactive.
        var (otherId, _) = await NewEmployeeAsync(admin, PositionCodes.Waiter, "Planned");
        var other = await admin.GetEmployeeAsync(otherId);
        await admin.UpdateEmploymentAsync(otherId, new UpdateEmploymentRequest(other.PositionId, other.ShiftId, other.DayOff, HiredOn: other.HiredOn, EndedOn: new DateOnly(2026, 11, 20)));
        await admin.UpdateStaffAsync(otherId, new UpdateStaffRequest(other.Staff.FullName, other.Staff.Type, IsActive: false));
        Assert.Equal(new DateOnly(2026, 11, 20), (await admin.GetEmployeeAsync(otherId)).EndedOn);
    }

    [Fact]
    public async Task A_staff_member_made_active_again_works_on_his_position_and_shift_and_a_given_last_day_wins()
    {
        var admin = await fx.AdminAsync();
        var (staffId, code) = await NewEmployeeAsync(admin, PositionCodes.Barista, "Back");
        var before = await admin.GetEmployeeAsync(staffId);
        fx.Time.Set(At(10, 19, 9)); // Monday 19 October
        await admin.UpdateStaffAsync(staffId, new UpdateStaffRequest(before.Staff.FullName, before.Staff.Type, IsActive: false));
        Assert.Equal(new DateOnly(2026, 10, 19), (await admin.GetEmployeeAsync(staffId)).EndedOn);

        // Ticked active again two days later without a last day: no hidden end date, the same position and shift.
        fx.Time.Set(At(10, 21, 6));
        var back = await admin.UpdateStaffAsync(staffId, new UpdateStaffRequest(before.Staff.FullName, before.Staff.Type, IsActive: true));
        var employee = await admin.GetEmployeeAsync(staffId);
        Assert.True(back.IsActive);
        Assert.Equal((null, before.PositionId, before.ShiftId, before.DayOff), (employee.EndedOn, employee.PositionId, employee.ShiftId, employee.DayOff));
        await PunchAtAsync(admin, code, At(10, 21, 7, 10));
        fx.Time.Set(At(10, 21, 9));
        var today = Assert.Single(await admin.GetAttendanceDaysAsync(new DateOnly(2026, 10, 21), new DateOnly(2026, 10, 21), staffId));
        Assert.Equal((AttendanceDayStatus.Present, before.ShiftStart, 10), (today.Status, today.ShiftStart, today.LateMinutes));
        Assert.Contains((await admin.GetPayrollAsync(2026, 10)).Lines, l => l.StaffId == staffId && l.PositionId == before.PositionId);

        // A last day given in the request wins, made inactive or active.
        await admin.UpdateStaffAsync(staffId, new UpdateStaffRequest(before.Staff.FullName, before.Staff.Type, IsActive: false, EndedOn: new DateOnly(2026, 10, 30)));
        Assert.Equal(new DateOnly(2026, 10, 30), (await admin.GetEmployeeAsync(staffId)).EndedOn);
        await admin.UpdateStaffAsync(staffId, new UpdateStaffRequest(before.Staff.FullName, before.Staff.Type, IsActive: true, EndedOn: new DateOnly(2026, 12, 31)));
        Assert.Equal(new DateOnly(2026, 12, 31), (await admin.GetEmployeeAsync(staffId)).EndedOn);
        fx.Time.Set(TestTimeProvider.DefaultStart);
    }

    [Fact]
    public async Task Two_scans_at_the_same_moment_record_one_punch()
    {
        var admin = await fx.AdminAsync();
        var (staffId, code) = await NewEmployeeAsync(admin, PositionCodes.Bar, "Twice");
        fx.Time.Set(At(11, 26, 7, 0));

        var results = await Task.WhenAll(
            fx.Anonymous().KioskPunchAsync(new PunchRequest("Admin desk", Code: code)),
            admin.PunchAsync(new PunchRequest("Reception 1", Code: code)),
            fx.Anonymous().KioskPunchAsync(new PunchRequest("Admin desk", Code: code)));

        Assert.Equal(1, results.Count(r => r.Outcome == PunchOutcome.Recorded));
        Assert.Single(results.Select(r => r.Punch!.Id).Distinct());
        await using var db = fx.CreateDbContext();
        Assert.Equal(1, await db.AttendancePunches.CountAsync(p => p.StaffId == staffId));
    }

    [Fact]
    public async Task The_login_free_kiosk_answers_only_the_server_pc()
    {
        var (_, code) = await NewEmployeeAsync(await fx.AdminAsync(), PositionCodes.Bar, "Remote");
        var http = fx.CreateClient();
        http.DefaultRequestHeaders.Add(TestClientAddress.Header, "192.168.1.20");
        var otherPc = new GymApiClient(http);

        foreach (var call in new Func<Task>[]
        {
            () => otherPc.KioskPunchAsync(new PunchRequest("Somewhere", Code: code)),
            () => otherPc.GetKioskTodayAsync(),
            () => otherPc.GetKioskFingerprintsAsync(),
            () => otherPc.GetRateReminderStatusAsync(),
        })
        {
            var refused = await Assert.ThrowsAsync<GymApiException>(call);
            Assert.Equal((HttpStatusCode.Forbidden, "local_only"), (refused.StatusCode, refused.Code));
        }

        Assert.NotNull(await fx.Anonymous().GetKioskTodayAsync());
    }

    [Fact]
    public async Task Minutes_recorded_after_an_approval_wait_for_a_decision_again()
    {
        var admin = await fx.AdminAsync();
        var (staffId, code) = await NewEmployeeAsync(admin, PositionCodes.Chef, "Approved");
        await PunchAtAsync(admin, code, At(10, 5, 7, 0));
        await PunchAtAsync(admin, code, At(10, 5, 15, 30));
        await PunchAtAsync(admin, code, At(10, 6, 7, 0));
        await PunchAtAsync(admin, code, At(10, 6, 15, 30));
        fx.Time.Set(At(10, 7, 9));

        // Monday 5 October: all 30 minutes approved, then the out is corrected to 16:00 (30 more minutes, not decided yet).
        var monday = await admin.ApproveOvertimeAsync(staffId, new DateOnly(2026, 10, 5), new ApproveOvertimeRequest());
        Assert.Equal((30, false), (monday.PaidMinutes, monday.AwaitsDecision));
        var outPunch = (await admin.GetPunchesAsync(new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 5), staffId)).Single(p => p.Direction == PunchDirection.Out);
        await admin.MovePunchAsync(outPunch.Id, new MovePunchRequest(At(10, 5, 16, 0).UtcDateTime, "Left later"));
        // Tuesday: the manager approves 10 of the 30 minutes on purpose: decided.
        var tuesday = await admin.ApproveOvertimeAsync(staffId, new DateOnly(2026, 10, 6), new ApproveOvertimeRequest(10, "Only the delivery"));

        var days = await admin.GetOvertimeAsync(new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 6), staffId);
        var later = days.Single(d => d.Date == new DateOnly(2026, 10, 5));
        Assert.Equal((60, 30, 30, true), (later.RecordedMinutes, later.PaidMinutes, later.UnpaidMinutes, later.AwaitsDecision));
        Assert.Equal((10, 20, false), (tuesday.PaidMinutes, tuesday.UnpaidMinutes, tuesday.AwaitsDecision));
        var line = (await admin.GetPayrollAsync(2026, 10)).Lines.Single(l => l.StaffId == staffId);
        Assert.Contains(PayrollNotice.OvertimeAwaitsDecision, line.Notices);
    }

    [Fact]
    public async Task A_deduction_by_days_is_valued_with_the_months_pay_and_kept_when_paid()
    {
        var admin = await fx.AdminAsync();
        var supervisor = (await admin.GetPositionsAsync()).Single(p => p.Code == PositionCodes.Supervisor);
        var (staffId, _) = await NewEmployeeAsync(admin, PositionCodes.Supervisor, "Days");

        // Recorded while the salary is still 0 (not set), in a month of its own.
        fx.Time.Set(new DateTimeOffset(2027, 1, 4, 9, 0, 0, TimeSpan.Zero));
        var penalty = await admin.CreatePenaltyAsync(new CreatePenaltyRequest(staffId, PenaltyStep.Deduction, new DateOnly(2027, 1, 4), "Absent twice", DeductionDays: 1.5m));
        Assert.Equal(0m, penalty.DeductionValue);

        // The salary is set afterwards: the draft values the days with January's pay ($1 an hour, 8-hour shift).
        await admin.SetPositionTermsAsync(supervisor.Id, new SetPositionTermsRequest(new DateOnly(2027, 1, 1), 208m, 208));
        Assert.Equal(12m, (await admin.GetPayrollAsync(2027, 1)).Lines.Single(l => l.StaffId == staffId).PenaltyDeductions);
        Assert.Equal(12m, (await admin.GetPenaltiesAsync(staffId)).Single(p => p.Id == penalty.Id).DeductionValue);

        await admin.PayPayrollAsync(2027, 1, new PayPayrollRequest());
        await admin.SetPositionTermsAsync(supervisor.Id, new SetPositionTermsRequest(new DateOnly(2027, 2, 1), 416m, 208));
        Assert.Equal(12m, (await admin.GetPenaltiesAsync(staffId)).Single(p => p.Id == penalty.Id).DeductionValue);
        Assert.Equal(12m, (await admin.GetPayslipAsync(2027, 1, staffId)).Line.PenaltyDeductions);
        fx.Time.Set(TestTimeProvider.DefaultStart);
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
