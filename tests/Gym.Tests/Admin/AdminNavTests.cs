using Gym.Admin;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Tests.Admin;

/// <summary>
/// v0.8 (owner, 2026-12-09): the Admin sidebar in the owner's collapsible groups and order, every page in a group, the
/// clearer names, the Reset data page for full administrators only.
/// </summary>
public sealed class AdminNavTests
{
    [Fact]
    public void The_groups_follow_the_owners_order_and_names()
    {
        Assert.Equal(
            ["home", "members", "staff", "finance", "accounting", "cafeteria", "reports", "messages", "settings"],
            AdminNav.Layout.Select(g => g.Group.Id));
        Assert.Equal(
            ["الرئيسية", "الأعضاء والاشتراكات", "الموظفون", "الرواتب والمالية", "المحاسبة", "الكافتيريا والمخزون", "التقارير", "الرسائل", "الإعدادات"],
            AdminNav.Layout.Select(g => g.Group.Label.Ar));
        Assert.Equal(
            ["Home", "Members & subscriptions", "Staff", "Payroll & finance", "Accounting", "Cafeteria & stock", "Reports", "Messages", "Settings"],
            AdminNav.Layout.Select(g => g.Group.Label.En));
    }

    [Fact]
    public void Every_admin_page_is_in_one_group_and_the_groups_are_runs_in_order()
    {
        var pages = AdminApp.Definition.Pages;
        Assert.All(pages, p => Assert.NotNull(p.Group));
        Assert.Equal(pages.Count, pages.Select(p => p.Id).Distinct().Count());
        Assert.Equal(AdminNav.Layout.SelectMany(g => g.Pages), pages.Select(p => p.Id));

        // Each group is one run (its header shows once), in the layout's order.
        var runs = pages.Select(p => p.Group!.Id).Aggregate(new List<string>(), (list, id) =>
        {
            if (list.Count == 0 || list[^1] != id)
            {
                list.Add(id);
            }

            return list;
        });
        Assert.Equal(AdminNav.Layout.Select(g => g.Group.Id), runs);
        Assert.Equal("dashboard", pages[0].Id); // the first page after login
    }

    [Fact]
    public void The_owners_pages_are_in_their_groups()
    {
        string[] Of(NavGroup group) => AdminApp.Definition.Pages.Where(p => p.Group == group).Select(p => p.Id).ToArray();

        Assert.Equal(["dashboard"], Of(AdminNav.Home));
        Assert.Equal(["members", "unpaid-visits", "plans"], Of(AdminNav.Members));
        Assert.Equal(["staff", "positions", "schedule", "attendance", "overtime", "leave", "contracts"], Of(AdminNav.Staff));
        Assert.Equal(["payroll", "pay-adjustments", "pay-rules", "penalties", "expenses", "profit"], Of(AdminNav.Finance));
        Assert.Equal(["cash-boxes", "cash-collections", "vouchers", "suppliers", "purchases", "debts", "refunds", "warehouses", "section-profit", "month-close", "accounting-setup"], Of(AdminNav.Accounting));
        Assert.Equal(["cafeteria-items"], Of(AdminNav.Cafeteria));
        Assert.Equal(["reports", "weekly-report"], Of(AdminNav.Reports));
        Assert.Equal(["messages-send", "messages-templates", "messages-automatic", "messages-log", "messages-settings"], Of(AdminNav.Messages));
        Assert.Equal(
            ["settings", "permissions", "lists", "custom-fields", "documents", "acceptances", "backups", ResetDataPage.Id],
            Of(AdminNav.Settings));
    }

    [Fact]
    public void A_page_without_a_group_or_a_group_naming_no_page_is_refused()
    {
        var pages = AdminApp.Definition.Pages.Select(p => p with { Group = null }).ToList();
        var extra = new ShellPage("later", UiIcons.Box, new LocalText("Later", "لاحقًا"), _ => throw new InvalidOperationException());

        Assert.Contains("later", Assert.Throws<InvalidOperationException>(() => AdminNav.Arrange([.. pages, extra])).Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => AdminNav.Arrange(pages.Where(p => p.Id != "plans").ToList()));
        Assert.Equal(pages.Count, AdminNav.Arrange(pages).Count);
    }

    [Fact]
    public void The_clearer_names_are_used_in_both_languages()
    {
        var pages = AdminApp.Definition.Pages.ToDictionary(p => p.Id);

        Assert.Equal(("Currency & exchange rate", "العملة وسعر الصرف"), (pages["settings"].Label.En, pages["settings"].Label.Ar));
        Assert.Equal(NavText.CurrencyRateTitle, pages["settings"].Title);
        Assert.Equal("Bonuses & deductions", pages["pay-adjustments"].Label.En);
        Assert.Equal("Items & stock", pages["cafeteria-items"].Label.En);
        Assert.Equal(("Reset data", "تصفير البيانات"), (pages[ResetDataPage.Id].Label.En, pages[ResetDataPage.Id].Label.Ar));
        Assert.Empty(LocalTextAudit.FindProblems(typeof(NavText).Assembly).Where(p => p.StartsWith("NavText.", StringComparison.Ordinal)));
        Assert.Equal(AdminNav.Settings, AdminNav.GroupOf(ResetDataPage.Id));
        Assert.Null(AdminNav.GroupOf("no-such-page"));
    }

    [Fact]
    public void Reset_data_is_shown_to_full_administrators_only()
    {
        Assert.True(AdminAccess.CanOpen(ResetDataPage.Id, AccessDto.Administrator));
        Assert.False(AdminAccess.CanOpen(ResetDataPage.Id, new AccessDto(false, PermissionCatalog.Names)));
        Assert.False(AdminAccess.CanOpen(ResetDataPage.Id, new AccessDto(false, [PermissionNames.Backups, PermissionNames.Settings])));
    }

    [Fact]
    public void A_group_without_a_page_the_login_may_open_has_no_header()
    {
        // A supervisor: dashboard, reports, weekly report, schedule, attendance, leave (H2 sample position).
        var access = new AccessDto(false, [PermissionNames.AppAdmin, PermissionNames.Dashboard, PermissionNames.Reports, PermissionNames.ReportsWeekly,
            PermissionNames.Attendance, PermissionNames.Schedule, PermissionNames.Leave]);
        var pages = AdminApp.Definition.Pages;
        var entries = SidebarLayout.Compute(pages.Select(p => p.Group?.Id).ToList(), pages.Select(p => AdminAccess.CanOpen(p.Id, access)).ToList(), "staff");

        var headers = pages.Where((p, i) => entries[i].ShowsHeader).Select(p => p.Group!.Id);
        Assert.Equal(["home", "staff", "reports"], headers);
        Assert.Equal(["schedule", "attendance", "leave"], pages.Where((p, i) => entries[i].ShowsItem).Select(p => p.Id));
    }
}
