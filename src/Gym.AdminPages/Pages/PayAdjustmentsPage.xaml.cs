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

/// <summary>Finance > Bonuses &amp; deductions: one-off amounts in a month's payroll (H1); a paid month is read-only.</summary>
public partial class PayAdjustmentsPage : PageView
{
    private IReadOnlyList<DateOnly> months = [];
    private IReadOnlyList<PayrollSummaryDto> payrolls = [];
    private IReadOnlyList<PayAdjustmentDto> adjustments = [];
    private IReadOnlyList<EmployeeDto> employees = [];
    private DateOnly month;
    private bool updating;

    public PayAdjustmentsPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    private bool IsPaid => IsPaidMonth(month);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        payrolls = await Context.Api.GetPayrollsAsync(cancellationToken).ConfigureAwait(true);
        employees = await Context.Api.GetEmployeesAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        months = FinanceMonths.Recent(FinanceUi.Today, 12);
        if (month == default || !months.Contains(month))
        {
            month = months[0];
        }

        FillMonths();
        await LoadMonthAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        FillMonths();
        Render();
    }

    /// <summary>Smoke screenshots: the add form for the month on screen, filled in.</summary>
    internal void AddForSmoke() => _ = AddAsync(fill: true);

    /// <summary>Smoke screenshots: a paid month (read-only).</summary>
    internal async Task ShowPaidMonthForSmokeAsync()
    {
        if (payrolls.FirstOrDefault(p => p.Status == PayrollStatus.Paid) is { } paid)
        {
            month = FinanceMonths.FirstDay(paid.Year, paid.Month);
            FillMonths();
            await LoadMonthAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    private bool IsPaidMonth(DateOnly day) => payrolls.Any(p => p.Year == day.Year && p.Month == day.Month && p.Status == PayrollStatus.Paid);

    private void FillMonths()
    {
        var language = Context.Language;
        updating = true;
        var choices = months
            .Select(m => new Choice(
                m,
                IsPaidMonth(m)
                    ? FinanceText.MonthWithStatus.Format(language, FinanceMonths.Name(m, language), FinanceText.MonthPaid.For(language))
                    : FinanceMonths.Name(m, language)))
            .ToList();
        MonthBox.ItemsSource = choices;
        MonthBox.SelectedItem = choices.FirstOrDefault(c => Equals(c.Value, month));
        updating = false;
    }

    private async Task LoadMonthAsync(CancellationToken cancellationToken)
    {
        adjustments = await Context.Api.GetPayAdjustmentsAsync(month.Year, month.Month, ct: cancellationToken).ConfigureAwait(true);
        Render();
    }

    private async Task ReloadAsync()
    {
        try
        {
            await LoadMonthAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void Render()
    {
        var language = Context.Language;
        var paid = IsPaid;
        var name = FinanceMonths.Name(month, language);
        AddButton.IsEnabled = !paid;
        ListHintText.Text = paid ? FinanceText.PaidMonthLocked.Format(language, name) : PayAdjustmentsText.ListHint.For(language);
        ListHintText.SetResourceReference(TextBlock.ForegroundProperty, paid ? "Brush.Warning" : "Brush.TextSecondary");
        MonthTitle.Text = paid ? FinanceText.MonthWithStatus.Format(language, name, FinanceText.MonthPaid.For(language)) : name;

        var rows = adjustments
            .OrderBy(a => a.StaffName, StringComparer.CurrentCulture).ThenBy(a => a.Id)
            .Select(a => new AdjustmentRow(
                a,
                a.StaffName,
                FinanceText.ByAndDate.Format(language, a.CreatedBy, DateText.ShortDate(DateOnly.FromDateTime(a.CreatedAt.ToLocalTime()), language)),
                (a.Kind == PayAdjustmentKind.Bonus ? PayAdjustmentsText.KindBonus : PayAdjustmentsText.KindDeduction).For(language),
                a.Kind == PayAdjustmentKind.Bonus ? PillTone.Good : PillTone.Bad,
                Money.Format(a.Currency, a.Amount, language),
                a.Reason,
                paid ? Visibility.Collapsed : Visibility.Visible))
            .ToList();
        AdjustmentsGrid.ItemsSource = rows;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var preferred = ExchangeRates.Current.InputCurrency;
        BonusTotal.Text = MoneyByCurrency.Sum(adjustments.Where(a => a.Kind == PayAdjustmentKind.Bonus), a => a.Amount, a => a.Currency).Format(language, preferred);
        DeductionTotal.Text = MoneyByCurrency.Sum(adjustments.Where(a => a.Kind == PayAdjustmentKind.Deduction), a => a.Amount, a => a.Currency).Format(language, preferred);
        CountText.Text = PayAdjustmentsText.EntryCount.Format(language, NumberText.Format(adjustments.Count));
    }

    private async Task AddAsync(bool fill = false)
    {
        var language = Context.Language;
        var target = month;
        var staffChoices = FinanceUi.StaffChoices(employees);
        var staff = Forms.Pick(FinanceText.ColumnStaff, staffChoices, staffChoices.FirstOrDefault()?.Value);
        var kind = Forms.Pick(
            PayAdjustmentsText.KindLabel,
            [new Choice(PayAdjustmentKind.Bonus, PayAdjustmentsText.KindBonus.For(language)), new Choice(PayAdjustmentKind.Deduction, PayAdjustmentsText.KindDeduction.For(language))],
            PayAdjustmentKind.Bonus);
        var amount = AmountInput.Create();
        var reason = Forms.Text(FinanceText.Reason, maxLength: 200);
        if (fill)
        {
            amount.Box.Text = amount.Currency == Currency.Syp ? "250000" : "20";
            reason.Box.Text = PayAdjustmentsText.KindBonus.For(language) + " · " + FinanceMonths.Name(target, language);
        }

        var content = Forms.Stack(staff.Field, Forms.Columns(kind.Field, amount.Field), reason.Field);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = PayAdjustmentsText.AddTitle,
            Message = FinanceUi.Both(l => PayAdjustmentsText.AddMessage.Format(l, FinanceMonths.Name(target, l))),
            Content = content,
            PrimaryText = CommonText.Save,
            OnPrimary = async () =>
            {
                var result = FinanceForms.Adjustment(
                    FinanceUi.SelectedId(staff.Box), target, Forms.Selected<PayAdjustmentKind>(kind.Box), amount.Box.Text, reason.Box.Text, amount.Currency);
                staff.Field.Error = result.StaffError?.For(language);
                amount.Field.Error = result.AmountError?.For(language);
                reason.Field.Error = result.ReasonError?.For(language);
                if (result.Request is not { } request)
                {
                    return false;
                }

                try
                {
                    _ = await Context.Api.CreatePayAdjustmentAsync(request).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    Context.Ui.Toast(FinanceForms.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                Context.Ui.Toast(AdminText.Saved);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async Task DeleteAsync(AdjustmentRow row)
    {
        var language = Context.Language;
        var a = row.Adjustment;
        var confirmed = await Context.Ui.ConfirmAsync(
            PayAdjustmentsText.DeleteTitle,
            FinanceUi.Both(l => PayAdjustmentsText.DeleteMessage.Format(
                l,
                (a.Kind == PayAdjustmentKind.Bonus ? PayAdjustmentsText.KindBonus : PayAdjustmentsText.KindDeduction).For(l),
                Money.Format(a.Currency, a.Amount, l),
                a.StaffName)),
            CommonText.Delete,
            danger: true).ConfigureAwait(true);
        if (!confirmed)
        {
            return;
        }

        try
        {
            await Context.Api.DeletePayAdjustmentAsync(a.Id).ConfigureAwait(true);
            Context.Ui.Toast(FinanceText.Deleted);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(FinanceForms.Describe(ex, language), ToastKind.Error);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnMonthChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updating || MonthBox.SelectedItem is not Choice { Value: DateOnly picked } || picked == month)
        {
            return;
        }

        month = picked;
        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnAddClick(object sender, RoutedEventArgs e) => await AddAsync().ConfigureAwait(true);

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: AdjustmentRow row })
        {
            await DeleteAsync(row).ConfigureAwait(true);
        }
    }

    /// <summary>A row of the month's list.</summary>
    public sealed record AdjustmentRow(
        PayAdjustmentDto Adjustment,
        string Name,
        string AddedBy,
        string KindText,
        PillTone Tone,
        string Amount,
        string Reason,
        Visibility DeleteVisibility);
}
