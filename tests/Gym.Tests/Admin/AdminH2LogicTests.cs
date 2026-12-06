using Gym.Admin;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Tests.Admin;

/// <summary>
/// The Admin screens of H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)", stage 2): which page a login may open,
/// the permissions page, the lists, the custom fields, the pay rules and their payroll lines, the weekly report, the
/// payment method of an expense, and the strings.
/// </summary>
public sealed class AdminH2LogicTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    private static AccessDto Access(params string[] names) => new(false, names);

    [Fact]
    public void The_sidebar_shows_only_the_pages_the_login_may_open()
    {
        var pages = AdminApp.Definition.Pages.Select(p => p.Id).ToList();

        Assert.All(pages, id => Assert.True(AdminAccess.CanOpen(id, AccessDto.Administrator)));
        Assert.All(pages, id => Assert.True(AdminAccess.PagePermissions.ContainsKey(id), $"{id} has no permission"));
        Assert.All(AdminAccess.PagePermissions.Values.SelectMany(n => n), name => Assert.True(PermissionNames.IsKnown(name), name));

        var supervisor = Access(PermissionNames.AppAdmin, PermissionNames.Dashboard, PermissionNames.Reports, PermissionNames.ReportsWeekly,
            PermissionNames.Attendance, PermissionNames.Schedule, PermissionNames.Leave);
        Assert.Equal(
            new[] { "dashboard", "reports", "schedule", "attendance", "leave", "weekly-report" },
            pages.Where(id => AdminAccess.CanOpen(id, supervisor)));
        Assert.True(AdminAccess.CanOpen("a-page-of-later", AccessDto.None)); // a page without an entry is always shown

        // Any of the names opens a page: the exchange rate alone opens Settings, finance.pay alone the positions.
        Assert.True(AdminAccess.CanOpen("settings", Access(PermissionNames.ExchangeRate)));
        Assert.True(AdminAccess.CanOpen("positions", Access(PermissionNames.FinancePay)));
        Assert.True(AdminAccess.CanOpen("pay-rules", Access(PermissionNames.FinancePay)));
        Assert.False(AdminAccess.CanOpen("payroll", Access(PermissionNames.FinancePay)));
        Assert.False(AdminAccess.CanOpen("permissions", Access(PermissionNames.Staff)));
    }

    [Fact]
    public void The_H2_pages_sit_in_the_finance_and_setup_groups()
    {
        var pages = AdminApp.Definition.Pages;
        var finance = pages.Select((p, i) => (p, i)).Where(x => x.p.Group == FinanceText.Group).Select(x => x.i).ToList();
        var setup = pages.Select((p, i) => (p, i)).Where(x => x.p.Group == SetupText.Group).Select(x => x.i).ToList();

        Assert.Equal(
            new[] { "penalties", "pay-adjustments", "payroll", "expenses", "profit", "pay-rules", "weekly-report" },
            finance.Select(i => pages[i].Id));
        Assert.Equal(finance.Count, finance[^1] - finance[0] + 1);
        Assert.Equal(new[] { "permissions", "lists", "custom-fields" }, setup.Select(i => pages[i].Id));
        Assert.Equal(setup.Count, setup[^1] - setup[0] + 1);
        Assert.Equal(pages.Count, pages.Select(p => p.Id).Distinct().Count());
        Assert.All(AdminH2.SmokeStates.Concat(AdminH2.SypStates), s => Assert.Contains(pages, p => p.Id == s.PageId));
        Assert.NotNull(AdminApp.Definition.CanOpenPage);
    }

    [Fact]
    public void The_permissions_page_lists_the_catalog_in_groups_each_with_an_explanation()
    {
        var groups = PermissionMatrix.Groups(PermissionCatalog.All);

        Assert.Equal(
            new[] { PermissionCatalog.GroupApps, PermissionCatalog.GroupReception, PermissionCatalog.GroupCafeteria, PermissionCatalog.GroupAdmin,
                PermissionCatalog.GroupHr, PermissionCatalog.GroupFinance, PermissionCatalog.GroupDocuments },
            groups.Select(g => g.Key));
        Assert.Equal(PermissionCatalog.Names, groups.SelectMany(g => g.Items).Select(i => i.Name));
        Assert.All(PermissionCatalog.Names, name =>
        {
            Assert.True(PermissionHelp.ByName.ContainsKey(name), name);
            Assert.NotEqual(PermissionsText.NoExplanation, PermissionMatrix.Explanation(name));
        });
        Assert.All(groups, g => Assert.False(string.IsNullOrWhiteSpace(g.Title.Ar)));
        Assert.Equal("Reception", PermissionMatrix.GroupTitle(PermissionCatalog.GroupReception).En);
        Assert.Equal("فتح تطبيق الإدارة", PermissionMatrix.Title(PermissionCatalog.ByName[PermissionNames.AppAdmin], AppLanguage.Arabic));
    }

    [Fact]
    public void A_positions_switches_become_its_set_in_catalog_order()
    {
        var position = new PositionPermissionsDto(2, PositionCodes.Receptionist, "Receptionist", "موظف استقبال", false,
            [PermissionNames.CheckIn, PermissionNames.AppReception], 3);
        var saved = PermissionMatrix.SetOf(position);
        var shown = new HashSet<string>(saved, StringComparer.Ordinal) { PermissionNames.MembersDelete };

        Assert.False(PermissionMatrix.HasChanges(saved, new HashSet<string>(saved, StringComparer.Ordinal)));
        Assert.True(PermissionMatrix.HasChanges(saved, shown));
        Assert.Equal(
            new[] { PermissionNames.AppReception, PermissionNames.CheckIn, PermissionNames.MembersDelete },
            PermissionMatrix.PositionRequest(shown).Permissions);

        var administrator = position with { Code = PositionCodes.Administrator, IsAdministrator = true, Permissions = [] };
        Assert.Equal(PermissionCatalog.Names.Count, PermissionMatrix.SetOf(administrator).Count);
        Assert.Equal($"12 of {PermissionCatalog.Names.Count} allowed", PermissionMatrix.CountText(12, AppLanguage.English));
        Assert.Equal("No change yet.", PermissionMatrix.LastChange(null, null, AppLanguage.English));
        Assert.StartsWith("Last change: Khaled, ", PermissionMatrix.LastChange("Khaled", new DateTime(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc), AppLanguage.English),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_persons_own_changes_give_the_effective_result_like_the_server()
    {
        var cashier = new StaffPermissionsDto(5, "Hiba", 3, "Cashier", "كاشير", StaffRole.Cashier, PermissionNames.CashierDefaults,
            [new PermissionOverrideDto(PermissionNames.CafeteriaStockCount, true)], AccessDto.None);
        var choices = PermissionMatrix.Choices(cashier.Overrides);

        Assert.Equal(PermissionCatalog.Names.Count, choices.Count);
        Assert.Equal(OverrideChoice.Grant, choices[PermissionNames.CafeteriaStockCount]);
        Assert.Equal(OverrideChoice.Inherit, choices[PermissionNames.CafeteriaSell]);
        Assert.False(PermissionMatrix.HasChanges(cashier.Overrides, choices));

        choices[PermissionNames.CafeteriaShiftClose] = OverrideChoice.Deny;
        Assert.True(PermissionMatrix.HasChanges(cashier.Overrides, choices));
        var effective = PermissionMatrix.Effective(cashier, choices);
        Assert.True(effective.Allows(PermissionNames.CafeteriaStockCount));
        Assert.True(effective.Allows(PermissionNames.CafeteriaSell));
        Assert.False(effective.Allows(PermissionNames.CafeteriaShiftClose));
        Assert.Equal(
            new[] { new PermissionOverrideDto(PermissionNames.CafeteriaShiftClose, false), new PermissionOverrideDto(PermissionNames.CafeteriaStockCount, true) },
            PermissionMatrix.Overrides(choices));

        // A full administrator has everything, whatever is chosen.
        Assert.True(PermissionMatrix.Effective(cashier with { Role = StaffRole.Admin }, choices).IsAdministrator);
    }

    [Fact]
    public async Task The_lists_page_shows_each_list_with_its_built_in_rows()
    {
        var api = new SampleGymApi(Today);
        var payTypes = await api.GetPayItemTypesAsync(includeInactive: true);
        var leaveTypes = await api.GetLeaveTypesAsync(includeInactive: true);
        var methods = await api.GetPaymentMethodsAsync(includeInactive: true);

        var deductions = ListsLogic.Entries(ListTab.Deductions, payTypes, leaveTypes, methods);
        Assert.Contains(deductions, e => e.NameEn == "Social insurance" && e.IsBuiltIn && e.CanDeactivate);
        Assert.DoesNotContain(deductions, e => e.NameEn == "Bonus");
        var allowances = ListsLogic.Entries(ListTab.Allowances, payTypes, leaveTypes, methods);
        Assert.Contains(allowances, e => !e.IsActive);
        var leave = ListsLogic.Entries(ListTab.LeaveTypes, payTypes, leaveTypes, methods);
        Assert.All(leave.Where(e => e.IsBuiltIn), e => Assert.False(e.CanDeactivate));
        Assert.Contains(leave, e => e.NameEn == "Marriage leave" && e.Paid == true && e.FromAnnualBalance == false && e.CanDeactivate);
        var paymentMethods = ListsLogic.Entries(ListTab.PaymentMethods, payTypes, leaveTypes, methods);
        Assert.False(paymentMethods.Single(e => e.NameEn == "Cash").CanDeactivate);
        Assert.True(paymentMethods.Single(e => e.NameEn == "Card").CanDeactivate);

        Assert.Equal(deductions.Max(e => e.SortOrder) + 1, ListsLogic.NextSortOrder(deductions));
        Assert.Equal(1, ListsLogic.NextSortOrder([]));
        Assert.Equal("1 on · 1 off", ListsLogic.CountText([deductions[0], deductions[0] with { IsActive = false }], AppLanguage.English));
        Assert.Equal("التأمينات الاجتماعية", ListsLogic.Name(deductions.Single(e => e.NameEn == "Social insurance"), AppLanguage.Arabic));
        Assert.Equal("Social insurance", ListsLogic.OtherName(deductions.Single(e => e.NameEn == "Social insurance"), AppLanguage.Arabic));
    }

    [Fact]
    public void The_lists_forms_need_both_names_and_keep_order_and_state()
    {
        var bad = ListsLogic.Names("  ", "تأمين");
        Assert.False(bad.IsValid);
        Assert.Equal(AdminText.Required, bad.EnError);
        Assert.Null(bad.ArError);
        var ok = ListsLogic.Names(" Health insurance ", "التأمين الصحي");
        Assert.Equal("Health insurance", ok.En);

        var entry = new ListEntry(9, "Health", "صحي", false, false, true, 6);
        Assert.Equal(new SavePayItemTypeRequest(PayItemKind.Deduction, "A", "ب", 6, false), ListsLogic.PayItemType(ListTab.Deductions, "A", "ب", entry, 99));
        Assert.Equal(new SavePayItemTypeRequest(PayItemKind.Allowance, "A", "ب", 99, true), ListsLogic.PayItemType(ListTab.Allowances, "A", "ب", null, 99));
        Assert.Equal(new SaveLeaveTypeRequest("A", "ب", false, false, 6, true), ListsLogic.LeaveType("A", "ب", false, false, entry, 99, isActive: true));
        Assert.Equal(new SavePaymentMethodRequest("A", "ب", 4, true), ListsLogic.PaymentMethod("A", "ب", null, 4));
    }

    [Fact]
    public void An_expense_is_paid_by_a_method_cash_when_none()
    {
        IReadOnlyList<PaymentMethodDto> methods =
        [
            new(1, PaymentMethodCodes.Card, "Card", "بطاقة", 2, true),
            new(2, PaymentMethodCodes.Cash, "Cash", "نقدًا", 1, true),
            new(3, null, "Old wallet", "محفظة قديمة", 3, false),
        ];

        Assert.Equal(new[] { 2, 1 }, ListsLogic.PickerMethods(methods).Select(m => m.Id));
        Assert.Equal(new[] { 2, 1, 3 }, ListsLogic.PickerMethods(methods, current: 3).Select(m => m.Id));
        Assert.Equal(2, ListsLogic.MethodOf(methods, null)!.Id);
        Assert.Equal(1, ListsLogic.MethodOf(methods, 1)!.Id);
        var day = new DateOnly(2026, 12, 1);
        Assert.Equal(new SaveExpenseRequest(4, day, 45m, "Door", 1), FinanceForms.Expense(4, day, "45", "Door", Currency.Usd, 1).Request);
    }

    [Fact]
    public void Custom_field_values_are_checked_shown_and_their_choices_keep_their_keys()
    {
        var blood = new CustomFieldDto(1, CustomFieldEntity.Member, "Blood type", "زمرة الدم", CustomFieldKind.Choice,
            [new("a", "A+", "A+"), new("o", "O+", "O+")], 1, true);
        var weight = new CustomFieldDto(2, CustomFieldEntity.Member, "Weight (kg)", "الوزن (كغ)", CustomFieldKind.Number, [], 2, true);
        var check = new CustomFieldDto(3, CustomFieldEntity.Member, "Medical check", "تاريخ الفحص الطبي", CustomFieldKind.Date, [], 3, true);
        var off = new CustomFieldDto(4, CustomFieldEntity.Member, "Old", "قديم", CustomFieldKind.Text, [], 4, false);

        var normalized = CustomFieldLogic.Normalize(weight, "12,5");
        Assert.Equal("12.5", normalized.Value);
        Assert.Null(normalized.Error);
        Assert.Equal(CustomFieldsText.NumberInvalid, CustomFieldLogic.Normalize(weight, "heavy").Error);
        Assert.Equal(CustomFieldsText.ChoiceInvalid, CustomFieldLogic.Normalize(blood, "B-").Error);
        Assert.Equal("o", CustomFieldLogic.Normalize(blood, "o").Value);
        Assert.Null(CustomFieldLogic.Normalize(weight, "  ").Value);
        Assert.Equal("2026-11-30", CustomFieldLogic.Normalize(check, "2026-11-30").Value);

        Assert.Equal("O+", CustomFieldLogic.Display(blood, "o", AppLanguage.English));
        Assert.Equal("30 Nov 2026", CustomFieldLogic.Display(check, "2026-11-30", AppLanguage.English));
        Assert.Equal("—", CustomFieldLogic.Display(weight, null, AppLanguage.English));
        var shown = CustomFieldLogic.Shown([check, blood, weight, off], [new(1, "a"), new(3, "2026-11-30"), new(4, "x")], AppLanguage.English);
        Assert.Equal(new[] { "Blood type", "Medical check" }, shown.Select(s => s.Field.LabelEn));

        var options = CustomFieldLogic.ParseOptions("O+\r\nAB- | AB-\n\n  Rare | نادر  ", blood.Options);
        Assert.Equal(new[] { "o", "", "" }, options.Select(o => o.Key));
        Assert.Equal(("Rare", "نادر"), (options[2].LabelEn, options[2].LabelAr));
        Assert.Equal("A+" + Environment.NewLine + "O+", CustomFieldLogic.OptionsEditText(blood.Options));
        Assert.Equal("A+, O+", CustomFieldLogic.OptionsText(blood, AppLanguage.English));
        Assert.Equal("\u200EA\u200E+\u200E\u200F، \u200EO\u200E+\u200E\u200F", CustomFieldLogic.OptionsText(blood, AppLanguage.Arabic));
        Assert.Equal("\u200EWeight\u200E \u200E\u200E(\u200Ekg\u200E)\u200E\u200F", CustomFieldLogic.InSentence("Weight (kg)", AppLanguage.Arabic));
        Assert.Equal("زمرة الدم", CustomFieldLogic.InSentence("زمرة الدم", AppLanguage.Arabic));

        var noChoices = CustomFieldLogic.Validate(CustomFieldEntity.Member, "Shift", "الوردية", CustomFieldKind.Choice, " \n ", "5", true, null);
        Assert.False(noChoices.IsValid);
        Assert.Equal(CustomFieldsText.OptionsNeeded, noChoices.OptionsError);
        var request = CustomFieldLogic.Validate(CustomFieldEntity.Staff, " Shift ", "الوردية", CustomFieldKind.Text, "ignored", "5", false, null).Request;
        Assert.NotNull(request);
        Assert.Equal(new SaveCustomFieldRequest(CustomFieldEntity.Staff, "Shift", "الوردية", CustomFieldKind.Text, request.Options, 5, false), request);
        Assert.Empty(request.Options ?? []);
        Assert.Equal(5, CustomFieldLogic.NextSortOrder([blood, weight, check, off], CustomFieldEntity.Member));
        Assert.Equal(1, CustomFieldLogic.NextSortOrder([blood], CustomFieldEntity.Staff));
    }

    [Fact]
    public void A_pay_rule_reads_as_a_line_and_its_form_follows_the_servers_rule()
    {
        var rule = new PayRuleDto(1, 4, "Social insurance", "التأمينات الاجتماعية", PayItemKind.Deduction, null, 7m, Currency.Usd, PayRuleScope.All,
            null, null, null, null, null, new DateOnly(2026, 11, 1), null, null, true, "admin", DateTime.UtcNow);

        Assert.Equal("7 % of the base salary", PayRuleLogic.ValueText(rule, AppLanguage.English));
        Assert.Equal("$20.00", PayRuleLogic.ValueText(rule with { Percent = null, Amount = 20m }, AppLanguage.English));
        Assert.Equal("All staff", PayRuleLogic.ScopeText(rule, AppLanguage.English));
        Assert.Equal("Position: Trainer", PayRuleLogic.ScopeText(rule with { Scope = PayRuleScope.Position, PositionNameEn = "Trainer" }, AppLanguage.English));
        Assert.Equal("Rana", PayRuleLogic.ScopeText(rule with { Scope = PayRuleScope.Staff, StaffName = "Rana" }, AppLanguage.English));
        Assert.Equal("From Nov 2026", PayRuleLogic.MonthsText(rule.FromMonth, null, AppLanguage.English));
        Assert.Equal("Nov 2026 only", PayRuleLogic.MonthsText(rule.FromMonth, new DateOnly(2026, 11, 30), AppLanguage.English));
        Assert.Equal("Nov 2026 to Jan 2027", PayRuleLogic.MonthsText(rule.FromMonth, new DateOnly(2027, 1, 1), AppLanguage.English));

        Assert.Equal(PayRuleState.Current, PayRuleLogic.State(rule, Today));
        Assert.Equal(PayRuleState.Upcoming, PayRuleLogic.State(rule with { FromMonth = new DateOnly(2027, 1, 1) }, Today));
        Assert.Equal(PayRuleState.Ended, PayRuleLogic.State(rule with { ToMonth = new DateOnly(2026, 11, 1) }, Today));
        Assert.Equal(PayRuleState.Off, PayRuleLogic.State(rule with { IsActive = false }, Today));
        var listed = PayRuleLogic.Listed([rule with { Id = 2, IsActive = false }, rule], all: false, Today);
        Assert.Equal(new[] { 1 }, listed.Select(r => r.Id));
        Assert.Equal(2, PayRuleLogic.Listed([rule with { Id = 2, IsActive = false }, rule], all: true, Today).Count);

        Assert.Equal(7m, PayRuleLogic.Percent("7٪").Value);
        Assert.Equal(2.5m, PayRuleLogic.Percent("2,5").Value);
        Assert.Equal(PayRulesText.PercentInvalid, PayRuleLogic.Percent("101").Error);
        Assert.Equal(PayRulesText.PercentInvalid, PayRuleLogic.Percent("0").Error);
        Assert.Equal(PayRulesText.PercentInvalid, PayRuleLogic.Percent("2.555").Error);

        var months = PayRuleLogic.Months(Today, new DateOnly(2024, 3, 15));
        Assert.Equal(new DateOnly(2024, 3, 1), months[0]);
        Assert.Contains(new DateOnly(2027, 12, 1), months);
    }

    [Fact]
    public void The_pay_rule_form_gives_the_request_or_the_errors()
    {
        var from = new DateOnly(2026, 12, 9);
        var percent = PayRuleLogic.Validate(4, true, "7", Currency.Usd, PayRuleScope.All, 3, 5, from, null, "  ", true);
        Assert.Equal(new SavePayRuleRequest(4, PayRuleScope.All, new DateOnly(2026, 12, 1), null, 7m, null, null, null, null, true), percent.Request);

        var amount = PayRuleLogic.Validate(6, false, "20", Currency.Usd, PayRuleScope.Position, 3, 5, from, new DateOnly(2027, 2, 14), "Trainers", false);
        Assert.Equal(new SavePayRuleRequest(6, PayRuleScope.Position, new DateOnly(2026, 12, 1), 20m, null, 3, null, new DateOnly(2027, 2, 1), "Trainers", false), amount.Request);

        var bad = PayRuleLogic.Validate(null, false, "0", Currency.Usd, PayRuleScope.Staff, null, null, from, new DateOnly(2026, 11, 1), null, true);
        Assert.False(bad.IsValid);
        Assert.Equal(AdminText.Required, bad.TypeError);
        Assert.NotNull(bad.ValueError);
        Assert.Equal(AdminText.Required, bad.TargetError);
        Assert.Equal(PayRulesText.ToBeforeFrom, bad.ToError);
        Assert.Equal(AdminText.Required, PayRuleLogic.Validate(4, true, "5", Currency.Syp, PayRuleScope.All, null, null, null, null, null, true).FromError);
    }

    [Fact]
    public async Task The_rule_lines_show_in_the_payroll_sheet_and_on_the_payslip()
    {
        var api = new SampleGymApi(Today);
        var payroll = await api.GetPayrollAsync(2026, 11);
        var totals = PayRuleLogic.MonthTotals(payroll);
        var insurance = Assert.Single(totals, t => t.NameEn == "Social insurance");
        Assert.Equal(PayItemKind.Deduction, insurance.Kind);
        Assert.True(insurance.StaffCount > 1);
        Assert.Equal(payroll.Lines.Sum(l => l.RuleDeductions), totals.Where(t => t.Kind == PayItemKind.Deduction).Sum(t => t.Total));

        var line = payroll.Lines.First(l => l.Items is { Count: > 0 } && l.BaseSalary > 0);
        Assert.Contains("Social insurance 7 %", PayrollSheet.DeductionsDetail(line, payroll.Currency, AppLanguage.English), StringComparison.Ordinal);
        var slip = PayslipLayout.Build(await api.GetPayslipAsync(2026, 11, line.StaffId), AppLanguage.English);
        var row = Assert.Single(slip.Deductions, r => r.Label == "Social insurance");
        Assert.Equal("7 % of the base salary · recurring", row.Detail);

        var withItems = new PayrollLineDto(
            1, "Rana", 1, "Trainer", "مدرب", 400m, 143, 1m, 30, 30, 400m, 0m, 0, 0m, 0m, 0m, 0m, 0, 0m, 0, 0m, 0, 0, [],
            [new PayrollItemDto(9, 6, "Transport allowance", "بدل مواصلات", PayItemKind.Allowance, 20m), new PayrollItemDto(8, 4, "Social insurance", "التأمينات الاجتماعية", PayItemKind.Deduction, 28m, 7m)],
            20m, 28m);
        Assert.Equal("Transport allowance $20.00", PayRuleLogic.ItemsDetail(withItems, PayItemKind.Allowance, Currency.Usd, AppLanguage.English));
        Assert.Equal("Recurring (pay rule)", PayslipLayout.RuleDetail(withItems.Items![0], AppLanguage.English));
        var csv = PayrollSheet.Document(new PayrollDto(2026, 11, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), PayrollStatus.Draft, Currency.Usd, [withItems]), AppLanguage.English);
        Assert.Contains(csv.Tables[0].Columns, c => c.Header == "Recurring deductions");
        Assert.Contains(csv.Tables[0].Rows[0], c => c.Raw == "28.00");
    }

    [Fact]
    public void The_weekly_report_compares_the_week_with_the_week_before()
    {
        Assert.Equal((new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 11)), WeeklyTables.WeekOf(Today, DayOfWeek.Saturday));
        Assert.Equal((new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 6)), WeeklyTables.WeekOf(Today, DayOfWeek.Monday));

        Assert.Equal(new WeekChange(10m, 10m), WeeklyTables.Change(110m, 100m));
        Assert.Equal(new WeekChange(50m, null), WeeklyTables.Change(50m, 0m));
        Assert.Equal("+$10.00 (+10\u00A0%)", WeeklyTables.ChangeText(WeeklyTables.Change(110m, 100m), Currency.Usd, AppLanguage.English));
        Assert.Equal("-$40.00 (-40\u00A0%)", WeeklyTables.ChangeText(WeeklyTables.Change(60m, 100m), Currency.Usd, AppLanguage.English));
        Assert.Equal("no change", WeeklyTables.ChangeText(WeeklyTables.Change(5m, 5m), Currency.Usd, AppLanguage.English));

        // Arabic: the signs stay inside the numbers' left-to-right runs (no "$465.55+" or "58.9-" in the sentence).
        const char lrm = '\u200E', rlm = '\u200F';
        Assert.Equal($"{lrm}+{lrm}${lrm}465.55{rlm} ({lrm}{lrm}+{lrm}168{lrm}.{lrm}3{rlm}\u00A0%)",
            WeeklyTables.ChangeText(WeeklyTables.Change(188.85m, -276.70m), Currency.Usd, AppLanguage.Arabic));
        Assert.Equal($"{lrm}-${lrm}299.45{rlm} ({lrm}{lrm}-{lrm}58{lrm}.{lrm}9{rlm}\u00A0%)",
            WeeklyTables.ChangeText(WeeklyTables.Change(208.85m, 508.30m), Currency.Usd, AppLanguage.Arabic));
        Assert.Equal(PillTone.Good, WeeklyTables.ChangeTone(-5m, higherIsBetter: false));
        Assert.Equal(PillTone.Bad, WeeklyTables.ChangeTone(-5m, higherIsBetter: true));
        Assert.Equal("+2", WeeklyTables.DifferenceText(2));
        Assert.Equal("-1", WeeklyTables.DifferenceText(-1));

        var report = new WeeklyReportDto(
            Currency.Usd,
            DayOfWeek.Saturday,
            new WeekFiguresDto(new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 11), 300m, 50m, 120m, [new(5, "Rent", "إيجار", 1, 200m)]),
            new WeekFiguresDto(new DateOnly(2026, 11, 28), new DateOnly(2026, 12, 4), 250m, 50m, 100m, [new(7, "Other", "أخرى", 2, 30m)]),
            [new StockCountDifferenceDto(1, new DateTime(2026, 12, 5, 20, 0, 0, DateTimeKind.Utc), 3, "Water", "ماء", -2, -1.5m)]);

        var lines = WeeklyTables.ExpenseLines(report, AppLanguage.English);
        Assert.Equal(new[] { ("Rent", 200m, 0m), ("Other", 0m, 30m) }, lines.Select(l => (l.Name, l.ThisWeek, l.PreviousWeek)));
        var document = WeeklyTables.Build(report, AppLanguage.English);
        Assert.Equal("weekly", document.FileKey);
        Assert.Equal("titanfit-weekly-20261205-20261211.csv", CsvExport.FileName(document));
        Assert.Equal(4, document.Tables.Count);
        Assert.Equal("Profit", document.Totals[2].Label);
        Assert.Equal("270.00", document.Totals[2].Raw); // 300 + 50 + 120 − 200
        Assert.Equal("-1.50", document.Totals[^1].Raw);
        Assert.Equal("70.00", document.Tables[1].Rows[^1][3].Raw); // total revenue: 470 against 400
        Assert.Equal("-2", document.Tables[3].Rows[0][2].Raw);
        Assert.Contains("Stock count differences", CsvExport.Build(document, AppLanguage.English), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_weekly_report_logic_reads_the_sample()
    {
        var api = new SampleGymApi(Today);
        var report = await api.GetWeeklyReportAsync(Today);
        var document = WeeklyTables.Build(report, AppLanguage.Arabic);

        Assert.Equal(DayOfWeek.Saturday, report.WeekStartsOn);
        Assert.Equal(WeeklyTables.WeekOf(Today, DayOfWeek.Saturday).From, report.Week.From);
        Assert.Equal(3, WeeklyTables.RevenueLines(report, AppLanguage.Arabic).Count);
        Assert.Equal(report.CountDifferences.Count, document.Tables[3].Rows.Count);
        Assert.Equal("ربح الأسبوع", document.Tables[0].Title);
    }

    [Fact]
    public void Every_H2_admin_string_has_both_languages()
    {
        string[] classes =
        [
            "PermissionsText", "PermissionHelp", "ListsText", "CustomFieldsText", "PayRulesText", "PayrollH2Text", "WeeklyText", "StaffH2Text",
            "MembersH2Text", "ExpensesH2Text", "SettingsH2Text", "SetupText", "H2Errors",
        ];
        var texts = LocalTextAudit.FindTexts(typeof(PermissionsText).Assembly)
            .Where(t => classes.Contains(t.Name.Split('.')[0]))
            .ToList();

        Assert.All(classes, c => Assert.Contains(texts, t => t.Name.StartsWith(c + ".", StringComparison.Ordinal)));
        Assert.Empty(texts.SelectMany(t => LocalTextAudit.Check(t.Name, t.Text)));
    }

    [Theory]
    [InlineData("administrator_has_all")]
    [InlineData("built_in_type")]
    [InlineData("invalid_pay_rule")]
    [InlineData("invalid_custom_field")]
    [InlineData("invalid_field_value")]
    [InlineData("payment_method_not_found")]
    public void Server_H2_errors_have_their_own_messages(string code)
    {
        var error = new Gym.Client.GymApiException(System.Net.HttpStatusCode.BadRequest, code, "server text");
        Assert.NotEqual("server text", H2Errors.Describe(error, AppLanguage.Arabic));
        Assert.NotEqual("server text", H2Errors.Describe(error, AppLanguage.English));
    }
}
