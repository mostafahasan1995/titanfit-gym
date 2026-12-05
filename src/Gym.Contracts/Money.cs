namespace Gym.Contracts;

/// <summary>
/// How the customer pays. <see cref="ExchangeRateId"/> is the rate the station showed (so the amount in pounds is the
/// one the customer saw); without it the server uses the newest rate. Paying in pounds needs a rate
/// (<c>no_exchange_rate</c>). <see cref="PaymentMethodId"/> (H2): how the customer paid (null: cash;
/// <c>payment_method_not_found</c> for an unknown one).
/// </summary>
public sealed record PaymentRequest(Currency Currency = Currency.Usd, int? ExchangeRateId = null, int? PaymentMethodId = null);

/// <summary>
/// One exchange rate the manager entered: Syrian pounds for 1 US dollar. <see cref="Kept"/>: the manager kept the
/// previous rate for that day ("Keep same rate").
/// </summary>
public sealed record ExchangeRateDto(int Id, DateOnly Date, decimal SypPerUsd, int EnteredById, string EnteredBy, DateTime EnteredAt, bool Kept = false);

/// <summary>
/// The rate in use: the newest one entered (<see cref="Rate"/>, null when none exists yet). <see cref="State"/> says
/// whether it is today's (<see cref="ExchangeRateState.Today"/>), an older one still in use
/// (<see cref="ExchangeRateState.Stale"/>, warn) or missing (<see cref="ExchangeRateState.None"/>: amounts in pounds are
/// hidden, dollars still work). <see cref="Today"/> is the server's local day. <see cref="InputCurrency"/> is the
/// currency prices are entered and shown in: in Syrian pounds no rate is needed and nothing is shown in dollars.
/// </summary>
public sealed record ExchangeRateStatusDto(
    DateOnly Today, ExchangeRateDto? Rate, ExchangeRateState State, int SypRoundingStep, Currency InputCurrency = Currency.Usd);

/// <summary>Today's rate: Syrian pounds for 1 US dollar (more than 0).</summary>
public sealed record SetExchangeRateRequest(decimal SypPerUsd);

/// <summary>
/// What was taken in each currency: <see cref="Usd"/> = the dollars taken, <see cref="Syp"/> = the pounds taken (whole
/// pounds), <see cref="UsdValue"/> and <see cref="SypValue"/> = their value in the report's currency (the gym's input
/// currency: in dollars the pounds are worth their dollar value, in pounds the dollars their pounds), and the counts.
/// </summary>
public sealed record CurrencyTotals(decimal Usd, decimal Syp, decimal UsdValue, decimal SypValue, int UsdCount = 0, int SypCount = 0)
{
    /// <summary>
    /// Adds up payments: each one's currency, the amount taken in it, and its value in the report's currency.
    /// </summary>
    public static CurrencyTotals Of(IEnumerable<(Currency Currency, decimal Paid, decimal Value)> payments)
    {
        ArgumentNullException.ThrowIfNull(payments);
        decimal usd = 0, syp = 0, usdValue = 0, sypValue = 0;
        int usdCount = 0, sypCount = 0;
        foreach (var (currency, paid, value) in payments)
        {
            if (currency == Currency.Syp)
            {
                syp += paid;
                sypValue += value;
                sypCount++;
            }
            else
            {
                usd += paid;
                usdValue += value;
                usdCount++;
            }
        }

        return new CurrencyTotals(usd, syp, usdValue, sypValue, usdCount, sypCount);
    }
}

/// <summary>
/// Switches the input currency. To US dollars a rate is required (it is saved as today's rate); to Syrian pounds the
/// rate given, else the newest one, converts the prices.
/// </summary>
public sealed record ChangeCurrencyRequest(Currency InputCurrency, decimal? SypPerUsd = null);

/// <summary>One change of the input currency: the rate the prices were converted at, who did it, and how many prices changed.</summary>
public sealed record CurrencyChangeDto(
    int Id,
    Currency FromCurrency,
    Currency ToCurrency,
    decimal SypPerUsd,
    int ChangedById,
    string ChangedBy,
    DateTime ChangedAt,
    int PlansConverted,
    int ProductsConverted);

/// <summary>The answer to a change of the input currency: the new settings and what was converted.</summary>
public sealed record CurrencyChangeResultDto(SettingsDto Settings, CurrencyChangeDto Change);
