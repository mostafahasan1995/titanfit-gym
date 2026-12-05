namespace Gym.IntegrationTests.Api;

/// <summary>
/// H2: a switch of the input currency converts the recurring pay rules with an amount that still apply, like the
/// allowances; ended rules and percent rules stay as they are (own database: the switch changes the whole gym).
/// </summary>
public sealed class ListCurrencyTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_currency_switch_converts_the_amount_rules_still_in_use()
    {
        var admin = await fx.AdminAsync();
        var types = await admin.GetPayItemTypesAsync();
        var allowance = types.Single(t => t.Code == PayItemTypeCodes.Allowance);
        var social = types.Single(t => t.Code == PayItemTypeCodes.SocialInsurance);
        var running = await admin.CreatePayRuleAsync(new SavePayRuleRequest(allowance.Id, PayRuleScope.All, new DateOnly(2026, 6, 1), Amount: 20m));
        var ended = await admin.CreatePayRuleAsync(new SavePayRuleRequest(allowance.Id, PayRuleScope.All, new DateOnly(2026, 6, 1), Amount: 10m, ToMonth: new DateOnly(2026, 9, 1)));
        var percent = await admin.CreatePayRuleAsync(new SavePayRuleRequest(social.Id, PayRuleScope.All, new DateOnly(2026, 6, 1), Percent: 7m));

        await admin.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(Currency.Syp, 10_000m));

        var rules = await admin.GetPayRulesAsync();
        Assert.Equal(((decimal?)200_000m, Currency.Syp), (rules.Single(r => r.Id == running.Id).Amount, rules.Single(r => r.Id == running.Id).Currency));
        Assert.Equal(((decimal?)10m, Currency.Usd), (rules.Single(r => r.Id == ended.Id).Amount, rules.Single(r => r.Id == ended.Id).Currency));
        Assert.Equal(((decimal?)null, (decimal?)7m), (rules.Single(r => r.Id == percent.Id).Amount, rules.Single(r => r.Id == percent.Id).Percent));

        // A new rule now is in pounds; an amount rule edited without a new amount keeps its currency.
        var fresh = await admin.CreatePayRuleAsync(new SavePayRuleRequest(allowance.Id, PayRuleScope.All, new DateOnly(2026, 12, 1), Amount: 50_000m));
        Assert.Equal(Currency.Syp, fresh.Currency);
        var kept = await admin.UpdatePayRuleAsync(ended.Id, new SavePayRuleRequest(allowance.Id, PayRuleScope.All, new DateOnly(2026, 6, 1), Amount: 10m, ToMonth: new DateOnly(2026, 9, 1), Note: "Old"));
        Assert.Equal((Currency.Usd, "Old"), (kept.Currency, kept.Note));
    }
}
