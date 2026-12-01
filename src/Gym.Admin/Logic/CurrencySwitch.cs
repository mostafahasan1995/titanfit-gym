using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>One line of the conversion preview: what, the price now, the price after the switch.</summary>
public sealed record CurrencySwitchRow(string What, string Before, string After);

/// <summary>
/// The preview shown before the input currency changes: every plan, the private training fee and a few cafeteria items
/// with their price now and after, converted exactly like the server does (<see cref="CurrencyRules.ConvertPrice"/>:
/// dollars to pounds × the rate rounded to the step, pounds to dollars ÷ the rate rounded to cents).
/// </summary>
public static class CurrencySwitch
{
    /// <summary>How many cafeteria items are listed by name (the rest are counted).</summary>
    public const int ItemExamples = 3;

    /// <summary>The rows of the preview. Without a rate (null or 0) the "after" column says "—".</summary>
    public static IReadOnlyList<CurrencySwitchRow> Preview(
        IReadOnlyList<PlanDto> plans,
        SettingsDto settings,
        IReadOnlyList<ProductDto> products,
        Currency to,
        decimal? sypPerUsd,
        AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(products);
        var step = settings.SypRoundingStep;
        string After(decimal amount, Currency from) =>
            sypPerUsd is { } rate && rate > 0
                ? Money.Format(to, CurrencyRules.ConvertPrice(amount, from, to, rate, step), language)
                : AdminText.Dash.For(language);

        var rows = new List<CurrencySwitchRow>();
        foreach (var plan in plans.OrderByDescending(p => p.IsActive).ThenBy(p => p.Months))
        {
            var name = SettingsText.PlanRow.Format(language, AdminText.Months(plan.Months, language));
            rows.Add(new(name, Money.Format(plan.PriceCurrency, plan.Price, language), After(plan.Price, plan.PriceCurrency)));
        }

        rows.Add(new(
            SettingsText.FeeRow.For(language),
            Money.Format(settings.InputCurrency, settings.PrivateTrainingMonthlyFee, language),
            After(settings.PrivateTrainingMonthlyFee, settings.InputCurrency)));

        foreach (var product in products.Where(p => p.IsActive).OrderBy(p => p.CategoryId).ThenBy(p => p.NameEn, StringComparer.OrdinalIgnoreCase).Take(ItemExamples))
        {
            var name = language == AppLanguage.Arabic ? product.NameAr : product.NameEn;
            rows.Add(new(name, Money.Format(product.PriceCurrency, product.Price, language), After(product.Price, product.PriceCurrency)));
        }

        return rows;
    }

    /// <summary>"4 plans, the private training fee and 17 cafeteria items are converted."</summary>
    public static string Summary(int plans, int products, AppLanguage language) =>
        SettingsText.SwitchCounts.Format(language, NumberText.Format(plans), NumberText.Format(products));
}
