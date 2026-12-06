using System.Globalization;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Logic;

/// <summary>A notice of a payroll line, for the "Check before paying" list.</summary>
public sealed record PayrollNoticeEntry(int StaffId, string StaffName, PayrollNotice Notice);

/// <summary>
/// The payroll page's logic: the notices (names, tones, the HR page that fixes them), the month to open, the deductions
/// breakdown and the CSV sheet (UTF-8 with BOM through <see cref="CsvExport"/>, like the reports).
/// </summary>
public static class PayrollSheet
{
    public static LocalText NoticeName(PayrollNotice notice) => notice switch
    {
        PayrollNotice.NoPosition => PayrollText.NoticeNoPosition,
        PayrollNotice.SalaryNotSet => PayrollText.NoticeSalaryNotSet,
        PayrollNotice.FewerHours => PayrollText.NoticeFewerHours,
        PayrollNotice.OvertimeAwaitsDecision => PayrollText.NoticeOvertime,
        PayrollNotice.MissingOut => PayrollText.NoticeMissingOut,
        PayrollNotice.AbsenceNotReviewed => PayrollText.NoticeAbsence,
        PayrollNotice.StartedMidMonth => PayrollText.NoticeStarted,
        _ => PayrollText.NoticeEnded,
    };

    /// <summary>Started or left mid-month is information (the base is prorated); the others ask for a look (amber).</summary>
    public static PillTone NoticeTone(PayrollNotice notice) =>
        notice is PayrollNotice.StartedMidMonth or PayrollNotice.EndedMidMonth ? PillTone.Info : PillTone.Warning;

    /// <summary>
    /// The pages that fix a notice, best first (the HR pages of the Admin app). The page uses the first one the app has;
    /// none: the notice is shown without a link.
    /// </summary>
    public static IReadOnlyList<string> NoticePages(PayrollNotice notice) => notice switch
    {
        PayrollNotice.NoPosition => new[] { "staff" },
        PayrollNotice.SalaryNotSet => new[] { "positions" },
        PayrollNotice.FewerHours => new[] { "attendance" },
        PayrollNotice.OvertimeAwaitsDecision => new[] { "overtime", "attendance" },
        PayrollNotice.MissingOut => new[] { "attendance" },
        PayrollNotice.AbsenceNotReviewed => new[] { "leave", "attendance" },
        PayrollNotice.StartedMidMonth or PayrollNotice.EndedMidMonth => new[] { "staff" },
        _ => Array.Empty<string>(),
    };

    /// <summary>Every notice of the month, by staff name, in the order of the enum.</summary>
    public static IReadOnlyList<PayrollNoticeEntry> Notices(PayrollDto payroll)
    {
        ArgumentNullException.ThrowIfNull(payroll);
        return payroll.Lines
            .SelectMany(line => line.Notices.Distinct().Order().Select(notice => new PayrollNoticeEntry(line.StaffId, line.StaffName, notice)))
            .ToList();
    }

    /// <summary>
    /// The month to open: the oldest draft before this month (the one to pay now), else this month, else the newest.
    /// Null when there is none.
    /// </summary>
    public static PayrollSummaryDto? DefaultMonth(IReadOnlyList<PayrollSummaryDto> months, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(months);
        var current = (today.Year * 12) + today.Month;
        return months
                   .Where(m => m.Status == PayrollStatus.Draft && (m.Year * 12) + m.Month < current)
                   .OrderBy(m => m.Year).ThenBy(m => m.Month)
                   .FirstOrDefault()
               ?? months.FirstOrDefault(m => m.Year == today.Year && m.Month == today.Month)
               ?? months.OrderByDescending(m => m.Year).ThenByDescending(m => m.Month).FirstOrDefault();
    }

    /// <summary>"One-off $5.00 · Penalty $20.00 · Absence 1 day $8.00" (only the parts that are not 0).</summary>
    public static string DeductionsDetail(PayrollLineDto line, Currency currency, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(line);
        var parts = new List<string>();
        if (line.Deductions != 0m)
        {
            parts.Add(PayrollText.DeductionOneOff.Format(language, Money.Format(currency, line.Deductions, language)));
        }

        if (line.PenaltyDeductions != 0m)
        {
            parts.Add(PayrollText.DeductionPenalty.Format(language, Money.Format(currency, line.PenaltyDeductions, language)));
        }

        if (line.AbsenceDays > 0 || line.AbsenceDeduction != 0m)
        {
            parts.Add(PayrollText.DeductionAbsence.Format(language, $"{DaysText(line.AbsenceDays, language)} {Money.Format(currency, line.AbsenceDeduction, language)}"));
        }

        if (line.UnpaidLeaveDays > 0 || line.UnpaidLeaveDeduction != 0m)
        {
            parts.Add(PayrollText.DeductionUnpaid.Format(language, $"{DaysText(line.UnpaidLeaveDays, language)} {Money.Format(currency, line.UnpaidLeaveDeduction, language)}"));
        }

        // H2: the recurring deductions of the pay rules, each with its type ("Social insurance 7 % $28.00").
        foreach (var item in (line.Items ?? []).Where(i => i.Kind == PayItemKind.Deduction))
        {
            parts.Add(PayRuleLogic.ItemName(item, language) + " " + Money.Format(currency, item.Amount, language));
        }

        return string.Join(" · ", parts);
    }

    /// <summary>"1 day", "3 days" (0 too: "0 days").</summary>
    public static string DaysText(int days, AppLanguage language) =>
        AdminText.Counted(days, AdminText.DayOne, AdminText.DayTwo, AdminText.DaysFew, AdminText.DaysMany, language);

