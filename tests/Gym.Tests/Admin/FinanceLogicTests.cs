using System.Net;
using System.Text;
using Gym.Admin;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Tests.Admin;

/// <summary>
/// The finance pages of the Admin app (H1): money per currency, the penalties ladder and its form, bonuses and expenses
/// forms, the payroll sheet and its CSV, the payslip, the expense totals, the profit report and the permissions list.
/// </summary>
public sealed class FinanceLogicTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    [Fact]
    public void Money_per_currency_shows_one_part_or_both()
    {
        Assert.Equal("$12.50", new MoneyByCurrency(12.5m, 0m).Format(AppLanguage.English, Currency.Usd));
        Assert.Equal("230,000 SYP", new MoneyByCurrency(0m, 230_000m).Format(AppLanguage.English, Currency.Usd));
        Assert.Equal("$12.50 + 230,000 SYP", new MoneyByCurrency(12.5m, 230_000m).Format(AppLanguage.English, Currency.Usd));
        Assert.Equal("230,000 SYP + $12.50", new MoneyByCurrency(12.5m, 230_000m).Format(AppLanguage.English, Currency.Syp));
        Assert.Equal("0 SYP", MoneyByCurrency.Zero.Format(AppLanguage.English, Currency.Syp));
        Assert.Contains("ل.س", new MoneyByCurrency(0m, 5_000m).Format(AppLanguage.Arabic, Currency.Syp), StringComparison.Ordinal);

        var sum = MoneyByCurrency.Sum(new[] { (10m, Currency.Usd), (2.5m, Currency.Usd), (1000m, Currency.Syp) }, x => x.Item1, x => x.Item2);
        Assert.Equal(new MoneyByCurrency(12.5m, 1000m), sum);
        Assert.True(sum.IsMixed);
        Assert.Equal(1000m, sum.In(Currency.Syp));
    }

    [Fact]
    public void Months_run_from_the_first_to_the_last_day()
    {
        Assert.Equal(new DateOnly(2028, 2, 29), FinanceMonths.LastDay(2028, 2));
        Assert.Equal(new DateOnly(2026, 11, 30), FinanceMonths.LastDay(2026, 11));
        var recent = FinanceMonths.Recent(Today, 12);
        Assert.Equal(13, recent.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), recent[0]);
        Assert.Equal(new DateOnly(2025, 12, 1), recent[^1]);
    }

    [Theory]
    [InlineData(0, "0 min", "0 د")]
    [InlineData(45, "45 min", "45 د")]
    [InlineData(60, "1 h", "1 س")]
    [InlineData(200, "3 h 20 min", "3 س 20 د")]
    [InlineData(12_480, "208 h", "208 س")]
    public void Durations_are_hours_and_minutes(int minutes, string english, string arabic)
    {
        Assert.Equal(english, DurationText.Format(minutes, AppLanguage.English));
        Assert.Equal(arabic, DurationText.Format(minutes, AppLanguage.Arabic));
    }

    [Fact]
    public void The_ladder_suggests_the_step_after_the_last_and_nothing_after_a_dismissal()
    {
        Assert.Equal(PenaltyStep.Warning, PenaltyLadder.Next(null));
        Assert.Equal(PenaltyStep.SecondWarning, PenaltyLadder.Next(PenaltyStep.Warning));
        Assert.Equal(PenaltyStep.Deduction, PenaltyLadder.Next(PenaltyStep.SecondWarning));
        Assert.Equal(PenaltyStep.FinalWarning, PenaltyLadder.Next(PenaltyStep.Deduction));
        Assert.Equal(PenaltyStep.Dismissal, PenaltyLadder.Next(PenaltyStep.FinalWarning));
        Assert.Null(PenaltyLadder.Next(PenaltyStep.Dismissal));
        Assert.Equal(5, PenaltyLadder.Steps.Count);
        Assert.Equal(PillTone.Gold, PenaltyLadder.Tone(PenaltyStep.Deduction));
        Assert.Equal(PillTone.Bad, PenaltyLadder.Tone(PenaltyStep.Dismissal));
    }

    [Fact]
    public void The_ladder_chips_show_done_current_suggested_and_ahead()
    {
        var chips = PenaltyLadder.Chips(PenaltyStep.SecondWarning, PenaltyStep.Deduction, AppLanguage.Arabic);

        Assert.Equal(
            new[] { LadderState.Done, LadderState.Current, LadderState.Suggested, LadderState.Ahead, LadderState.Ahead },
            chips.Select(c => c.State));
        Assert.Equal("إنذار ثانٍ", chips[1].Text);
        Assert.All(PenaltyLadder.Chips(null, PenaltyStep.Warning, AppLanguage.English).Skip(1), c => Assert.Equal(LadderState.Ahead, c.State));
    }

    [Fact]
    public void A_deduction_takes_the_amount_or_days_of_the_days_pay()
    {
        // $416 a month for 208 hours = $2 an hour; an 8-hour shift = $16 a day.
        var hourly = 416m / 208m;
        Assert.Equal(480, PenaltyLadder.ShiftMinutes(null, null));
        Assert.Equal(300, PenaltyLadder.ShiftMinutes(new TimeOnly(7, 0), new TimeOnly(12, 0)));
        Assert.Equal(16m, PenaltyLadder.DayPay(hourly, 480, Currency.Usd));
        Assert.Equal(20m, PenaltyLadder.DeductionValue(20m, null, hourly, 480, Currency.Usd));
        Assert.Equal(24m, PenaltyLadder.DeductionValue(null, 1.5m, hourly, 480, Currency.Usd));
        Assert.Equal(0m, PenaltyLadder.DeductionValue(null, 2m, 0m, 480, Currency.Usd));

        // Pounds are whole: 2,500,000 for 208 hours, half a day of 5.5 hours.
        Assert.Equal(33_053m, PenaltyLadder.DeductionValue(null, 0.5m, 2_500_000m / 208m, 330, Currency.Syp));
        Assert.Equal("2 unjustified absences", PenaltyLadder.AbsenceCount(2, AppLanguage.English));
        Assert.Equal("غيابان غير مبررين", PenaltyLadder.AbsenceCount(2, AppLanguage.Arabic));
    }

    [Fact]
    public void The_penalty_form_needs_a_staff_member_a_reason_and_for_a_deduction_an_amount_or_days()
    {
        var date = new DateOnly(2026, 12, 3);

        var noReason = PenaltyForm.Validate(5, PenaltyStep.Warning, date, "  ", false, null, Currency.Usd);
        Assert.False(noReason.IsValid);
        Assert.NotNull(noReason.ReasonError);

        var noStaff = PenaltyForm.Validate(null, PenaltyStep.Warning, date, "Late", false, null, Currency.Usd);
        Assert.NotNull(noStaff.StaffError);

        var warning = PenaltyForm.Validate(5, PenaltyStep.Warning, date, " Late three times ", false, "abc", Currency.Usd);
        Assert.Equal(new CreatePenaltyRequest(5, PenaltyStep.Warning, date, "Late three times"), warning.Request);

        Assert.NotNull(PenaltyForm.Validate(5, PenaltyStep.Deduction, date, "Cash short", false, "", Currency.Usd).ValueError);
        Assert.Equal(FinanceText.AmountAboveZero, PenaltyForm.Validate(5, PenaltyStep.Deduction, date, "Cash short", false, "0", Currency.Usd).ValueError);
        Assert.Equal(PenaltiesText.DaysInvalid, PenaltyForm.Validate(5, PenaltyStep.Deduction, date, "x", true, "40", Currency.Usd).ValueError);

        var byAmount = PenaltyForm.Validate(5, PenaltyStep.Deduction, date, "Cash short", false, "12.50", Currency.Usd).Request!;
        Assert.Equal(12.5m, byAmount.DeductionAmount);
        Assert.Null(byAmount.DeductionDays);

        var byDays = PenaltyForm.Validate(5, PenaltyStep.Deduction, date, "Absent", true, "٠٫٥", Currency.Syp).Request!;
        Assert.Equal(0.5m, byDays.DeductionDays);
        Assert.Null(byDays.DeductionAmount);

        Assert.NotNull(PenaltyForm.Validate(5, PenaltyStep.Deduction, date, "x", false, "12.5", Currency.Syp).ValueError);
    }

    [Fact]
    public void A_bonus_or_deduction_needs_a_staff_member_an_amount_above_zero_and_a_reason()
    {
        var month = new DateOnly(2026, 11, 1);

        var ok = FinanceForms.Adjustment(3, month, PayAdjustmentKind.Deduction, "5", " Cafeteria cash short ", Currency.Usd);
        Assert.Equal(new SavePayAdjustmentRequest(3, 2026, 11, PayAdjustmentKind.Deduction, 5m, "Cafeteria cash short"), ok.Request);

        var bad = FinanceForms.Adjustment(null, month, PayAdjustmentKind.Bonus, "0", "", Currency.Usd);
        Assert.False(bad.IsValid);
        Assert.NotNull(bad.StaffError);
        Assert.Equal(FinanceText.AmountAboveZero, bad.AmountError);
        Assert.NotNull(bad.ReasonError);
        Assert.Equal(AdminText.AmountInvalidSyp, FinanceForms.Adjustment(3, month, PayAdjustmentKind.Bonus, "10.5", "x", Currency.Syp).AmountError);
    }

    [Fact]
    public void An_expense_needs_a_category_a_day_and_an_amount_the_note_is_optional()
    {
        var day = new DateOnly(2026, 12, 2);

        Assert.Equal(new SaveExpenseRequest(4, day, 450_000m, null), FinanceForms.Expense(4, day, "450,000", "  ", Currency.Syp).Request);
        Assert.Equal("Generator fuel", FinanceForms.Expense(4, day, "95", " Generator fuel ", Currency.Usd).Request!.Note);
        var bad = FinanceForms.Expense(null, null, "-3", null, Currency.Usd);
        Assert.NotNull(bad.CategoryError);
        Assert.NotNull(bad.DateError);
        Assert.NotNull(bad.AmountError);
    }

    [Fact]
    public void A_category_needs_both_names_and_keeps_its_order_and_state()
    {
        var current = new ExpenseCategoryDto(3, ExpenseCategoryCodes.Maintenance, "Maintenance", "صيانة", 3, false);

        Assert.Equal(new SaveExpenseCategoryRequest("Repairs", "إصلاحات", 3, false), FinanceForms.Category(" Repairs ", "إصلاحات", current, 8).Request);
        Assert.Equal(new SaveExpenseCategoryRequest("Cleaning", "تنظيف", 8, true), FinanceForms.Category("Cleaning", "تنظيف", null, 8).Request);
        Assert.NotNull(FinanceForms.Category("", "تنظيف", null, 8).EnglishError);
        Assert.NotNull(FinanceForms.Category("Cleaning", " ", null, 8).ArabicError);
        Assert.Equal(new SaveExpenseCategoryRequest("Maintenance", "صيانة", 3, true), FinanceForms.Toggle(current));
    }

    [Fact]
    public void Finance_error_codes_have_staff_messages()
    {
        Assert.Equal(FinanceErrorText.PayrollPaid, FinanceForms.ErrorFor("payroll_paid"));
        Assert.Equal(FinanceErrorText.ExpenseFromPayroll, FinanceForms.ErrorFor("expense_from_payroll"));
        foreach (var code in new[] { "deduction_required", "invalid_amount", "invalid_permission", "invalid_month", "invalid_range", "invalid_dates", "penalty_not_found" })
        {
            Assert.NotNull(FinanceForms.ErrorFor(code));
        }

        Assert.Null(FinanceForms.ErrorFor("something_else"));
        var paid = new GymApiException(HttpStatusCode.Conflict, "payroll_paid", "paid");
        Assert.Equal(FinanceErrorText.PayrollPaid.Ar, FinanceForms.Describe(paid, AppLanguage.Arabic));
        var lastAdmin = new GymApiException(HttpStatusCode.Conflict, "last_admin", "last");
        Assert.Equal(AdminErrors.LastAdmin.En, FinanceForms.Describe(lastAdmin, AppLanguage.English));
    }

    [Fact]
    public void The_payroll_opens_on_the_oldest_unpaid_month_before_this_one()
    {
        static PayrollSummaryDto Month(int year, int month, PayrollStatus status) => new(year, month, status, Currency.Usd, 10, 1000m);

        var months = new[] { Month(2026, 12, PayrollStatus.Draft), Month(2026, 11, PayrollStatus.Draft), Month(2026, 10, PayrollStatus.Paid) };
        Assert.Equal((2026, 11), Pick(months));

        var allPaid = new[] { Month(2026, 12, PayrollStatus.Draft), Month(2026, 11, PayrollStatus.Paid) };
        Assert.Equal((2026, 12), Pick(allPaid));

        var older = new[] { Month(2026, 9, PayrollStatus.Paid) };
        Assert.Equal((2026, 9), Pick(older));
        Assert.Null(PayrollSheet.DefaultMonth([], Today));

        static (int, int)? Pick(PayrollSummaryDto[] list) => PayrollSheet.DefaultMonth(list, Today) is { } m ? (m.Year, m.Month) : null;
    }

    [Fact]
    public void Payroll_notices_are_listed_per_staff_member_and_link_to_the_hr_page_that_fixes_them()
    {
        var payroll = Payroll(
            Line(1, "Rana", notices: [PayrollNotice.MissingOut, PayrollNotice.FewerHours, PayrollNotice.MissingOut]),
            Line(2, "Samir"),
            Line(3, "Wael", notices: [PayrollNotice.EndedMidMonth]));

        var notices = PayrollSheet.Notices(payroll);
        Assert.Equal(
            new[] { (1, PayrollNotice.FewerHours), (1, PayrollNotice.MissingOut), (3, PayrollNotice.EndedMidMonth) },
            notices.Select(n => (n.StaffId, n.Notice)));
        Assert.Contains("leave", PayrollSheet.NoticePages(PayrollNotice.AbsenceNotReviewed));
        Assert.Contains("overtime", PayrollSheet.NoticePages(PayrollNotice.OvertimeAwaitsDecision));
        Assert.Contains("positions", PayrollSheet.NoticePages(PayrollNotice.SalaryNotSet));
        Assert.Equal(PillTone.Info, PayrollSheet.NoticeTone(PayrollNotice.StartedMidMonth));
        Assert.Equal(PillTone.Warning, PayrollSheet.NoticeTone(PayrollNotice.AbsenceNotReviewed));
        Assert.All(Enum.GetValues<PayrollNotice>(), n => Assert.False(string.IsNullOrWhiteSpace(PayrollSheet.NoticeName(n).Ar)));
    }

    [Fact]
    public void The_deductions_detail_lists_only_the_parts_that_are_not_zero()
    {
        var line = Line(1, "Rana", deductions: 5m, penalty: 20m, absenceDays: 1, absence: 16m);

        Assert.Equal("One-off $5.00 · Penalty $20.00 · Absence 1 day $16.00", PayrollSheet.DeductionsDetail(line, Currency.Usd, AppLanguage.English));
        Assert.Equal("", PayrollSheet.DeductionsDetail(Line(2, "Samir"), Currency.Usd, AppLanguage.English));
        Assert.Equal("No position", PayrollSheet.PositionName(null, null, AppLanguage.English));
        Assert.Equal("مدرب", PayrollSheet.PositionName("Trainer", "مدرب", AppLanguage.Arabic));
    }

    [Fact]
    public void The_payroll_csv_has_every_part_of_the_pay_and_the_totals()
    {
        var payroll = Payroll(
            Line(1, "Rana, front desk", bonuses: 15m, notices: [PayrollNotice.FewerHours]),
            Line(2, "سمير", deductions: 5m));

        var document = PayrollSheet.Document(payroll, AppLanguage.English);
        var csv = CsvExport.Build(document, AppLanguage.English);
        var bytes = CsvExport.ToBytes(csv);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        Assert.Equal("payroll", document.FileKey);
        Assert.Equal("titanfit-payroll-20261101-20261130.csv", CsvExport.FileName(document));
        var table = Assert.Single(document.Tables);
        Assert.Equal(21, table.Columns.Count);
        Assert.Equal(2, table.Rows.Count);
        Assert.Contains("\"Rana, front desk\"", csv, StringComparison.Ordinal);
        Assert.Contains("سمير", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
        Assert.Contains("Fewer hours than the target", csv, StringComparison.Ordinal);
        Assert.Contains("Net to pay," + (payroll.TotalNet).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), csv, StringComparison.Ordinal);
        Assert.Contains("Draft", document.Title, StringComparison.Ordinal);
    }

    [Fact]
    public void The_payslip_has_the_earnings_the_deductions_the_net_and_the_items_behind_them()
    {
        var line = Line(7, "Rana", employedDays: 20, bonuses: 15m, deductions: 5m, penalty: 20m, absenceDays: 1, absence: 16m, overtimeMinutes: 90, overtime: 4.5m,
            notices: [PayrollNotice.StartedMidMonth]);
        var slip = new PayslipDto(
            2026, 11, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), PayrollStatus.Draft, Currency.Usd, line, [],
            [
                new PayAdjustmentDto(1, 7, "Rana", 2026, 11, PayAdjustmentKind.Bonus, 15m, Currency.Usd, "Excellent rating", "admin", new DateTime(2026, 11, 21, 9, 0, 0, DateTimeKind.Utc)),
                new PayAdjustmentDto(2, 7, "Rana", 2026, 11, PayAdjustmentKind.Deduction, 5m, Currency.Usd, "Cash short", "admin", new DateTime(2026, 11, 22, 9, 0, 0, DateTimeKind.Utc)),
            ],
            [new PenaltyDto(3, 7, "Rana", PenaltyStep.Deduction, new DateOnly(2026, 11, 10), "Repeated cash short", 20m, null, 20m, Currency.Usd, "admin", DateTime.UtcNow)],
            [new AbsenceDto(7, "Rana", new DateOnly(2026, 11, 5), 1, 480, false, null, 16m, Currency.Usd)],
            []);

        var document = PayslipLayout.Build(slip, AppLanguage.English, sypPerUsd: 11_500m);

        Assert.Equal("Rana", document.StaffName);
        Assert.Equal(new[] { "Base salary", "Allowance", "Overtime", "Bonuses" }, document.Earnings.Select(r => r.Label));
        Assert.Equal("20 of 30 days · $400.00 a month", document.Earnings[0].Detail);
        Assert.Equal("1 h 30 min × 1.5", document.Earnings[2].Detail);
        Assert.Equal(new[] { "Deductions", "Penalty deductions", "Unjustified absence" }, document.Deductions.Select(r => r.Label));
        Assert.Equal(Money.Format(line.Net, AppLanguage.English), document.Net.Amount);
        Assert.Equal(PayslipRowKind.Net, document.Net.Kind);
        Assert.StartsWith("≈ ", document.NetSyp, StringComparison.Ordinal);
        Assert.Equal(4, document.Details.Count);
        Assert.Equal("5 Nov 2026", document.Details[0].Date);
        Assert.Equal("-$16.00", document.Details[0].Amount);
        Assert.Contains("Started mid-month", document.Notes);
        Assert.Null(PayslipLayout.Build(slip with { Currency = Currency.Syp }, AppLanguage.Arabic, sypPerUsd: 11_500m).NetSyp);
        Assert.Equal(AppLanguage.Arabic, PayslipLayout.Build(slip, AppLanguage.Arabic).Language);
    }

    [Fact]
    public void Expense_periods_and_totals_per_category_keep_the_managers_order()
    {
        Assert.Equal((new DateOnly(2026, 12, 1), Today), ExpenseTotals.Period(ExpensePreset.ThisMonth, Today));
        Assert.Equal((new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)), ExpenseTotals.Period(ExpensePreset.LastMonth, Today));
        Assert.Equal((new DateOnly(2026, 10, 1), Today), ExpenseTotals.Period(ExpensePreset.LastThreeMonths, Today));

        var categories = new[]
        {
            new ExpenseCategoryDto(1, ExpenseCategoryCodes.Salaries, "Salaries", "رواتب", 1, true),
            new ExpenseCategoryDto(5, ExpenseCategoryCodes.Rent, "Rent", "إيجار", 5, true),
            new ExpenseCategoryDto(4, ExpenseCategoryCodes.RawMaterials, "Raw materials", "مواد أولية", 4, true),
        };
        var expenses = new[] { Expense(5, "Rent", 600m), Expense(4, "Raw materials", 55m), Expense(4, "Raw materials", 45m), Expense(1, "Salaries", 300m) };

        var totals = ExpenseTotals.ByCategory(expenses, categories);
        Assert.Equal(new[] { "Salaries", "Raw materials", "Rent" }, totals.Select(t => t.NameEn));
        Assert.Equal(2, totals[1].Count);
        Assert.Equal(100m, totals[1].Total.Usd);
        Assert.Equal(0.6, totals[2].Share, 3);
        Assert.Equal(1000m, ExpenseTotals.Total(expenses).Usd);
        Assert.Equal(8, ExpenseTotals.NextSortOrder([.. categories, new ExpenseCategoryDto(9, null, "Other", "أخرى", 7, true)]));

        // Pounds and dollars are not added up: no share bars.
        var mixed = ExpenseTotals.ByCategory([.. expenses, Expense(5, "Rent", 230_000m, Currency.Syp)], categories);
        Assert.All(mixed, t => Assert.Equal(0d, t.Share));
        Assert.Equal(new MoneyByCurrency(600m, 230_000m), mixed.Single(t => t.CategoryId == 5).Total);
    }

    [Fact]
    public void The_profit_report_has_revenue_expenses_profit_and_each_month()
    {
        Assert.Equal((new DateOnly(2026, 7, 1), Today), ProfitTables.Period(ProfitPreset.LastSixMonths, Today));
        Assert.Equal((new DateOnly(2026, 1, 1), Today), ProfitTables.Period(ProfitPreset.ThisYear, Today));
        Assert.Equal((new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)), ProfitTables.Period(ProfitPreset.LastMonth, Today));
        Assert.Equal("11/2026", ProfitTables.ChartLabel(2026, 11));
        Assert.Equal("01/27", ProfitTables.ChartLabel(2027, 1, compact: true));

        var report = new ProfitReportDto(
            new DateOnly(2026, 11, 1), Today, Currency.Usd, 900m, 100m, 200m,
            [new ExpenseCategoryTotalDto(5, "Rent", "إيجار", 1, 600m), new ExpenseCategoryTotalDto(1, "Salaries", "رواتب", 1, 800m)],
            [new ProfitMonthDto(2026, 11, 600m, 50m, 120m, 1400m), new ProfitMonthDto(2026, 12, 300m, 50m, 80m, 0m)]);

        var document = ProfitTables.Build(report, AppLanguage.English);
        Assert.Equal("profit", document.FileKey);
        Assert.Equal(-200m, report.Profit);
        Assert.Equal("Loss", document.Totals[2].Label);
        Assert.Equal("-200.00", document.Totals[2].Raw);
        Assert.Equal(3, document.Tables.Count);
        Assert.Equal("1200.00", document.Tables[0].Rows[^1][1].Raw);
        Assert.Equal("1400.00", document.Tables[1].Rows[^1][2].Raw);
        Assert.Equal("2026-11", document.Tables[2].Rows[0][0].Raw);
        Assert.Equal("-630.00", document.Tables[2].Rows[0][6].Raw);
        Assert.Equal("Profit", ProfitTables.ProfitLabel(0m).En);
        Assert.Equal("الإيجار", "ال" + ProfitTables.Build(report, AppLanguage.Arabic).Tables[1].Rows[0][0].Display);
    }

    [Fact]
    public void The_permissions_list_is_receptions_grantable_names_and_nothing_of_finance()
    {
        Assert.Equal(PermissionNames.Reception, PermissionList.Reception.Select(p => p.Name));
        Assert.All(PermissionList.Reception, p =>
        {
            Assert.True(PermissionNames.IsGrantable(StaffRole.Reception, p.Name));
            Assert.False(string.IsNullOrWhiteSpace(p.Explanation.Ar));
        });
        Assert.Equal(6, PermissionList.AdminOnlyAreas.Count);

        // A missing row means allowed.
        var saved = new List<PermissionDto> { new(StaffRole.Reception, PermissionNames.MembersEdit, false, "admin", new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc)) };
        var allowed = PermissionList.Allowed(saved);
        Assert.False(allowed[PermissionNames.MembersEdit]);
        Assert.True(allowed[PermissionNames.StaffAttendance]);
        Assert.Equal(PermissionNames.MembersEdit, PermissionList.LastChange(saved)!.Name);
        Assert.Null(PermissionList.LastChange([]));

        var shown = new Dictionary<string, bool>(allowed) { [PermissionNames.CheckIn] = false };
        Assert.True(PermissionList.HasChanges(allowed, shown));
        Assert.False(PermissionList.HasChanges(allowed, new Dictionary<string, bool>(allowed)));
        var request = PermissionList.Request(shown);
        Assert.Equal(StaffRole.Reception, request.Role);
        Assert.Equal(PermissionNames.Reception.Count, request.Permissions.Count);
        Assert.Equal(2, request.Permissions.Count(p => !p.Allowed));
    }

    [Fact]
    public async Task The_finance_logic_reads_the_sample_data()
    {
        var api = new SampleGymApi(Today);
        var months = await api.GetPayrollsAsync();
        var open = PayrollSheet.DefaultMonth(months, Today)!;
        Assert.Equal((2026, 11, PayrollStatus.Draft), (open.Year, open.Month, open.Status));

        var payroll = await api.GetPayrollAsync(open.Year, open.Month);
        var document = PayrollSheet.Document(payroll, AppLanguage.Arabic);
        Assert.Equal(payroll.Lines.Count, document.Tables[0].Rows.Count);
        Assert.NotEmpty(PayrollSheet.Notices(payroll));

        var line = payroll.Lines.First(l => l.Bonuses > 0);
        var slip = PayslipLayout.Build(await api.GetPayslipAsync(open.Year, open.Month, line.StaffId), AppLanguage.Arabic, 11_500m);
        Assert.Contains(slip.Earnings, r => r.Label == PayslipText.Bonuses.Ar);

        var (from, to) = ProfitTables.Period(ProfitPreset.LastSixMonths, Today);
        var profit = ProfitTables.Build(await api.GetProfitReportAsync(from, to), AppLanguage.English);
        Assert.Equal(6, profit.Tables[2].Rows.Count);

        var expenses = await api.GetExpensesAsync(new DateOnly(2026, 10, 1), Today);
        Assert.Contains(expenses, x => x.IsFromPayroll);
        Assert.True(ExpenseTotals.ByCategory(expenses, await api.GetExpenseCategoriesAsync(includeInactive: true)).Count >= 6);

        Assert.All(PermissionList.Allowed(await api.GetPermissionsAsync()).Values, Assert.True);
        Assert.Contains(await api.GetPenaltyOverviewAsync(), s => s.SuggestedStep == PenaltyStep.Deduction);
    }

    [Fact]
    public void Every_finance_string_has_both_languages()
    {
        var problems = LocalTextAudit.FindTexts(typeof(FinanceText).Assembly)
            .Where(t => t.Name.Split('.')[0] is "FinanceText" or "FinanceErrorText" or "PenaltiesText" or "PayAdjustmentsText" or "PayrollText"
                or "PayslipText" or "ExpensesText" or "ProfitText" or "PermissionsText")
            .SelectMany(t => LocalTextAudit.Check(t.Name, t.Text))
            .ToList();
        Assert.Empty(problems);
    }

    private static PayrollDto Payroll(params PayrollLineDto[] lines) =>
        new(2026, 11, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), PayrollStatus.Draft, Currency.Usd, lines);

    private static PayrollLineDto Line(
        int id,
        string name,
        int employedDays = 30,
        decimal bonuses = 0m,
        decimal deductions = 0m,
        decimal penalty = 0m,
        int absenceDays = 0,
        decimal absence = 0m,
        int overtimeMinutes = 0,
        decimal overtime = 0m,
        PayrollNotice[]? notices = null) =>
        new(
            id, name, 1, "Receptionist", "موظف استقبال", 400m, 200, 1.5m, employedDays, 30, 400m * employedDays / 30, 10m,
            overtimeMinutes, overtime, bonuses, deductions, penalty, absenceDays, absence, 0, 0m, 12_000, 11_400, notices ?? []);

    private static ExpenseDto Expense(int categoryId, string name, decimal amount, Currency currency = Currency.Usd) =>
        new(categoryId * 100 + (int)amount, categoryId, name, name, Today, amount, currency, null, "admin", DateTime.UtcNow);
}
