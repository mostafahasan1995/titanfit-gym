using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>Reads what the admin typed. Each check gives the value or the message to show under the input.</summary>
public static class FormChecks
{
    /// <summary>A whole number from <paramref name="min"/> to <paramref name="max"/> (Western or Arabic-Indic digits).</summary>
    public static (int? Value, LocalText? Error) WholeNumber(string? text, int min, int max)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, AdminText.Required);
        }

        var digits = SearchText.NormalizeDigits(text.Trim()).Replace(",", "", StringComparison.Ordinal).Replace("٬", "", StringComparison.Ordinal);
        if (!int.TryParse(digits, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var value))
        {
            return (null, AdminText.WholeNumber);
        }

        return value < min || value > max ? (null, RangeError(min, max)) : (value, null);
    }

    /// <summary>An amount in US dollars, 0 or more, at most 2 decimals ("20", "12.50", "1,250.00", "١٢٫٥").</summary>
    public static (decimal? Value, LocalText? Error) Amount(string? text) => Amount(text, Currency.Usd);

    /// <summary>
    /// An amount in <paramref name="currency"/>, 0 or more: dollars with at most 2 decimals, or whole Syrian pounds
    /// ("230000", "230,000", "٢٣٠٠٠٠").
    /// </summary>
    public static (decimal? Value, LocalText? Error) Amount(string? text, Currency currency)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, AdminText.Required);
        }

        var error = currency == Currency.Syp ? AdminText.AmountInvalidSyp : AdminText.AmountInvalid;
        return Money.Parse(currency, text) is { } amount && amount >= 0 && amount <= CurrencyRules.MaxAmount(currency) ? (amount, null) : (null, error);
    }

    /// <summary>An exchange rate: Syrian pounds for 1 US dollar, more than 0 ("11500", "11,500", "١١٥٠٠").</summary>
    public static (decimal? Value, LocalText? Error) Rate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, AdminText.Required);
        }

        return Money.Parse(text) is { } rate && rate > 0 && rate <= ExchangeRate.MaxSypPerUsd ? (rate, null) : (null, AdminText.RateInvalid);
    }

    /// <summary>Trimmed text, or the "required" message when empty.</summary>
    public static (string? Value, LocalText? Error) Required(string? text) =>
        string.IsNullOrWhiteSpace(text) ? (null, AdminText.Required) : (text.Trim(), null);

    /// <summary>"Enter a number from 0 to 60." with the numbers filled in (both languages).</summary>
    public static LocalText RangeError(int min, int max) => new(
        AdminText.NumberRange.Format(AppLanguage.English, min, max),
        AdminText.NumberRange.Format(AppLanguage.Arabic, min, max));

    /// <summary>Empty text means null; otherwise trimmed.</summary>
    public static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>
/// The settings page form: expiring-soon days (0 to 60), the private training fee (in the input currency) and the
/// rounding step of amounts in Syrian pounds (whole pounds, 1 or more).
/// </summary>
public static class SettingsForm
{
    public const int MaxExpiringSoonDays = GymSettings.MaxExpiringSoonDays;

    public sealed record Result(
        int? ExpiringSoonDays, decimal? PrivateTrainingFee, int? SypRoundingStep, LocalText? DaysError, LocalText? FeeError, LocalText? StepError = null)
    {
        public bool IsValid => DaysError is null && FeeError is null && StepError is null;
    }

    public static Result Validate(string? days, string? fee, string? roundingStep = "1", Currency currency = Currency.Usd)
    {
        var (dayValue, dayError) = FormChecks.WholeNumber(days, 0, MaxExpiringSoonDays);
        var (feeValue, feeError) = FormChecks.Amount(fee, currency);
        var (stepValue, stepError) = FormChecks.WholeNumber(roundingStep, 1, CurrencyRules.MaxSypRoundingStep);
        return new Result(dayValue, feeValue, stepValue, dayError, feeError, stepError);
    }
}
