using System.Globalization;
using Gym.Admin.Pages;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// Amounts added up per currency. Recorded amounts (expenses, bonuses, deductions, penalties, paid payrolls) keep the
/// currency of their time, so a list across a currency switch is totalled like the cafeteria's day: "$12.50 + 230,000 SYP".
/// </summary>
public sealed record MoneyByCurrency(decimal Usd, decimal Syp)
{
    public static MoneyByCurrency Zero { get; } = new(0m, 0m);

    public bool IsZero => Usd == 0m && Syp == 0m;

    /// <summary>Both currencies have an amount.</summary>
    public bool IsMixed => Usd != 0m && Syp != 0m;

    public MoneyByCurrency Add(decimal amount, Currency currency) =>
        currency == Currency.Syp ? this with { Syp = Syp + amount } : this with { Usd = Usd + amount };

    public static MoneyByCurrency Sum<T>(IEnumerable<T> items, Func<T, decimal> amount, Func<T, Currency> currency)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(amount);
        ArgumentNullException.ThrowIfNull(currency);
        var total = Zero;
        foreach (var item in items)
        {
            total = total.Add(amount(item), currency(item));
        }

        return total;
    }

    /// <summary>The amount in one currency.</summary>
    public decimal In(Currency currency) => currency == Currency.Syp ? Syp : Usd;

    /// <summary>
    /// "$12.50", "230,000 SYP" or "$12.50 + 230,000 SYP" (the <paramref name="preferred"/> currency first). Nothing at all
    /// is 0 in <paramref name="preferred"/>.
    /// </summary>
    public string Format(AppLanguage language, Currency preferred)
    {
        if (IsZero)
        {
            return Money.Format(preferred, 0m, language);
        }

        if (!IsMixed)
        {
            return Syp != 0m ? Money.FormatSyp(Syp, language) : Money.Format(Usd, language);
        }

        return preferred == Currency.Syp
            ? $"{Money.FormatSyp(Syp, language)} + {Money.Format(Usd, language)}"
            : $"{Money.Format(Usd, language)} + {Money.FormatSyp(Syp, language)}";
    }
}

/// <summary>The months of the finance pages (payroll, bonuses and deductions): the 1st to the last day.</summary>
public static class FinanceMonths
{
    public static DateOnly FirstDay(int year, int month) => new(year, month, 1);

    public static DateOnly LastDay(int year, int month) => new DateOnly(year, month, 1).AddMonths(1).AddDays(-1);

    /// <summary>This month first, then <paramref name="back"/> months before it.</summary>
    public static IReadOnlyList<DateOnly> Recent(DateOnly today, int back)
    {
        var first = new DateOnly(today.Year, today.Month, 1);
        return Enumerable.Range(0, Math.Max(0, back) + 1).Select(i => first.AddMonths(-i)).ToList();
    }

    /// <summary>"Nov 2026" / "تشرين الثاني 2026".</summary>
    public static string Name(int year, int month, AppLanguage language) => DateText.Month(year, month, language);

    public static string Name(DateOnly month, AppLanguage language) => Name(month.Year, month.Month, language);
}

/// <summary>Worked time and overtime as hours and minutes: "3 h 20 min" / "3 س 20 د".</summary>
public static class DurationText
{
    public static string Format(int minutes, AppLanguage language)
    {
        var sign = minutes < 0 ? "-" : "";
        var abs = Math.Abs(minutes);
        var hours = abs / 60;
        var rest = abs % 60;
        var text = hours == 0
            ? FinanceText.MinutesOnly.Format(language, rest)
            : rest == 0
                ? FinanceText.HoursOnly.Format(language, NumberText.Format(hours))
                : FinanceText.HoursMinutes.Format(language, NumberText.Format(hours), rest);
        return sign + text;
    }

    /// <summary>"1.5" (no trailing zeros), for a multiplier or a number of days.</summary>
    public static string Decimal(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Hours with one decimal for the CSV file ("180.5").</summary>
    public static string HoursRaw(int minutes) => (minutes / 60m).ToString("0.##", CultureInfo.InvariantCulture);
}
