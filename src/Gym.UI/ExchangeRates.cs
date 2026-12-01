using System.ComponentModel;
using System.Net.Http;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.UI;

/// <summary>
/// The money state of this station, shared by every page and control: the gym's input currency
/// (<see cref="InputCurrency"/>) and the exchange rate in use (Syrian pounds for 1 US dollar). The window loads it at
/// login, keeps it current from the live updates and reloads it every few minutes (a rate from yesterday turns stale
/// after midnight). Change it on the UI thread only.
/// <para>
/// Prices in US dollars: the pounds at the rate are shown next to them and can be taken. No rate (<see cref="HasRate"/>
/// false): amounts in pounds are hidden and only dollars can be taken. A rate from an earlier day (<see cref="IsStale"/>)
/// is still used (the Admin app warns). Prices in Syrian pounds (<see cref="IsSypMode"/>): no rate is used, nothing is
/// shown in dollars and every payment is in pounds.
/// </para>
/// </summary>
public sealed class ExchangeRates : INotifyPropertyChanged
{
    private ExchangeRateStatusDto? status;

    /// <summary>The one used by the controls (<see cref="Controls.SypText"/>, <see cref="Controls.CurrencyPicker"/>) and the shell.</summary>
    public static ExchangeRates Current { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised after every change (also when the same values come again).</summary>
    public event EventHandler? Changed;

    /// <summary>What the server said last, or null before it was loaded (or after logout).</summary>
    public ExchangeRateStatusDto? Status => status;

    public bool IsLoaded => status is not null;

    /// <summary>The currency prices are entered, shown and paid in (US dollars before loading).</summary>
    public Currency InputCurrency => status?.InputCurrency ?? Currency.Usd;

    /// <summary>The gym works in Syrian pounds: no exchange rate, no dollars anywhere.</summary>
    public bool IsSypMode => InputCurrency == Currency.Syp;

    /// <summary>The newest rate entered, or null.</summary>
    public ExchangeRateDto? Rate => status?.Rate;

    /// <summary>Pounds for 1 dollar, or null when no rate exists.</summary>
    public decimal? SypPerUsd => status?.Rate?.SypPerUsd;

    public bool HasRate => SypPerUsd is > 0;

    /// <summary>
    /// <see cref="ExchangeRateState.Today"/>, <see cref="ExchangeRateState.Stale"/> or
    /// <see cref="ExchangeRateState.None"/> (also before it was loaded). The later of the server's and this PC's day counts.
    /// </summary>
    public ExchangeRateState State
    {
        get
        {
            if (status is null)
            {
                return ExchangeRateState.None;
            }

            var today = DateOnly.FromDateTime(DateTime.Today);
            return CurrencyRules.GetState(status.Rate?.Date, status.Today > today ? status.Today : today);
        }
    }

    public bool IsStale => State == ExchangeRateState.Stale;

    /// <summary>Amounts in pounds are rounded to a multiple of this (default 1).</summary>
    public int RoundingStep => status?.SypRoundingStep ?? CurrencyRules.DefaultSypRoundingStep;

    /// <summary>
    /// The pounds for a dollar price of <paramref name="usd"/> at the rate, rounded; null without a rate, and null when
    /// prices are in pounds already (nothing to convert).
    /// </summary>
    public decimal? ToSyp(decimal usd) => !IsSypMode && SypPerUsd is { } rate && rate > 0 ? CurrencyRules.ToSyp(usd, rate, RoundingStep) : null;

    /// <summary>
    /// What the customer pays for a price of <paramref name="usd"/> in <paramref name="currency"/>: the dollars, or the
    /// rounded pounds. Pounds without a rate fall back to dollars (the pickers do not offer pounds then). With prices in
    /// pounds the price itself, in pounds.
    /// </summary>
    public PaymentAmount Due(decimal usd, Currency currency)
    {
        if (IsSypMode)
        {
            return new PaymentAmount(Currency.Syp, usd, null, Currency.Syp);
        }

        return currency == Currency.Syp && SypPerUsd is { } rate && rate > 0
            ? new PaymentAmount(Currency.Syp, CurrencyRules.ToSyp(usd, rate, RoundingStep), rate)
            : new PaymentAmount(Currency.Usd, usd, SypPerUsd);
    }

    /// <summary>
    /// The payment to send: the currency and the rate shown (so the server uses the same amount in pounds). With prices
    /// in pounds: pounds, no rate.
    /// </summary>
    public PaymentRequest Payment(Currency currency) =>
        IsSypMode ? new(Currency.Syp, null) : new(currency == Currency.Syp && HasRate ? Currency.Syp : Currency.Usd, Rate?.Id);

    /// <summary>Whether pounds can be taken: always with prices in pounds, else while a rate exists.</summary>
    public bool CanTakeSyp => IsSypMode || HasRate;

    /// <summary>An amount in the input currency: "$12.50", or "150,000 ل.س" with prices in pounds.</summary>
    public string Format(decimal amount, AppLanguage language) => Money.Format(InputCurrency, amount, language);

    /// <summary>
    /// The price with its pounds at the rate ("$20.00 · 230,000 SYP"); in pounds only the price ("230,000 SYP").
    /// </summary>
    public string FormatWithSyp(decimal amount, AppLanguage language) =>
        IsSypMode ? Money.FormatSyp(amount, language) : Money.FormatWithSyp(amount, ToSyp(amount), language);

    /// <summary>Reads an amount typed in the input currency (dollars with up to 2 decimals, or whole pounds).</summary>
    public decimal? Parse(string? text) => Money.Parse(InputCurrency, text);

    /// <summary>"12.50" or "150,000": the amount for a text box, without the currency.</summary>
    public string FormatAmount(decimal amount) => Money.FormatAmount(InputCurrency, amount);

    public void Set(ExchangeRateStatusDto? value)
    {
        status = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Loads the rate. A failure keeps the last one (the server may be restarting); a lost login is passed on.</summary>
    public async Task RefreshAsync(IGymApi api, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(api);
        try
        {
            Set(await api.GetExchangeRateAsync(ct).ConfigureAwait(true));
        }
        catch (GymApiException ex) when (!ErrorText.IsSessionExpired(ex))
        {
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
        }
    }
}
