using Gym.Contracts;

namespace Gym.Admin;

/// <summary>
/// H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)"): which permission opens each Admin page. The sidebar shows a
/// page when the login has any of its names (a full administrator has them all); a page not listed here is always shown.
/// The server checks every call as well, so this only keeps the sidebar to what the login can use.
/// </summary>
internal static class AdminAccess
{
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> PagePermissions { get; } = new Dictionary<string, IReadOnlyList<string>>(AdminAccounting.Permissions, StringComparer.Ordinal)
    {
        ["dashboard"] = [PermissionNames.Dashboard],
        ["members"] = [PermissionNames.MembersView],
        [Pages.UnpaidVisitsPage.Id] = [PermissionNames.MembersView],
        ["plans"] = [PermissionNames.Plans],
        ["cafeteria-items"] = [PermissionNames.CafeteriaItems],
        ["settings"] = [PermissionNames.Settings, PermissionNames.ExchangeRate],
        ["reports"] = [PermissionNames.Reports],
        ["backups"] = [PermissionNames.Backups],
        ["staff"] = [PermissionNames.Staff, PermissionNames.StaffDelete],
        ["positions"] = [PermissionNames.Positions, PermissionNames.FinancePay],
        ["schedule"] = [PermissionNames.Schedule],
        ["attendance"] = [PermissionNames.Attendance],
        ["overtime"] = [PermissionNames.Overtime],
        ["leave"] = [PermissionNames.Leave],
        ["penalties"] = [PermissionNames.FinancePenalties],
        ["pay-adjustments"] = [PermissionNames.FinanceAdjustments],
        ["payroll"] = [PermissionNames.FinancePayroll],
        ["expenses"] = [PermissionNames.FinanceExpenses],
        ["profit"] = [PermissionNames.FinanceProfit],
        ["pay-rules"] = [PermissionNames.FinancePay],
        ["weekly-report"] = [PermissionNames.ReportsWeekly],
        ["permissions"] = [PermissionNames.Permissions],
        ["lists"] = [PermissionNames.Lists],
        ["custom-fields"] = [PermissionNames.Lists],

        // H3: documents and contracts (AdminDocuments.Permissions).
        [AdminDocuments.TemplatesId] = [PermissionNames.Documents],
        [AdminDocuments.ContractsId] = [PermissionNames.DocumentsContracts],
        [AdminDocuments.AcceptancesId] = [PermissionNames.Documents],

        // v0.9: messages to the members.
        [AdminMessages.SendId] = [PermissionNames.MessagesSend],
        [AdminMessages.LogId] = [PermissionNames.MessagesSend, PermissionNames.MessagesManage],
        [AdminMessages.TemplatesId] = [PermissionNames.MessagesManage],
        [AdminMessages.AutomaticId] = [PermissionNames.MessagesManage],
        [AdminMessages.SettingsId] = [PermissionNames.MessagesManage],

        // v0.8: Reset data is for full administrators only (no permission opens it; the server checks the same).
        [Pages.ResetDataPage.Id] = [],
    };

    /// <summary>True when the login may open the page (a page without an entry: always).</summary>
    public static bool CanOpen(string pageId, AccessDto access)
    {
        ArgumentNullException.ThrowIfNull(access);
        return access.IsAdministrator
            || !PagePermissions.TryGetValue(pageId, out var names)
            || names.Any(access.Allows);
    }
}
