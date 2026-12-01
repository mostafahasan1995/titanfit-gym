namespace Gym.Domain;

/// <summary>
/// Puts recorded amounts into one currency (<see cref="Target"/>, the gym's input currency today) for reports, the
/// dashboard and a shift summary, also over a period that spans a change of the input currency. Every payment, sale and
/// shift keeps the currency of its amounts (<c>price_currency</c> / <c>cash_currency</c>), what was paid and in which
/// currency, and the day's rate (dollar prices only). Nothing recorded is changed.
/// <list type="bullet">
/// <item>Same currency as the target: the amount as recorded.</item>
/// <item>A dollar payment taken in pounds, shown in pounds: the pounds really taken.</item>
/// <item>Otherwise: converted at the row's own rate (the day's rate stored with a dollar payment), else at the rate of
/// the currency change that ended the row's period (pounds to dollars, or dollars without a day's rate), else at
/// <c>fallbackRate</c>. Pounds are whole, dollars have cents.</item>
/// </list>
/// </summary>
public sealed class MoneyConverter
{
    private readonly List<(DateTime At, decimal SypPerUsd)> changes;
    private readonly decimal? fallbackRate;

    /// <param name="target">The currency to show totals in.</param>
    /// <param name="changes">The changes of the input currency (when, and the rate the prices were converted at).</param>
    /// <param name="fallbackRate">Used when neither the row nor a later change has a rate (the newest rate).</param>
    public MoneyConverter(Currency target, IEnumerable<(DateTime At, decimal SypPerUsd)>? changes = null, decimal? fallbackRate = null)
    {
        Target = target;
        this.changes = (changes ?? []).Where(c => c.SypPerUsd > 0).OrderBy(c => c.At).ToList();
        this.fallbackRate = fallbackRate is > 0 ? fallbackRate : null;
    }

    public Currency Target { get; }

    /// <summary>The rate of the first currency change after <paramref name="at"/> (the one that ended that period), or null.</summary>
    public decimal? RateAfter(DateTime at)
    {
        foreach (var (changedAt, rate) in changes)
        {
            if (changedAt > at)
            {
                return rate;
            }
        }

        return null;
    }

    /// <summary>
    /// A payment (subscription or sale) in <see cref="Target"/>: <paramref name="value"/> is its amount in
    /// <paramref name="priceCurrency"/>, <paramref name="paidAmount"/> what was taken in <paramref name="paidCurrency"/>,
    /// <paramref name="rate"/> the rate stored with it, <paramref name="at"/> when it was made.
    /// </summary>
    public decimal Payment(Currency priceCurrency, decimal value, Currency paidCurrency, decimal paidAmount, decimal? rate, DateTime at)
    {
        if (priceCurrency == Target)
        {
            return value;
        }

        return Target == Currency.Syp && paidCurrency == Currency.Syp
            ? paidAmount
            : Amount(priceCurrency, value, rate, at);
    }

    /// <summary>Another amount of a row (a line total, cash) in <see cref="Target"/>, at the row's rate or the change's rate.</summary>
    public decimal Amount(Currency currency, decimal value, decimal? rate, DateTime at)
    {
        if (currency == Target)
        {
            return value;
        }

        var used = rate is > 0 ? rate : RateAfter(at) ?? fallbackRate;
        if (used is not { } sypPerUsd)
        {
            return 0m;
        }

        return Target == Currency.Syp ? CurrencyRules.ToSyp(value, sypPerUsd) : CurrencyRules.ToUsd(value, sypPerUsd);
    }
}