    /// <summary>"Payroll · Nov 2026".</summary>
    public static string Title(int year, int month, AppLanguage language) =>
        PayrollText.SheetTitle.Format(language, FinanceMonths.Name(year, month, language));

    /// <summary>
    /// The month's sheet for the CSV file: the totals (staff, gross, deductions, net) and one row per staff member with
    /// every part of his pay, his hours and his notices.
    /// </summary>
    public static ReportDocument Document(PayrollDto payroll, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(payroll);
        var currency = payroll.Currency;
        ReportCell Amount(decimal amount) => ReportTables.MoneyCell(amount, currency, language);
        ReportCell Number(long value) => ReportTables.NumberCell(value);
        ReportCell Text(string value) => ReportTables.TextCell(value);
        ReportCell Hours(int minutes) => new(DurationText.Format(minutes, language), DurationText.HoursRaw(minutes));

        var columns = new List<ReportColumn>
        {
            new(FinanceText.ColumnStaff.For(language), ReportColumnKind.Text),
            new(FinanceText.ColumnPosition.For(language), ReportColumnKind.Text),
            new(PayrollText.CsvDaysEmployed.For(language), ReportColumnKind.Number),
            new(PayrollText.CsvMonthlySalary.For(language), ReportColumnKind.Money),
            new(PayslipText.BaseSalary.For(language), ReportColumnKind.Money),
            new(PayrollText.ColumnAllowance.For(language), ReportColumnKind.Money),
            new(PayrollText.CsvOvertimeMinutes.For(language), ReportColumnKind.Number),
            new(PayrollText.ColumnOvertime.For(language), ReportColumnKind.Money),
            new(PayrollText.ColumnBonuses.For(language), ReportColumnKind.Money),
            new(PayrollText.CsvOneOffDeductions.For(language), ReportColumnKind.Money),
            new(PayrollText.CsvPenaltyDeductions.For(language), ReportColumnKind.Money),
            new(PayrollText.CsvAbsenceDays.For(language), ReportColumnKind.Number),
            new(PayrollText.CsvAbsenceDeduction.For(language), ReportColumnKind.Money),
            new(PayrollText.CsvUnpaidDays.For(language), ReportColumnKind.Number),
            new(PayrollText.CsvUnpaidDeduction.For(language), ReportColumnKind.Money),
            new(PayrollH2Text.CsvRuleAllowances.For(language), ReportColumnKind.Money),
            new(PayrollH2Text.CsvRuleDeductions.For(language), ReportColumnKind.Money),
            new(PayrollText.TotalGross.For(language), ReportColumnKind.Money),
            new(PayrollText.CsvTotalDeductions.For(language), ReportColumnKind.Money),
            new(PayrollText.ColumnNet.For(language), ReportColumnKind.Money),
            new(PayrollText.CsvWorkedHours.For(language), ReportColumnKind.Number),
            new(PayrollText.CsvTargetHours.For(language), ReportColumnKind.Number),
            new(PayrollText.ColumnNotices.For(language), ReportColumnKind.Text),
        };
        var rows = payroll.Lines.Select(line => (IReadOnlyList<ReportCell>)new List<ReportCell>
        {
            Text(line.StaffName),
            Text(PositionName(line.PositionNameEn, line.PositionNameAr, language)),
            Number(line.EmployedDays),
            Amount(line.MonthlySalary),
            Amount(line.BaseSalary),
            Amount(line.Allowance),
            Number(line.OvertimeMinutes),
            Amount(line.OvertimePay),
            Amount(line.Bonuses),
            Amount(line.Deductions),
            Amount(line.PenaltyDeductions),
            Number(line.AbsenceDays),
            Amount(line.AbsenceDeduction),
            Number(line.UnpaidLeaveDays),
            Amount(line.UnpaidLeaveDeduction),
            Amount(line.RuleAllowances),
            Amount(line.RuleDeductions),
            Amount(line.Gross),
            Amount(line.TotalDeductions),
            Amount(line.Net),
            Hours(line.WorkedMinutes),
            Hours(line.TargetMinutes),
            Text(string.Join("; ", line.Notices.Distinct().Order().Select(n => NoticeName(n).For(language)))),
        }).ToList();

        var status = (payroll.Status == PayrollStatus.Paid ? FinanceText.MonthPaid : FinanceText.MonthDraft).For(language);
        return new ReportDocument(
            "payroll",
            $"{Title(payroll.Year, payroll.Month, language)} · {status}",
            ReportTables.RangeText(payroll.From, payroll.To, language),
            payroll.From,
            payroll.To,
            [
                new ReportTotal(PayrollText.TotalStaff.For(language), NumberText.Format(payroll.Lines.Count),
                    payroll.Lines.Count.ToString(CultureInfo.InvariantCulture), false),
                Total(PayrollText.TotalGross, payroll.TotalGross, currency, language),
                Total(PayrollText.TotalDeductions, payroll.TotalDeductions, currency, language),
                Total(PayrollText.TotalNet, payroll.TotalNet, currency, language),
            ],
            [new ReportTable(PayrollText.CsvTitle.For(language), columns, rows)]);
    }

    /// <summary>The position in the language, or "No position".</summary>
    public static string PositionName(string? nameEn, string? nameAr, AppLanguage language)
    {
        var name = language == AppLanguage.Arabic ? nameAr ?? nameEn : nameEn ?? nameAr;
        return string.IsNullOrWhiteSpace(name) ? FinanceText.NoPosition.For(language) : name;
    }

    private static ReportTotal Total(LocalText label, decimal amount, Currency currency, AppLanguage language)
    {
        var cell = ReportTables.MoneyCell(amount, currency, language);
        return new ReportTotal(label.For(language), cell.Display, cell.Raw, true);
    }
}
