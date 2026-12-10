using System.Security.Claims;
using Gym.Api.Auth;
using Gym.Api.Live;
using Gym.Infrastructure.Storage;

namespace Gym.Api.Endpoints;

/// <summary>
/// HR, attendance and finance (H1, docs/PLAN.md "HR, attendance and finance (H1)"), checked by permission since H2: each
/// page's own (staff, positions, schedule, attendance, overtime, leave, finance.*), any of which can be given to any
/// position; salaries are shown only with <c>finance.pay</c>. The kiosk needs <c>staff-attendance</c>; the kiosk on the
/// server PC works without a login from that PC only. Also the permissions of H2.
/// </summary>
internal static class HrEndpoints
{
    public static void MapHrEndpoints(this RouteGroupBuilder api)
    {
        MapSetUp(api);
        MapAttendance(api);
        MapLeaveAndPenalties(api);
        MapPayrollAndFinance(api);
        MapPermissionsAndFingerprints(api);
    }

    private static void MapSetUp(RouteGroupBuilder api)
    {
        var hr = api.MapGroup("/hr").WithTags("HR");
        hr.MapGet("/settings", (HrService service, CancellationToken ct) => service.GetSettingsAsync(ct)).RequireAuthorization(Policies.AnyStaff);
        hr.MapPut("/settings", (HrSettingsDto request, HrService service, CancellationToken ct) => service.UpdateSettingsAsync(request, ct))
            .RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Positions);

        // Positions: their pay terms (salaries) only with finance.pay (H2).
        var positions = api.MapGroup("/positions").WithTags("HR").RequireAuthorization(Policies.AnyStaff);
        positions.MapGet("/", async (bool? includeInactive, HttpContext http, HrService service, CancellationToken ct) =>
            WithoutPayUnless(await http.AllowsAsync(PermissionNames.FinancePay), await service.ListPositionsAsync(includeInactive ?? false, ct)))
            .RequirePermission(Readers.Positions);
        positions.MapPost("/", async (SavePositionRequest request, HttpContext http, HrService service, CancellationToken ct) =>
        {
            var position = WithoutPayUnless(await http.AllowsAsync(PermissionNames.FinancePay), [await service.CreatePositionAsync(request, ct)])[0];
            return Results.Created($"/api/positions/{position.Id}", position);
        }).RequirePermission(PermissionNames.Positions);
        positions.MapPut("/{id:int}", async (int id, SavePositionRequest request, HttpContext http, HrService service, LiveUpdates live, CancellationToken ct) =>
        {
            var position = await service.UpdatePositionAsync(id, request, ct);
            await live.PermissionsChangedAsync(positionId: id);
            return WithoutPayUnless(await http.AllowsAsync(PermissionNames.FinancePay), [position])[0];
        }).RequirePermission(PermissionNames.Positions);
        positions.MapGet("/{id:int}/terms", (int id, HrService service, CancellationToken ct) => service.ListTermsAsync(id, ct))
            .RequirePermission(PermissionNames.FinancePay);
        positions.MapPost("/{id:int}/terms", (int id, SetPositionTermsRequest request, ClaimsPrincipal user, HrService service, CancellationToken ct) =>
            service.SetTermsAsync(id, request, user.StaffId(), ct)).RequirePermission(PermissionNames.FinancePay);

        var shifts = api.MapGroup("/work-shifts").WithTags("HR").RequireAuthorization(Policies.AnyStaff);
        shifts.MapGet("/", (bool? includeInactive, HrService service, CancellationToken ct) => service.ListShiftsAsync(includeInactive ?? false, ct));
        shifts.MapPost("/", async (SaveWorkShiftRequest request, HrService service, CancellationToken ct) =>
        {
            var shift = await service.CreateShiftAsync(request, ct);
            return Results.Created($"/api/work-shifts/{shift.Id}", shift);
        }).RequirePermission(PermissionNames.Positions);
        shifts.MapPut("/{id:int}", (int id, SaveWorkShiftRequest request, HrService service, CancellationToken ct) => service.UpdateShiftAsync(id, request, ct))
            .RequirePermission(PermissionNames.Positions);

