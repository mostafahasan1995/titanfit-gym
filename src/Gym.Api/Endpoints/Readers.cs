namespace Gym.Api.Endpoints;

/// <summary>
/// v0.8 part 4 (docs/PLAN.md "v0.8", part 4): who may read the shared lists an Admin page needs besides its own data. Before,
/// these were read with <c>app.admin</c> (every Admin app login has it); now each Admin page also works for a login that has
/// only its own permission, e.g. a receptionist given the page in the Reception app's Management group. Names and positions
/// only: salaries stay with <c>finance.pay</c> (stripped otherwise).
/// </summary>
internal static class Readers
{
    /// <summary>The staff list, one staff member and his HR record: the Admin app and every page that lists or picks staff.</summary>
    public static readonly string[] Staff =
    [
        PermissionNames.AppAdmin, PermissionNames.Staff, PermissionNames.StaffDelete, PermissionNames.Schedule, PermissionNames.Attendance,
        PermissionNames.Overtime, PermissionNames.Leave, PermissionNames.FinancePay, PermissionNames.FinancePenalties,
        PermissionNames.FinanceAdjustments, PermissionNames.Permissions, PermissionNames.Documents, PermissionNames.DocumentsContracts,
        PermissionNames.Dashboard,
    ];

    /// <summary>The positions list: the Admin app and the pages that show positions (positions, staff, penalties, pay rules, dashboard).</summary>
    public static readonly string[] Positions =
    [
        PermissionNames.AppAdmin, PermissionNames.Positions, PermissionNames.Staff, PermissionNames.StaffDelete, PermissionNames.FinancePay,
        PermissionNames.FinancePenalties, PermissionNames.Dashboard,
    ];

    /// <summary>A staff member's ratings and own fields (the Staff page's details): who may open the Staff page.</summary>
    public static readonly string[] StaffDetails = [PermissionNames.Staff, PermissionNames.StaffDelete];
}
