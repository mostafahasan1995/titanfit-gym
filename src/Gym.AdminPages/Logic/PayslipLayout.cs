using System.Globalization;
using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

public enum PayslipRowKind
{
    Earning,
    Deduction,
    Subtotal,
    Net,
}

/// <summary>A line of the payslip: what it is, how it was made (e.g. "26 of 30 days · $400.00 a month") and the amount.</summary>
public sealed record PayslipRow(string Label, string Detail, string Amount, PayslipRowKind Kind);

/// <summary>A day or item behind the amounts (a bonus and its reason, a penalty deduction, an unjustified absence...).</summary>
public sealed record PayslipDetail(string Date, string Text, string Amount);

/// <summary>One employee's payslip, ready for the screen and the printer, in one language.</summary>
public sealed record PayslipDocument(
    AppLanguage Language,
    string Title,
    string Month,
    string Period,
    string StaffName,
    string Position,
    string Status,
    IReadOnlyList<PayslipRow> Earnings,
    IReadOnlyList<PayslipRow> Deductions,
    PayslipRow Gross,
    PayslipRow TotalDeductions,
    PayslipRow Net,
    string? NetSyp,
    IReadOnlyList<PayslipDetail> Details,
    IReadOnlyList<string> Notes);

/// <summary>
/// Builds the payslip from the server's <see cref="PayslipDto"/>: earnings (base salary prorated, allowance, overtime,
/// bonuses), deductions (one-off, penalty, unjustified absence, unpaid leave), the net, the items behind them and the
/// notes (hours against the target, the notices). Amounts in the payroll's currency; each item in its own.
/// </summary>
public static class PayslipLayout
{
    public static PayslipDocument Build(PayslipDto slip, AppLanguage language, decimal? sypPerUsd = null, int roundingStep = CurrencyRules.DefaultSypRoundingStep)
    {
        ArgumentNullException.ThrowIfNull(slip);
        var line = slip.Line;
        var currency = slip.Currency;
        string Amount(decimal value) => Money.Format(currency, value, language);

        var earnings = new List<PayslipRow>
        {
            new(
                PayslipText.BaseSalary.For(language),
                line.EmployedDays < line.DaysInMonth
                    ? PayslipText.BaseProrated.Format(language, line.EmployedDays, line.DaysInMonth, Amount(line.MonthlySalary))
                    : PayslipText.BaseDetail.Format(language, Amount(line.MonthlySalary)),
                Amount(line.BaseSalary),
                PayslipRowKind.Earning),
        };
        if (line.Allowance != 0m)
        {
            earnings.Add(new(PayslipText.Allowance.For(language), "", Amount(line.Allowance), PayslipRowKind.Earning));
        }

        if (line.OvertimeMinutes > 0 || line.OvertimePay != 0m)
        {
            earnings.Add(new(
                PayslipText.Overtime.For(language),
                PayslipText.OvertimeDetail.Format(language, DurationText.Format(line.OvertimeMinutes, language), DurationText.Decimal(line.OvertimeMultiplier)),
                Amount(line.OvertimePay),
                PayslipRowKind.Earning));
        }

        if (line.Bonuses != 0m)
        {
            earnings.Add(new(PayslipText.Bonuses.For(language), "", Amount(line.Bonuses), PayslipRowKind.Earning));
        }

        // H2: each recurring pay rule is its own line (allowances here, deductions below), with its percent of the base.
        foreach (var item in (line.Items ?? []).Where(i => i.Kind == PayItemKind.Allowance))
        {
            earnings.Add(new(HrFormat.Name(item.NameEn, item.NameAr, language), RuleDetail(item, language), Amount(item.Amount), PayslipRowKind.Earning));
        }

        var deductions = new List<PayslipRow>();
        if (line.Deductions != 0m)
        {
            deductions.Add(new(PayslipText.OneOffDeductions.For(language), "", Amount(line.Deductions), PayslipRowKind.Deduction));
        }

        if (line.PenaltyDeductions != 0m)
        {
            deductions.Add(new(PayslipText.PenaltyDeductions.For(language), "", Amount(line.PenaltyDeductions), PayslipRowKind.Deduction));
        }

        if (line.AbsenceDays > 0 || line.AbsenceDeduction != 0m)
        {
            deductions.Add(new(
                PayslipText.AbsenceDeduction.For(language), PayrollSheet.DaysText(line.AbsenceDays, language), Amount(line.AbsenceDeduction), PayslipRowKind.Deduction));
        }

        if (line.UnpaidLeaveDays > 0 || line.UnpaidLeaveDeduction != 0m)
        {
            deductions.Add(new(
                PayslipText.UnpaidLeave.For(language), PayrollSheet.DaysText(line.UnpaidLeaveDays, language), Amount(line.UnpaidLeaveDeduction), PayslipRowKind.Deduction));
        }

        foreach (var item in (line.Items ?? []).Where(i => i.Kind == PayItemKind.Deduction))
        {
            deductions.Add(new(HrFormat.Name(item.NameEn, item.NameAr, language), RuleDetail(item, language), Amount(item.Amount), PayslipRowKind.Deduction));
        }

        string? netSyp = null;
        if (currency == Currency.Usd && sypPerUsd is { } rate && rate > 0m)
        {
            netSyp = PayslipText.NetSyp.Format(
                language,
                Money.FormatSyp(CurrencyRules.ToSyp(line.Net, rate, roundingStep), language),
                Money.FormatSyp(rate, language));
        }

        var month = FinanceMonths.Name(slip.Year, slip.Month, language);
        var status = slip.Status == PayrollStatus.Paid
            ? PayslipText.PaidNote.Format(language, DateText.ShortDate(slip.PaidOn ?? DateOnly.FromDateTime((slip.PaidAt ?? DateTime.UtcNow).ToLocalTime()), language))
            : PayslipText.DraftNote.For(language);

        var notes = new List<string>
        {
            PayslipText.Worked.Format(language, DurationText.Format(line.WorkedMinutes, language), DurationText.Format(line.TargetMinutes, language)),
        };
        notes.AddRange(line.Notices.Distinct().Order().Select(n => PayrollSheet.NoticeName(n).For(language)));

        return new PayslipDocument(
            language,
            PayslipText.Title.For(language),
            month,
            ReportTables.RangeText(slip.From, slip.To, language),
            line.StaffName,
            PayrollSheet.PositionName(line.PositionNameEn, line.PositionNameAr, language),
            status,
            earnings,
            deductions,
            new PayslipRow(PayslipText.Gross.For(language), "", Amount(line.Gross), PayslipRowKind.Subtotal),
            new PayslipRow(PayslipText.TotalDeductions.For(language), "", Amount(line.TotalDeductions), PayslipRowKind.Subtotal),
            new PayslipRow(PayslipText.Net.For(language), "", Amount(line.Net), PayslipRowKind.Net),
            netSyp,
            Details(slip, language),
            notes);
    }