        // Employees: their pay extras only with finance.pay (H2).
        var staff = api.MapGroup("/staff").WithTags("HR").RequireAuthorization(Policies.AnyStaff);
        staff.MapGet("/hr", async (bool? includeInactive, HttpContext http, HrService service, CancellationToken ct) =>
            WithoutPayUnless(await http.AllowsAsync(PermissionNames.FinancePay), await service.ListEmployeesAsync(includeInactive ?? true, ct)))
            .RequirePermission(Readers.Staff);
        staff.MapGet("/{id:int}/hr", async (int id, HttpContext http, HrService service, CancellationToken ct) =>
            WithoutPayUnless(await http.AllowsAsync(PermissionNames.FinancePay), [await service.GetEmployeeAsync(id, ct)])[0])
            .RequirePermission(Readers.Staff);
        staff.MapPut("/{id:int}/hr", async (int id, UpdateEmploymentRequest request, HttpContext http, HrService service, LiveUpdates live, CancellationToken ct) =>
        {
            var employee = await service.UpdateEmploymentAsync(id, request, ct);
            await live.PermissionsChangedAsync(staffId: id);
            return WithoutPayUnless(await http.AllowsAsync(PermissionNames.FinancePay), [employee])[0];
        }).RequirePermission(PermissionNames.Staff);
        staff.MapPut("/{id:int}/pay", (int id, SaveStaffPayRequest request, ClaimsPrincipal user, HrService service, CancellationToken ct) =>
            service.SetPayAsync(id, request, user.StaffId(), ct)).RequirePermission(PermissionNames.FinancePay);
        staff.MapGet("/{id:int}/attendance-card", (int id, HrService service, CancellationToken ct) => service.GetCardAsync(id, ct))
            .RequirePermission(PermissionNames.Staff);
        staff.MapPost("/{id:int}/attendance-card", (int id, HrService service, CancellationToken ct) => service.IssueCardAsync(id, ct))
            .RequirePermission(PermissionNames.Staff);
        staff.MapGet("/{id:int}/fingerprints", (int id, FingerprintService service, CancellationToken ct) => service.ListAsync(id, null, ct))
            .RequirePermission(PermissionNames.Staff);
        staff.MapPost("/{id:int}/fingerprints", (int id, EnrollFingerprintRequest request, ClaimsPrincipal user, FingerprintService service, CancellationToken ct) =>
            service.EnrollStaffAsync(id, request, user.StaffId(), ct)).RequirePermission(PermissionNames.Staff);

