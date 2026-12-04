using System.Security.Claims;
using Gym.Api.Auth;
using Gym.Api.Live;

namespace Gym.Api.Endpoints;

/// <summary>
/// HR, attendance and finance (H1, docs/PLAN.md "HR, attendance and finance (H1)"). Finance (pay, payroll, expenses,
/// profit) is Admin only and never grantable; the kiosk needs the reception permission <c>staff-attendance</c>; the
/// kiosk on the server PC works without a login from that PC only.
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
        hr.MapGet("/settings", (HrService service, CancellationToken ct) => service.GetSettingsAsync(ct)).RequireAuthorization(Policies.Reception);
        hr.MapPut("/settings", (HrSettingsDto request, HrService service, CancellationToken ct) => service.UpdateSettingsAsync(request, ct))
            .RequireAuthorization(Policies.Admin);

        var positions = api.MapGroup("/positions").WithTags("HR").RequireAuthorization(Policies.Admin);
        positions.MapGet("/", (bool? includeInactive, HrService service, CancellationToken ct) => service.ListPositionsAsync(includeInactive ?? false, ct));
        positions.MapPost("/", async (SavePositionRequest request, HrService service, CancellationToken ct) =>
        {
            var position = await service.CreatePositionAsync(request, ct);
            return Results.Created($"/api/positions/{position.Id}", position);
        });
        positions.MapPut("/{id:int}", (int id, SavePositionRequest request, HrService service, CancellationToken ct) => service.UpdatePositionAsync(id, request, ct));
        positions.MapGet("/{id:int}/terms", (int id, HrService service, CancellationToken ct) => service.ListTermsAsync(id, ct));
        positions.MapPost("/{id:int}/terms", (int id, SetPositionTermsRequest request, ClaimsPrincipal user, HrService service, CancellationToken ct) =>
            service.SetTermsAsync(id, request, user.StaffId(), ct));

        var shifts = api.MapGroup("/work-shifts").WithTags("HR");
        shifts.MapGet("/", (bool? includeInactive, HrService service, CancellationToken ct) => service.ListShiftsAsync(includeInactive ?? false, ct))
            .RequireAuthorization(Policies.Reception);
        shifts.MapPost("/", async (SaveWorkShiftRequest request, HrService service, CancellationToken ct) =>
        {
            var shift = await service.CreateShiftAsync(request, ct);
            return Results.Created($"/api/work-shifts/{shift.Id}", shift);
        }).RequireAuthorization(Policies.Admin);
        shifts.MapPut("/{id:int}", (int id, SaveWorkShiftRequest request, HrService service, CancellationToken ct) => service.UpdateShiftAsync(id, request, ct))
            .RequireAuthorization(Policies.Admin);

        var staff = api.MapGroup("/staff").WithTags("HR").RequireAuthorization(Policies.Admin);
        staff.MapGet("/hr", (bool? includeInactive, HrService service, CancellationToken ct) => service.ListEmployeesAsync(includeInactive ?? true, ct));
        staff.MapGet("/{id:int}/hr", (int id, HrService service, CancellationToken ct) => service.GetEmployeeAsync(id, ct));
        staff.MapPut("/{id:int}/hr", (int id, UpdateEmploymentRequest request, HrService service, CancellationToken ct) =>
            service.UpdateEmploymentAsync(id, request, ct));
        staff.MapPut("/{id:int}/pay", (int id, SaveStaffPayRequest request, ClaimsPrincipal user, HrService service, CancellationToken ct) =>
            service.SetPayAsync(id, request, user.StaffId(), ct));
        staff.MapGet("/{id:int}/attendance-card", (int id, HrService service, CancellationToken ct) => service.GetCardAsync(id, ct));
        staff.MapPost("/{id:int}/attendance-card", (int id, HrService service, CancellationToken ct) => service.IssueCardAsync(id, ct));
        staff.MapGet("/{id:int}/fingerprints", (int id, FingerprintService service, CancellationToken ct) => service.ListAsync(id, null, ct));
        staff.MapPost("/{id:int}/fingerprints", (int id, EnrollFingerprintRequest request, ClaimsPrincipal user, FingerprintService service, CancellationToken ct) =>
            service.EnrollStaffAsync(id, request, user.StaffId(), ct));

        var schedule = api.MapGroup("/schedule").WithTags("HR");
        schedule.MapGet("/", (DateOnly from, DateOnly to, int? staffId, HrService service, CancellationToken ct) => service.ScheduleAsync(from, to, staffId, ct))
            .RequireAuthorization(Policies.Reception);
        schedule.MapPut("/{staffId:int}/{date}", (int staffId, DateOnly date, SetScheduleDayRequest request, ClaimsPrincipal user, HrService service, CancellationToken ct) =>
            service.SetScheduleDayAsync(staffId, date, request, user.StaffId(), ct)).RequireAuthorization(Policies.Admin);
        schedule.MapDelete("/{staffId:int}/{date}", async (int staffId, DateOnly date, HrService service, CancellationToken ct) =>
        {
            await service.ClearScheduleDayAsync(staffId, date, ct);
            return Results.NoContent();
        }).RequireAuthorization(Policies.Admin);
    }

    private static void MapAttendance(RouteGroupBuilder api)
    {
        var attendance = api.MapGroup("/attendance").WithTags("Attendance");

        // The kiosk at reception (A, or R with the permission): a scan toggles in / out; 2 minutes later it is a new punch.
        attendance.MapPost("/punches", async (PunchRequest request, AttendanceService service, LiveUpdates live, CancellationToken ct) =>
        {
            var result = await service.PunchAsync(request, ct);
            await AnnounceAsync(result, live);
            return result;
        }).RequireAuthorization(Policies.Reception).RequirePermission(PermissionNames.StaffAttendance);
        attendance.MapGet("/today", (AttendanceService service, CancellationToken ct) => service.TodayAsync(ct))
            .RequireAuthorization(Policies.Reception).RequirePermission(PermissionNames.StaffAttendance);

        attendance.MapGet("/punches", (DateOnly from, DateOnly to, int? staffId, AttendanceService service, CancellationToken ct) =>
            service.PunchesAsync(from, to, staffId, ct)).RequireAuthorization(Policies.Admin);
        attendance.MapGet("/days", (DateOnly from, DateOnly to, int? staffId, bool? issuesOnly, AttendanceService service, CancellationToken ct) =>
            service.DaysAsync(from, to, staffId, issuesOnly ?? false, ct)).RequireAuthorization(Policies.Admin);
        attendance.MapGet("/months/{year:int}/{month:int}", (int year, int month, AttendanceService service, CancellationToken ct) =>
            service.MonthAsync(year, month, ct)).RequireAuthorization(Policies.Admin);

        // Corrections with a note, audited.
        attendance.MapPost("/punches/manual", (ManualPunchRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.AddManualAsync(request, user.StaffId(), ct)).RequireAuthorization(Policies.Admin);
        attendance.MapPut("/punches/{id:long}", (long id, MovePunchRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.MoveAsync(id, request, user.StaffId(), ct)).RequireAuthorization(Policies.Admin);
        attendance.MapPost("/punches/{id:long}/void", async (long id, VoidPunchRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
        {
            await service.VoidAsync(id, request, user.StaffId(), ct);
            return Results.NoContent();
        }).RequireAuthorization(Policies.Admin);
        attendance.MapGet("/corrections", (DateOnly? from, DateOnly? to, int? staffId, AttendanceService service, CancellationToken ct) =>
            service.CorrectionsAsync(from, to, staffId, ct)).RequireAuthorization(Policies.Admin);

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

        var overtime = api.MapGroup("/overtime").WithTags("Attendance").RequireAuthorization(Policies.Admin);
        overtime.MapGet("/", (DateOnly from, DateOnly to, int? staffId, AttendanceService service, CancellationToken ct) =>
            service.OvertimeAsync(from, to, staffId, ct));
        overtime.MapPost("/requests", (CreateOvertimeRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.RequestOvertimeAsync(request, user.StaffId(), ct));
        overtime.MapDelete("/requests/{id:int}", async (int id, AttendanceService service, CancellationToken ct) =>
        {
            await service.DeleteOvertimeRequestAsync(id, ct);
            return Results.NoContent();
        });
        overtime.MapPut("/approvals/{staffId:int}/{date}", (int staffId, DateOnly date, ApproveOvertimeRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.ApproveOvertimeAsync(staffId, date, request, user.StaffId(), ct));
        overtime.MapDelete("/approvals/{staffId:int}/{date}", async (int staffId, DateOnly date, AttendanceService service, CancellationToken ct) =>
        {
            await service.RemoveApprovalAsync(staffId, date, ct);
            return Results.NoContent();
        });

        var absences = api.MapGroup("/absences").WithTags("Attendance").RequireAuthorization(Policies.Admin);
        absences.MapGet("/", (DateOnly from, DateOnly to, int? staffId, AttendanceService service, CancellationToken ct) =>
            service.AbsencesAsync(from, to, staffId, ct));
        absences.MapPut("/{staffId:int}/{date}", (int staffId, DateOnly date, JustifyAbsenceRequest request, ClaimsPrincipal user, AttendanceService service, CancellationToken ct) =>
            service.JustifyAsync(staffId, date, request, user.StaffId(), ct));
    }

    private static void MapLeaveAndPenalties(RouteGroupBuilder api)
    {
        var leaves = api.MapGroup("/leaves").WithTags("Leave").RequireAuthorization(Policies.Admin);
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

        var penalties = api.MapGroup("/penalties").WithTags("Penalties").RequireAuthorization(Policies.Admin);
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

        var adjustments = api.MapGroup("/pay-adjustments").WithTags("Payroll").RequireAuthorization(Policies.Admin);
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
        var payroll = api.MapGroup("/payroll").WithTags("Payroll").RequireAuthorization(Policies.Admin);
        payroll.MapGet("/", (PayrollService service, CancellationToken ct) => service.ListAsync(ct));
        payroll.MapGet("/{year:int}/{month:int}", (int year, int month, PayrollService service, CancellationToken ct) => service.GetAsync(year, month, ct));
        payroll.MapPost("/{year:int}/{month:int}/pay", (int year, int month, PayPayrollRequest request, ClaimsPrincipal user, PayrollService service, CancellationToken ct) =>
            service.PayAsync(year, month, request, user.StaffId(), ct));
        payroll.MapGet("/{year:int}/{month:int}/staff/{staffId:int}", (int year, int month, int staffId, PayrollService service, CancellationToken ct) =>
            service.PayslipAsync(year, month, staffId, ct));

        var categories = api.MapGroup("/expense-categories").WithTags("Expenses").RequireAuthorization(Policies.Admin);
        categories.MapGet("/", (bool? includeInactive, FinanceService service, CancellationToken ct) => service.CategoriesAsync(includeInactive ?? false, ct));
        categories.MapPost("/", async (SaveExpenseCategoryRequest request, FinanceService service, CancellationToken ct) =>
        {
            var category = await service.CreateCategoryAsync(request, ct);
            return Results.Created($"/api/expense-categories/{category.Id}", category);
        });
        categories.MapPut("/{id:int}", (int id, SaveExpenseCategoryRequest request, FinanceService service, CancellationToken ct) =>
            service.UpdateCategoryAsync(id, request, ct));

        var expenses = api.MapGroup("/expenses").WithTags("Expenses").RequireAuthorization(Policies.Admin);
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
            .WithTags("Reports").RequireAuthorization(Policies.Admin);
    }

    private static void MapPermissionsAndFingerprints(RouteGroupBuilder api)
    {
        var permissions = api.MapGroup("/permissions").WithTags("Permissions");
        permissions.MapGet("/", (PermissionService service, CancellationToken ct) => service.ListAsync(ct)).RequireAuthorization(Policies.AnyStaff);
        permissions.MapPut("/", (SetPermissionsRequest request, ClaimsPrincipal user, PermissionService service, CancellationToken ct) =>
            service.SetAsync(request, user.StaffId(), ct)).RequireAuthorization(Policies.Admin);

        var members = api.MapGroup("/members").WithTags("Members").RequireAuthorization(Policies.Reception);
        members.MapGet("/{id:guid}/fingerprints", (Guid id, FingerprintService service, CancellationToken ct) => service.ListAsync(null, id, ct));
        members.MapPost("/{id:guid}/fingerprints", async (Guid id, EnrollFingerprintRequest request, ClaimsPrincipal user, FingerprintService service, LiveUpdates live, CancellationToken ct) =>
        {
            var fingerprint = await service.EnrollMemberAsync(id, request, user.StaffId(), ct);
            await live.MemberChangedAsync(id, MemberChangeKind.Updated);
            return fingerprint;
        }).RequirePermission(PermissionNames.MembersEdit);

        var fingerprints = api.MapGroup("/fingerprints").WithTags("Fingerprints").RequireAuthorization(Policies.Reception);
        fingerprints.MapDelete("/{id:long}", async (long id, ClaimsPrincipal user, FingerprintService service, LiveUpdates live, CancellationToken ct) =>
        {
            var removed = await service.DeleteAsync(id, user.Role(), ct);
            if (removed.MemberId is { } memberId)
            {
                await live.MemberChangedAsync(memberId, MemberChangeKind.Updated);
            }

            return Results.NoContent();
        }).RequirePermission(PermissionNames.MembersEdit);
        fingerprints.MapGet("/templates", (FingerprintOwner owner, FingerprintService service, CancellationToken ct) => service.TemplatesAsync(owner, ct));
    }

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
