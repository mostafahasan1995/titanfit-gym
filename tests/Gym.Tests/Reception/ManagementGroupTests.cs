using Gym.Admin;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception;
using Gym.Reception.Logic;
using Gym.Tests.Cafeteria;
using Gym.UI;
using Gym.UI.Shell;
using Gym.UI.Station;

namespace Gym.Tests.Reception;

/// <summary>
/// v0.8 part 4 (owner, 2026-12-09, decision 4): the Admin pages a Reception login may open appear in the Reception app's
/// sidebar group إدارة / Management, in the Admin app's order and names; the group is hidden when nothing is granted;
/// Reset data and the Admin Members page never; a change of the permissions follows at once.
/// </summary>
public sealed class ManagementGroupTests
{
    private static readonly string[] OwnPages = ["check-in", "new-member", "members", "unpaid-visits", "private-trainers", "staff-attendance", "shift"];

    private static AccessDto Receptionist(params string[] grants) =>
        PermissionRules.Effective(StaffRole.Reception, PermissionNames.ReceptionistDefaults, grants.Select(g => new PermissionOverrideDto(g, true)).ToList());

    private static IReadOnlyList<string> Shown(AccessDto access) =>
        ReceptionApp.Definition.Pages.Where(p => ReceptionPermissions.CanOpenPage(p.Id, access)).Select(p => p.Id).ToList();

    [Fact]
    public void The_reception_pages_come_first_then_the_admin_pages_in_the_admin_order_and_names()
    {
        var pages = ReceptionApp.Definition.Pages;
        Assert.Equal(OwnPages, pages.Take(OwnPages.Length).Select(p => p.Id));
        Assert.All(pages.Take(OwnPages.Length), p => Assert.Null(p.Group));

        var management = pages.Skip(OwnPages.Length).ToList();
        var admin = AdminPages.All.Where(p => p.Id is not ("members" or "unpaid-visits" or "reset-data")).ToList();
        Assert.Equal(admin.Select(p => p.Id), management.Select(p => p.Id));
        Assert.Equal(admin.Select(p => p.Label.En), management.Select(p => p.Label.En));
        Assert.Equal(admin.Select(p => p.Label.Ar), management.Select(p => p.Label.Ar));
        Assert.Equal(admin.Select(p => (p.Title ?? p.Label).En), management.Select(p => (p.Title ?? p.Label).En));
        Assert.All(management, p => Assert.Equal(StationManagement.GroupId, p.Group?.Id));
        Assert.All(management, p => Assert.False(p.InPageScreenshots)); // shot in the Admin app; Reception shoots one in its states
        Assert.Equal(("Management", "إدارة"), (StationManagement.Group.Label.En, StationManagement.Group.Label.Ar));
        Assert.Equal(pages.Count, pages.Select(p => p.Id).Distinct().Count());
        Assert.Contains(typeof(StationManagement).Assembly, ReceptionApp.Definition.TextAssemblies);
    }

    [Fact]
    public void A_receptionist_with_nothing_extra_sees_no_management_group()
    {
        var access = Receptionist();

        Assert.Equal(OwnPages, Shown(access));
        Assert.Empty(StationManagement.Visible(access));
        var entries = Layout(access, StationManagement.GroupId);
        Assert.DoesNotContain(entries, e => e.ShowsHeader);
    }

    [Fact]
    public void Granted_admin_pages_appear_under_one_management_header_in_the_admin_order()
    {
        var access = Receptionist(PermissionNames.Reports, PermissionNames.Plans, PermissionNames.FinanceExpenses, PermissionNames.ExchangeRate);

        Assert.Equal(["plans", "expenses", "reports", "settings"], StationManagement.Visible(access));
        Assert.Equal([.. OwnPages, "plans", "expenses", "reports", "settings"], Shown(access));

        // One header, above the first granted page; the pages listed only while the group is open (the accordion).
        var pages = ReceptionApp.Definition.Pages;
        var closed = Layout(access, null);
        Assert.Equal(1, closed.Count(e => e.ShowsHeader));
        Assert.Equal("plans", pages[closed.ToList().FindIndex(e => e.ShowsHeader)].Id);
        Assert.Equal(OwnPages, pages.Where((_, i) => closed[i].ShowsItem).Select(p => p.Id));
        var open = Layout(access, StationManagement.GroupId);
        Assert.Equal([.. OwnPages, "plans", "expenses", "reports", "settings"], pages.Where((_, i) => open[i].ShowsItem).Select(p => p.Id));
    }

