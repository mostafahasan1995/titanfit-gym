namespace Gym.Domain;

/// <summary>System-wide settings edited by the admin. One row.</summary>
public class GymSettings
{
    public const int SingletonId = 1;
    public const decimal DefaultPrivateTrainingMonthlyFee = 25m;
    public const int MaxExpiringSoonDays = 60;

    public int Id { get; set; } = SingletonId;

    /// <summary>"Expiring soon" threshold in days (default 3).</summary>
    public int ExpiringSoonDays { get; set; } = SubscriptionRules.DefaultExpiringSoonDays;

    /// <summary>
    /// Fixed monthly fee of the private training service in the <see cref="InputCurrency"/>, the same for all private
    /// trainers.
    /// </summary>
    public decimal PrivateTrainingMonthlyFee { get; set; } = DefaultPrivateTrainingMonthlyFee;

    /// <summary>
    /// The currency prices are entered, shown and paid in: US dollars (the default; pounds at the day's rate are shown
    /// next to them and can be taken) or Syrian pounds (no exchange rate needed). Plan prices, the private training fee
    /// and product prices are in this currency.
    /// </summary>
    public Currency InputCurrency { get; set; } = Currency.Usd;

    /// <summary>Amounts in Syrian pounds are rounded to a multiple of this many pounds (default 1).</summary>
    public int SypRoundingStep { get; set; } = CurrencyRules.DefaultSypRoundingStep;

    public DateTime UpdatedAt { get; set; }

    /// <summary>The gym opens (H1, staff schedule). Default 07:00.</summary>
    public TimeOnly GymOpensAt { get; set; } = HrDefaults.GymOpensAt;

    /// <summary>The gym closes (H1). Default 23:00.</summary>
    public TimeOnly GymClosesAt { get; set; } = HrDefaults.GymClosesAt;

    /// <summary>Changes the gym hours (it must open before it closes).</summary>
    public void SetGymHours(TimeOnly opensAt, TimeOnly closesAt, DateTime nowUtc)
    {
        if (opensAt >= closesAt)
        {
            throw new DomainException("invalid_gym_hours", "The gym must open before it closes.");
        }

        GymOpensAt = opensAt;
        GymClosesAt = closesAt;
        UpdatedAt = nowUtc;
    }

    public void Update(int expiringSoonDays, decimal privateTrainingMonthlyFee, DateTime nowUtc, int sypRoundingStep = CurrencyRules.DefaultSypRoundingStep)
    {
        if (expiringSoonDays is < 0 or > MaxExpiringSoonDays)
        {
            throw new DomainException("invalid_setting", $"The expiring-soon threshold must be 0 to {MaxExpiringSoonDays} days.");
        }

        if (privateTrainingMonthlyFee < 0 || privateTrainingMonthlyFee > CurrencyRules.MaxAmount(InputCurrency))
        {
            throw new DomainException("invalid_setting", "The private training fee cannot be negative.");
        }

        if (sypRoundingStep is < 1 or > CurrencyRules.MaxSypRoundingStep)
        {
            throw new DomainException("invalid_setting", $"The rounding step must be 1 to {CurrencyRules.MaxSypRoundingStep} pounds.");
        }

        ExpiringSoonDays = expiringSoonDays;
        PrivateTrainingMonthlyFee = CurrencyRules.Round(privateTrainingMonthlyFee, InputCurrency);
        SypRoundingStep = sypRoundingStep;
        UpdatedAt = nowUtc;
    }

    /// <summary>
    /// Switches the input currency to <paramref name="to"/> and converts the private training fee at
    /// <paramref name="sypPerUsd"/> (see <see cref="CurrencyRules.ConvertPrice"/>). The plans and products are converted
    /// by the caller in the same transaction.
    /// </summary>
    public void ChangeInputCurrency(Currency to, decimal sypPerUsd, DateTime nowUtc)
    {
        if (!Enum.IsDefined(to))
        {
            throw new DomainException("validation", "The currency is not valid.");
        }

        if (to == InputCurrency)
        {
            throw new DomainException("currency_unchanged", $"The prices are already in {to}.");
        }

        PrivateTrainingMonthlyFee = CurrencyRules.ConvertPrice(PrivateTrainingMonthlyFee, InputCurrency, to, sypPerUsd, SypRoundingStep);
        InputCurrency = to;
        UpdatedAt = nowUtc;
    }
}
