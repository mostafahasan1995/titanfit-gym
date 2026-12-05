using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Tests.Foundation;

/// <summary>
/// The H2 dynamic lists in the sample (docs/PLAN.md "Dynamic staff, lists and network (H2)", decision 4): every list the
/// screens need, the recurring pay rules in the payroll drafts (and not in the paid month), custom fields on members and
/// staff, typed adjustments, a custom leave type and payments by card, following the server's rules.
/// </summary>
public sealed class SampleListsTests
{
    private readonly SampleGymApi api = new();

    private DateOnly ThisMonth => new(api.Today.Year, api.Today.Month, 1);

    [Fact]
    public async Task The_lists_have_the_built_in_rows_and_some_of_the_managers_own()
    {
        var payTypes = await api.GetPayItemTypesAsync(includeInactive: true);
        Assert.Equal(PayItemTypeCodes.All, payTypes.Where(t => t.IsBuiltIn).Select(t => t.Code!));
        Assert.Contains(payTypes, t => !t.IsBuiltIn && t.Kind == PayItemKind.Deduction);
        Assert.Contains(payTypes, t => !t.IsActive);
        Assert.DoesNotContain(await api.GetPayItemTypesAsync(), t => !t.IsActive);

        var leaveTypes = await api.GetLeaveTypesAsync();
        Assert.Equal([LeaveType.Annual, LeaveType.Sick, LeaveType.Unpaid], leaveTypes.Where(t => t.IsBuiltIn).Select(t => t.BuiltIn!.Value));
        Assert.Contains(leaveTypes, t => !t.IsBuiltIn && t.Paid && !t.FromAnnualBalance);

        var methods = await api.GetPaymentMethodsAsync();
        Assert.Equal(PaymentMethodCodes.All, methods.Where(m => m.IsBuiltIn).Select(m => m.Code!));

        var memberFields = await api.GetCustomFieldsAsync(CustomFieldEntity.Member);
        Assert.Equal(4, memberFields.Count);
        Assert.Equal(
            [CustomFieldKind.Choice, CustomFieldKind.Text, CustomFieldKind.Number, CustomFieldKind.Date],
            memberFields.Select(f => f.Kind));
        Assert.Equal(8, memberFields[0].Options.Count);
        Assert.Equal(2, (await api.GetCustomFieldsAsync(CustomFieldEntity.Staff)).Count);
        Assert.Equal(6, (await api.GetCustomFieldsAsync()).Count);
    }

    [Fact]
    public async Task The_pay_rules_are_their_own_lines_in_the_drafts_and_the_paid_month_stays_as_it_was()
    {
        var rules = await api.GetPayRulesAsync();
        Assert.Equal([PayRuleScope.All, PayRuleScope.Position, PayRuleScope.Staff], rules.Select(r => r.Scope));

        var lastMonth = await api.GetPayrollAsync(ThisMonth.AddMonths(-1).Year, ThisMonth.AddMonths(-1).Month);
        Assert.Equal(PayrollStatus.Draft, lastMonth.Status);
        foreach (var line in lastMonth.Lines)
        {
            var social = Assert.Single(line.Items!, i => i.Percent == 7m);
            Assert.Equal((PayItemKind.Deduction, CurrencyRules.Round(line.BaseSalary * 0.07m, lastMonth.Currency)), (social.Kind, social.Amount));
            Assert.Equal(line.Items!.Where(i => i.Kind == PayItemKind.Allowance).Sum(i => i.Amount), line.RuleAllowances);
            Assert.Equal(line.Items!.Where(i => i.Kind == PayItemKind.Deduction).Sum(i => i.Amount), line.RuleDeductions);
            Assert.Equal(line.BaseSalary + line.Allowance + line.OvertimePay + line.Bonuses + line.RuleAllowances, line.Gross);
        }

        Assert.Contains(lastMonth.Lines, l => l.Items!.Any(i => i.Kind == PayItemKind.Allowance && i.Amount == 20m)); // the trainers' transport
        var insured = rules.Single(r => r.Scope == PayRuleScope.Staff);
        Assert.Contains(lastMonth.Lines.Single(l => l.StaffId == insured.StaffId).Items!, i => i.RuleId == insured.Id);

        // This month: the staff rule ended last month.
        var thisMonth = await api.GetPayrollAsync(ThisMonth.Year, ThisMonth.Month);
        Assert.DoesNotContain(thisMonth.Lines.SelectMany(l => l.Items!), i => i.RuleId == insured.Id);

        // The paid month before: nothing from the rules (they start later).
        var paid = (await api.GetPayrollsAsync()).First(p => p.Status == PayrollStatus.Paid);
        var paidMonth = await api.GetPayrollAsync(paid.Year, paid.Month);
        Assert.All(paidMonth.Lines, l => Assert.Equal(0m, l.RuleDeductions));
    }

