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

    /// <summary>The gym's name (H2): the LAN discovery answer and, later, receipts. Default "TitanFit".</summary>
    public string GymName { get; set; } = DefaultGymName;

    /// <summary>The first day of the weekly report's week (H2). Default Saturday (Saturday to Friday).</summary>
    public DayOfWeek WeekStartsOn { get; set; } = DefaultWeekStartsOn;

    public const string DefaultGymName = "TitanFit";
    public const int GymNameMaxLength = 64;
    public const DayOfWeek DefaultWeekStartsOn = DayOfWeek.Saturday;

    // H3 (documents): the gym's details the document placeholders are filled from, and the contracts' notice days.
    public const int LegalNameMaxLength = 128;
    public const int AddressMaxLength = 200;
    public const int PhoneMaxLength = 32;
    public const int ManagerNameMaxLength = 128;
    public const int RegistrationNoMaxLength = 64;

    /// <summary>The gym's legal (company) name on the documents ({{gym.legal_name}}; the gym name when empty).</summary>
    public string? LegalName { get; set; }

    /// <summary>The gym's address ({{gym.address}}).</summary>
    public string? Address { get; set; }

    /// <summary>The gym's phone ({{gym.phone}}).</summary>
    public string? Phone { get; set; }

    /// <summary>The manager who signs for the gym ({{gym.manager}}).</summary>
    public string? ManagerName { get; set; }

    /// <summary>The commercial registration number, optional ({{gym.registration_no}}).</summary>
    public string? RegistrationNo { get; set; }

    /// <summary>A contract is "expiring" in its last this many days (default 30): a notice and a reminder, never a block.</summary>
    public int ContractNoticeDays { get; set; } = ContractRules.DefaultNoticeDays;

    /// <summary>
    /// Sets the document details (H3): an empty text clears one, null keeps it (<c>invalid_setting</c> when too long);
    /// the notice days 0 to 365 (null keeps them).
    /// </summary>
    public void SetDocumentInfo(string? legalName, string? address, string? phone, string? managerName, string? registrationNo, int? contractNoticeDays, DateTime nowUtc)
    {
        LegalName = Text(legalName, LegalName, LegalNameMaxLength, "legal name");
        Address = Text(address, Address, AddressMaxLength, "address");
        Phone = Text(phone, Phone, PhoneMaxLength, "phone");
        ManagerName = Text(managerName, ManagerName, ManagerNameMaxLength, "manager name");
        RegistrationNo = Text(registrationNo, RegistrationNo, RegistrationNoMaxLength, "registration number");
        if (contractNoticeDays is { } days)
        {
            if (days is < 0 or > ContractRules.MaxNoticeDays)
            {
                throw new DomainException("invalid_setting", $"The contract notice is 0 to {ContractRules.MaxNoticeDays} days.");
            }

            ContractNoticeDays = days;
        }

        UpdatedAt = nowUtc;

        static string? Text(string? value, string? current, int max, string field)
        {
            if (value is null)
            {
                return current;
            }

            var trimmed = value.Trim();
            if (trimmed.Length > max)
            {
                throw new DomainException("invalid_setting", $"The {field} can be at most {max} characters.");
            }

            return trimmed.Length == 0 ? null : trimmed;
        }
    }

    /// <summary>Changes the gym name and the week's first day (H2); null keeps a value.</summary>
    public void SetGymNameAndWeek(string? gymName, DayOfWeek? weekStartsOn, DateTime nowUtc)
    {
        if (gymName is not null)
        {
            var name = gymName.Trim();
            if (name.Length is 0 or > GymNameMaxLength)
            {
                throw new DomainException("invalid_setting", $"The gym name must be 1 to {GymNameMaxLength} characters.");
            }

            GymName = name;
        }

        if (weekStartsOn is { } day)
        {
            if (!Enum.IsDefined(day))
            {
                throw new DomainException("invalid_setting", "The week's first day is not valid.");
            }

            WeekStartsOn = day;
        }

        UpdatedAt = nowUtc;
    }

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
