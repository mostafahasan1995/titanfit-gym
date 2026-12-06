using System.Windows.Media;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin;

/// <summary>The "Setup" sidebar group (H2): permissions, lists, custom fields.</summary>
public static class SetupText
{
    public static LocalText Group { get; } = new("Setup", "التهيئة");
}

/// <summary>Line icons of the H2 pages (24 x 24 grid, 1.8 stroke, like <see cref="UiIcons"/>).</summary>
public static class H2Icons
{
    /// <summary>Lists: lines with bullets.</summary>
    public static Geometry List { get; } = Make("M9,6.5 H20 M9,12 H20 M9,17.5 H20 M4.5,6.5 H5 M4.5,12 H5 M4.5,17.5 H5");

    /// <summary>Custom fields: a form with a plus.</summary>
    public static Geometry Fields { get; } = Make(
        "M5.5,4 H14.5 A1.5,1.5 0 0 1 16,5.5 V11 M16,20 H5.5 A1.5,1.5 0 0 1 4,18.5 V5.5 A1.5,1.5 0 0 1 5.5,4 M7.5,8.5 H12.5 M7.5,12.5 H11 "
        + "M18.5,14 V20 M15.5,17 H21.5");

    private static Geometry Make(string pathData)
    {
        var geometry = Geometry.Parse(pathData);
        geometry.Freeze();
        return geometry;
    }
}

/// <summary>
/// H2 stage 2 (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the pay rules and the weekly report in the Finance
/// group, the Setup group (permissions, lists, custom fields), and their smoke screenshot states. Spread into
/// <see cref="AdminApp"/>; which login sees which page is in <see cref="AdminAccess"/>.
/// </summary>
internal static class AdminH2
{
    /// <summary>After the H1 finance pages (the same "Finance" group).</summary>
    public static IReadOnlyList<ShellPage> FinancePages { get; } =
    [
        new("pay-rules", UiIcons.Renew, PayRulesText.Nav, context => new PayRulesPage(context)) { Group = FinanceText.Group },
        new("weekly-report", UiIcons.Calendar, WeeklyText.Nav, context => new WeeklyReportPage(context)) { Group = FinanceText.Group },
    ];

    /// <summary>The Setup group, last in the sidebar.</summary>
    public static IReadOnlyList<ShellPage> SetupPages { get; } =
    [
        new("permissions", UiIcons.Lock, FinanceText.Permissions, context => new PermissionsPage(context)) { Group = SetupText.Group },
        new("lists", H2Icons.List, ListsText.Nav, context => new ListsPage(context)) { Group = SetupText.Group },
        new("custom-fields", H2Icons.Fields, CustomFieldsText.Nav, context => new CustomFieldsPage(context)) { Group = SetupText.Group },
    ];

    /// <summary>The H2 pages' dialogs and states, prices in dollars (before the exchange rate states).</summary>
    public static IReadOnlyList<SmokeState> SmokeStates { get; } =
    [
        new("permissions-administrator", "permissions", view => ((PermissionsPage)view).ShowAdministratorForSmokeAsync()),
        new("permissions-changed", "permissions", view => ((PermissionsPage)view).ChangeForSmokeAsync()),
        new("permissions-staff", "permissions", view => ((PermissionsPage)view).ShowStaffForSmokeAsync()),
        new("lists-deductions", "lists", view => ((ListsPage)view).ShowTabForSmokeAsync(ListTab.Deductions)),
        new("lists-leave-types", "lists", view => ((ListsPage)view).ShowTabForSmokeAsync(ListTab.LeaveTypes)),
        new("lists-payment-methods", "lists", view => ((ListsPage)view).ShowTabForSmokeAsync(ListTab.PaymentMethods)),
        new("lists-add", "lists", view => Open(((ListsPage)view).AddLeaveTypeForSmoke)),
        new("custom-fields-staff", "custom-fields", view => Open(((CustomFieldsPage)view).ShowStaffForSmoke)),
        new("custom-fields-edit", "custom-fields", view => Open(((CustomFieldsPage)view).EditChoiceForSmoke)),
        new("pay-rules-all", "pay-rules", view => Open(((PayRulesPage)view).ShowAllForSmoke)),
        new("pay-rules-add", "pay-rules", view => Open(((PayRulesPage)view).AddForSmoke)),
        new("pay-rules-edit", "pay-rules", view => Open(((PayRulesPage)view).EditForSmoke)),
        new("weekly-report-previous", "weekly-report", view => ((WeeklyReportPage)view).ShowPreviousWeekForSmokeAsync()),
        new("staff-deleted", "staff", view => ((StaffPage)view).ShowDeletedForSmokeAsync()),
        new("staff-delete", "staff", view => ((StaffPage)view).DeleteForSmokeAsync()),
        new("staff-edit-fields", "staff", view => ((StaffPage)view).EditWithFieldsForSmokeAsync()),
        new("members-deleted", "members", view => ((MembersPage)view).ShowDeletedForSmokeAsync()),
        new("members-edit-fields", "members", view => ((MembersPage)view).EditFieldsForSmokeAsync()),
        new("expenses-add-method", "expenses", view => Open(((ExpensesPage)view).AddWithMethodForSmoke)),

        // The sidebar of a Supervisor (his position's pages only), then the full administrator's again.
        new("sidebar-supervisor", "dashboard", view => SidebarForSmokeAsync((PageView)view, supervisor: true)),
        new("sidebar-administrator", "dashboard", view => SidebarForSmokeAsync((PageView)view, supervisor: false)),
    ];

    /// <summary>After the switch to Syrian pounds.</summary>
    public static IReadOnlyList<SmokeState> SypStates { get; } =
    [
        new("pay-rules-syp", "pay-rules", _ => Task.CompletedTask),
        new("weekly-report-syp", "weekly-report", _ => Task.CompletedTask),
    ];

    private static Task Open(Action open)
    {
        open();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Smoke screenshots: the sidebar as a Supervisor sees it (the sample's Supervisor position: dashboard, reports, weekly
    /// report, schedule, attendance, leave), by giving this login that position's permissions; then the administrator's again.
    /// </summary>
    private static async Task SidebarForSmokeAsync(PageView view, bool supervisor)
    {
        var context = view.Context;
        if (!supervisor)
        {
            context.Session.Access = AccessDto.Administrator;
            return;
        }

        var positions = await context.Api.GetPositionPermissionsAsync().ConfigureAwait(true);
        if (positions.FirstOrDefault(p => p.Code == PositionCodes.Supervisor) is { } position)
        {
            context.Session.Access = new AccessDto(false, position.Permissions);
        }
    }
}
