using System.Globalization;

namespace Gym.Domain;

/// <summary>
/// The rules of the dynamic lists (H2): which recurring pay rules apply to a payroll line and what they are worth, and the
/// canonical form of a custom field value. One place: the server, the stations and the sample use them.
/// </summary>
public static class ListRules
{
    public const decimal MaxPercent = 100m;

    /// <summary>
    /// Whether <paramref name="rule"/> applies to the line of <paramref name="staffId"/> (in <paramref name="positionId"/>)
    /// for the month of <paramref name="month"/>: active, the month inside its months, and its scope covers him.
    /// </summary>
    public static bool Applies(PayRule rule, DateOnly month, int staffId, int? positionId)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var first = new DateOnly(month.Year, month.Month, 1);
        if (!rule.IsActive || first < MonthOf(rule.FromMonth) || (rule.ToMonth is { } last && first > MonthOf(last)))
        {
            return false;
        }

        return rule.Scope switch
        {
            PayRuleScope.All => true,
            PayRuleScope.Position => positionId is not null && rule.PositionId == positionId,
            PayRuleScope.Staff => rule.StaffId == staffId,
            _ => false,
        };
    }

    /// <summary>
    /// What a rule is worth on a line, in <paramref name="currency"/> and rounded like the other parts: a percent of the
    /// line's <paramref name="baseSalary"/>, or the amount (<paramref name="amountInCurrency"/>, already converted).
    /// </summary>
    public static decimal Value(PayRule rule, decimal baseSalary, decimal amountInCurrency, Currency currency)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Percent is { } percent
            ? CurrencyRules.Round(baseSalary * percent / 100m, currency)
            : CurrencyRules.Round(amountInCurrency, currency);
    }

    /// <summary>
    /// Checks a rule (<c>invalid_pay_rule</c>): an amount above 0 or a percent above 0 and up to 100 (not both), the scope's
    /// target, the last month not before the first.
    /// </summary>
    public static void CheckRule(decimal? amount, decimal? percent, Currency currency, PayRuleScope scope, int? positionId, int? staffId, DateOnly from, DateOnly? to)
    {
        var amountOk = amount is { } a && a > 0 && a <= CurrencyRules.MaxAmount(currency);
        var percentOk = percent is { } p && p > 0 && p <= MaxPercent;
        if (amountOk == percentOk || (amount is not null && percent is not null))
        {
            throw new DomainException("invalid_pay_rule", "Give either an amount above 0 or a percent from 0 to 100 of the base salary.");
        }

        if ((scope == PayRuleScope.Position && positionId is null) || (scope == PayRuleScope.Staff && staffId is null))
        {
            throw new DomainException("invalid_pay_rule", "Choose the position or the staff member the rule is for.");
        }

        if (to is { } last && MonthOf(last) < MonthOf(from))
        {
            throw new DomainException("invalid_pay_rule", "The last month cannot be before the first month.");
        }
    }

    public static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);

    /// <summary>
    /// The canonical text of a custom field value (null or blank: no value). <c>invalid_field_value</c> when it does not fit
    /// the kind: a number (dot or comma decimals, Arabic digits read), a day (yyyy-MM-dd, d/M/yyyy), one of the option keys.
    /// </summary>
    public static string? NormalizeFieldValue(CustomFieldKind kind, string? value, IReadOnlyCollection<string> optionKeys, string label)
    {
        ArgumentNullException.ThrowIfNull(optionKeys);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        switch (kind)
        {
            case CustomFieldKind.Number:
            {
                var digits = SearchText.NormalizeDigits(text).Replace(" ", "", StringComparison.Ordinal).Replace(',', '.');
                return decimal.TryParse(digits, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
                    ? number.ToString("0.############################", CultureInfo.InvariantCulture)
                    : throw Invalid(label, "a number");
            }

            case CustomFieldKind.Date:
            {
                var digits = SearchText.NormalizeDigits(text);
                string[] formats = ["yyyy-MM-dd", "yyyy-M-d", "d/M/yyyy", "dd/MM/yyyy"];
                return DateOnly.TryParseExact(digits, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                    ? day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : throw Invalid(label, "a day (yyyy-MM-dd)");
            }

            case CustomFieldKind.Choice:
                return optionKeys.Contains(text) ? text : throw Invalid(label, "one of its choices");

            default:
                return text.Length <= MemberFieldValue.ValueMaxLength ? text : throw Invalid(label, $"at most {MemberFieldValue.ValueMaxLength} characters");
        }
    }

    private static DomainException Invalid(string label, string what) =>
        new("invalid_field_value", $"The field '{label}' must be {what}.");
}
