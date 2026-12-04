using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// The exchange rate part of the sample: a month of rates (today's included), payments in both currencies, and the
/// input currency (US dollars, or Syrian pounds after <see cref="ChangeInputCurrencyAsync"/>).
/// </summary>
public sealed partial class SampleGymApi
{
    /// <summary>Today's sample rate: Syrian pounds for 1 US dollar.</summary>
    public const decimal SampleRate = 11_500m;

    private readonly List<ExchangeRateDto> rates = [];
    private readonly List<CurrencyChangeDto> currencyChanges = [];

    public Task<ExchangeRateStatusDto> GetExchangeRateAsync(CancellationToken ct = default) => Task.FromResult(RateStatus());

    public Task<ExchangeRateDto> SetExchangeRateAsync(SetExchangeRateRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.SypPerUsd <= 0 || request.SypPerUsd > ExchangeRate.MaxSypPerUsd)
        {
            throw Bad("invalid_exchange_rate", "The exchange rate must be more than 0 pounds for 1 dollar.");
        }

        var by = current ?? staff.First(s => s.Role == StaffRole.Admin);
        var rate = new ExchangeRateDto(rates.Count == 0 ? 1 : rates.Max(r => r.Id) + 1, Today, Math.Round(request.SypPerUsd, 2), by.Id, by.FullName, DateTime.UtcNow);
        rates.Add(rate);
        Live.PublishExchangeRateChanged(RateStatus());
        return Task.FromResult(rate);
    }

    public Task<IReadOnlyList<ExchangeRateDto>> GetExchangeRatesAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        ListOf(rates.Where(r => (from is null || r.Date >= from) && (to is null || r.Date <= to)).OrderByDescending(r => r.EnteredAt).ThenByDescending(r => r.Id));

    public Task<ExchangeRateDto> KeepExchangeRateAsync(CancellationToken ct = default)
    {
        var last = NewestRate() ?? throw Bad("no_exchange_rate", "No exchange rate has been entered yet: enter one first.");
        var by = current ?? staff.First(s => s.Role == StaffRole.Admin);
        var rate = new ExchangeRateDto(rates.Max(r => r.Id) + 1, Today, last.SypPerUsd, by.Id, by.FullName, DateTime.UtcNow, Kept: true);
        rates.Add(rate);
        Live.PublishExchangeRateChanged(RateStatus());
        return Task.FromResult(rate);
    }

    public Task<ExchangeRateStatusDto> GetRateReminderStatusAsync(CancellationToken ct = default) => Task.FromResult(RateStatus());

    public Task<IReadOnlyList<CurrencyChangeDto>> GetCurrencyChangesAsync(CancellationToken ct = default) =>
        ListOf(currencyChanges.OrderByDescending(c => c.ChangedAt).ThenByDescending(c => c.Id));

    /// <summary>Like the server: converts the plans, the fee, the products and open shifts at one rate, records the change.</summary>
    public async Task<CurrencyChangeResultDto> ChangeInputCurrencyAsync(ChangeCurrencyRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var from = settings.InputCurrency;
        var to = request.InputCurrency;
        if (!Enum.IsDefined(to))
        {
            throw Bad("validation", "The currency is not valid.");
        }

        if (to == from)
        {
            throw Bad("currency_unchanged", "The prices are already in this currency.");
        }

        decimal rate;
        if (request.SypPerUsd is { } typed)
        {
            rate = (await SetExchangeRateAsync(new SetExchangeRateRequest(typed), ct).ConfigureAwait(false)).SypPerUsd;
        }
        else if (to == Currency.Usd || NewestRate() is not { } newest)
        {
            throw Bad("exchange_rate_required", "Enter an exchange rate to convert the prices.");
        }
        else
        {
            rate = newest.SypPerUsd;
        }

        var step = settings.SypRoundingStep;
        decimal Convert(decimal amount, Currency currency) => CurrencyRules.ConvertPrice(amount, currency, to, rate, step);
        var plansConverted = 0;
        for (var i = 0; i < plans.Count; i++)
        {
            if (plans[i].PriceCurrency != to)
            {
                plans[i] = plans[i] with { Price = Convert(plans[i].Price, plans[i].PriceCurrency), PriceCurrency = to };
                plansConverted++;
            }
        }

        var productsConverted = 0;
        foreach (var product in products.Where(p => p.PriceCurrency != to))
        {
            product.Price = Convert(product.Price, product.PriceCurrency);
            product.PriceCurrency = to;
            productsConverted++;
        }

        ConvertHrPrices(to, Convert);
        for (var i = 0; i < shifts.Count; i++)
        {
            if (shifts[i].ClosedAt is null && shifts[i].CashCurrency != to)
            {
                shifts[i] = shifts[i] with { OpeningCash = Convert(shifts[i].OpeningCash, shifts[i].CashCurrency), CashCurrency = to };
            }
        }

        settings = settings with { PrivateTrainingMonthlyFee = Convert(settings.PrivateTrainingMonthlyFee, from), InputCurrency = to };
        var by = current ?? staff.First(s => s.Role == StaffRole.Admin);
        var change = new CurrencyChangeDto(
            currencyChanges.Count + 1, from, to, rate, by.Id, by.FullName, DateTime.UtcNow, plansConverted, productsConverted);
        currencyChanges.Add(change);
        Live.PublishSettingsChanged(settings);
        Live.PublishExchangeRateChanged(RateStatus());
        return new CurrencyChangeResultDto(settings, change);
    }

    /// <summary>
    /// For the screenshots of the Syrian pound mode: switches the input currency at the newest rate (or today's sample
    /// rate) as the admin, like the Settings page does. Publishes the live events.
    /// </summary>
    public async Task SimulateInputCurrencyAsync(Currency currency)
    {
        if (settings.InputCurrency == currency)
        {
            return;
        }

        var rate = NewestRate()?.SypPerUsd;
        await ChangeInputCurrencyAsync(new ChangeCurrencyRequest(currency, currency == Currency.Usd || rate is null ? SampleRate : null)).ConfigureAwait(false);
    }

    /// <summary>
    /// For the screenshots of the warnings: <see cref="ExchangeRateState.Stale"/> removes today's rates (yesterday's is
    /// used), <see cref="ExchangeRateState.None"/> removes them all, <see cref="ExchangeRateState.Today"/> adds today's
    /// sample rate back when it is missing. Publishes <see cref="SampleLiveConnection.ExchangeRateChanged"/>.
    /// </summary>
    public void SimulateExchangeRate(ExchangeRateState state)
    {
        switch (state)
        {
            case ExchangeRateState.None:
                rates.Clear();
                break;
            case ExchangeRateState.Stale:
                rates.RemoveAll(r => r.Date >= Today);
                if (rates.Count == 0)
                {
                    AddRate(Today.AddDays(-1), SampleRate - 100);
                }

                break;
            default:
                if (rates.All(r => r.Date < Today))
                {
                    AddRate(Today, SampleRate);
                }

                break;
        }

        Live.PublishExchangeRateChanged(RateStatus());
    }

    private ExchangeRateStatusDto RateStatus()
    {
        var newest = NewestRate();
        return new ExchangeRateStatusDto(Today, newest, CurrencyRules.GetState(newest?.Date, Today), settings.SypRoundingStep, settings.InputCurrency);
    }

    private ExchangeRateDto? NewestRate() => rates.OrderByDescending(r => r.EnteredAt).ThenByDescending(r => r.Id).FirstOrDefault();

    /// <summary>
    /// What the customer pays for a price of <paramref name="usd"/> in <paramref name="priceCurrency"/>, like the server
    /// (pounds as they are; dollars at the shown rate, else the newest).
    /// </summary>
    private PaymentAmount Due(decimal usd, Currency priceCurrency, PaymentRequest? payment)
    {
        if (priceCurrency == Currency.Syp)
        {
            return CurrencyRules.Due(usd, Currency.Syp, null, settings.SypRoundingStep, Currency.Syp);
        }

        decimal? rate = payment?.ExchangeRateId is { } id
            ? (rates.FirstOrDefault(r => r.Id == id) ?? throw NotFound("exchange_rate_not_found", "No such exchange rate.")).SypPerUsd
            : NewestRate()?.SypPerUsd;
        try
        {
            return CurrencyRules.Due(usd, payment?.Currency ?? Currency.Usd, rate, settings.SypRoundingStep);
        }
        catch (DomainException ex)
        {
            throw Bad(ex.Code, ex.Message);
        }
    }

    private void AddRate(DateOnly day, decimal sypPerUsd)
    {
        var admin = staff.First(s => s.Role == StaffRole.Admin);
        rates.Add(new ExchangeRateDto(rates.Count == 0 ? 1 : rates.Max(r => r.Id) + 1, day, sypPerUsd, admin.Id, admin.FullName, EnteredAt(day)));
    }

    /// <summary>
    /// When a seeded rate was entered: 08:15 that day, but never later than a minute ago. The newest rate is the one
    /// entered last (like the server: by entry time, then id), so a rate entered now (before 08:15) must come after
    /// today's seeded one.
    /// </summary>
    private static DateTime EnteredAt(DateOnly day)
    {
        var at = At(day, 8, 15);
        var past = DateTime.UtcNow.AddMinutes(-1);
        return at <= past ? at : new DateTime(Math.Max(past.Ticks, At(day, 0, 0).Ticks), DateTimeKind.Utc);
    }

    /// <summary>The rate of a past day (the one entered that day or before), for the seeded payments.</summary>
    private decimal? RateOn(DateOnly day) =>
        rates.Where(r => r.Date <= day).OrderByDescending(r => r.EnteredAt).Select(r => (decimal?)r.SypPerUsd).FirstOrDefault();

    /// <summary>A month of rates, one a day, slowly rising to today's <see cref="SampleRate"/>.</summary>
    private void SeedRates()
    {
        for (var back = 29; back >= 0; back--)
        {
            AddRate(Today.AddDays(-back), SampleRate - (back + 1) / 2 * 20);
        }
    }
}
