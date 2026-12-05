using Gym.Domain;

namespace Gym.Tests.Domain;

/// <summary>
/// The H2 list rules (docs/PLAN.md "Dynamic staff, lists and network (H2)", decision 4): which recurring pay rules apply
/// to a payroll line and what they are worth, the leave type flags, and the canonical custom field values.
/// </summary>
public sealed class ListRulesTests
{
    private static readonly DateOnly March = new(2027, 3, 1);

    private static PayRule Rule(PayRuleScope scope = PayRuleScope.All, decimal? amount = null, decimal? percent = 7m, int? positionId = null, int? staffId = null,
        DateOnly? from = null, DateOnly? to = null, bool active = true) => new()
    {
        Id = 1, TypeId = 1, Scope = scope, Amount = amount, Percent = amount is null ? percent : null, Currency = Currency.Usd, PositionId = positionId, StaffId = staffId,
        FromMonth = from ?? new DateOnly(2027, 1, 1), ToMonth = to, IsActive = active,
    };

    [Fact]
    public void A_rule_applies_in_its_months_to_the_staff_its_scope_covers()
    {
        Assert.True(ListRules.Applies(Rule(), March.AddDays(20), staffId: 5, positionId: null));
        Assert.False(ListRules.Applies(Rule(from: new DateOnly(2027, 4, 15)), March, 5, null)); // starts in April
        Assert.True(ListRules.Applies(Rule(to: new DateOnly(2027, 3, 31)), March, 5, null)); // its last month
        Assert.False(ListRules.Applies(Rule(to: new DateOnly(2027, 2, 10)), March, 5, null)); // ended in February
        Assert.False(ListRules.Applies(Rule(active: false), March, 5, null));

        Assert.True(ListRules.Applies(Rule(PayRuleScope.Position, positionId: 3), March, 5, 3));
        Assert.False(ListRules.Applies(Rule(PayRuleScope.Position, positionId: 3), March, 5, 4));
        Assert.False(ListRules.Applies(Rule(PayRuleScope.Position, positionId: 3), March, 5, null));
        Assert.True(ListRules.Applies(Rule(PayRuleScope.Staff, staffId: 5), March, 5, 3));
        Assert.False(ListRules.Applies(Rule(PayRuleScope.Staff, staffId: 6), March, 5, 3));
    }

    [Fact]
    public void A_percent_is_of_the_base_salary_and_rounded_like_the_other_parts()
    {
        Assert.Equal(17.50m, ListRules.Value(Rule(percent: 7m), 250m, 0m, Currency.Usd));
        Assert.Equal(12.13m, ListRules.Value(Rule(percent: 7m), 173.33m, 0m, Currency.Usd)); // 12.1331
        Assert.Equal(23_333m, ListRules.Value(Rule(percent: 7m), 333_333m, 0m, Currency.Syp)); // whole pounds
        Assert.Equal(20m, ListRules.Value(Rule(amount: 20m), 250m, 20m, Currency.Usd));
        Assert.Equal(230_000m, ListRules.Value(Rule(amount: 20m), 0m, 230_000m, Currency.Syp)); // the amount converted by the caller
        Assert.Equal(0m, ListRules.Value(Rule(percent: 7m), 0m, 0m, Currency.Usd)); // salary not set
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(20, 5)]
    [InlineData(0, null)]
    [InlineData(null, 0)]
    [InlineData(null, 101)]
    [InlineData(-3, null)]
    public void A_rule_needs_either_an_amount_or_a_percent(int? amount, int? percent)
    {
        var refused = Assert.Throws<DomainException>(() =>
            ListRules.CheckRule(amount, percent, Currency.Usd, PayRuleScope.All, null, null, March, null));
        Assert.Equal("invalid_pay_rule", refused.Code);
    }

    [Fact]
    public void A_rule_needs_its_target_and_months_in_order()
    {
        ListRules.CheckRule(20m, null, Currency.Usd, PayRuleScope.All, null, null, March, March);
        ListRules.CheckRule(null, 100m, Currency.Usd, PayRuleScope.Staff, null, 4, March, null);
        Assert.Equal("invalid_pay_rule", Assert.Throws<DomainException>(() =>
            ListRules.CheckRule(20m, null, Currency.Usd, PayRuleScope.Position, null, null, March, null)).Code);
        Assert.Equal("invalid_pay_rule", Assert.Throws<DomainException>(() =>
            ListRules.CheckRule(20m, null, Currency.Usd, PayRuleScope.Staff, null, null, March, null)).Code);
        Assert.Equal("invalid_pay_rule", Assert.Throws<DomainException>(() =>
            ListRules.CheckRule(20m, null, Currency.Usd, PayRuleScope.All, null, null, March, new DateOnly(2027, 2, 28))).Code);
    }

