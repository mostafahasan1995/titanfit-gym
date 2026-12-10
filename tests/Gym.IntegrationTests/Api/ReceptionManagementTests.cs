using System.Net;
using Gym.Client;
using Gym.IntegrationTests.Sync;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// v0.8 part 4 (owner, 2026-12-09, decision 4) on the real API and PostgreSQL: a Reception login given Admin pages by the
/// manager (plans, reports, a finance page, an HR page) can call what those pages need, without <c>app.admin</c>; taken
/// away, the calls are refused at once (403). On a real Reception PC the Management pages talk to the server through the
/// station's own login (also after an offline login), and say "offline" while the server cannot be reached.
/// </summary>
public sealed class ReceptionManagementTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_receptionist_given_admin_pages_can_use_them_and_loses_them_at_once()
    {
        var admin = await fx.AdminAsync();
        var (reception, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var from = fx.Today.AddDays(-30);
        Assert.False((await reception.GetMyAccessAsync()).Allows(PermissionNames.AppAdmin));

        // Before: the reception scope only.
        await AssertForbiddenAsync(() => reception.CreatePlanAsync(new SavePlanRequest(11, 5m)));
        await AssertForbiddenAsync(() => reception.GetSubscriptionReportAsync(from, fx.Today));
        await AssertForbiddenAsync(() => reception.GetWeeklyReportAsync(fx.Today));
        await AssertForbiddenAsync(() => reception.GetExpensesAsync(from, fx.Today));
        await AssertForbiddenAsync(() => reception.GetEmployeesAsync());
        await AssertForbiddenAsync(() => reception.GetOvertimeAsync(from, fx.Today));
        await AssertForbiddenAsync(() => reception.GetPayrollsAsync());

        await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest(
        [
            new(PermissionNames.Plans, true), new(PermissionNames.Reports, true), new(PermissionNames.ReportsWeekly, true),
            new(PermissionNames.FinanceExpenses, true), new(PermissionNames.Attendance, true), new(PermissionNames.FinanceAdjustments, true),
        ]));
        PlanDto? plan = null;
        try
        {
            // Plans & prices: add and change a plan (the Management page's calls).
            plan = await reception.CreatePlanAsync(new SavePlanRequest(11, 5m));
            Assert.Equal(6m, (await reception.UpdatePlanAsync(plan.Id, new SavePlanRequest(11, 6m))).Price);

            // Reports and the weekly report.
            await reception.GetSubscriptionReportAsync(from, fx.Today);
            await reception.GetSalesReportAsync(from, fx.Today);
            await reception.GetAttendanceReportAsync(from, fx.Today);
            await reception.GetWeeklyReportAsync(fx.Today);

            // Expenses (finance): the categories, the list, a new expense.
            var category = (await reception.GetExpenseCategoriesAsync()).First();
            var expense = await reception.CreateExpenseAsync(new SaveExpenseRequest(category.Id, fx.Today, 12m, "Light bulbs"));
            Assert.Contains(await reception.GetExpensesAsync(fx.Today, fx.Today), e => e.Id == expense.Id);

            // Attendance (HR): the staff list of its filters and the overtime next to the days, without app.admin; salaries
            // stay hidden without finance.pay.
            var employees = await reception.GetEmployeesAsync();
            Assert.Contains(employees, e => e.Staff.Id == receptionist.Id);
            Assert.All(employees, e => Assert.Equal(0m, e.Pay.MonthlyAllowance));
            await reception.GetAttendanceDaysAsync(from, fx.Today);
            await reception.GetOvertimeAsync(from, fx.Today);
            await AssertForbiddenAsync(() => reception.CreateOvertimeRequestAsync(new CreateOvertimeRequest(receptionist.Id, fx.Today, new TimeOnly(18, 0), new TimeOnly(19, 0))));

            // Bonuses & deductions: which months are paid, without the payroll's totals.
            Assert.All(await reception.GetPayrollsAsync(), p => Assert.Equal(0m, p.TotalNet));
            await AssertForbiddenAsync(() => reception.GetPayrollAsync(fx.Today.Year, fx.Today.Month));

            // Still not the rest: Reset data, the payroll, permissions.
            await AssertForbiddenAsync(() => reception.ResetDataAsync(new ResetDataRequest(ApiFactory.StaffPassword)));
            await AssertForbiddenAsync(() => reception.GetPositionPermissionsAsync());
        }
        finally
        {
            await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([]));
        }

        // Taken away: refused at once, no new login needed.
        await AssertForbiddenAsync(() => reception.UpdatePlanAsync(plan!.Id, new SavePlanRequest(11, 7m)));
        await AssertForbiddenAsync(() => reception.GetSubscriptionReportAsync(from, fx.Today));
        await AssertForbiddenAsync(() => reception.GetExpensesAsync(from, fx.Today));
        await AssertForbiddenAsync(() => reception.GetEmployeesAsync());
        await AssertForbiddenAsync(() => reception.GetOvertimeAsync(from, fx.Today));
        await AssertForbiddenAsync(() => reception.GetPayrollsAsync());
        await admin.UpdatePlanAsync(plan!.Id, new SavePlanRequest(11, 6m, IsActive: false));
    }

    [Fact]
    public async Task Each_admin_page_reads_its_lists_with_its_own_permission_only()
    {
        var admin = await fx.AdminAsync();
        var (reception, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var from = fx.Today.AddDays(-7);

        // The page's own permission is enough for the lists it shows (before v0.8 part 4 they needed app.admin).
        var pages = new (string Permission, Func<Task> Load)[]
        {
            (PermissionNames.Schedule, async () => { await reception.GetEmployeesAsync(); await reception.GetScheduleAsync(from, fx.Today); }),
            (PermissionNames.Overtime, async () => { await reception.GetEmployeesAsync(); await reception.GetOvertimeAsync(from, fx.Today); }),
            (PermissionNames.Leave, async () => { await reception.GetEmployeesAsync(); await reception.GetLeavesAsync(from, fx.Today); }),
            (PermissionNames.FinancePenalties, async () => { await reception.GetEmployeesAsync(); await reception.GetPositionsAsync(); await reception.GetPenaltiesAsync(); }),
            (PermissionNames.FinancePay, async () => { await reception.GetEmployeesAsync(); await reception.GetPositionsAsync(); await reception.GetPayRulesAsync(); }),
            (PermissionNames.Staff, async () => { await reception.GetEmployeesAsync(); await reception.GetPositionsAsync(); await reception.GetStaffAsync(); }),
            (PermissionNames.StaffDelete, async () => { await reception.GetEmployeesAsync(); await reception.GetRatingsAsync(receptionist.Id); }),
            (PermissionNames.Permissions, async () => { await reception.GetEmployeesAsync(); await reception.GetPositionPermissionsAsync(); }),
            (PermissionNames.DocumentsContracts, async () => { await reception.GetStaffAsync(); await reception.GetStaffContractsAsync(); }),
            (PermissionNames.Documents, async () => { await reception.GetStaffAsync(); await reception.GetDocumentTemplatesAsync(); }),
            (PermissionNames.Dashboard, async () =>
            {
                await reception.GetDashboardAsync();
                await reception.GetSubscriptionReportAsync(from, fx.Today);
                await reception.GetSalesReportAsync(from, fx.Today);
                await reception.GetStaffAsync();
                await reception.GetPositionsAsync();
            }),
        };

        foreach (var (permission, load) in pages)
        {
            await AssertForbiddenAsync(load);
            await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([new(permission, true)]));
            try
            {
                await load();
                output.WriteLine($"{permission}: the page's lists load");
            }
            finally
            {
                await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([]));
            }

            await AssertForbiddenAsync(load);
        }
    }

    [Fact]
    public async Task On_a_reception_pc_the_management_pages_use_the_server_and_need_it()
    {
        var admin = await fx.AdminAsync();
        var (_, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([new(PermissionNames.Plans, true)]));
        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception M");
        try
        {
            await station.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.True((await station.Api.GetMyAccessAsync()).Allows(PermissionNames.Plans)); // the sidebar's rule, from the PC's copy

            // The Plans page on the server's API: the new plan is the server's at once (not queued on the PC).
            var plan = await station.Api.Server.CreatePlanAsync(new SavePlanRequest(13, 8m));
            Assert.Contains(await admin.GetPlansAsync(), p => p.Id == plan.Id && p.Days == 13);
            Assert.Equal(0, station.Api.Sync.PendingCount);

            // Server unreachable: the call fails as a connection failure (the page shows "Needs a connection to the server");
            // the PC's own work goes on from its copy.
            station.Offline = true;
            var offline = await Assert.ThrowsAnyAsync<Exception>(() => station.Api.Server.GetPlansAsync());
            Assert.True(offline is HttpRequestException or GymApiException { Code: "offline" } or TaskCanceledException, offline.ToString());
            Assert.False(station.Api.Sync.IsOnline);
            Assert.NotEmpty(await station.Api.GetPlansAsync());

            // An offline login on the PC: back online, the page's first call signs in on the server by itself.
            station.Api.Logout();
            await station.Api.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            Assert.True(string.IsNullOrEmpty(station.Api.AccessToken));
            station.Offline = false;
            Assert.Contains(await station.Api.Server.GetPlansAsync(), p => p.Id == plan.Id);
            Assert.False(string.IsNullOrEmpty(station.Api.AccessToken));

            // Taken away: the server refuses the page's change (403 as it is), and the PC's copy no longer opens the page.
            await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([]));
            var refused = await Assert.ThrowsAsync<GymApiException>(() => station.Api.Server.UpdatePlanAsync(plan.Id, new SavePlanRequest(13, 9m)));
            Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (refused.StatusCode, refused.Code));
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.False((await station.Api.GetMyAccessAsync()).Allows(PermissionNames.Plans));
            await admin.UpdatePlanAsync(plan.Id, new SavePlanRequest(13, 8m, IsActive: false));
        }
        finally
        {
            station.Offline = false;
            await admin.SetStaffPermissionsAsync(receptionist.Id, new SetStaffPermissionsRequest([]));
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    private static async Task AssertForbiddenAsync(Func<Task> call)
    {
        var error = await Assert.ThrowsAsync<GymApiException>(call);
        Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (error.StatusCode, error.Code));
    }
}
