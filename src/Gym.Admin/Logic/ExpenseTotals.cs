using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// A category's expenses in a period: how many, the total per currency, and its share of all the expenses (0 to 1;
/// only when every expense of the period is in one currency, else 0: amounts in two currencies are not added up).
/// </summary>
public sealed record ExpenseCategoryTotal(int CategoryId, string NameEn, string NameAr, int Count, MoneyByCurrency Total, double Share)
{
    public string Name(AppLanguage language) => language == AppLanguage.Arabic ? NameAr : NameEn;
}

/// <summary>The period buttons of the Expenses page.</summary>
public enum ExpensePreset
{
    ThisMonth,
    LastMonth,

    /// <summary>The 1st of the month two months ago to today.</summary>
    LastThreeMonths,
    Custom,
}

/// <summary>The Expenses page: periods, totals per category and per currency.</summary>
public static class ExpenseTotals
{
    public static (DateOnly From, DateOnly To) Period(ExpensePreset preset, DateOnly today, DateOnly? customFrom = null, DateOnly? customTo = null)
    {
        var first = new DateOnly(today.Year, today.Month, 1);
        return preset switch
        {
            ExpensePreset.ThisMonth => (first, today),
            ExpensePreset.LastMonth => (first.AddMonths(-1), first.AddDays(-1)),
            ExpensePreset.LastThreeMonths => (first.AddMonths(-2), today),
            _ => (customFrom ?? first, customTo ?? today),
        };
    }

    /// <summary>All the expenses, per currency.</summary>
    public static MoneyByCurrency Total(IEnumerable<ExpenseDto> expenses) => MoneyByCurrency.Sum(expenses, x => x.Amount, x => x.Currency);

    /// <summary>The totals per category, in the categories' order (the manager's sort order), only categories with expenses.</summary>
    public static IReadOnlyList<ExpenseCategoryTotal> ByCategory(IReadOnlyList<ExpenseDto> expenses, IReadOnlyList<ExpenseCategoryDto> categories)
    {
        ArgumentNullException.ThrowIfNull(expenses);
        ArgumentNullException.ThrowIfNull(categories);
        var all = Total(expenses);
        var single = all.IsMixed ? (Currency?)null : all.Syp != 0m ? Currency.Syp : Currency.Usd;
        var grand = single is { } c ? all.In(c) : 0m;
        var order = categories.Select((category, index) => (category.Id, category.SortOrder, index)).ToDictionary(x => x.Id, x => (x.SortOrder, x.index));
        return expenses
            .GroupBy(x => x.CategoryId)
            .Select(group =>
            {
                var first = group.First();
                var total = Total(group);
                var share = single is { } currency && grand > 0m ? (double)(total.In(currency) / grand) : 0d;
                return new ExpenseCategoryTotal(group.Key, first.CategoryNameEn, first.CategoryNameAr, group.Count(), total, share);
            })
            .OrderBy(t => order.TryGetValue(t.CategoryId, out var o) ? o.SortOrder : int.MaxValue)
            .ThenBy(t => order.TryGetValue(t.CategoryId, out var o) ? o.index : int.MaxValue)
            .ThenBy(t => t.NameEn, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>The category name in the language.</summary>
    public static string CategoryName(ExpenseDto expense, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(expense);
        return language == AppLanguage.Arabic ? expense.CategoryNameAr : expense.CategoryNameEn;
    }

    /// <summary>The category name in the language.</summary>
    public static string CategoryName(ExpenseCategoryDto category, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(category);
        return language == AppLanguage.Arabic ? category.NameAr : category.NameEn;
    }

    /// <summary>The next sort order for a new category (after the last one).</summary>
    public static int NextSortOrder(IReadOnlyList<ExpenseCategoryDto> categories)
    {
        ArgumentNullException.ThrowIfNull(categories);
        return categories.Count == 0 ? 1 : categories.Max(c => c.SortOrder) + 1;
    }

    /// <summary>"Expenses: 12".</summary>
    public static string CountText(int count, AppLanguage language) => ExpensesText.ExpenseCount.Format(language, NumberText.Format(count));
}
