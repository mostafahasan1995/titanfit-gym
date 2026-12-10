using System.Globalization;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Logic;

/// <summary>Where a pay rule stands this month.</summary>
public enum PayRuleState
{
    /// <summary>Active and covering this month.</summary>
    Current,

    /// <summary>Active, from a later month.</summary>
    Upcoming,

    /// <summary>Its last month is over.</summary>
    Ended,

    /// <summary>Switched off.</summary>
    Off,
}

/// <summary>A recurring rule's lines in one month's payroll: its type, the total and how many staff it touched.</summary>
public sealed record PayRuleMonthTotal(int TypeId, string NameEn, string NameAr, PayItemKind Kind, decimal Total, int StaffCount);

/// <summary>
/// The Pay rules page (H2): how a recurring rule reads (amount or percent of the base salary, who it is for, the months,
/// where it stands), the form check (the server's <see cref="ListRules.CheckRule"/> in the admin's words), the months to
/// pick, and the rule lines of a month's payroll draft.
/// </summary>
public static class PayRuleLogic
{
    public static string TypeName(PayRuleDto rule, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return HrFormat.Name(rule.TypeNameEn, rule.TypeNameAr, language);
    }

    public static LocalText KindName(PayItemKind kind) => kind == PayItemKind.Deduction ? PayRulesText.KindDeduction : PayRulesText.KindAllowance;

    /// <summary>"7 % of the base salary" or "$20.00" (in the rule's currency).</summary>
    public static string ValueText(PayRuleDto rule, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Percent is { } percent
            ? PayRulesText.PercentOfBase.Format(language, PercentText(percent))
            : Money.Format(rule.Currency, rule.Amount ?? 0m, language);
    }

    /// <summary>"7", "2.5".</summary>
    public static string PercentText(decimal percent) => percent.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>"All staff", "Position: Trainer" or the staff member's name.</summary>
    public static string ScopeText(PayRuleDto rule, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Scope switch
        {
            PayRuleScope.All => PayRulesText.ScopeAll.For(language),
            PayRuleScope.Position => PayRulesText.ScopePositionOf.Format(language, HrFormat.Name(rule.PositionNameEn, rule.PositionNameAr, language)),
            _ => rule.StaffName ?? AdminText.Dash.For(language),
        };
    }

    /// <summary>"From Nov 2026", "Nov 2026 only" or "Nov 2026 to Jan 2027".</summary>
    public static string MonthsText(DateOnly from, DateOnly? to, AppLanguage language)
    {
        var first = FinanceMonths.Name(ListRules.MonthOf(from), language);
        if (to is not { } last)
        {
            return PayRulesText.FromMonth.Format(language, first);
        }

        return ListRules.MonthOf(last) == ListRules.MonthOf(from)
            ? PayRulesText.OnlyMonth.Format(language, first)
            : PayRulesText.FromTo.Format(language, first, FinanceMonths.Name(ListRules.MonthOf(last), language));
    }

    public static PayRuleState State(PayRuleDto rule, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var month = ListRules.MonthOf(today);
        if (!rule.IsActive)
        {
            return PayRuleState.Off;
        }

        if (rule.ToMonth is { } last && ListRules.MonthOf(last) < month)
        {
            return PayRuleState.Ended;
        }

        return ListRules.MonthOf(rule.FromMonth) > month ? PayRuleState.Upcoming : PayRuleState.Current;
    }

    public static (LocalText Text, PillTone Tone) StateLabel(PayRuleState state) => state switch
    {
        PayRuleState.Current => (PayRulesText.StateCurrent, PillTone.Good),
        PayRuleState.Upcoming => (PayRulesText.StateUpcoming, PillTone.Info),
        PayRuleState.Ended => (PayRulesText.StateEnded, PillTone.Neutral),
        _ => (ListsText.Off, PillTone.Neutral),
    };

    /// <summary>The rules the page lists: in effect and upcoming first (or all), deductions and allowances by their first month.</summary>
    public static IReadOnlyList<PayRuleDto> Listed(IReadOnlyList<PayRuleDto> rules, bool all, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules
            .Where(r => all || State(r, today) is PayRuleState.Current or PayRuleState.Upcoming)
            .OrderBy(r => State(r, today))
            .ThenBy(r => r.Scope)
            .ThenBy(r => r.FromMonth)
            .ThenBy(r => r.Id)
            .ToList();
    }

