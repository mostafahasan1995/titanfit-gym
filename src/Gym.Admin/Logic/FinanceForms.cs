using Gym.Admin.Pages;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>The finance forms: one-off bonuses and deductions, expenses, expense categories; and the finance error messages.</summary>
public static class FinanceForms
{
    /// <summary>An amount above 0 in the input currency (dollars with cents, or whole pounds).</summary>
    public static (decimal? Value, LocalText? Error) PositiveAmount(string? text, Currency currency)
    {
        var (value, error) = FormChecks.Amount(text, currency);
        if (error is not null)
        {
            return (null, error);
        }

        return value is { } amount && amount > 0m ? (amount, null) : (null, FinanceText.AmountAboveZero);
    }

    public sealed record AdjustmentResult(SavePayAdjustmentRequest? Request, LocalText? StaffError, LocalText? AmountError, LocalText? ReasonError)
    {
        public bool IsValid => Request is not null;
    }

    /// <summary>A bonus or a deduction for a month: a staff member, an amount above 0 and the reason.</summary>
    public static AdjustmentResult Adjustment(int? staffId, DateOnly month, PayAdjustmentKind kind, string? amount, string? reason, Currency currency)
    {
        LocalText? staffError = staffId is null ? AdminText.Required : null;
        var (value, amountError) = PositiveAmount(amount, currency);
        var (text, reasonError) = FormChecks.Required(reason);
        if (staffId is not { } id || value is not { } positive || text is null)
        {
            return new AdjustmentResult(null, staffError, amountError, reasonError);
        }

        return new AdjustmentResult(new SavePayAdjustmentRequest(id, month.Year, month.Month, kind, positive, text), null, null, null);
    }

    public sealed record ExpenseResult(SaveExpenseRequest? Request, LocalText? CategoryError, LocalText? DateError, LocalText? AmountError)
    {
        public bool IsValid => Request is not null;
    }

    /// <summary>An expense: a category, a day, an amount above 0 in the input currency, an optional note.</summary>
    public static ExpenseResult Expense(int? categoryId, DateOnly? date, string? amount, string? note, Currency currency, int? paymentMethodId = null)
    {
        LocalText? categoryError = categoryId is null ? AdminText.Required : null;
        LocalText? dateError = date is null ? AdminText.Required : null;
        var (value, amountError) = PositiveAmount(amount, currency);
        if (categoryId is not { } id || date is not { } day || value is not { } positive)
        {
            return new ExpenseResult(null, categoryError, dateError, amountError);
        }

        return new ExpenseResult(new SaveExpenseRequest(id, day, positive, FormChecks.Optional(note), paymentMethodId), null, null, null);
    }

    public sealed record CategoryResult(SaveExpenseCategoryRequest? Request, LocalText? EnglishError, LocalText? ArabicError)
    {
        public bool IsValid => Request is not null;
    }

    /// <summary>A category: both names (the sort order and the active flag are kept from <paramref name="current"/>).</summary>
    public static CategoryResult Category(string? nameEn, string? nameAr, ExpenseCategoryDto? current, int nextSortOrder)
    {
        var (en, enError) = FormChecks.Required(nameEn);
        var (ar, arError) = FormChecks.Required(nameAr);
        if (en is null || ar is null)
        {
            return new CategoryResult(null, enError, arError);
        }

        return new CategoryResult(
            new SaveExpenseCategoryRequest(en, ar, current?.SortOrder ?? nextSortOrder, current?.IsActive ?? true), null, null);
    }

    /// <summary>The same category with its active flag switched.</summary>
    public static SaveExpenseCategoryRequest Toggle(ExpenseCategoryDto category)
    {
        ArgumentNullException.ThrowIfNull(category);
        return new SaveExpenseCategoryRequest(category.NameEn, category.NameAr, category.SortOrder, !category.IsActive);
    }

    /// <summary>The message for a finance error code, or null when it is not one.</summary>
    public static LocalText? ErrorFor(string? code) => code switch
    {
        "payroll_paid" => FinanceErrorText.PayrollPaid,
        "expense_from_payroll" => FinanceErrorText.ExpenseFromPayroll,
        "reason_required" => FinanceErrorText.ReasonRequired,
        "deduction_required" => FinanceErrorText.DeductionRequired,
        "invalid_amount" => FinanceErrorText.InvalidAmount,
        "invalid_permission" => FinanceErrorText.InvalidPermission,
        "invalid_month" => FinanceErrorText.InvalidMonth,
        "invalid_range" => FinanceErrorText.InvalidRange,
        "invalid_dates" => FinanceErrorText.InvalidDates,
        "payslip_not_found" => FinanceErrorText.PayslipNotFound,
        "penalty_not_found" or "pay_adjustment_not_found" or "expense_not_found" or "expense_category_not_found" or "staff_not_found" => FinanceErrorText.NotFound,
        _ => null,
    };

    /// <summary>A finance message first, then the Admin and shared ones.</summary>
    public static string Describe(Exception error, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error is GymApiException { Code: var code } && ErrorFor(code) is { } text
            ? text.For(language)
            : AdminErrors.Describe(error, language);
    }
}
