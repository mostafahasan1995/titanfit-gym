namespace Gym.Domain;

/// <summary>
/// One change of the gym's input currency (<see cref="GymSettings.InputCurrency"/>). The plan prices, the private
/// training fee, the product prices and the opening cash of open shifts were converted at <see cref="SypPerUsd"/>.
/// Payments, sales and closed shifts keep what was recorded. Reports use the rate to put a period that spans the change
/// into one currency (<see cref="MoneyConverter"/>).
/// </summary>
public class CurrencyChange
{
    public int Id { get; set; }

    public Currency FromCurrency { get; set; }

    public Currency ToCurrency { get; set; }

    /// <summary>The rate the prices were converted at: Syrian pounds for 1 US dollar.</summary>
    public decimal SypPerUsd { get; set; }

    public int ChangedById { get; set; }

    public StaffMember? ChangedBy { get; set; }

    public DateTime ChangedAt { get; set; }

    /// <summary>How many plans were converted.</summary>
    public int PlansConverted { get; set; }

    /// <summary>How many cafeteria items were converted.</summary>
    public int ProductsConverted { get; set; }
}
