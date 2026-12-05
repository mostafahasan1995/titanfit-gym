using System.Net;
using Gym.Client;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// H2 dynamic lists on the real API and PostgreSQL (docs/PLAN.md "Dynamic staff, lists and network (H2)", decision 4): the
/// built-in rows, the manager's own types, recurring pay rules in the drafts and frozen when paid, typed adjustments, leave
/// types with their flags, payment methods on payments and expenses, staff custom fields. The business clock is UTC.
/// </summary>
public sealed class ListFlowTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_built_in_rows_are_seeded_and_the_manager_adds_renames_and_deactivates_his_own()
    {
        var admin = await fx.AdminAsync();
        var reception = await fx.ReceptionAsync();

        Assert.Equal(PayItemTypeCodes.All, (await admin.GetPayItemTypesAsync()).Where(t => t.IsBuiltIn).Select(t => t.Code!));
        var leaveTypes = await reception.GetLeaveTypesAsync(); // any login reads the lists
        Assert.Equal(LeaveTypeCodes.All, leaveTypes.Where(t => t.IsBuiltIn).Select(t => t.Code!));
        Assert.Equal([LeaveType.Annual, LeaveType.Sick, LeaveType.Unpaid], leaveTypes.Where(t => t.IsBuiltIn).Select(t => t.BuiltIn!.Value));
        var methods = await reception.GetPaymentMethodsAsync();
        Assert.Equal(PaymentMethodCodes.All, methods.Where(m => m.IsBuiltIn).Select(m => m.Code!));

        var health = await admin.CreatePayItemTypeAsync(new SavePayItemTypeRequest(PayItemKind.Deduction, "Health insurance", "تأمين صحي", 10));
        Assert.Equal((PayItemKind.Deduction, (string?)null), (health.Kind, health.Code));
        var bonus = (await admin.GetPayItemTypesAsync()).Single(t => t.Code == PayItemTypeCodes.Bonus);
        var renamed = await admin.UpdatePayItemTypeAsync(bonus.Id, new SavePayItemTypeRequest(PayItemKind.Deduction, "Reward", "مكافأة", 1));
        Assert.Equal((PayItemKind.Allowance, "Reward", PayItemTypeCodes.Bonus), (renamed.Kind, renamed.NameEn, renamed.Code)); // a built-in keeps its kind
        await admin.UpdatePayItemTypeAsync(health.Id, new SavePayItemTypeRequest(PayItemKind.Deduction, "Health insurance", "تأمين صحي", 10, IsActive: false));
        Assert.DoesNotContain(await admin.GetPayItemTypesAsync(), t => t.Id == health.Id);
        Assert.Contains(await admin.GetPayItemTypesAsync(includeInactive: true), t => t.Id == health.Id && !t.IsActive);

        // The built-in leave types keep their rules and stay; cash stays.
        var unpaid = leaveTypes.Single(t => t.Code == LeaveTypeCodes.Unpaid);
        var builtIn = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.UpdateLeaveTypeAsync(unpaid.Id, new SaveLeaveTypeRequest("Unpaid", "بلا أجر", Paid: true)));
        Assert.Equal((HttpStatusCode.BadRequest, "built_in_type"), (builtIn.StatusCode, builtIn.Code));
        Assert.Equal("Leave without pay", (await admin.UpdateLeaveTypeAsync(unpaid.Id, new SaveLeaveTypeRequest("Leave without pay", "بلا أجر", Paid: false, SortOrder: 3))).NameEn);
        var cash = methods.Single(m => m.IsCash);
        Assert.Equal("built_in_type", (await Assert.ThrowsAsync<GymApiException>(() =>
            admin.UpdatePaymentMethodAsync(cash.Id, new SavePaymentMethodRequest("Cash", "نقدًا", 1, IsActive: false)))).Code);
        var wallet = await admin.CreatePaymentMethodAsync(new SavePaymentMethodRequest("Mobile wallet", "محفظة", 4));
        Assert.Contains(await reception.GetPaymentMethodsAsync(), m => m.Id == wallet.Id);

        // A choice field gets keys for its options; the entity cannot change.
        var blood = await admin.CreateCustomFieldAsync(new SaveCustomFieldRequest(
            CustomFieldEntity.Member, "Blood type", "زمرة الدم", CustomFieldKind.Choice, [new("", "A+", "A+"), new("", "O+", "O+"), new("ab", "AB", "AB")]));
        Assert.Equal(["o1", "o2", "ab"], blood.Options.Select(o => o.Key));
        var entity = await Assert.ThrowsAsync<GymApiException>(() => admin.UpdateCustomFieldAsync(blood.Id, new SaveCustomFieldRequest(
            CustomFieldEntity.Staff, "Blood type", "زمرة الدم", CustomFieldKind.Choice, blood.Options)));
        Assert.Equal("invalid_custom_field", entity.Code);
        var noOptions = await Assert.ThrowsAsync<GymApiException>(() => admin.CreateCustomFieldAsync(new SaveCustomFieldRequest(
            CustomFieldEntity.Member, "Size", "المقاس", CustomFieldKind.Choice)));
        Assert.Equal("invalid_custom_field", noOptions.Code);
        Assert.Contains(await reception.GetCustomFieldsAsync(CustomFieldEntity.Member), f => f.Id == blood.Id);

        // Changing a list needs the "lists" permission (reception does not have it).
        var refused = await Assert.ThrowsAsync<GymApiException>(() =>
            reception.CreatePaymentMethodAsync(new SavePaymentMethodRequest("Cheque", "شيك")));
        Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (refused.StatusCode, refused.Code));
    }

    [Fact]
    public async Task Pay_rules_are_lines_of_the_drafts_frozen_when_paid_and_later_changes_touch_only_the_drafts()
    {
        var admin = await fx.AdminAsync();
        var cleaning = (await admin.GetPositionsAsync()).Single(p => p.Code == PositionCodes.Cleaning);
        await admin.SetPositionTermsAsync(cleaning.Id, new SetPositionTermsRequest(new DateOnly(2026, 8, 1), 208m, 208));
        var staffId = await NewEmployeeAsync(admin, PositionCodes.Cleaning, "Rules");
        var types = await admin.GetPayItemTypesAsync();
        var social = types.Single(t => t.Code == PayItemTypeCodes.SocialInsurance);
        var allowance = types.Single(t => t.Code == PayItemTypeCodes.Allowance);
        var deduction = types.Single(t => t.Code == PayItemTypeCodes.Deduction);
        var august = new DateOnly(2026, 8, 1);

        var forAll = await admin.CreatePayRuleAsync(new SavePayRuleRequest(social.Id, PayRuleScope.All, august.AddDays(9), Percent: 7m, ToMonth: august.AddMonths(1)));
        var forCleaning = await admin.CreatePayRuleAsync(new SavePayRuleRequest(allowance.Id, PayRuleScope.Position, august, Amount: 20m, PositionId: cleaning.Id));
        var forHim = await admin.CreatePayRuleAsync(new SavePayRuleRequest(deduction.Id, PayRuleScope.Staff, august, Amount: 5m, StaffId: staffId, ToMonth: august, Note: "Loan"));
        Assert.Equal((august, (decimal?)7m, Currency.Usd), (forAll.FromMonth, forAll.Percent, forAll.Currency));
        Assert.Equal((cleaning.Id, cleaning.NameEn, PayItemKind.Allowance), (forCleaning.PositionId, forCleaning.PositionNameEn, forCleaning.Kind));
        Assert.Equal((staffId, (DateOnly?)august, "Loan"), (forHim.StaffId, forHim.ToMonth, forHim.Note));
        var invalid = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.CreatePayRuleAsync(new SavePayRuleRequest(deduction.Id, PayRuleScope.Position, august, Amount: 5m)));
        Assert.Equal("invalid_pay_rule", invalid.Code);

        var line = (await admin.GetPayrollAsync(2026, 8)).Lines.Single(l => l.StaffId == staffId);
        Assert.Equal(208m, line.BaseSalary);
        Assert.Equal(
            [(forCleaning.Id, PayItemKind.Allowance, 20m), (forHim.Id, PayItemKind.Deduction, 5m), (forAll.Id, PayItemKind.Deduction, 14.56m)],
            line.Items!.Select(i => (i.RuleId!.Value, i.Kind, i.Amount)));
        Assert.Equal((20m, 19.56m), (line.RuleAllowances, line.RuleDeductions));
        Assert.Equal(line.BaseSalary + line.Allowance + line.OvertimePay + line.Bonuses + 20m, line.Gross);

        var paid = await admin.PayPayrollAsync(2026, 8, new PayPayrollRequest(new DateOnly(2026, 9, 1)));
        var paidLine = paid.Lines.Single(l => l.StaffId == staffId);
        Assert.Equal((line.Net, 3, 19.56m), (paidLine.Net, paidLine.Items!.Count, paidLine.RuleDeductions));

        // Later changes: the rule becomes 10 %, the position's allowance is removed. August keeps what it was paid with.
        await admin.UpdatePayRuleAsync(forAll.Id, new SavePayRuleRequest(social.Id, PayRuleScope.All, august, Percent: 10m, ToMonth: august.AddMonths(1)));
        await admin.DeletePayRuleAsync(forCleaning.Id);
        var august2 = (await admin.GetPayrollAsync(2026, 8)).Lines.Single(l => l.StaffId == staffId);
        Assert.Equal((line.Net, 19.56m, 20m), (august2.Net, august2.RuleDeductions, august2.RuleAllowances));
        Assert.Contains(august2.Items!, i => i.Percent == 7m && i.Amount == 14.56m);
        var payslip = await admin.GetPayslipAsync(2026, 8, staffId);
        Assert.Equal((PayrollStatus.Paid, 3), (payslip.Status, payslip.Line.Items!.Count));

        var september = (await admin.GetPayrollAsync(2026, 9)).Lines.Single(l => l.StaffId == staffId);
        var only = Assert.Single(september.Items!); // his own rule ended in August, the position's was removed
        Assert.Equal((forAll.Id, 20.80m, 10m), (only.RuleId!.Value, only.Amount, only.Percent!.Value));
        Assert.Equal((0m, 20.80m), (september.RuleAllowances, september.RuleDeductions));
        Assert.Empty((await admin.GetPayrollAsync(2026, 10)).Lines.Single(l => l.StaffId == staffId).Items!); // the 10 % ended in September

        // A typed one-off amount takes its type's kind; the rules list keeps the inactive ones.
        var typed = await admin.CreatePayAdjustmentAsync(new SavePayAdjustmentRequest(staffId, 2026, 9, PayAdjustmentKind.Bonus, 4m, "Insurance back pay", social.Id));
        Assert.Equal((PayAdjustmentKind.Deduction, social.Id, social.NameEn), (typed.Kind, typed.TypeId, typed.TypeNameEn));
        Assert.Contains((await admin.GetPayslipAsync(2026, 9, staffId)).Adjustments, a => a.TypeNameEn == social.NameEn);
        await admin.UpdatePayRuleAsync(forHim.Id, new SavePayRuleRequest(deduction.Id, PayRuleScope.Staff, august, Amount: 5m, StaffId: staffId, ToMonth: august, IsActive: false));
        Assert.Contains(await admin.GetPayRulesAsync(), r => r.Id == forHim.Id && !r.IsActive);
        Assert.DoesNotContain(await admin.GetPayRulesAsync(includeInactive: false), r => r.Id == forHim.Id);
        Assert.Equal("not_allowed", (await Assert.ThrowsAsync<GymApiException>(async () => await (await fx.ReceptionAsync()).GetPayRulesAsync())).Code);
    }

    [Fact]
    public async Task A_leave_type_of_the_list_is_paid_or_not_and_counts_against_the_annual_balance_or_not()
    {
        var admin = await fx.AdminAsync();
        var waiter = (await admin.GetPositionsAsync()).Single(p => p.Code == PositionCodes.Waiter);
        await admin.SetPositionTermsAsync(waiter.Id, new SetPositionTermsRequest(new DateOnly(2026, 10, 1), 208m, 208));
        var staffId = await NewEmployeeAsync(admin, PositionCodes.Waiter, "Leave types");
        var marriage = await admin.CreateLeaveTypeAsync(new SaveLeaveTypeRequest("Marriage", "زواج", Paid: true, FromAnnualBalance: false));
        var exam = await admin.CreateLeaveTypeAsync(new SaveLeaveTypeRequest("Exams", "امتحانات", Paid: true, FromAnnualBalance: true));
        var study = await admin.CreateLeaveTypeAsync(new SaveLeaveTypeRequest("Unpaid study", "دراسة بلا أجر", Paid: false));

        // October 2026: Mon 5 to Wed 7 marriage, Mon 12 + Tue 13 exams, Wed 14 unpaid study; Fridays off.
        var m = await admin.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Annual, new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 7), "Wedding", marriage.Id));
        var e = await admin.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Sick, new DateOnly(2026, 10, 12), new DateOnly(2026, 10, 13), null, exam.Id));
        var s = await admin.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Annual, new DateOnly(2026, 10, 14), new DateOnly(2026, 10, 14), null, study.Id));
        Assert.Equal((LeaveType.Sick, marriage.Id, "Marriage", true, false, 3), (m.Type, m.LeaveTypeId!.Value, m.LeaveTypeNameEn, m.Paid, m.FromAnnualBalance, m.Days));
        Assert.Equal((LeaveType.Annual, true, true, 2), (e.Type, e.Paid, e.FromAnnualBalance, e.Days));
        Assert.Equal((LeaveType.Unpaid, false, false), (s.Type, s.Paid, s.FromAnnualBalance));
        var annual = await admin.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Annual, new DateOnly(2026, 10, 19), new DateOnly(2026, 10, 19)));
        Assert.Equal((annual.LeaveTypeId, "Annual leave"), ((await admin.GetLeaveTypesAsync()).Single(t => t.Code == LeaveTypeCodes.Annual).Id, annual.LeaveTypeNameEn));
        Assert.Equal("leave_type_not_found", (await Assert.ThrowsAsync<GymApiException>(() =>
            admin.CreateLeaveAsync(new SaveLeaveRequest(staffId, LeaveType.Annual, new DateOnly(2026, 10, 20), new DateOnly(2026, 10, 20), null, 99_999)))).Code);

        var balance = Assert.Single(await admin.GetLeaveBalancesAsync(2026, staffId));
        Assert.Equal((2 + 1, 0, 1), (balance.AnnualUsed, balance.SickDays, balance.UnpaidDays));
        Assert.Equal(
            [("Annual leave", 1), ("Marriage", 3), ("Exams", 2), ("Unpaid study", 1)],
            balance.ByType!.OrderBy(t => t.LeaveTypeId).Select(t => (t.NameEn, t.Days)));

        var days = await admin.GetAttendanceDaysAsync(new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 14), staffId);
        var wedding = days.Single(d => d.Date == new DateOnly(2026, 10, 5));
        Assert.Equal((AttendanceDayStatus.Leave, (int?)marriage.Id, (bool?)true), (wedding.Status, wedding.LeaveTypeId, wedding.LeavePaid));
        Assert.Equal((bool?)false, days.Single(d => d.Date == new DateOnly(2026, 10, 14)).LeavePaid);

        var line = (await admin.GetPayrollAsync(2026, 10)).Lines.Single(l => l.StaffId == staffId);
        Assert.Equal((1, 8m), (line.UnpaidLeaveDays, line.UnpaidLeaveDeduction)); // only the unpaid type costs a day
    }

    [Fact]
    public async Task Payments_and_expenses_record_their_method_and_an_unknown_one_is_refused()
    {
        var admin = await fx.AdminAsync();
        var methods = await admin.GetPaymentMethodsAsync();
        var card = methods.Single(m => m.Code == PaymentMethodCodes.Card);
        var transfer = methods.Single(m => m.Code == PaymentMethodCodes.Transfer);

        var member = await admin.NewMemberAsync();
        var oneMonth = await admin.PlanIdAsync(1);
        var renewal = await admin.RenewMemberAsync(member.Id, oneMonth, new PaymentRequest(PaymentMethodId: card.Id));
        Assert.Equal(card.Id, renewal.PaymentMethodId);
        var history = await admin.GetMemberSubscriptionsAsync(member.Id);
        Assert.Equal([card.Id, (int?)null], history.Select(h => h.PaymentMethodId)); // the first month was cash
        var unknown = await Assert.ThrowsAsync<GymApiException>(() =>
            admin.RenewMemberAsync(member.Id, oneMonth, new PaymentRequest(PaymentMethodId: 99_999)));
        Assert.Equal((HttpStatusCode.NotFound, "payment_method_not_found"), (unknown.StatusCode, unknown.Code));
        Assert.Equal(2, (await admin.GetMemberSubscriptionsAsync(member.Id)).Count);

        var created = await admin.CreateMemberAsync(new CreateMemberRequest(
            "Card", "Payer", NationalNo: TestData.NationalNo(), PlanId: await admin.PlanIdAsync(3), Payment: new PaymentRequest(PaymentMethodId: transfer.Id)));
        Assert.Equal(transfer.Id, Assert.Single(await admin.GetMemberSubscriptionsAsync(created.Id)).PaymentMethodId);

        var product = await admin.NewProductAsync(price: 2m, stock: 5);
        var cashier = await fx.CashierAsync();
        var receipt = await cashier.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(product.Id, 2)], Payment: new PaymentRequest(PaymentMethodId: card.Id)));
        Assert.Equal(card.Id, receipt.PaymentMethodId);
        Assert.Equal(card.Id, (await cashier.GetSaleAsync(receipt.Id)).PaymentMethodId);
        Assert.Contains(await cashier.GetSalesAsync(), x => x.Id == receipt.Id && x.PaymentMethodId == card.Id);
        Assert.Equal("payment_method_not_found", (await Assert.ThrowsAsync<GymApiException>(() =>
            cashier.CreateSaleAsync(new CreateSaleRequest("Cafeteria 1", [new(product.Id, 1)], Payment: new PaymentRequest(PaymentMethodId: 99_999))))).Code);
        Assert.Equal(3, (await admin.GetProductAsync(product.Id)).Stock); // the refused sale took nothing

        var category = (await admin.GetExpenseCategoriesAsync()).Single(c => c.Code == ExpenseCategoryCodes.Maintenance);
        var expense = await admin.CreateExpenseAsync(new SaveExpenseRequest(category.Id, fx.Today, 30m, "Paint", transfer.Id));
        Assert.Equal(transfer.Id, expense.PaymentMethodId);
        Assert.Null((await admin.UpdateExpenseAsync(expense.Id, new SaveExpenseRequest(category.Id, fx.Today, 30m, "Paint"))).PaymentMethodId);
    }

    [Fact]
    public async Task Staff_custom_fields_are_checked_kept_and_need_the_staff_permission()
    {
        var admin = await fx.AdminAsync();
        var bank = await admin.CreateCustomFieldAsync(new SaveCustomFieldRequest(CustomFieldEntity.Staff, "Bank account", "الحساب", CustomFieldKind.Text, SortOrder: 2));
        var ends = await admin.CreateCustomFieldAsync(new SaveCustomFieldRequest(CustomFieldEntity.Staff, "Contract ends", "نهاية العقد", CustomFieldKind.Date, SortOrder: 1));
        var memberField = await admin.CreateCustomFieldAsync(new SaveCustomFieldRequest(CustomFieldEntity.Member, "Weight", "الوزن", CustomFieldKind.Number));
        var staffId = await NewEmployeeAsync(admin, PositionCodes.Chef, "Fields");

        Assert.Empty(await admin.GetStaffFieldsAsync(staffId));
        var set = await admin.SetStaffFieldsAsync(staffId, [new(bank.Id, " SY-77 "), new(ends.Id, "31/12/2027")]);
        Assert.Equal([new CustomFieldValueDto(ends.Id, "2027-12-31"), new CustomFieldValueDto(bank.Id, "SY-77")], set);
        set = await admin.SetStaffFieldsAsync(staffId, [new(ends.Id, "")]);
        Assert.Equal([new CustomFieldValueDto(bank.Id, "SY-77")], set);

        Assert.Equal("invalid_field_value", (await Assert.ThrowsAsync<GymApiException>(() =>
            admin.SetStaffFieldsAsync(staffId, [new(ends.Id, "next year")]))).Code);
        Assert.Equal("invalid_field_value", (await Assert.ThrowsAsync<GymApiException>(() =>
            admin.SetStaffFieldsAsync(staffId, [new(memberField.Id, "80")]))).Code);
        Assert.Equal(HttpStatusCode.NotFound, (await Assert.ThrowsAsync<GymApiException>(() => admin.GetStaffFieldsAsync(99_999))).StatusCode);
        var reception = await fx.ReceptionAsync();
        Assert.Equal("not_allowed", (await Assert.ThrowsAsync<GymApiException>(() => reception.GetStaffFieldsAsync(staffId))).Code);

        // A member's fields travel with the member and are in his change log.
        var member = await admin.CreateMemberAsync(new CreateMemberRequest("Field", "Member", NationalNo: TestData.NationalNo(), Fields: [new(memberField.Id, "٧٥")]));
        Assert.Equal("75", Assert.Single(member.Fields!).Value);
        var edited = await admin.UpdateMemberAsync(member.Id, new UpdateMemberRequest("Field", "Member", NationalNo: member.NationalNo, Fields: [new(memberField.Id, "77.5")]));
        Assert.Equal("77.5", Assert.Single(edited.Fields!).Value);
        var kept = await admin.UpdateMemberAsync(member.Id, new UpdateMemberRequest("Field", "Member", NationalNo: member.NationalNo, Notes: "No fields given"));
        Assert.Equal("77.5", Assert.Single(kept.Fields!).Value);
        var log = await admin.GetMemberChangesAsync(member.Id);
        var withFields = log.Single(c => c.Values.Fields is not null);
        Assert.Equal("77.5", Assert.Single(withFields.Values.Fields!).Value);
        Assert.Equal("75", Assert.Single(withFields.Previous!.Fields!).Value);
    }

    private static async Task<int> NewEmployeeAsync(GymApiClient admin, string positionCode, string name)
    {
        var position = (await admin.GetPositionsAsync()).Single(p => p.Code == positionCode);
        var shift = (await admin.GetWorkShiftsAsync()).First(s => s.Group == position.ShiftGroup);
        var staff = await admin.CreateStaffAsync(new CreateStaffRequest(name + " " + Guid.NewGuid().ToString("N")[..6], StaffType.Other, PositionId: position.Id));
        await admin.UpdateEmploymentAsync(staff.Id, new UpdateEmploymentRequest(position.Id, shift.Id, DayOfWeek.Friday, HiredOn: new DateOnly(2026, 1, 1)));
        return staff.Id;
    }
}
