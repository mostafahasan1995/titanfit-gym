using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin;

/// <summary>
/// The Admin pages (v0.8 part 4: in this library, docs/PLAN.md "v0.8", part 4), in the sidebar order, each in its group with
/// the owner's clearer names (<see cref="AdminNav"/>). The Admin app shows all of them (<c>AdminApp</c>); the Reception app
/// shows those a login may open in its Management group (<see cref="StationManagement"/>): the same pages and logic.
/// To add a page: a PageView in Pages/, its strings, one line below, its group in <see cref="AdminNav"/> and its permission in
/// <see cref="AdminAccess"/>. The smoke screenshots pick it up.
/// </summary>
internal static class AdminPages
{
    /// <summary>Who attends without renewing: also a page of the Reception app itself (on this PC's copy, so it works offline).</summary>
    public static ShellPage UnpaidVisits { get; } =
        new(UnpaidVisitsPage.Id, UiIcons.Alert, UnpaidVisitsText.Page, context => new UnpaidVisitsPage(context)) { Title = UnpaidVisitsText.Title };

    /// <summary>Every Admin page in the owner's sidebar order and groups.</summary>
    public static IReadOnlyList<ShellPage> All { get; } = AdminNav.Arrange(
    [
        new("dashboard", UiIcons.Dashboard, AdminText.Dashboard, context => new DashboardPage(context)),
        new("members", UiIcons.Users, AdminText.Members, context => new MembersPage(context)),
        UnpaidVisits,
        new("plans", UiIcons.Tag, AdminText.Plans, context => new PlansPage(context)),
        new("cafeteria-items", UiIcons.Box, AdminText.CafeteriaItems, context => new CafeteriaItemsPage(context)),
        new("settings", UiIcons.Settings, AdminText.Settings, context => new SettingsPage(context)),
        new("reports", UiIcons.Reports, AdminText.Reports, context => new ReportsPage(context)),
        new("backups", UiIcons.Database, AdminText.Backups, context => new BackupsPage(context)),

        // HR (H1): staff, positions and shifts, schedule, attendance, overtime, leave.
        .. AdminHr.Pages,

        // Finance (H1): penalties, bonuses and deductions, payroll, expenses, profit; H2: pay rules, weekly report.
        .. AdminFinance.Pages,
        .. AdminH2.FinancePages,

        // Accounting (A1): cash boxes, vouchers, suppliers, debts, section profit, month close, setup.
        .. AdminAccounting.Pages,

        // H2 Setup: permissions, lists, custom fields.
        .. AdminH2.SetupPages,

        // Documents & contracts (H3): templates, staff contracts, acceptances.
        .. AdminDocuments.Pages,

        // Messages (v0.9): send, templates, automatic messages, log, settings.
        .. AdminMessages.Pages,

        // v0.8: Reset data (administrators only), in the Settings group.
        new(ResetDataPage.Id, UiIcons.Trash, ResetDataText.Nav, context => new ResetDataPage(context)),
    ]);
}

/// <summary>
/// v0.8 part 4 (owner, 2026-12-09, decision 4: "any permission the manager gives to Reception, the receptionist can use
/// fully"): the Admin pages inside a station app, the Reception app's sidebar group <b>إدارة / Management</b>. A login sees
/// there every Admin page his permissions open (<see cref="AdminAccess"/>, the Admin app's own rule), in the Admin app's
/// order and with its names; the group is hidden when none is allowed. Each page is the Admin app's own page, held by a
/// <see cref="ServerPage"/>: it works on the server's data (never the station's copy) and shows "Needs a connection to the
/// server" while the server cannot be reached. Left out: Reset data (full administrators only, on the server PC) and the
/// Admin Members and Attending unpaid pages (the Reception app has its own for <c>members.view</c>).
/// </summary>
internal static class StationManagement
{
    /// <summary>The group's id in the sidebar.</summary>
    public const string GroupId = "management";

    /// <summary>The Admin pages a station never shows (see the class summary).</summary>
    public static IReadOnlyList<string> LeftOut { get; } = ["members", UnpaidVisitsPage.Id, ResetDataPage.Id];

    /// <summary>إدارة / Management.</summary>
    public static NavGroup Group { get; } = new(GroupId, NetworkText.Management, HrIcons.Briefcase);

    /// <summary>The Management pages in the Admin app's order and names: the Admin pages, each in a <see cref="ServerPage"/>.</summary>
    public static IReadOnlyList<ShellPage> Pages { get; } = AdminPages.All
        .Where(page => !LeftOut.Contains(page.Id, StringComparer.Ordinal))
        .Select(page => page with
        {
            Group = StationManagement.Group,
            Create = context => new ServerPage(context, page.Create),
            InPageScreenshots = false,
        })
        .ToList();

    /// <summary>True when <paramref name="pageId"/> is one of the Management pages.</summary>
    public static bool Contains(string pageId) => Pages.Any(p => string.Equals(p.Id, pageId, StringComparison.Ordinal));

    /// <summary>
    /// Whether the login may open a Management page: the permission that opens it in the Admin app (a full administrator
    /// may open them all). Never a page outside the group, never one without a permission.
    /// </summary>
    public static bool CanOpen(string pageId, AccessDto access)
    {
        ArgumentNullException.ThrowIfNull(access);
        return Contains(pageId)
               && AdminAccess.PagePermissions.TryGetValue(pageId, out var names)
               && names.Count > 0
               && (access.IsAdministrator || names.Any(access.Allows));
    }

    /// <summary>The Management pages the login may open, in order (the group is hidden when there is none).</summary>
    public static IReadOnlyList<string> Visible(AccessDto access) =>
        Pages.Where(p => CanOpen(p.Id, access)).Select(p => p.Id).ToList();
}
