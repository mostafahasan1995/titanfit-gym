using System.Net;
using Gym.Api.Auth;
using Gym.Client;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// H2 permissions on the real API and PostgreSQL (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the seeded sets,
/// any permission (finance too) given to any position and taking effect at once, the staff overrides, the Administrator
/// position, the role as a label, every endpoint checked by permission, the audit log.
/// </summary>
public sealed class PermissionFlowTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    /// <summary>The endpoints any login may call (shared reference data, own account; the sync checks its scope inside).</summary>
    private static readonly string[] AnyLogin =
    [
        "GET /api/auth/me", "GET /api/auth/access", "POST /api/auth/change-password",
        "GET /api/plans", "GET /api/product-categories", "GET /api/products", "GET /api/products/{id:int}", "GET /api/products/by-barcode/{barcode}",
        "GET /api/settings", "GET /api/exchange-rates/current", "GET /api/hr/settings", "GET /api/work-shifts", "GET /api/schedule",
        "GET /api/permissions/catalog", "GET /api/permissions", "GET /api/sync/changes", "POST /api/sync/push",
        "GET /api/lists/pay-item-types", "GET /api/lists/leave-types", "GET /api/lists/payment-methods", "GET /api/lists/custom-fields",
        "GET /api/documents/templates", "GET /api/documents/templates/{id:int}", "GET /api/documents/placeholders", "GET /api/documents/settings",
    ];

    [Fact]
    public void Every_endpoint_names_its_permissions_unless_any_login_may_call_it()
    {
        var endpoints = fx.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        var unchecked_ = new List<string>();
        foreach (var endpoint in endpoints)
        {
            var route = "/" + endpoint.RoutePattern.RawText?.Trim('/');
            if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null || route.StartsWith("/hubs/", StringComparison.Ordinal))
            {
                continue;
            }

            // v0.8: full administrators only (Reset data): no permission can open it.
            if (endpoint.Metadata.GetMetadata<Gym.Api.Auth.AdministratorOnly>() is not null)
            {
                Assert.Equal("/api/maintenance/reset-data", route);
                continue;
            }

            var methods = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? ["*"];
            var name = methods[0] + " " + route;
            var required = endpoint.Metadata.GetOrderedMetadata<RequiredPermissions>();
            Assert.All(required.SelectMany(r => r.Names), n => Assert.True(PermissionNames.IsKnown(n), $"{name}: unknown permission '{n}'"));
            if (required.Count == 0 && !AnyLogin.Contains(name))
            {
                unchecked_.Add(name);
            }
        }

        Assert.True(unchecked_.Count == 0, "Endpoints without a permission: " + string.Join(", ", unchecked_));
    }

    [Fact]
    public async Task The_seeded_positions_carry_what_the_roles_could_do_and_the_administrator_has_everything()
    {
        var admin = await fx.AdminAsync();

        var sets = await admin.GetPositionPermissionsAsync();
        Assert.Equal(PermissionNames.ReceptionistDefaults.Order(), sets.Single(p => p.Code == PositionCodes.Receptionist).Permissions.Order());
        Assert.Equal(PermissionNames.CashierDefaults.Order(), sets.Single(p => p.Code == PositionCodes.Cashier).Permissions.Order());
        var administrator = sets.Single(p => p.Code == PositionCodes.Administrator);
        Assert.True(administrator.IsAdministrator);
        Assert.Equal(PermissionCatalog.Names, administrator.Permissions);
        Assert.Empty(sets.Single(p => p.Code == PositionCodes.Trainer).Permissions);
        Assert.Equal(PermissionCatalog.All.Count, (await admin.GetPermissionCatalogAsync()).Count);

        var refused = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.SetPositionPermissionsAsync(administrator.PositionId, new SetPositionPermissionsRequest([PermissionNames.CheckIn])));
        Assert.Equal("administrator_has_all", refused.Code);
        var unknown = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.SetPositionPermissionsAsync(sets.Single(p => p.Code == PositionCodes.Bar).PositionId, new SetPositionPermissionsRequest(["payroll"])));
        Assert.Equal("invalid_permission", unknown.Code);

        var reception = await fx.Anonymous().LoginAsync((await fx.StaffAsync(StaffRole.Reception)).Staff.Username!, ApiFactory.StaffPassword);
        Assert.True(reception.Access!.CanOpen(PermissionApp.Reception));
        Assert.False(reception.Access.CanOpen(PermissionApp.Admin));
        Assert.False(reception.Access.Allows(PermissionNames.MembersDelete));
        var owner = await fx.Anonymous().LoginAsync(ApiFactory.AdminUsername, ApiFactory.AdminPassword);
        Assert.True(owner.Access!.IsAdministrator);
    }

    [Fact]
    public async Task Any_permission_finance_included_can_be_given_to_a_position_and_applies_at_once()
    {
        var admin = await fx.AdminAsync();
        var sets = await admin.GetPositionPermissionsAsync();
        var head = sets.Single(p => p.Code == PositionCodes.HeadTrainer);
        var username = "head" + Guid.NewGuid().ToString("N")[..6];
        var staff = await admin.CreateStaffAsync(new CreateStaffRequest("Head " + username, StaffType.ClubTrainer, Username: username, Password: ApiFactory.StaffPassword, PositionId: head.PositionId));
        Assert.Null(staff.Role);
        var client = fx.Anonymous();
        var login = await client.LoginAsync(username, ApiFactory.StaffPassword);
        Assert.Empty(login.Access!.Permissions);
        await AssertForbiddenAsync(() => client.GetPayrollsAsync());

        try
        {
            // The manager gives the head trainers the Admin app and the payroll: no new login needed.
            await admin.SetPositionPermissionsAsync(head.PositionId, new SetPositionPermissionsRequest([PermissionNames.AppAdmin, PermissionNames.FinancePayroll]));
            await client.GetPayrollsAsync();
            Assert.Equal(new[] { PermissionNames.AppAdmin, PermissionNames.FinancePayroll }, (await client.GetMyAccessAsync()).Permissions);
            await AssertForbiddenAsync(() => client.GetProfitReportAsync(fx.Today.AddDays(-30), fx.Today));

            // His own overrides: the profit report added, the payroll taken away.
            await admin.SetStaffPermissionsAsync(staff.Id, new SetStaffPermissionsRequest(
                [new(PermissionNames.FinanceProfit, true), new(PermissionNames.FinancePayroll, false)]));
            await client.GetProfitReportAsync(fx.Today.AddDays(-30), fx.Today);
            await AssertForbiddenAsync(() => client.GetPayrollsAsync());
            var his = await admin.GetStaffPermissionsAsync(staff.Id);
            Assert.Equal(new[] { PermissionNames.AppAdmin, PermissionNames.FinancePayroll }, his.PositionPermissions);
            Assert.Equal(new[] { PermissionNames.AppAdmin, PermissionNames.FinanceProfit }, his.Effective.Permissions);
            Assert.Equal(2, his.Overrides.Count);
            Assert.All(his.Overrides, o => Assert.Equal("Owner", o.SetBy));

            // Salaries stay hidden without finance.pay, even with the Admin app and the staff page.
            await admin.SetPositionPermissionsAsync(head.PositionId, new SetPositionPermissionsRequest([PermissionNames.AppAdmin, PermissionNames.Positions]));
            Assert.All(await client.GetPositionsAsync(), p => Assert.Null(p.Terms));
            Assert.Contains(await admin.GetPositionsAsync(), p => p.Terms is not null);
            await AssertForbiddenAsync(() => client.GetPositionTermsAsync(head.PositionId));

            // Every change is in the audit log.
            var log = await admin.GetAuditLogAsync();
            Assert.Contains(log, a => a.Action == "permissions.position" && a.EntityId == head.PositionId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Assert.Contains(log, a => a.Action == "permissions.staff" && a.EntityId == staff.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)
                                      && a.Detail!.Contains("+finance.profit", StringComparison.Ordinal) && a.StaffName == "Owner");
        }
        finally
        {
            await admin.SetPositionPermissionsAsync(head.PositionId, new SetPositionPermissionsRequest([]));
        }
    }

    [Fact]
    public async Task The_administrator_position_makes_a_full_administrator_and_the_last_one_cannot_leave_it()
    {
        var admin = await fx.AdminAsync();
        var positions = await admin.GetPositionsAsync();
        var administrator = positions.Single(p => p.Code == PositionCodes.Administrator);
        var bar = positions.Single(p => p.Code == PositionCodes.Bar);
        var username = "boss" + Guid.NewGuid().ToString("N")[..6];
        var staff = await admin.CreateStaffAsync(new CreateStaffRequest("Boss " + username, StaffType.Other, Username: username, Password: ApiFactory.StaffPassword, PositionId: bar.Id));
        Assert.Null(staff.Role);

        await admin.UpdateEmploymentAsync(staff.Id, new UpdateEmploymentRequest(administrator.Id, null, null));
        var boss = fx.Anonymous();
        var login = await boss.LoginAsync(username, ApiFactory.StaffPassword);
        Assert.Equal(StaffRole.Admin, login.Staff.Role);
        Assert.True(login.Access!.IsAdministrator);
        await boss.GetBackupStatusAsync();

        // An override never limits a full administrator.
        await admin.SetStaffPermissionsAsync(staff.Id, new SetStaffPermissionsRequest([new(PermissionNames.Backups, false)]));
        await boss.GetBackupStatusAsync();

        // Back to the bar: an ordinary login again (signed out at once: his role changed).
        await admin.UpdateEmploymentAsync(staff.Id, new UpdateEmploymentRequest(bar.Id, null, null));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Assert.ThrowsAsync<GymApiException>(() => boss.GetMeAsync())).StatusCode);
        var again = await fx.Anonymous().LoginAsync(username, ApiFactory.StaffPassword);
        Assert.Null(again.Staff.Role);
        Assert.Empty(again.Access!.Permissions);

        // The owner is the last administrator: he cannot leave the Administrator position.
        var me = await admin.GetMeAsync();
        var last = await Assert.ThrowsAsync<GymApiException>(() => admin.UpdateEmploymentAsync(me.Id, new UpdateEmploymentRequest(bar.Id, null, null)));
        Assert.Equal("last_admin", last.Code);
    }

    [Fact]
    public async Task All_sales_lets_a_cashier_see_every_cashiers_sales_and_shifts()
    {
        var admin = await fx.AdminAsync();
        var (first, firstStaff) = await fx.StaffAsync(StaffRole.Cashier);
        var (second, _) = await fx.StaffAsync(StaffRole.Cashier);
        var product = await admin.NewProductAsync(stock: 10);
        await first.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(product.Id, 1)]));
        await second.CreateSaleAsync(new CreateSaleRequest("Cafeteria 2", [new(product.Id, 1)]));

        Assert.Single(await first.GetSalesAsync());
        await admin.SetStaffPermissionsAsync(firstStaff.Id, new SetStaffPermissionsRequest([new(PermissionNames.CafeteriaAllSales, true)]));
        Assert.True((await first.GetSalesAsync()).Count >= 2);
        Assert.True((await first.GetShiftsAsync()).Count >= 2);
    }

    private static async Task AssertForbiddenAsync(Func<Task> call)
    {
        var error = await Assert.ThrowsAsync<GymApiException>(call);
        Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (error.StatusCode, error.Code));
    }
}