    [Theory]
    [InlineData(PermissionNames.Dashboard, "dashboard")]
    [InlineData(PermissionNames.Plans, "plans")]
    [InlineData(PermissionNames.Staff, "staff")]
    [InlineData(PermissionNames.StaffDelete, "staff")]
    [InlineData(PermissionNames.Positions, "positions")]
    [InlineData(PermissionNames.Schedule, "schedule")]
    [InlineData(PermissionNames.Attendance, "attendance")]
    [InlineData(PermissionNames.Overtime, "overtime")]
    [InlineData(PermissionNames.Leave, "leave")]
    [InlineData(PermissionNames.DocumentsContracts, "contracts")]
    [InlineData(PermissionNames.FinancePayroll, "payroll")]
    [InlineData(PermissionNames.FinanceAdjustments, "pay-adjustments")]
    [InlineData(PermissionNames.FinancePenalties, "penalties")]
    [InlineData(PermissionNames.FinanceExpenses, "expenses")]
    [InlineData(PermissionNames.FinanceProfit, "profit")]
    [InlineData(PermissionNames.AccountingBoxes, "cash-boxes")]
    [InlineData(PermissionNames.AccountingTransfers, "cash-collections")]
    [InlineData(PermissionNames.AccountingVouchers, "vouchers")]
    [InlineData(PermissionNames.AccountingSuppliers, "suppliers")]
    [InlineData(PermissionNames.AccountingPurchases, "purchases")]
    [InlineData(PermissionNames.AccountingDebts, "debts")]
    [InlineData(PermissionNames.AccountingRefunds, "refunds")]
    [InlineData(PermissionNames.AccountingWarehouses, "warehouses")]
    [InlineData(PermissionNames.AccountingSections, "section-profit")]
    [InlineData(PermissionNames.AccountingMonthClose, "month-close")]
    [InlineData(PermissionNames.AccountingSetup, "accounting-setup")]
    [InlineData(PermissionNames.CafeteriaItems, "cafeteria-items")]
    [InlineData(PermissionNames.Reports, "reports")]
    [InlineData(PermissionNames.ReportsWeekly, "weekly-report")]
    [InlineData(PermissionNames.Settings, "settings")]
    [InlineData(PermissionNames.ExchangeRate, "settings")]
    [InlineData(PermissionNames.Permissions, "permissions")]
    [InlineData(PermissionNames.Backups, "backups")]
    public void Each_admin_page_permission_opens_its_page_in_the_management_group(string permission, string page)
    {
        var visible = StationManagement.Visible(Receptionist(permission));

        Assert.Contains(page, visible);
        Assert.Equal(AdminPages.All.Where(p => AdminAccess.CanOpen(p.Id, Receptionist(permission)) && AdminAccess.PagePermissions.ContainsKey(p.Id)
                                                   && p.Id is not ("members" or "unpaid-visits")).Select(p => p.Id),
            visible);
    }

    [Theory]
    [InlineData(PermissionNames.FinancePay, new[] { "positions", "pay-rules" })]
    [InlineData(PermissionNames.Lists, new[] { "lists", "custom-fields" })]
    [InlineData(PermissionNames.Documents, new[] { "documents", "acceptances" })]
    [InlineData(PermissionNames.MessagesSend, new[] { "messages-send", "messages-log" })]
    [InlineData(PermissionNames.MessagesManage, new[] { "messages-templates", "messages-automatic", "messages-log", "messages-settings" })]
    public void A_permission_of_several_admin_pages_opens_them_all(string permission, string[] pages) =>
        Assert.Equal(pages, StationManagement.Visible(Receptionist(permission)));

    [Fact]
    public void Every_admin_page_permission_opens_something_and_the_others_open_nothing_here()
    {
        var adminPageNames = AdminAccess.PagePermissions.Values.SelectMany(n => n).ToHashSet(StringComparer.Ordinal);
        foreach (var name in PermissionCatalog.Names)
        {
            var visible = StationManagement.Visible(PermissionRules.Effective(null, [name], []));
            if (adminPageNames.Contains(name) && name != PermissionNames.MembersView)
            {
                Assert.NotEmpty(visible);
            }
            else
            {
                // The app permissions, the Reception and Cafeteria app permissions: their own apps (members.view: the
                // Reception app's own Members page).
                Assert.Empty(visible);
            }
        }
    }

    [Fact]
    public void Reset_data_and_the_admin_members_page_never_show_not_even_for_a_full_administrator()
    {
        var all = StationManagement.Visible(AccessDto.Administrator);

        Assert.Equal(StationManagement.Pages.Select(p => p.Id), all);
        Assert.DoesNotContain("reset-data", all);
        Assert.DoesNotContain(ReceptionApp.Definition.Pages, p => p.Id == "reset-data");
        Assert.Single(ReceptionApp.Definition.Pages, p => p.Id == "members"); // the Reception app's own
        Assert.False(StationManagement.CanOpen("reset-data", AccessDto.Administrator));
        Assert.False(StationManagement.CanOpen("check-in", AccessDto.Administrator)); // not a Management page
    }

    [Fact]
    public void A_grant_or_a_removal_follows_at_once_through_the_stations_access()
    {
        Sta.Run(() =>
        {
            var api = new SampleGymApi(new DateOnly(2026, 12, 10));
            var login = api.LoginAsync(SampleGymApi.UsernameFor(StaffRole.Reception), SampleGymApi.SamplePassword).GetAwaiter().GetResult();
            var context = new PageContext(ReceptionApp.Definition, api, api.Live, new UserSession(login), new StationSettings(), null!, isSample: true);
            var access = StationAccess.For(context);
            var changes = 0;
            access.Changed += (_, _) => changes++;
            Assert.False(ReceptionPermissions.CanOpenPage("plans", context.Session.Access));

            // The manager gives her the plans (Admin > Permissions): the PC reads it again (live PermissionsChanged / sync).
            api.SetStaffPermissionsAsync(login.Staff.Id, new SetStaffPermissionsRequest([new(PermissionNames.Plans, true)])).GetAwaiter().GetResult();
            access.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.Equal(1, changes);
            Assert.True(ReceptionPermissions.CanOpenPage("plans", context.Session.Access));
            Assert.Equal(["plans"], StationManagement.Visible(context.Session.Access));

            // Taken away: gone again.
            api.SetStaffPermissionsAsync(login.Staff.Id, new SetStaffPermissionsRequest([])).GetAwaiter().GetResult();
            access.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();
            Assert.Equal(2, changes);
            Assert.Empty(StationManagement.Visible(context.Session.Access));
        });
    }

    private static IReadOnlyList<SidebarEntry> Layout(AccessDto access, string? openGroup)
    {
        var pages = ReceptionApp.Definition.Pages;
        return SidebarLayout.Compute(
            pages.Select(p => p.Group?.Id).ToList(),
            pages.Select(p => ReceptionApp.Definition.CanOpenPage!(p.Id, access)).ToList(),
            openGroup);
    }
}