        var schedule = api.MapGroup("/schedule").WithTags("HR").RequireAuthorization(Policies.AnyStaff);
        schedule.MapGet("/", (DateOnly from, DateOnly to, int? staffId, HrService service, CancellationToken ct) => service.ScheduleAsync(from, to, staffId, ct));
        schedule.MapPut("/{staffId:int}/{date}", (int staffId, DateOnly date, SetScheduleDayRequest request, ClaimsPrincipal user, HrService service, CancellationToken ct) =>
            service.SetScheduleDayAsync(staffId, date, request, user.StaffId(), ct)).RequirePermission(PermissionNames.Schedule);
        schedule.MapDelete("/{staffId:int}/{date}", async (int staffId, DateOnly date, HrService service, CancellationToken ct) =>
        {
            await service.ClearScheduleDayAsync(staffId, date, ct);
            return Results.NoContent();
        }).RequirePermission(PermissionNames.Schedule);
    }

    private static void MapAttendance(RouteGroupBuilder api)
    {
        var attendance = api.MapGroup("/attendance").WithTags("Attendance");
        var manage = api.MapGroup("/attendance").WithTags("Attendance").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Attendance);

        // The kiosk at reception (A, or R with the permission): a scan toggles in / out; 2 minutes later it is a new punch.
        attendance.MapPost("/punches", async (PunchRequest request, AttendanceService service, LiveUpdates live, CancellationToken ct) =>
        {
            var result = await service.PunchAsync(request, ct);
            await AnnounceAsync(result, live);
            return result;
        }).RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.StaffAttendance);
        attendance.MapGet("/today", (AttendanceService service, CancellationToken ct) => service.TodayAsync(ct))
            .RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.StaffAttendance, PermissionNames.Attendance);

        manage.MapGet("/punches", (DateOnly from, DateOnly to, int? staffId, AttendanceService service, CancellationToken ct) =>
            service.PunchesAsync(from, to, staffId, ct));
        manage.MapGet("/days", (DateOnly from, DateOnly to, int? staffId, bool? issuesOnly, AttendanceService service, CancellationToken ct) =>
            service.DaysAsync(from, to, staffId, issuesOnly ?? false, ct));
        manage.MapGet("/months/{year:int}/{month:int}", (int year, int month, AttendanceService service, CancellationToken ct) =>
            service.MonthAsync(year, month, ct));

        // Corrections with a note, audited.
        manage.MapPost("/punches/manual", (ManualPunchRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.AddManualAsync(request, user.StaffId(), ct));
        manage.MapPut("/punches/{id:long}", (long id, MovePunchRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.MoveAsync(id, request, user.StaffId(), ct));
        manage.MapPost("/punches/{id:long}/void", async (long id, VoidPunchRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
        {
            await service.VoidAsync(id, request, user.StaffId(), ct);
            return Results.NoContent();
        });
        manage.MapGet("/corrections", (DateOnly? from, DateOnly? to, int? staffId, AttendanceService service, CancellationToken ct) =>
            service.CorrectionsAsync(from, to, staffId, ct));

        // The kiosk on the server PC (Gym.Admin.exe --attendance-kiosk): no login, from the server PC itself only.
        attendance.MapPost("/kiosk/punch", async (PunchRequest request, HttpContext http, AttendanceService service, LiveUpdates live, CancellationToken ct) =>
        {
            EnsureLocal(http);
            var result = await service.PunchAsync(request, ct);
            await AnnounceAsync(result, live);
            return result;
        }).AllowAnonymous();
        attendance.MapGet("/kiosk/today", (HttpContext http, AttendanceService service, CancellationToken ct) =>
        {
            EnsureLocal(http);
            return service.TodayAsync(ct);
        }).AllowAnonymous();
        attendance.MapGet("/kiosk/fingerprints", (HttpContext http, FingerprintService service, CancellationToken ct) =>
        {
            EnsureLocal(http);
            return service.TemplatesAsync(FingerprintOwner.Staff, ct);
        }).AllowAnonymous();

        // v0.8: the photo on the kiosk card after a punch (the server PC kiosk has no login).
        attendance.MapGet("/kiosk/staff/{id:int}/photo", async (int id, HttpContext http, StaffService service, PhotoStore photos, CancellationToken ct) =>
        {
            EnsureLocal(http);
            var path = photos.GetPath(await service.GetPhotoFileAsync(id, ct));
            return path is null ? Results.NotFound() : Results.File(path, PhotoStore.ContentTypeFor(path));
        }).AllowAnonymous();

        // v0.8 part 4: the Attendance page shows the overtime next to the days, so reading it needs overtime or attendance.
        var overtime = api.MapGroup("/overtime").WithTags("Attendance").RequireAuthorization(Policies.AnyStaff);
        overtime.MapGet("/", (DateOnly from, DateOnly to, int? staffId, AttendanceService service, CancellationToken ct) =>
            service.OvertimeAsync(from, to, staffId, ct)).RequirePermission(PermissionNames.Overtime, PermissionNames.Attendance);
        overtime.MapPost("/requests", (CreateOvertimeRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.RequestOvertimeAsync(request, user.StaffId(), ct)).RequirePermission(PermissionNames.Overtime);
        overtime.MapDelete("/requests/{id:int}", async (int id, AttendanceService service, CancellationToken ct) =>
        {
            await service.DeleteOvertimeRequestAsync(id, ct);
            return Results.NoContent();
        }).RequirePermission(PermissionNames.Overtime);
        overtime.MapPut("/approvals/{staffId:int}/{date}", (int staffId, DateOnly date, ApproveOvertimeRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.ApproveOvertimeAsync(staffId, date, request, user.StaffId(), ct)).RequirePermission(PermissionNames.Overtime);
        overtime.MapDelete("/approvals/{staffId:int}/{date}", async (int staffId, DateOnly date, AttendanceService service, CancellationToken ct) =>
        {
            await service.RemoveApprovalAsync(staffId, date, ct);
            return Results.NoContent();
        }).RequirePermission(PermissionNames.Overtime);

        var absences = api.MapGroup("/absences").WithTags("Attendance").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Leave);
        absences.MapGet("/", (DateOnly from, DateOnly to, int? staffId, AttendanceService service, CancellationToken ct) =>
            service.AbsencesAsync(from, to, staffId, ct));
        absences.MapPut("/{staffId:int}/{date}", (int staffId, DateOnly date, JustifyAbsenceRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.JustifyAsync(staffId, date, request, user.StaffId(), ct));
    }

    private static void MapLeaveAndPenalties(RouteGroupBuilder api)
    {
        var leaves = api.MapGroup("/leaves").WithTags("Leave").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Leave);
        leaves.MapGet("/", (DateOnly? from, DateOnly? to, int? staffId, LeaveService service, CancellationToken ct) => service.ListAsync(from, to, staffId, ct));
        leaves.MapPost("/", async (SaveLeaveRequest request, ClaimsPrincipal user, LeaveService service, CancellationToken ct) =>
        {
            var leave = await service.CreateAsync(request, user.StaffId(), ct);
            return Results.Created($"/api/leaves/{leave.Id}", leave);
        });
        leaves.MapPut("/{id:int}", (int id, SaveLeaveRequest request, LeaveService service, CancellationToken ct) => service.UpdateAsync(id, request, ct));
        leaves.MapDelete("/{id:int}", async (int id, LeaveService service, CancellationToken ct) =>
        {
            await service.DeleteAsync(id, ct);
            return Results.NoContent();
        });

        // Body: the image bytes with Content-Type image/jpeg or image/png (max 5 MB).
        leaves.MapPut("/{id:int}/attachment", async (int id, HttpRequest request, LeaveService service, CancellationToken ct) =>
        {
            await service.SetAttachmentAsync(id, request.Body, request.ContentType, request.ContentLength, ct);
            return Results.NoContent();
        });
        leaves.MapGet("/{id:int}/attachment", async (int id, LeaveService service, CancellationToken ct) =>
        {
            var path = await service.AttachmentPathAsync(id, ct);
            return Results.File(path, Gym.Infrastructure.Storage.PhotoStore.ContentTypeFor(path));
        });
        leaves.MapGet("/balances", (int year, int? staffId, LeaveService service, CancellationToken ct) => service.BalancesAsync(year, staffId, ct));

        var penalties = api.MapGroup("/penalties").WithTags("Penalties").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.FinancePenalties);
        penalties.MapGet("/", (int? staffId, PayrollService service, CancellationToken ct) => service.PenaltiesAsync(staffId, ct));
        penalties.MapGet("/overview", (PayrollService service, CancellationToken ct) => service.OverviewAsync(ct));
        penalties.MapPost("/", async (CreatePenaltyRequest request, ClaimsPrincipal user, PayrollService service, CancellationToken ct) =>
        {
            var penalty = await service.CreatePenaltyAsync(request, user.StaffId(), ct);
            return Results.Created($"/api/penalties/{penalty.Id}", penalty);
        });
        penalties.MapDelete("/{id:int}", async (int id, PayrollService service, CancellationToken ct) =>
        {
            await service.DeletePenaltyAsync(id, ct);
            return Results.NoContent();
        });

        var adjustments = api.MapGroup("/pay-adjustments").WithTags("Payroll").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.FinanceAdjustments);
        adjustments.MapGet("/", (int year, int month, int? staffId, PayrollService service, CancellationToken ct) => service.AdjustmentsAsync(year, month, staffId, ct));
        adjustments.MapPost("/", async (SavePayAdjustmentRequest request, ClaimsPrincipal user, PayrollService service, CancellationToken ct) =>
        {
            var adjustment = await service.CreateAdjustmentAsync(request, user.StaffId(), ct);
            return Results.Created($"/api/pay-adjustments/{adjustment.Id}", adjustment);
        });
        adjustments.MapDelete("/{id:int}", async (int id, PayrollService service, CancellationToken ct) =>
        {
            await service.DeleteAdjustmentAsync(id, ct);
            return Results.NoContent();
        });
    }

    private static void MapPayrollAndFinance(RouteGroupBuilder api)
    {
        // v0.8 part 4: the Bonuses & deductions page reads the months' list for which are paid (frozen); without
        // finance.payroll its totals are left out.
        var payroll = api.MapGroup("/payroll").WithTags("Payroll").RequireAuthorization(Policies.AnyStaff);
        payroll.MapGet("/", async (HttpContext http, PayrollService service, CancellationToken ct) =>
            WithoutTotalsUnless(await http.AllowsAsync(PermissionNames.FinancePayroll), await service.ListAsync(ct)))
            .RequirePermission(PermissionNames.FinancePayroll, PermissionNames.FinanceAdjustments);
        payroll.MapGet("/{year:int}/{month:int}", (int year, int month, PayrollService service, CancellationToken ct) => service.GetAsync(year, month, ct))
            .RequirePermission(PermissionNames.FinancePayroll);
        payroll.MapPost("/{year:int}/{month:int}/pay", (int year, int month, PayPayrollRequest request, ClaimsPrincipal user, PayrollService service, CancellationToken ct) =>
            service.PayAsync(year, month, request, user.StaffId(), ct)).RequirePermission(PermissionNames.FinancePayroll);
        payroll.MapGet("/{year:int}/{month:int}/staff/{staffId:int}", (int year, int month, int staffId, PayrollService service, CancellationToken ct) =>
            service.PayslipAsync(year, month, staffId, ct)).RequirePermission(PermissionNames.FinancePayroll);

        var categories = api.MapGroup("/expense-categories").WithTags("Expenses").RequireAuthorization(Policies.AnyStaff);
        categories.MapGet("/", (bool? includeInactive, FinanceService service, CancellationToken ct) => service.CategoriesAsync(includeInactive ?? false, ct))
            .RequirePermission(PermissionNames.FinanceExpenses, PermissionNames.FinanceProfit, PermissionNames.ReportsWeekly);
        categories.MapPost("/", async (SaveExpenseCategoryRequest request, FinanceService service, CancellationToken ct) =>
        {
            var category = await service.CreateCategoryAsync(request, ct);
            return Results.Created($"/api/expense-categories/{category.Id}", category);
        }).RequirePermission(PermissionNames.FinanceExpenses);
        categories.MapPut("/{id:int}", (int id, SaveExpenseCategoryRequest request, FinanceService service, CancellationToken ct) =>
            service.UpdateCategoryAsync(id, request, ct)).RequirePermission(PermissionNames.FinanceExpenses);

        var expenses = api.MapGroup("/expenses").WithTags("Expenses").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.FinanceExpenses);
        expenses.MapGet("/", (DateOnly from, DateOnly to, int? categoryId, FinanceService service, CancellationToken ct) =>
            service.ExpensesAsync(from, to, categoryId, ct));
        expenses.MapPost("/", async (SaveExpenseRequest request, ClaimsPrincipal user, FinanceService service, CancellationToken ct) =>
        {
            var expense = await service.CreateExpenseAsync(request, user.StaffId(), ct);
            return Results.Created($"/api/expenses/{expense.Id}", expense);
        });
        expenses.MapPut("/{id:long}", (long id, SaveExpenseRequest request, FinanceService service, CancellationToken ct) =>
            service.UpdateExpenseAsync(id, request, ct));
        expenses.MapDelete("/{id:long}", async (long id, FinanceService service, CancellationToken ct) =>
        {
            await service.DeleteExpenseAsync(id, ct);
            return Results.NoContent();
        });

        api.MapGet("/reports/profit", (DateOnly from, DateOnly to, FinanceService service, CancellationToken ct) => service.ProfitAsync(from, to, ct))
            .WithTags("Reports").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.FinanceProfit);
    }

    private static void MapPermissionsAndFingerprints(RouteGroupBuilder api)
    {
        // H2: the catalog, the positions' sets and the staff overrides (permission "permissions"; audited).
        var permissions = api.MapGroup("/permissions").WithTags("Permissions").RequireAuthorization(Policies.AnyStaff);
        permissions.MapGet("/catalog", () => PermissionCatalog.All);
        permissions.MapGet("/positions", (PermissionService service, CancellationToken ct) => service.ListPositionsAsync(ct))
            .RequirePermission(PermissionNames.Permissions);
        permissions.MapPut("/positions/{id:int}", async (int id, SetPositionPermissionsRequest request, ClaimsPrincipal user, PermissionService service, LiveUpdates live, CancellationToken ct) =>
        {
            var result = await service.SetPositionAsync(id, request, user.StaffId(), ct);
            await live.PermissionsChangedAsync(positionId: id);
            return result;
        }).RequirePermission(PermissionNames.Permissions);
        permissions.MapGet("/staff/{id:int}", (int id, PermissionService service, CancellationToken ct) => service.GetStaffAsync(id, ct))
            .RequirePermission(PermissionNames.Permissions);
        permissions.MapPut("/staff/{id:int}", async (int id, SetStaffPermissionsRequest request, ClaimsPrincipal user, PermissionService service, LiveUpdates live, CancellationToken ct) =>
        {
            var result = await service.SetStaffAsync(id, request, user.StaffId(), ct);
            await live.PermissionsChangedAsync(staffId: id);
            return result;
        }).RequirePermission(PermissionNames.Permissions);

        // H1 compatibility (the H1 Permissions page until the stage 2 screen): the Receptionist position's reception names.
        permissions.MapGet("/", (PermissionService service, CancellationToken ct) => service.ListAsync(ct));
        permissions.MapPut("/", async (SetPermissionsRequest request, ClaimsPrincipal user, PermissionService service, LiveUpdates live, CancellationToken ct) =>
        {
            var result = await service.SetAsync(request, user.StaffId(), ct);
            await live.PermissionsChangedAsync();
            return result;
        }).RequirePermission(PermissionNames.Permissions);

        var members = api.MapGroup("/members").WithTags("Members").RequireAuthorization(Policies.AnyStaff);
        members.MapGet("/{id:guid}/fingerprints", (Guid id, FingerprintService service, CancellationToken ct) => service.ListAsync(null, id, ct))
            .RequirePermission(MemberEndpoints.MemberReaders);
        members.MapPost("/{id:guid}/fingerprints", async (Guid id, EnrollFingerprintRequest request, ClaimsPrincipal user, FingerprintService service, LiveUpdates live, CancellationToken ct) =>
        {
            var fingerprint = await service.EnrollMemberAsync(id, request, user.StaffId(), ct);
            await live.MemberChangedAsync(id, MemberChangeKind.Updated);
            return fingerprint;
        }).RequirePermission(PermissionNames.MembersEdit);

        var fingerprints = api.MapGroup("/fingerprints").WithTags("Fingerprints").RequireAuthorization(Policies.AnyStaff);
        fingerprints.MapDelete("/{id:long}", async (long id, HttpContext http, FingerprintService service, LiveUpdates live, CancellationToken ct) =>
        {
            var access = await http.AccessAsync();
            var removed = await service.DeleteAsync(id, access.Allows(PermissionNames.MembersEdit), access.Allows(PermissionNames.Staff), ct);
            if (removed.MemberId is { } memberId)
            {
                await live.MemberChangedAsync(memberId, MemberChangeKind.Updated);
            }

            return Results.NoContent();
        }).RequirePermission(PermissionNames.MembersEdit, PermissionNames.Staff);
        fingerprints.MapGet("/templates", (FingerprintOwner owner, FingerprintService service, CancellationToken ct) => service.TemplatesAsync(owner, ct))
            .RequirePermission(PermissionNames.AppReception, PermissionNames.Staff, PermissionNames.MembersView);
    }

    /// <summary>Positions without their pay terms unless the login has <c>finance.pay</c> (H2).</summary>
    private static IReadOnlyList<PositionDto> WithoutPayUnless(bool allowed, IReadOnlyList<PositionDto> positions) =>
        allowed ? positions : positions.Select(p => p with { Terms = null, UpcomingTerms = null }).ToList();

    /// <summary>v0.8 part 4: the payroll months without their totals unless the login has <c>finance.payroll</c>.</summary>
    private static IReadOnlyList<PayrollSummaryDto> WithoutTotalsUnless(bool allowed, IReadOnlyList<PayrollSummaryDto> months) =>
        allowed ? months : months.Select(m => m with { TotalNet = 0 }).ToList();

    /// <summary>Employees without their pay extras unless the login has <c>finance.pay</c> (H2).</summary>
    private static IReadOnlyList<EmployeeDto> WithoutPayUnless(bool allowed, IReadOnlyList<EmployeeDto> employees) =>
        allowed ? employees : employees.Select(e => e with { Pay = e.Pay with { MonthlyAllowance = 0, OvertimeMultiplier = null, ExtraLeaveDays = 0, Note = null, UpdatedBy = null, UpdatedAt = null } }).ToList();

    private static async Task AnnounceAsync(PunchResultDto result, LiveUpdates live)
    {
        if (result.Outcome == PunchOutcome.Recorded && result.Punch is { } punch)
        {
            await live.StaffPunchedAsync(punch);
        }
    }

    private static void EnsureLocal(HttpContext http)
    {
        if (!AdminEndpoints.IsFromThisPc(http.Connection))
        {
            throw new ForbiddenException("local_only", "Only the server PC itself may use the kiosk without a login.");
        }
    }
}