    [Fact]
    public void The_built_in_leave_types_keep_the_H1_rules_and_others_map_to_the_nearest_kind()
    {
        Assert.Equal((true, true), LeaveTypeCodes.FlagsOf(LeaveType.Annual));
        Assert.Equal((true, false), LeaveTypeCodes.FlagsOf(LeaveType.Sick));
        Assert.Equal((false, false), LeaveTypeCodes.FlagsOf(LeaveType.Unpaid));
        Assert.All(LeaveTypeEntry.Defaults(), t => Assert.Equal(LeaveTypeCodes.FlagsOf(t.BuiltIn!.Value), (t.Paid, t.FromAnnualBalance)));
        Assert.Equal(LeaveType.Unpaid, new LeaveTypeEntry { Paid = false, FromAnnualBalance = true }.Kind);
        Assert.Equal(LeaveType.Annual, new LeaveTypeEntry { Paid = true, FromAnnualBalance = true }.Kind);
        Assert.Equal(LeaveType.Sick, new LeaveTypeEntry { Paid = true, FromAnnualBalance = false }.Kind);
        Assert.Null(new LeaveTypeEntry { Code = null }.BuiltIn);
        Assert.Equal(LeaveTypeCodes.All, LeaveTypeEntry.Defaults().Select(t => t.Code!));
        Assert.Equal(PaymentMethodCodes.All, PaymentMethod.Defaults().Select(m => m.Code!));
        Assert.Equal(PayItemTypeCodes.All, PayItemType.Defaults().Select(t => t.Code!));
        Assert.Equal(PayItemKind.Deduction, PayItemType.Defaults().Single(t => t.Code == PayItemTypeCodes.SocialInsurance).Kind);
    }

    [Theory]
    [InlineData(CustomFieldKind.Number, " 72,5 ", "72.5")]
    [InlineData(CustomFieldKind.Number, "٨٠", "80")]
    [InlineData(CustomFieldKind.Number, "-3.250", "-3.25")]
    [InlineData(CustomFieldKind.Date, "2027-03-09", "2027-03-09")]
    [InlineData(CustomFieldKind.Date, "9/3/2027", "2027-03-09")]
    [InlineData(CustomFieldKind.Date, "٢٠٢٧-٠٣-٠٩", "2027-03-09")]
    [InlineData(CustomFieldKind.Choice, "O+", "O+")]
    [InlineData(CustomFieldKind.Text, "  Call Omar  ", "Call Omar")]
    [InlineData(CustomFieldKind.Text, "   ", null)]
    [InlineData(CustomFieldKind.Number, null, null)]
    public void Field_values_are_stored_canonical(CustomFieldKind kind, string? value, string? expected) =>
        Assert.Equal(expected, ListRules.NormalizeFieldValue(kind, value, ["A+", "O+"], "Field"));

    [Theory]
    [InlineData(CustomFieldKind.Number, "seventy")]
    [InlineData(CustomFieldKind.Date, "2027-13-01")]
    [InlineData(CustomFieldKind.Date, "tomorrow")]
    [InlineData(CustomFieldKind.Choice, "B+")]
    public void A_value_that_does_not_fit_the_kind_is_refused(CustomFieldKind kind, string value)
    {
        var refused = Assert.Throws<DomainException>(() => ListRules.NormalizeFieldValue(kind, value, ["A+", "O+"], "Field"));
        Assert.Equal("invalid_field_value", refused.Code);
    }

    [Fact]
    public void A_text_value_is_at_most_500_characters()
    {
        Assert.Equal(500, ListRules.NormalizeFieldValue(CustomFieldKind.Text, new string('x', 500), [], "Notes")!.Length);
        Assert.Equal("invalid_field_value", Assert.Throws<DomainException>(() =>
            ListRules.NormalizeFieldValue(CustomFieldKind.Text, new string('x', 501), [], "Notes")).Code);
    }
}
