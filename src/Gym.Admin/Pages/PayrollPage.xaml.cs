using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
/// Finance > Payroll (H1): the months, a month's sheet with its notices, the payslip (view, print A5 / A4, EN / AR),
/// Export CSV and "Mark as paid" (recorded as one Salaries expense; 409 payroll_paid when another PC paid it first).
/// </summary>
public partial class PayrollPage : PageView
{
    private IReadOnlyList<PayrollSummaryDto> months = [];
    private PayrollDto? payroll;
    private (int Year, int Month)? selected;
    private int version;

    public PayrollPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        months = await Context.Api.GetPayrollsAsync(cancellationToken).ConfigureAwait(true);
        if (selected is not { } current || !months.Any(m => m.Year == current.Year && m.Month == current.Month))
        {
            selected = PayrollSheet.DefaultMonth(months, FinanceUi.Today) is { } month ? (month.Year, month.Month) : null;
        }

        RenderMonths();
        await LoadSheetAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        RenderMonths();
        RenderSheet();
    }

    /// <summary>Smoke screenshots: the notices to check before paying.</summary>
    internal void NoticesForSmoke() => _ = NoticesAsync();

    /// <summary>Smoke screenshots: the confirmation of "Mark as paid".</summary>
    internal void PayForSmoke() => _ = PayAsync();

    /// <summary>Smoke screenshots: a paid month (read-only).</summary>
    internal async Task ShowPaidForSmokeAsync()
    {
        if (months.FirstOrDefault(m => m.Status == PayrollStatus.Paid) is { } paid)
        {
            selected = (paid.Year, paid.Month);
            RenderMonths();
            await LoadSheetAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    /// <summary>Smoke screenshots: back to the month the page opens on (the draft to pay).</summary>
    internal Task ShowDefaultForSmokeAsync()
    {
        selected = null;
        return OnShownAsync(CancellationToken.None);
    }

    /// <summary>Smoke screenshots: the payslip of the line with the most parts (bonuses, deductions, overtime).</summary>
    internal void PayslipForSmoke()
    {
        if (payroll?.Lines.OrderByDescending(Parts).FirstOrDefault() is { } line)
        {
            SheetGrid.SelectedItem = (SheetGrid.ItemsSource as IEnumerable<SheetRow>)?.FirstOrDefault(r => r.Line.StaffId == line.StaffId);
            _ = PayslipAsync(line);
        }

        static int Parts(PayrollLineDto l) =>
            new[] { l.Allowance, l.OvertimePay, l.Bonuses, l.Deductions, l.PenaltyDeductions, l.AbsenceDeduction, l.UnpaidLeaveDeduction }.Count(v => v != 0m)
            + (l.Items?.Count ?? 0);
    }

    private async Task LoadSheetAsync(CancellationToken cancellationToken)
    {
        var mine = ++version;
        PayrollDto? result = null;
        if (selected is { } month)
        {
            result = await Context.Api.GetPayrollAsync(month.Year, month.Month, cancellationToken).ConfigureAwait(true);
        }

        if (mine != version)
        {
            return; // a newer request is on its way
        }

        payroll = result;
        RenderSheet();
    }

    private async Task ReloadAsync(bool withMonths)
    {
        try
        {
            if (withMonths)
            {
                await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
            }
            else
            {
                await LoadSheetAsync(CancellationToken.None).ConfigureAwait(true);
            }
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void RenderMonths()
    {
        var language = Context.Language;
        MonthList.ItemsSource = months.Select(m => new MonthRow(
                m,
                FinanceMonths.Name(m.Year, m.Month, language),
                (m.Status == PayrollStatus.Paid ? FinanceText.MonthPaid : FinanceText.MonthDraft).For(language),
                m.Status == PayrollStatus.Paid ? PillTone.Good : PillTone.Warning,
                PayrollText.MonthNet.Format(language, Money.Format(m.Currency, m.TotalNet, language)),
                selected is { } s && s.Year == m.Year && s.Month == m.Month))
            .ToList();
    }

    private void RenderSheet()
    {
        var language = Context.Language;
        if (payroll is not { } p)
        {
            SheetTitle.Text = FinanceText.Payroll.For(language);
            SheetStatus.Visibility = Visibility.Collapsed;
            SheetHint.Text = "";
            SheetGrid.ItemsSource = null;
            EmptyText.Visibility = Visibility.Visible;
            NoticesButton.Visibility = Visibility.Collapsed;
            PayButton.Visibility = Visibility.Collapsed;
            PayslipButton.IsEnabled = false;
            ExportButton.IsEnabled = false;
            return;
        }

        var paid = p.Status == PayrollStatus.Paid;
        var currency = p.Currency;
        SheetTitle.Text = PayrollSheet.Title(p.Year, p.Month, language);
        SheetStatus.Visibility = Visibility.Visible;
        SheetStatus.Tone = paid ? PillTone.Good : PillTone.Warning;
        SheetStatus.Text = (paid ? FinanceText.MonthPaid : FinanceText.MonthDraft).For(language);
        SheetHint.Text = paid
            ? PayrollText.PaidHint.Format(
                language,
                DateText.ShortDate(p.PaidOn ?? DateOnly.FromDateTime((p.PaidAt ?? DateTime.UtcNow).ToLocalTime()), language),
                p.PaidBy ?? "")
            : PayrollText.DraftHint.For(language);
        StaffTotal.Text = NumberText.Format(p.Lines.Count);
        GrossTotal.Text = Money.Format(currency, p.TotalGross, language);
        DeductionsTotal.Text = Money.Format(currency, p.TotalDeductions, language);
        NetTotal.Text = Money.Format(currency, p.TotalNet, language);
        CurrencyText.Text = (currency == Currency.Syp ? PayrollText.AmountsInSyp : PayrollText.AmountsInUsd).For(language);

        var notices = PayrollSheet.Notices(p);
        NoticesButton.Visibility = notices.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NoticesButton.Content = PayrollText.Notices.Format(language, NumberText.Format(notices.Count));
        PayButton.Visibility = paid ? Visibility.Collapsed : Visibility.Visible;
        PayButton.IsEnabled = p.Lines.Count > 0;
        PayslipButton.IsEnabled = p.Lines.Count > 0;
        ExportButton.IsEnabled = true;

        var keep = (SheetGrid.SelectedItem as SheetRow)?.Line.StaffId;
        var rows = p.Lines.Select(line => Row(line, currency, language)).ToList();
        SheetGrid.ItemsSource = rows;
        SheetGrid.SelectedItem = rows.FirstOrDefault(r => r.Line.StaffId == keep) ?? rows.FirstOrDefault();
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static SheetRow Row(PayrollLineDto line, Currency currency, AppLanguage language)
    {
        string Number(decimal value, bool dashWhenZero = true) =>
            dashWhenZero && value == 0m ? "–" : Money.FormatAmount(currency, value);
        var position = PayrollSheet.PositionName(line.PositionNameEn, line.PositionNameAr, language);
        if (line.EmployedDays < line.DaysInMonth)
        {
            position = $"{position} · {BidiText.Ltr($"{line.EmployedDays}/{line.DaysInMonth}")}";
        }

        var noticeNames = line.Notices.Distinct().Order().Select(n => PayrollSheet.NoticeName(n).For(language)).ToList();
        var deductionsDetail = PayrollSheet.DeductionsDetail(line, currency, language);
        return new SheetRow(
            line,
            line.StaffName,
            position,
            Number(line.BaseSalary, dashWhenZero: false),
            line.EmployedDays < line.DaysInMonth
                ? PayslipText.BaseProrated.Format(language, line.EmployedDays, line.DaysInMonth, Money.Format(currency, line.MonthlySalary, language))
                : PayslipText.BaseDetail.Format(language, Money.Format(currency, line.MonthlySalary, language)),
            Number(line.Allowance + line.RuleAllowances),
            AllowanceDetail(line, currency, language),
            Number(line.OvertimePay),
            line.OvertimeMinutes > 0 ? DurationText.Format(line.OvertimeMinutes, language) : "",
            line.OvertimeMinutes > 0 ? Visibility.Visible : Visibility.Collapsed,
            Number(line.Bonuses),
            Number(line.TotalDeductions),
            string.IsNullOrEmpty(deductionsDetail) ? null : deductionsDetail,
            line.TotalDeductions != 0m,
            Number(line.Net, dashWhenZero: false),
            NumberText.Format(noticeNames.Count),
            noticeNames.Count > 0 ? Visibility.Visible : Visibility.Collapsed,
            noticeNames.Count > 0 ? string.Join(" · ", noticeNames) : null);
    }

    /// <summary>H2: the allowance column adds the recurring allowances of the pay rules; the tool tip names them.</summary>
    private static string? AllowanceDetail(PayrollLineDto line, Currency currency, AppLanguage language)
    {
        var rules = PayRuleLogic.ItemsDetail(line, PayItemKind.Allowance, currency, language);
        if (rules.Length == 0)
        {
            return null;
        }

        return line.Allowance != 0m
            ? PayrollText.ColumnAllowance.For(language) + " " + Money.Format(currency, line.Allowance, language) + " · " + rules
            : rules;
    }

    /// <summary>The notices of the month by staff member, each with a link to the page that fixes it.</summary>
    private async Task NoticesAsync()
    {
        if (payroll is not { } p)
        {
            return;
        }

        var language = Context.Language;
        var list = new StackPanel();
        foreach (var person in PayrollSheet.Notices(p).GroupBy(n => (n.StaffId, n.StaffName)))
        {
            var name = new TextBlock { Text = person.Key.StaffName, Margin = new Thickness(0, list.Children.Count == 0 ? 0 : 12, 0, 4) };
            name.SetResourceReference(StyleProperty, "Text.Strong");
            list.Children.Add(name);
            foreach (var entry in person)
            {
                var line = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                if (ShellNavigation.Find(Context, PayrollSheet.NoticePages(entry.Notice)) is { } page)
                {
                    var open = new Button { Content = FinanceText.OpenPage.Format(language, page.Label.For(language)), Margin = new Thickness(8, 0, 0, 0) };
                    open.SetResourceReference(StyleProperty, "Button.Ghost");
                    open.Click += (_, _) => ShellNavigation.Go(this, Context, page);
                    DockPanel.SetDock(open, Dock.Right);
                    line.Children.Add(open);
                }

                line.Children.Add(new StatusPill
                {
                    Tone = PayrollSheet.NoticeTone(entry.Notice),
                    Text = PayrollSheet.NoticeName(entry.Notice).For(language),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                list.Children.Add(line);
            }
        }

        if (list.Children.Count == 0)
        {
            list.Children.Add(FinanceUi.Caption(PayrollText.NoNotices.For(language)));
        }

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = PayrollText.NoticesTitle,
            Message = PayrollText.NoticesMessage,
            Content = list,
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 600,
        }).ConfigureAwait(true);
    }

    /// <summary>"Mark as paid": confirmed with the day it is paid (the Salaries expense's day) and an optional note.</summary>
    private async Task PayAsync()
    {
        if (payroll is not { Status: PayrollStatus.Draft } p)
        {
            return;
        }

        var language = Context.Language;
        var name = FinanceUi.Both(l => FinanceMonths.Name(p.Year, p.Month, l));
        var paidOn = Forms.Date(PayrollText.PaidOnLabel, FinanceUi.Today);
        var note = Forms.Text(FinanceText.NoteOptional, maxLength: 200);
        var parts = new List<UIElement> { paidOn.Field, note.Field };
        var open = PayrollSheet.Notices(p).Count;
        if (open > 0)
        {
            parts.Add(FinanceUi.Caption(PayrollText.PayNoticesWarning.Format(language, NumberText.Format(open)), "Brush.Warning"));
        }

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = FinanceUi.Both(l => PayrollText.PayTitle.Format(l, FinanceMonths.Name(p.Year, p.Month, l))),
            Message = FinanceUi.Both(l => PayrollText.PayMessage.Format(l, Money.Format(p.Currency, p.TotalNet, l), NumberText.Format(p.Lines.Count))),
            Content = Forms.Stack(parts.ToArray()),
            PrimaryText = PayrollText.MarkPaid,
            Tone = DialogTone.Gold,
            OnPrimary = async () =>
            {
                var day = FinanceUi.SelectedDay(paidOn.Box);
                paidOn.Field.Error = day is null ? AdminText.Required.For(language) : null;
                if (day is null)
                {
                    return false;
                }

                try
                {
                    _ = await Context.Api.PayPayrollAsync(p.Year, p.Month, new PayPayrollRequest(day, FormChecks.Optional(note.Box.Text))).ConfigureAwait(true);
                }
                catch (GymApiException ex) when (ex.Code == "payroll_paid" || (ex.Code is null && ex.StatusCode == HttpStatusCode.Conflict))
                {
                    Context.Ui.Toast(PayrollText.AlreadyPaid, ToastKind.Warning);
                    await ReloadAsync(withMonths: true).ConfigureAwait(true);
                    return true;
                }
                catch (GymApiException ex)
                {
                    Context.Ui.Toast(FinanceForms.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                Context.Ui.Toast(PayrollText.PaidToast.Format(language, name.For(language)));
                await ReloadAsync(withMonths: true).ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>A staff member's payslip: the paper preview, the paper size and language, Print.</summary>
    private async Task PayslipAsync(PayrollLineDto line)
    {
        if (payroll is not { } p)
        {
            return;
        }

        PayslipDto slip;
        try
        {
            slip = await Context.Ui.RunBusyAsync(() => Context.Api.GetPayslipAsync(p.Year, p.Month, line.StaffId)).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.Toast(FinanceForms.Describe(ex, Context.Language), ToastKind.Error);
            return;
        }

        var (paperSegment, _, a4) = FinanceUi.Segment("PayslipPaper", new LocalText("A5", "A5"), new LocalText("A4", "A4"), firstChecked: true);
        var arabicFirst = Context.Language == AppLanguage.Arabic;
        var (languageSegment, english, arabic) = FinanceUi.Segment("PayslipLanguage", PayslipText.InEnglish, PayslipText.InArabic, firstChecked: !arabicFirst);
        var options = new WrapPanel();
        var paperField = FinanceUi.Labelled(PayslipText.Paper, paperSegment);
        paperField.Margin = new Thickness(0, 0, 18, 0);
        options.Children.Add(paperField);
        options.Children.Add(FinanceUi.Labelled(PayslipText.PrintLanguage, languageSegment));

        var frame = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Margin = new Thickness(0, Forms.Gap, 0, 0) };
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Paper");

        AppLanguage PrintLanguage() => arabic.IsChecked == true ? AppLanguage.Arabic : AppLanguage.English;
        PaperSize Paper() => a4.IsChecked == true ? PaperSize.A4 : PaperSize.A5;
        PayslipDocument Build() => PayslipLayout.Build(slip, PrintLanguage(), ExchangeRates.Current.SypPerUsd, ExchangeRates.Current.RoundingStep);
        void Show() => frame.Child = FinanceOutput.PayslipPaper(this, Build());
        english.Checked += (_, _) => Show();
        arabic.Checked += (_, _) => Show();
        Show();

        var content = new StackPanel();
        content.Children.Add(options);
        content.Children.Add(frame);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = FinanceUi.Both(l => PayslipText.DialogTitle.Format(l, line.StaffName)),
            Content = content,
            PrimaryText = ReportsText.Print,
            SecondaryText = CommonText.Close,
            Width = 640,
            OnPrimary = () => Task.FromResult(FinanceOutput.PrintPayslip(this, Context, Build(), Paper(), PayslipLayout.JobName(slip))),
        }).ConfigureAwait(true);
    }

    private async void OnMonthChecked(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: MonthRow row }
            || (selected is { } s && s.Year == row.Summary.Year && s.Month == row.Summary.Month))
        {
            return;
        }

        selected = (row.Summary.Year, row.Summary.Month);
        await ReloadAsync(withMonths: false).ConfigureAwait(true);
    }

    private async void OnNoticesClick(object sender, RoutedEventArgs e) => await NoticesAsync().ConfigureAwait(true);

    private async void OnPayClick(object sender, RoutedEventArgs e) => await PayAsync().ConfigureAwait(true);

    private async void OnExportClick(object sender, RoutedEventArgs e)
    {
        if (payroll is { } p)
        {
            await FinanceOutput.SaveCsvAsync(this, Context, PayrollSheet.Document(p, Context.Language)).ConfigureAwait(true);
        }
    }

    private async void OnPayslipClick(object sender, RoutedEventArgs e)
    {
        if (SheetGrid.SelectedItem is SheetRow row)
        {
            await PayslipAsync(row.Line).ConfigureAwait(true);
        }
        else
        {
            Context.Ui.Toast(PayrollText.PickRow, ToastKind.Info);
        }
    }

    private async void OnSheetDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SheetGrid.SelectedItem is SheetRow row)
        {
            await PayslipAsync(row.Line).ConfigureAwait(true);
        }
    }

    /// <summary>A month in the strip at the top.</summary>
    public sealed record MonthRow(PayrollSummaryDto Summary, string Name, string StatusText, PillTone Tone, string Net, bool IsSelected);

    /// <summary>A staff member's line of the sheet (amounts without the currency: the sheet says which).</summary>
    public sealed record SheetRow(
        PayrollLineDto Line,
        string Name,
        string Position,
        string Base,
        string BaseDetail,
        string Allowance,
        string? AllowanceDetail,
        string Overtime,
        string OvertimeDetail,
        Visibility OvertimeDetailVisibility,
        string Bonuses,
        string Deductions,
        string? DeductionsDetail,
        bool HasDeductions,
        string Net,
        string Notices,
        Visibility NoticesVisibility,
        string? NoticesDetail);
}
