using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Admin.Logic;

/// <summary>Where a step stands on a staff member's ladder (the chips on the Penalties page).</summary>
public enum LadderState
{
    /// <summary>Not reached.</summary>
    Ahead,

    /// <summary>Reached before the last step.</summary>
    Done,

    /// <summary>The last step recorded.</summary>
    Current,

    /// <summary>The suggested next step.</summary>
    Suggested,
}

/// <summary>One chip of the ladder.</summary>
public sealed record LadderStep(PenaltyStep Step, string Text, LadderState State);

/// <summary>
/// The penalties ladder (warning → second warning → deduction → final warning → dismissal) for the screen: names, tones,
/// the suggestion (the step after the last one; none after a dismissal) and the value of a deduction. The system only
/// suggests; the manager records every step.
/// </summary>
public static class PenaltyLadder
{
    /// <summary>A day's planned minutes when the staff member has no shift (8 hours, like the server).</summary>
    public const int DefaultShiftMinutes = 480;

    public static IReadOnlyList<PenaltyStep> Steps { get; } =
        [PenaltyStep.Warning, PenaltyStep.SecondWarning, PenaltyStep.Deduction, PenaltyStep.FinalWarning, PenaltyStep.Dismissal];

    public static LocalText Name(PenaltyStep step) => step switch
    {
        PenaltyStep.Warning => PenaltiesText.StepWarning,
        PenaltyStep.SecondWarning => PenaltiesText.StepSecondWarning,
        PenaltyStep.Deduction => PenaltiesText.StepDeduction,
        PenaltyStep.FinalWarning => PenaltiesText.StepFinalWarning,
        _ => PenaltiesText.StepDismissal,
    };

    /// <summary>Warnings amber, the deduction gold (money), the final warning and the dismissal red.</summary>
    public static PillTone Tone(PenaltyStep step) => step switch
    {
        PenaltyStep.Warning or PenaltyStep.SecondWarning => PillTone.Warning,
        PenaltyStep.Deduction => PillTone.Gold,
        _ => PillTone.Bad,
    };

    /// <summary>The suggestion: a warning when there is no step yet, the next one after it, none after a dismissal.</summary>
    public static PenaltyStep? Next(PenaltyStep? last) => last switch
    {
        null => PenaltyStep.Warning,
        PenaltyStep.Dismissal => null,
        { } step => step + 1,
    };

    /// <summary>The five chips for a staff member whose last step is <paramref name="last"/>.</summary>
    public static IReadOnlyList<LadderStep> Chips(PenaltyStep? last, PenaltyStep? suggested, AppLanguage language) =>
        Steps.Select(step => new LadderStep(
            step,
            Name(step).For(language),
            step == last ? LadderState.Current
            : step == suggested ? LadderState.Suggested
            : last is { } reached && step < reached ? LadderState.Done
            : LadderState.Ahead)).ToList();

    /// <summary>The planned minutes of the staff member's shift (8 hours without one).</summary>
    public static int ShiftMinutes(TimeOnly? start, TimeOnly? end) =>
        start is { } s && end is { } e && e > s ? (int)(e - s).TotalMinutes : DefaultShiftMinutes;

    /// <summary>One day's pay: the hourly rate × the shift's hours, rounded in the currency.</summary>
    public static decimal DayPay(decimal hourlyRate, int shiftMinutes, Currency currency) =>
        CurrencyRules.Round(hourlyRate * shiftMinutes / 60m, currency);

    /// <summary>What a deduction takes off the payroll: the amount, or days × the day's pay (like the server).</summary>
    public static decimal DeductionValue(decimal? amount, decimal? days, decimal hourlyRate, int shiftMinutes, Currency currency) =>
        amount is { } value && value > 0m
            ? CurrencyRules.Round(value, currency)
            : CurrencyRules.Round((days ?? 0m) * hourlyRate * shiftMinutes / 60m, currency);

    /// <summary>"2 unjustified absences" / "غيابان غير مبررين".</summary>
    public static string AbsenceCount(int count, AppLanguage language) =>
        AdminText.Counted(count, PenaltiesText.AbsenceOne, PenaltiesText.AbsenceTwo, PenaltiesText.AbsencesFew, PenaltiesText.AbsencesMany, language);

    /// <summary>"Unjustified absence · 28 Nov 2026".</summary>
    public static string NoticeText(PenaltyNoticeDto notice, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(notice);
        var text = PenaltiesText.NoticeAbsence.Format(language, DateText.ShortDate(notice.Date, language));
        return string.IsNullOrWhiteSpace(notice.Detail) ? text : $"{text} · {notice.Detail}";
    }

    /// <summary>The month whose payroll a step's deduction is in.</summary>
    public static string PayrollMonth(DateOnly date, AppLanguage language) => FinanceMonths.Name(date.Year, date.Month, language);
}

/// <summary>The "Record a step" form.</summary>
public static class PenaltyForm
{
    public const decimal MaxDays = 31m;

    public sealed record Result(CreatePenaltyRequest? Request, LocalText? StaffError, LocalText? ReasonError, LocalText? ValueError)
    {
        public bool IsValid => Request is not null;
    }

    /// <summary>
    /// A staff member, a reason, and for a deduction an amount above 0 in the input currency or the days (above 0, up to
    /// <see cref="MaxDays"/>, halves allowed).
    /// </summary>
    public static Result Validate(int? staffId, PenaltyStep step, DateOnly date, string? reason, bool byDays, string? value, Currency currency)
    {
        LocalText? staffError = staffId is null ? AdminText.Required : null;
        var (text, reasonError) = FormChecks.Required(reason);
        LocalText? valueError = null;
        decimal? amount = null;
        decimal? days = null;
        if (step == PenaltyStep.Deduction)
        {
            if (byDays)
            {
                (days, valueError) = Days(value);
            }
            else
            {
                (amount, valueError) = FinanceForms.PositiveAmount(value, currency);
            }
        }

        if (staffId is not { } id || text is null || staffError is not null || reasonError is not null || valueError is not null)
        {
            return new Result(null, staffError, reasonError, valueError);
        }

        return new Result(new CreatePenaltyRequest(id, step, date, text, amount, days), null, null, null);
    }

    /// <summary>Days of pay: above 0, at most <see cref="MaxDays"/>, up to 2 decimals ("1", "0.5", "١٫٥").</summary>
    public static (decimal? Value, LocalText? Error) Days(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, AdminText.Required);
        }

        return Money.Parse(text) is { } days && days > 0m && days <= MaxDays ? (days, null) : (null, PenaltiesText.DaysInvalid);
    }
}
