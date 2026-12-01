using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Gym.Domain;

namespace Gym.UI.Controls;

/// <summary>
/// An amount, in gold: <c>&lt;controls:MoneyText Amount="{Binding Total}" /&gt;</c> shows the amount in the gym's input
/// currency (<see cref="ExchangeRates.InputCurrency"/>: "$12.50", or "150,000 ل.س" when prices are in pounds) and follows
/// it live. With <c>Currency="Syp"</c> / <c>"Usd"</c> (or a binding, e.g. a past payment's currency) the currency is
/// fixed. Western digits; follows the language switch. Put a <see cref="SypText"/> next to it for the pounds at the
/// day's rate (hidden when prices are in pounds).
/// </summary>
public sealed class MoneyText : TextBlock
{
    public static readonly DependencyProperty AmountProperty = DependencyProperty.Register(
        nameof(Amount), typeof(decimal), typeof(MoneyText), new FrameworkPropertyMetadata(0m, OnChanged));

    public static readonly DependencyProperty ShowCurrencyProperty = DependencyProperty.Register(
        nameof(ShowCurrency), typeof(bool), typeof(MoneyText), new FrameworkPropertyMetadata(true, OnChanged));

    /// <summary>The value of <see cref="Currency"/> while it is not set: the gym's input currency is shown.</summary>
    public const Currency InputCurrency = (Currency)(-1);

    // The default is not a real currency, so setting or binding Usd or Syp always counts as a change (also when the
    // value is the same as before), and the text follows it.
    public static readonly DependencyProperty CurrencyProperty = DependencyProperty.Register(
        nameof(Currency), typeof(Currency), typeof(MoneyText), new FrameworkPropertyMetadata(InputCurrency, OnChanged));

    public MoneyText()
    {
        PropertyChangedEventManager.AddHandler(UiLanguage.Instance, OnLanguageChanged, nameof(UiLanguage.Language));
        PropertyChangedEventManager.AddHandler(ExchangeRates.Current, OnLanguageChanged, string.Empty);
        Update();
    }

    /// <summary>In <see cref="Currency"/>, or in the input currency when it is not set.</summary>
    public decimal Amount
    {
        get => (decimal)GetValue(AmountProperty);
        set => SetValue(AmountProperty, value);
    }

    /// <summary>False shows only the number ("12.50").</summary>
    public bool ShowCurrency
    {
        get => (bool)GetValue(ShowCurrencyProperty);
        set => SetValue(ShowCurrencyProperty, value);
    }

    /// <summary>The currency of <see cref="Amount"/>. Not set: the gym's input currency.</summary>
    public Currency Currency
    {
        get => (Currency)GetValue(CurrencyProperty);
        set => SetValue(CurrencyProperty, value);
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((MoneyText)d).Update();

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e) => Update();

    /// <summary>The currency shown: <see cref="Currency"/> when it was set (locally, by a binding or a style), else the input currency.</summary>
    public Currency ShownCurrency => Enum.IsDefined(Currency) ? Currency : ExchangeRates.Current.InputCurrency;

    private void Update()
    {
        var currency = ShownCurrency;
        Text = ShowCurrency ? Money.Format(currency, Amount, UiLanguage.Current) : Money.FormatAmount(currency, Amount);
    }
}
