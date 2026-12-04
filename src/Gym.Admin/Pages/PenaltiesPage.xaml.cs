using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>
/// Finance > Penalties (H1): the ladder per staff member, the suggested next step, the reminders and the history; record
/// any step (a deduction by amount or days shows its value; a dismissal asks first, it ends the employment) or delete one.
/// </summary>
public partial class PenaltiesPage : PageView
{
    /// <summary>The HR pages that show the absences (the first one the app has is linked).</summary>
    private static readonly string[] AbsencePages = ["leave", "attendance"];

    private IReadOnlyList<PenaltyStatusDto> overview = [];
    private IReadOnlyList<PenaltyDto> history = [];
    private IReadOnlyList<EmployeeDto> employees = [];
    private IReadOnlyList<PositionDto> positions = [];
    private int? selectedStaffId;
    private bool rendering;

    public PenaltiesPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        overview = await Context.Api.GetPenaltyOverviewAsync(cancellationToken).ConfigureAwait(true);
        history = await Context.Api.GetPenaltiesAsync(ct: cancellationToken).ConfigureAwait(true);
        employees = await Context.Api.GetEmployeesAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        positions = await Context.Api.GetPositionsAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        Render();
    }

    public override void OnLanguageChanged() => Render();

    /// <summary>Smoke screenshots: the record form for the selected person, a deduction by days with its value shown.</summary>
    internal void RecordDeductionForSmoke() => _ = RecordAsync(PenaltyStep.Deduction, fillDays: "1");

    private PenaltyStatusDto? Selected => overview.FirstOrDefault(s => s.StaffId == selectedStaffId);

    private void Render()
    {
        var language = Context.Language;
        rendering = true;
        var rows = overview.Select(s => new OverviewRow(
                s,
                s.StaffName,
                PayrollSheet.PositionName(s.PositionNameEn, s.PositionNameAr, language),
                s.LastStep is { } last ? PenaltyLadder.Name(last).For(language) : PenaltiesText.NoStep.For(language),
                s.LastStep is { } tone ? PenaltyLadder.Tone(tone) : PillTone.Neutral,
                s.LastStepDate is { } date ? DateText.ShortDate(date, language) : "",
                s.SuggestedStep is { } next ? PenaltyLadder.Name(next).For(language) : PenaltiesText.NoSuggestion.For(language),
                s.SuggestedStep is null ? PillTone.Neutral : PillTone.Info,
                PenaltyLadder.AbsenceCount(s.Notices.Count, language),
                NumberText.Format(s.Notices.Count),
                s.Notices.Count > 0 ? Visibility.Visible : Visibility.Collapsed))
            .ToList();
        OverviewGrid.ItemsSource = rows;
        if (selectedStaffId is null || rows.All(r => r.Status.StaffId != selectedStaffId))
        {
            selectedStaffId = rows.FirstOrDefault()?.Status.StaffId;
        }

        OverviewGrid.SelectedItem = rows.FirstOrDefault(r => r.Status.StaffId == selectedStaffId);
        if (OverviewGrid.SelectedItem is { } item)
        {
            OverviewGrid.ScrollIntoView(item);
        }

        rendering = false;
        ShowDetail();
    }

    private void ShowDetail()
    {
        var language = Context.Language;
        var status = Selected;
        NoneText.Visibility = status is null ? Visibility.Visible : Visibility.Collapsed;
        DetailScroller.Visibility = status is null ? Visibility.Collapsed : Visibility.Visible;
        RecordButton.IsEnabled = status is not null;
        if (status is null)
        {
            return;
        }

        BidiText.SetText(DetailName, status.StaffName);
        DetailPosition.Text = status.IsActive
            ? PayrollSheet.PositionName(status.PositionNameEn, status.PositionNameAr, language)
            : $"{PayrollSheet.PositionName(status.PositionNameEn, status.PositionNameAr, language)} · {AdminText.Inactive.For(language)}";
        LadderList.ItemsSource = PenaltyLadder.Chips(status.LastStep, status.SuggestedStep, language);

        SuggestedPill.Tone = status.SuggestedStep is null ? PillTone.Neutral : PillTone.Info;
        SuggestedPill.Text = status.SuggestedStep is { } next ? PenaltyLadder.Name(next).For(language) : PenaltiesText.NoSuggestion.For(language);
        LastStepText.Text = status.LastStep is { } last && status.LastStepDate is { } date
            ? PenaltiesText.LastStepOn.Format(language, PenaltyLadder.Name(last).For(language), DateText.ShortDate(date, language))
            : PenaltiesText.NoStep.For(language);

        NoticeList.ItemsSource = status.Notices.OrderByDescending(n => n.Date).Select(n => PenaltyLadder.NoticeText(n, language)).ToList();
        NoNoticesText.Visibility = status.Notices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var absencesPage = ShellNavigation.Find(Context, AbsencePages);
        OpenAbsencesButton.Visibility = status.Notices.Count > 0 && absencesPage is not null ? Visibility.Visible : Visibility.Collapsed;
        OpenAbsencesButton.Content = absencesPage is null ? "" : FinanceText.OpenPage.Format(language, absencesPage.Label.For(language));

        var steps = history.Where(p => p.StaffId == status.StaffId).OrderByDescending(p => p.Date).ThenByDescending(p => p.Id).ToList();
        HistoryList.ItemsSource = steps.Select(p => new HistoryRow(
            p,
            PenaltyLadder.Name(p.Step).For(language),
            PenaltyLadder.Tone(p.Step),
            DateText.ShortDate(p.Date, language),
            p.Reason,
            p.Step == PenaltyStep.Deduction ? DeductionText(p, language) : "",
            p.Step == PenaltyStep.Deduction ? Visibility.Visible : Visibility.Collapsed,
            FinanceText.ByAndDate.Format(language, p.CreatedBy, DateText.DateAndTime(p.CreatedAt, language)))).ToList();
        NoHistoryText.Visibility = steps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string DeductionText(PenaltyDto penalty, AppLanguage language)
    {
        var value = PenaltiesText.DeductedValue.Format(language, Money.Format(penalty.Currency, penalty.DeductionValue, language));
        return penalty.DeductionDays is { } days && days > 0m
            ? $"{value} · {PenaltiesText.DeductedDays.Format(language, DurationText.Decimal(days))}"
            : value;
    }

    /// <summary>The staff member's hourly rate (his position's terms this month) and planned shift minutes, for the deduction preview.</summary>
    private (decimal HourlyRate, int ShiftMinutes, bool SalaryNotSet) PayOf(int staffId)
    {
        var employee = employees.FirstOrDefault(e => e.Staff.Id == staffId);
        var terms = positions.FirstOrDefault(p => p.Id == employee?.PositionId)?.Terms;
        var minutes = PenaltyLadder.ShiftMinutes(employee?.ShiftStart, employee?.ShiftEnd);
        return (terms?.HourlyRate ?? 0m, minutes, terms is null || terms.SalaryNotSet);
    }

    private async Task RecordAsync(PenaltyStep? preset = null, string? fillDays = null)
    {
        var language = Context.Language;
        var current = Selected;
        var currency = ExchangeRates.Current.InputCurrency;
        var staffChoices = FinanceUi.StaffChoices(employees, current?.StaffId);
        var staff = Forms.Pick(FinanceText.ColumnStaff, staffChoices, current?.StaffId);
        var suggested = current?.SuggestedStep;
        var stepChoices = PenaltyLadder.Steps
            .Select(s => new Choice(s, s == suggested
                ? PenaltiesText.SuggestedMark.Format(language, PenaltyLadder.Name(s).For(language))
                : PenaltyLadder.Name(s).For(language)))
            .ToList();
        var step = Forms.Pick(PenaltiesText.StepLabel, stepChoices, preset ?? suggested ?? PenaltyStep.Warning);
        var date = Forms.Date(AdminText.Date, FinanceUi.Today);
        var reason = Forms.Text(FinanceText.Reason, maxLength: 300);

        // A deduction: an amount in the input currency or days of pay, with the value it takes off the payroll.
        var (segment, byAmount, byDays) = FinanceUi.Segment("PenaltyDeductBy", PenaltiesText.ByAmount, PenaltiesText.ByDays, firstChecked: fillDays is null);
        var amount = AmountInput.Create();
        var (daysField, daysBox) = Forms.Text(PenaltiesText.DaysLabel, fillDays, leftToRight: true, maxLength: 5);
        var preview = FinanceUi.Caption("", "Brush.Gold");
        var dayPay = FinanceUi.Caption("");
        var deduction = Forms.Stack(FinanceUi.Labelled(PenaltiesText.DeductBy, segment), amount.Field, daysField, dayPay, preview);
        var dismissal = FinanceUi.Caption(PenaltiesText.DismissalNote.For(language), "Brush.Bad");
        if (fillDays is not null)
        {
            reason.Box.Text = PenaltiesText.NoticeAbsence.Format(language, DateText.ShortDate(FinanceUi.Today.AddDays(-2), language));
        }

        void Update()
        {
            var picked = Forms.Selected<PenaltyStep>(step.Box);
            deduction.Visibility = picked == PenaltyStep.Deduction ? Visibility.Visible : Visibility.Collapsed;
            dismissal.Visibility = picked == PenaltyStep.Dismissal ? Visibility.Visible : Visibility.Collapsed;
            var days = byDays.IsChecked == true;
            amount.Field.Visibility = days ? Visibility.Collapsed : Visibility.Visible;
            daysField.Visibility = days ? Visibility.Visible : Visibility.Collapsed;

            var staffId = FinanceUi.SelectedId(staff.Box);
            var (hourly, minutes, salaryNotSet) = staffId is { } id ? PayOf(id) : (0m, PenaltyLadder.DefaultShiftMinutes, true);
            decimal? amountValue = days ? null : Money.Parse(currency, amount.Box.Text);
            decimal? dayValue = days ? PenaltyForm.Days(daysBox.Text).Value : null;
            var value = PenaltyLadder.DeductionValue(amountValue, dayValue, hourly, minutes, currency);
            var day = FinanceUi.SelectedDay(date.Box) ?? FinanceUi.Today;
            preview.Text = (amountValue ?? dayValue) is > 0m
                ? PenaltiesText.DeductionPreview.Format(language, Money.Format(currency, value, language), PenaltyLadder.PayrollMonth(day, language))
                : "";
            dayPay.Text = !days ? ""
                : salaryNotSet ? PenaltiesText.SalaryNotSet.For(language)
                : PenaltiesText.DayPay.Format(language, Money.Format(currency, PenaltyLadder.DayPay(hourly, minutes, currency), language));
        }

        step.Box.SelectionChanged += (_, _) => Update();
        staff.Box.SelectionChanged += (_, _) => Update();
        date.Box.SelectedDateChanged += (_, _) => Update();
        byAmount.Checked += (_, _) => Update();
        byDays.Checked += (_, _) => Update();
        amount.Box.TextChanged += (_, _) => Update();
        daysBox.TextChanged += (_, _) => Update();
        Update();

        var content = Forms.Stack(staff.Field, Forms.Columns(step.Field, date.Field), deduction, dismissal, reason.Field);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = PenaltiesText.RecordTitle,
            Message = PenaltiesText.RecordMessage,
            Content = content,
            PrimaryText = CommonText.Save,
            Width = 560,
            OnPrimary = async () =>
            {
                var picked = Forms.Selected<PenaltyStep>(step.Box);
                var day = FinanceUi.SelectedDay(date.Box);
                date.Field.Error = day is null ? AdminText.Required.For(language) : null;
                var result = PenaltyForm.Validate(
                    FinanceUi.SelectedId(staff.Box), picked, day ?? FinanceUi.Today, reason.Box.Text, byDays.IsChecked == true,
                    byDays.IsChecked == true ? daysBox.Text : amount.Box.Text, currency);
                staff.Field.Error = result.StaffError?.For(language);
                reason.Field.Error = result.ReasonError?.For(language);
                daysField.Error = byDays.IsChecked == true ? result.ValueError?.For(language) : null;
                amount.Field.Error = byDays.IsChecked == true ? null : result.ValueError?.For(language);
                if (day is null || result.Request is not { } request)
                {
                    return false;
                }

                if (picked == PenaltyStep.Dismissal)
                {
                    var name = staffChoices.FirstOrDefault(c => Equals(c.Value, request.StaffId))?.Text ?? "";
                    var confirmed = await Context.Ui.ConfirmAsync(
                        FinanceUi.Both(l => PenaltiesText.DismissTitle.Format(l, name)),
                        FinanceUi.Both(l => PenaltiesText.DismissMessage.Format(l, DateText.ShortDate(request.Date, l))),
                        PenaltiesText.Dismiss,
                        danger: true).ConfigureAwait(true);
                    if (!confirmed)
                    {
                        return false;
                    }
                }

                try
                {
                    _ = await Context.Api.CreatePenaltyAsync(request).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    Context.Ui.Toast(FinanceForms.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                selectedStaffId = request.StaffId;
                Context.Ui.Toast(PenaltiesText.Recorded);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async Task DeleteAsync(HistoryRow row)
    {
        var language = Context.Language;
        var p = row.Penalty;
        var message = p.Step == PenaltyStep.Dismissal ? PenaltiesText.DeleteDismissalMessage : PenaltiesText.DeleteMessage;
        var confirmed = await Context.Ui.ConfirmAsync(
            PenaltiesText.DeleteTitle,
            FinanceUi.Both(l => message.Format(l, PenaltyLadder.Name(p.Step).For(l), DateText.ShortDate(p.Date, l))),
            CommonText.Delete,
            danger: true).ConfigureAwait(true);
        if (!confirmed)
        {
            return;
        }

        try
        {
            await Context.Api.DeletePenaltyAsync(p.Id).ConfigureAwait(true);
            Context.Ui.Toast(FinanceText.Deleted);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(FinanceForms.Describe(ex, language), ToastKind.Error);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async Task ReloadAsync()
    {
        try
        {
            await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (rendering || OverviewGrid.SelectedItem is not OverviewRow row)
        {
            return;
        }

        selectedStaffId = row.Status.StaffId;
        ShowDetail();
    }

    private async void OnRecordClick(object sender, RoutedEventArgs e) => await RecordAsync().ConfigureAwait(true);

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: HistoryRow row })
        {
            await DeleteAsync(row).ConfigureAwait(true);
        }
    }

    private void OnOpenAbsencesClick(object sender, RoutedEventArgs e)
    {
        if (ShellNavigation.Find(Context, AbsencePages) is { } page)
        {
            ShellNavigation.Go(this, Context, page);
        }
    }

    /// <summary>A staff member on the ladder.</summary>
    public sealed record OverviewRow(
        PenaltyStatusDto Status,
        string Name,
        string Position,
        string LastText,
        PillTone LastTone,
        string LastDate,
        string SuggestedText,
        PillTone SuggestedTone,
        string NoticesText,
        string NoticesCount,
        Visibility NoticesVisibility);

    /// <summary>A recorded step.</summary>
    public sealed record HistoryRow(
        PenaltyDto Penalty,
        string StepText,
        PillTone Tone,
        string Date,
        string Reason,
        string Value,
        Visibility ValueVisibility,
        string By);
}