    /// <summary>The items behind the amounts, by date: bonuses and deductions, penalty deductions, unjustified absences, unpaid leave, paid overtime.</summary>
    public static IReadOnlyList<PayslipDetail> Details(PayslipDto slip, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(slip);
        var items = new List<(DateOnly Date, PayslipDetail Detail)>();
        foreach (var a in slip.Adjustments.OrderBy(a => a.CreatedAt))
        {
            var day = DateOnly.FromDateTime(a.CreatedAt.ToLocalTime());
            var text = (a.Kind == PayAdjustmentKind.Bonus ? PayslipText.DetailBonus : PayslipText.DetailDeduction).Format(language, a.Reason);
            var amount = a.Kind == PayAdjustmentKind.Deduction ? -a.Amount : a.Amount;
            items.Add((day, new PayslipDetail(DateText.ShortDate(day, language), text, Money.Format(a.Currency, amount, language))));
        }

        foreach (var p in slip.Penalties.Where(p => p.Step == PenaltyStep.Deduction))
        {
            items.Add((p.Date, new PayslipDetail(
                DateText.ShortDate(p.Date, language),
                PayslipText.DetailPenalty.Format(language, PenaltyLadder.Name(p.Step).For(language), p.Reason),
                Money.Format(p.Currency, -p.DeductionValue, language))));
        }

        foreach (var absence in slip.Absences.Where(a => !a.IsJustified))
        {
            items.Add((absence.Date, new PayslipDetail(
                DateText.ShortDate(absence.Date, language),
                PayslipText.AbsenceDeduction.For(language),
                Money.Format(absence.Currency, -absence.Deduction, language))));
        }

        foreach (var leave in slip.Leaves.Where(l => l.Type == LeaveType.Unpaid))
        {
            items.Add((leave.From, new PayslipDetail(
                ReportTables.RangeText(leave.From, leave.To, language),
                PayslipText.DetailUnpaidLeave.Format(language, PayrollSheet.DaysText(leave.Days, language)),
                "")));
        }

        foreach (var day in slip.Overtime.Where(o => o.PaidMinutes > 0))
        {
            items.Add((day.Date, new PayslipDetail(
                DateText.ShortDate(day.Date, language),
                PayslipText.DetailOvertime.Format(language, DurationText.Format(day.PaidMinutes, language)),
                "")));
        }

        return items.OrderBy(i => i.Date).Select(i => i.Detail).ToList();
    }

    /// <summary>"7 % of the base salary · recurring" or "recurring" (a pay rule's line on the payslip).</summary>
    public static string RuleDetail(PayrollItemDto item, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Percent is { } percent
            ? PayrollH2Text.RuleDetailPercent.Format(language, PayRuleLogic.PercentText(percent))
            : PayrollH2Text.RuleDetail.For(language);
    }

    /// <summary>A file-friendly name for the print job: "Payslip 2026-11 Rana".</summary>
    public static string JobName(PayslipDto slip)
    {
        ArgumentNullException.ThrowIfNull(slip);
        return string.Create(CultureInfo.InvariantCulture, $"TITANFIT payslip {slip.Year:0000}-{slip.Month:00} {slip.Line.StaffName}");
    }
}
