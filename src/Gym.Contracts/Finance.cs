namespace Gym.Contracts;

// Expenses and the profit report (H1). Admin only; never synced to the stations; never grantable to reception.

/// <summary>The seeded expense categories. Salaries is filled by the payroll; the manager adds more (no code).</summary>
public static class ExpenseCategoryCodes
{
    public const string Salaries = "salaries";
    public const string Wages = "wages";
    public const string Maintenance = "maintenance";
    public const string RawMaterials = "raw_materials";
    public const string Rent = "rent";
    public const string ElectricityFuel = "electricity_fuel";
    public const string Other = "other";

    public static IReadOnlyList<string> All { get; } = [Salaries, Wages, Maintenance, RawMaterials, Rent, ElectricityFuel, Other];
}

public sealed record ExpenseCategoryDto(int Id, string? Code, string NameEn, string NameAr, int SortOrder, bool IsActive)
{
    /// <summary>The Salaries category: its expenses come from the paid payrolls.</summary>
    public bool IsSalaries => Code == ExpenseCategoryCodes.Salaries;
}

public sealed record SaveExpenseCategoryRequest(string NameEn, string NameAr, int SortOrder = 0, bool IsActive = true);

/// <summary>
/// An expense on a day, in the input currency of its time. A paid payroll adds one Salaries expense
/// (<see cref="PayrollYear"/>, <see cref="PayrollMonth"/>): it changes only through the payroll (<c>expense_from_payroll</c>).
/// </summary>
public sealed record ExpenseDto(
    long Id,
    int CategoryId,
    string CategoryNameEn,
    string CategoryNameAr,
    DateOnly Date,
    decimal Amount,
    Currency Currency,
    string? Note,
    string CreatedBy,
    DateTime CreatedAt,
    int? PayrollYear = null,
    int? PayrollMonth = null,
    int? PaymentMethodId = null)
{
    public bool IsFromPayroll => PayrollYear is not null;
}

/// <summary>An expense in the input currency (more than 0); <see cref="PaymentMethodId"/> (H2): how it was paid (null: cash).</summary>
public sealed record SaveExpenseRequest(int CategoryId, DateOnly Date, decimal Amount, string? Note = null, int? PaymentMethodId = null);

public sealed record ExpenseCategoryTotalDto(int CategoryId, string NameEn, string NameAr, int Count, decimal Total);

/// <summary>A month of the profit report (in the report's currency).</summary>
public sealed record ProfitMonthDto(int Year, int Month, decimal Subscriptions, decimal PrivateTraining, decimal Cafeteria, decimal Expenses)
{
    public decimal Revenue => Subscriptions + PrivateTraining + Cafeteria;

    public decimal Profit => Revenue - Expenses;
}

/// <summary>
/// Profit over local days (both ends included) = subscriptions + private training + cafeteria − expenses, in today's
/// input currency (amounts from before a currency switch converted like the other reports), with the expenses by
/// category and each month of the period.
/// </summary>
public sealed record ProfitReportDto(
    DateOnly From,
    DateOnly To,
    Currency Currency,
    decimal Subscriptions,
    decimal PrivateTraining,
    decimal Cafeteria,
    IReadOnlyList<ExpenseCategoryTotalDto> ExpensesByCategory,
    IReadOnlyList<ProfitMonthDto> ByMonth)
{
    public decimal Revenue => Subscriptions + PrivateTraining + Cafeteria;

    public decimal Expenses => ExpensesByCategory.Sum(c => c.Total);

    public decimal Profit => Revenue - Expenses;
}