    /// <summary>The months to pick: from a year back to a year ahead (the 1st of each), with <paramref name="include"/> when outside.</summary>
    public static IReadOnlyList<DateOnly> Months(DateOnly today, DateOnly? include = null)
    {
        var first = ListRules.MonthOf(today);
        var months = Enumerable.Range(-12, 25).Select(i => first.AddMonths(i)).ToList();
        if (include is { } extra && !months.Contains(ListRules.MonthOf(extra)))
        {
            months.Add(ListRules.MonthOf(extra));
            months.Sort();
        }

        return months;
    }

    /// <summary>A percent above 0 and up to 100 (dot or comma, Arabic digits, an optional "%").</summary>
    public static (decimal? Value, LocalText? Error) Percent(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, AdminText.Required);
        }

        var digits = SearchText.NormalizeDigits(text.Trim()).Replace("%", "", StringComparison.Ordinal).Replace("٪", "", StringComparison.Ordinal)
            .Replace(',', '.').Replace('٫', '.').Trim();
        return decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
               && value > 0m && value <= ListRules.MaxPercent && decimal.Round(value, 2) == value
            ? (value, null)
            : (null, PayRulesText.PercentInvalid);
    }

    public sealed record RuleResult(
        SavePayRuleRequest? Request, LocalText? TypeError, LocalText? ValueError, LocalText? TargetError, LocalText? FromError, LocalText? ToError)
    {
        public bool IsValid => Request is not null;
    }

    /// <summary>
    /// A rule: a type, an amount above 0 (in <paramref name="currency"/>) or a percent, the position or staff member of its
    /// scope, a first month and an optional last month not before it.
    /// </summary>
    public static RuleResult Validate(
        int? typeId, bool percentMode, string? value, Currency currency, PayRuleScope scope, int? positionId, int? staffId,
        DateOnly? from, DateOnly? to, string? note, bool active)
    {
        LocalText? typeError = typeId is null ? AdminText.Required : null;
        decimal? amount = null;
        decimal? percent = null;
        LocalText? valueError;
        if (percentMode)
        {
            (percent, valueError) = Percent(value);
        }
        else
        {
            (amount, valueError) = FinanceForms.PositiveAmount(value, currency);
        }

        LocalText? targetError = (scope == PayRuleScope.Position && positionId is null) || (scope == PayRuleScope.Staff && staffId is null)
            ? AdminText.Required
            : null;
        LocalText? fromError = from is null ? AdminText.Required : null;
        LocalText? toError = from is { } f && to is { } t && ListRules.MonthOf(t) < ListRules.MonthOf(f) ? PayRulesText.ToBeforeFrom : null;
        if (typeError is not null || valueError is not null || targetError is not null || fromError is not null || toError is not null
            || typeId is not { } type || from is not { } first)
        {
            return new RuleResult(null, typeError, valueError, targetError, fromError, toError);
        }

        return new RuleResult(
            new SavePayRuleRequest(
                type,
                scope,
                ListRules.MonthOf(first),
                amount,
                percent,
                scope == PayRuleScope.Position ? positionId : null,
                scope == PayRuleScope.Staff ? staffId : null,
                to is { } last ? ListRules.MonthOf(last) : null,
                FormChecks.Optional(note),
                active),
            null, null, null, null, null);
    }

    /// <summary>The recurring lines of a month's payroll, per type (deductions first), with their total and the staff count.</summary>
    public static IReadOnlyList<PayRuleMonthTotal> MonthTotals(PayrollDto payroll)
    {
        ArgumentNullException.ThrowIfNull(payroll);
        return payroll.Lines
            .SelectMany(l => (l.Items ?? []).Select(i => (l.StaffId, Item: i)))
            .GroupBy(x => x.Item.TypeId)
            .Select(g => new PayRuleMonthTotal(
                g.Key, g.First().Item.NameEn, g.First().Item.NameAr, g.First().Item.Kind, g.Sum(x => x.Item.Amount), g.Select(x => x.StaffId).Distinct().Count()))
            .OrderByDescending(t => t.Kind)
            .ThenByDescending(t => t.Total)
            .ToList();
    }

    /// <summary>"Social insurance 7 %: −$28.00" lines of one payroll line (for the sheet's tool tips and the payslip).</summary>
    public static string ItemsDetail(PayrollLineDto line, PayItemKind kind, Currency currency, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(line);
        return string.Join(" · ", (line.Items ?? [])
            .Where(i => i.Kind == kind)
            .Select(i => ItemName(i, language) + " " + Money.Format(currency, i.Amount, language)));
    }

    /// <summary>The item's type name, with its percent ("Social insurance 7 %").</summary>
    public static string ItemName(PayrollItemDto item, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(item);
        var name = HrFormat.Name(item.NameEn, item.NameAr, language);
        return item.Percent is { } percent ? $"{name} {PercentText(percent)} %" : name;
    }
}