    [Fact]
    public async Task A_new_rule_shows_in_this_months_draft_and_goes_away_when_deleted()
    {
        var type = (await api.GetPayItemTypesAsync()).Single(t => t.Code == PayItemTypeCodes.Allowance);
        var staffId = (await api.GetPayrollAsync(ThisMonth.Year, ThisMonth.Month)).Lines[0].StaffId;
        var rule = await api.CreatePayRuleAsync(new SavePayRuleRequest(type.Id, PayRuleScope.Staff, ThisMonth.AddDays(4), Amount: 12.5m, StaffId: staffId));
        Assert.Equal((ThisMonth, (decimal?)12.5m, (decimal?)null), (rule.FromMonth, rule.Amount, rule.Percent));

        var line = (await api.GetPayrollAsync(ThisMonth.Year, ThisMonth.Month)).Lines.Single(l => l.StaffId == staffId);
        Assert.Contains(line.Items!, i => i.RuleId == rule.Id && i.Amount == 12.5m);

        await api.DeletePayRuleAsync(rule.Id);
        line = (await api.GetPayrollAsync(ThisMonth.Year, ThisMonth.Month)).Lines.Single(l => l.StaffId == staffId);
        Assert.DoesNotContain(line.Items!, i => i.RuleId == rule.Id);

        var both = await Assert.ThrowsAsync<GymApiException>(() =>
            api.CreatePayRuleAsync(new SavePayRuleRequest(type.Id, PayRuleScope.All, ThisMonth, Amount: 5m, Percent: 5m)));
        Assert.Equal("invalid_pay_rule", both.Code);
    }

    [Fact]
    public async Task Members_and_staff_have_custom_field_values_that_are_checked()
    {
        var fields = await api.GetCustomFieldsAsync(CustomFieldEntity.Member);
        var members = (await api.SearchMembersAsync(pageSize: 100)).Items;
        var details = new List<MemberDto>();
        foreach (var summary in members)
        {
            details.Add(await api.GetMemberAsync(summary.Id));
        }

        Assert.InRange(details.Count(m => m.Fields is { Count: > 0 }), 5, members.Count - 1);
        Assert.Contains(details, m => m.Fields?.Count == 4);

        var member = details.First(m => m.Fields is not { Count: > 0 });
        var updated = await api.UpdateMemberAsync(member.Id, new UpdateMemberRequest(
            member.FirstName, member.LastName, Phone: member.Phone, Fields: [new(fields[2].Id, "81,5"), new(fields[0].Id, "AB+")]));
        Assert.Equal([new CustomFieldValueDto(fields[0].Id, "AB+"), new CustomFieldValueDto(fields[2].Id, "81.5")], updated.Fields);

        // Fields not listed keep their value; a blank one clears it.
        updated = await api.UpdateMemberAsync(member.Id, new UpdateMemberRequest(member.FirstName, member.LastName, Fields: [new(fields[2].Id, " ")]));
        Assert.Equal([new CustomFieldValueDto(fields[0].Id, "AB+")], updated.Fields);
        Assert.Equal("invalid_field_value", (await Assert.ThrowsAsync<GymApiException>(() =>
            api.UpdateMemberAsync(member.Id, new UpdateMemberRequest(member.FirstName, member.LastName, Fields: [new(fields[0].Id, "Z")])))).Code);

        var created = await api.CreateMemberAsync(new CreateMemberRequest("Field", "Test", Fields: [new(fields[3].Id, "1/2/2027")]));
        Assert.Equal("2027-02-01", Assert.Single(created.Fields!).Value);

        var staffFields = await api.GetCustomFieldsAsync(CustomFieldEntity.Staff);
        var staffWith = 0;
        foreach (var person in await api.GetStaffAsync())
        {
            if ((await api.GetStaffFieldsAsync(person.Id)).Count == 2)
            {
                staffWith = person.Id;
                break;
            }
        }

        Assert.NotEqual(0, staffWith);
        var set = await api.SetStaffFieldsAsync(staffWith, [new(staffFields[0].Id, "SY-1")]);
        Assert.Contains(set, v => v.DefinitionId == staffFields[0].Id && v.Value == "SY-1");
        Assert.Equal("invalid_field_value", (await Assert.ThrowsAsync<GymApiException>(() =>
            api.SetStaffFieldsAsync(staffWith, [new(fields[0].Id, "A+")]))).Code); // a member field
    }

