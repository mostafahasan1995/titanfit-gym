using Gym.Admin.Pages;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin;

/// <summary>
/// Finance (H1, Admin only): the "Finance" group of the sidebar (penalties, bonuses and deductions, payroll, expenses,
/// profit, and the Reception permissions) and its smoke screenshot states. Spread into <see cref="AdminApp"/>.
/// </summary>
internal static class AdminFinance
{
    public static IReadOnlyList<ShellPage> Pages { get; } =
    [
        new("penalties", UiIcons.Alert, FinanceText.Penalties, context => new PenaltiesPage(context)) { Group = FinanceText.Group },
        new("pay-adjustments", FinanceIcons.PlusMinus, FinanceText.PayAdjustmentsNav, context => new PayAdjustmentsPage(context))
        {
            Title = FinanceText.PayAdjustments,
            Group = FinanceText.Group,
        },
        new("payroll", FinanceIcons.Wallet, FinanceText.Payroll, context => new PayrollPage(context)) { Group = FinanceText.Group },
        new("expenses", UiIcons.Receipt, FinanceText.Expenses, context => new ExpensesPage(context)) { Group = FinanceText.Group },
        new("profit", FinanceIcons.TrendUp, FinanceText.Profit, context => new ProfitPage(context)) { Group = FinanceText.Group },
        new("permissions", UiIcons.Lock, FinanceText.Permissions, context => new PermissionsPage(context)) { Group = FinanceText.Group },
    ];

    /// <summary>The finance dialogs and states, prices in dollars (before the exchange rate states).</summary>
    public static IReadOnlyList<SmokeState> SmokeStates { get; } =
    [
        new("penalties-record-deduction", "penalties", view => Open(((PenaltiesPage)view).RecordDeductionForSmoke)),
        new("pay-adjustments-add", "pay-adjustments", view => Open(((PayAdjustmentsPage)view).AddForSmoke)),
        new("pay-adjustments-paid", "pay-adjustments", view => ((PayAdjustmentsPage)view).ShowPaidMonthForSmokeAsync()),
        new("payroll-notices", "payroll", view => Open(((PayrollPage)view).NoticesForSmoke)),
        new("payroll-payslip", "payroll", view => Open(((PayrollPage)view).PayslipForSmoke)),
        new("payroll-pay", "payroll", view => Open(((PayrollPage)view).PayForSmoke)),
        new("payroll-paid", "payroll", view => ((PayrollPage)view).ShowPaidForSmokeAsync()),
        new("expenses-filter", "expenses", view => ((ExpensesPage)view).ShowFilteredForSmokeAsync()),
        new("expenses-add", "expenses", view => Open(((ExpensesPage)view).AddForSmoke)),
        new("expenses-categories", "expenses", view => Open(((ExpensesPage)view).CategoriesForSmoke)),
        new("profit-year", "profit", view => ((ProfitPage)view).ShowYearForSmokeAsync()),
        new("permissions-changed", "permissions", view => Open(((PermissionsPage)view).ChangeForSmoke)),
    ];

    /// <summary>The finance pages with prices in Syrian pounds (after the switch to pounds).</summary>
    public static IReadOnlyList<SmokeState> SypStates { get; } =
    [
        new("payroll-syp", "payroll", view => ((PayrollPage)view).ShowDefaultForSmokeAsync()),
        new("payroll-payslip-syp", "payroll", view => Open(((PayrollPage)view).PayslipForSmoke)),
        new("expenses-syp", "expenses", view => ((ExpensesPage)view).AddAfterResetForSmokeAsync()),
        new("pay-adjustments-syp", "pay-adjustments", view => Open(((PayAdjustmentsPage)view).AddForSmoke)),
        new("profit-syp", "profit", _ => ProfitPage.ChartDrawnForSmokeAsync()),
    ];

    private static Task Open(Action open)
    {
        open();
        return Task.CompletedTask;
    }
}