    [Fact]
    public async Task Leave_of_a_custom_type_keeps_its_flags_and_counts_in_the_balances()
    {
        var types = await api.GetLeaveTypesAsync();
        var marriage = types.Single(t => !t.IsBuiltIn && !t.FromAnnualBalance);
        var leaves = await api.GetLeavesAsync();
        var used = Assert.Single(leaves, l => l.LeaveTypeId == marriage.Id);
        Assert.Equal((LeaveType.Sick, true, false, marriage.NameEn), (used.Type, used.Paid, used.FromAnnualBalance, used.LeaveTypeNameEn));
        Assert.All(leaves.Where(l => l.LeaveTypeId != marriage.Id), l => Assert.NotNull(l.LeaveTypeId));

        var exam = types.Single(t => !t.IsBuiltIn && t.FromAnnualBalance);
        var staffId = used.StaffId;
        var before = Assert.Single(await api.GetLeaveBalancesAsync(api.Today.Year, staffId));
        var day = api.Today.AddDays(20);
        var taken = await api.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Annual, day, day.AddDays(6), "Exams", exam.Id));
        Assert.Equal((LeaveType.Annual, exam.Id), (taken.Type, taken.LeaveTypeId));
        var after = Assert.Single(await api.GetLeaveBalancesAsync(api.Today.Year, staffId));
        if (day.Year == api.Today.Year && day.AddDays(6).Year == api.Today.Year)
        {
            Assert.Equal(before.AnnualUsed + taken.Days, after.AnnualUsed);
            Assert.Contains(after.ByType!, d => d.LeaveTypeId == exam.Id && d.Days == taken.Days);
        }

        var renamed = await api.UpdateLeaveTypeAsync(types[0].Id, new SaveLeaveTypeRequest("Yearly leave", "إجازة سنوية", true, true, 1));
        Assert.Equal("Yearly leave", renamed.NameEn);
        Assert.Equal("built_in_type", (await Assert.ThrowsAsync<GymApiException>(() =>
            api.UpdateLeaveTypeAsync(types[2].Id, new SaveLeaveTypeRequest("Unpaid", "بلا أجر", Paid: true)))).Code);
    }

    [Fact]
    public async Task Payments_carry_their_method_and_typed_adjustments_their_type()
    {
        var card = (await api.GetPaymentMethodsAsync()).Single(m => m.Code == PaymentMethodCodes.Card);
        var member = (await api.SearchMembersAsync()).Items[0];
        var plan = (await api.GetPlansAsync())[0];
        var renewal = await api.RenewMemberAsync(member.Id, plan.Id, new PaymentRequest(PaymentMethodId: card.Id));
        Assert.Equal(card.Id, renewal.PaymentMethodId);
        Assert.Contains(await api.GetMemberSubscriptionsAsync(member.Id), s => s.Id == renewal.Id && s.PaymentMethodId == card.Id);
        Assert.Equal("payment_method_not_found", (await Assert.ThrowsAsync<GymApiException>(() =>
            api.RenewMemberAsync(member.Id, plan.Id, new PaymentRequest(PaymentMethodId: 99_999)))).Code);
        Assert.Contains(await api.GetSalesAsync(api.Today.AddDays(-7), api.Today), s => s.PaymentMethodId == card.Id);

        var insurance = (await api.GetPayItemTypesAsync()).Single(t => t.Code == PayItemTypeCodes.SocialInsurance);
        var staffId = (await api.GetPayrollAsync(ThisMonth.Year, ThisMonth.Month)).Lines[0].StaffId;
        var adjustment = await api.CreatePayAdjustmentAsync(new SavePayAdjustmentRequest(
            staffId, ThisMonth.Year, ThisMonth.Month, PayAdjustmentKind.Bonus, 3m, "Back pay of the insurance", insurance.Id));
        Assert.Equal((PayAdjustmentKind.Deduction, insurance.NameEn), (adjustment.Kind, adjustment.TypeNameEn));

        var category = (await api.GetExpenseCategoriesAsync())[1];
        var expense = await api.CreateExpenseAsync(new SaveExpenseRequest(category.Id, api.Today, 40m, "Paint", card.Id));
        Assert.Equal(card.Id, expense.PaymentMethodId);
    }
}
