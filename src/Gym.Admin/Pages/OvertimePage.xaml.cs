using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

public static class OvertimeText
{
    public static LocalText TabDays { get; } = new("Overtime by day", "الإضافي حسب اليوم");

    public static LocalText TabRequests { get; } = new("Asked beforehand", "الطلبات المسبقة");

    public static LocalText NewRequest { get; } = new("Ask for overtime", "طلب عمل إضافي");

    public static LocalText WaitingOnly { get; } = new("Waiting only", "بانتظار القرار فقط");

    public static LocalText Waiting { get; } = new(
        "Waiting for your decision: {0} · {1}. Not paid until you approve it.",
        "بانتظار قرارك: {0} · {1}. لا يُدفع حتى توافق عليه.");

    public static LocalText NothingWaiting { get; } = new(
        "Nothing waits for a decision. Overtime asked for beforehand is paid by itself.",
        "لا شيء بانتظار القرار. الإضافي المطلوب مسبقًا يُدفع تلقائيًا.");

    public static LocalText Recorded { get; } = new("Outside the shift", "خارج الوردية");

    public static LocalText Paid { get; } = new("Paid", "مدفوع");

    public static LocalText AskedValue { get; } = new("asked {0}", "مطلوب {0}");

    public static LocalText ApprovedValue { get; } = new("approved {0}", "موافق {0}");

    public static LocalText StateRequested { get; } = new("Asked, not worked yet", "مطلوب ولم يُعمل بعد");

    public static LocalText StatePaid { get; } = new("Paid", "مدفوع");

    public static LocalText StateWaiting { get; } = new("Waiting", "بانتظار القرار");

    public static LocalText StatePartly { get; } = new("Partly paid", "مدفوع جزئيًا");

    public static LocalText Approve { get; } = new("Approve", "موافقة");

    public static LocalText RemoveApproval { get; } = new("Remove approval", "إلغاء الموافقة");

    public static LocalText Approved { get; } = new("Overtime approved: it is paid with the month.", "تمت الموافقة: يُدفع الإضافي مع راتب الشهر.");

    public static LocalText ApprovalRemoved { get; } = new("Approval removed.", "أُلغيت الموافقة.");

    public static LocalText NoOvertimeTitle { get; } = new("No overtime", "لا يوجد عمل إضافي");

    public static LocalText NoRequestsTitle { get; } = new("No requests", "لا توجد طلبات");

    public static LocalText NoRequestsText { get; } = new(
        "Ask a staff member beforehand: his minutes in that time are paid without an approval.",
        "اطلب من الموظف مسبقًا: تُدفع دقائقه في ذلك الوقت دون موافقة لاحقة.");

    public static LocalText RequestBy { get; } = new("Asked by {0}", "طلبه {0}");

    public static LocalText RequestTitle { get; } = new("Ask for overtime", "طلب عمل إضافي");

    public static LocalText RequestText { get; } = new(
        "The minutes he works outside his shift in this time are paid (hourly rate × the overtime multiplier).",
        "تُدفع الدقائق التي يعملها خارج ورديته في هذا الوقت (أجر الساعة × معامل الإضافي).");

    public static LocalText RequestSaved { get; } = new("Overtime asked for.", "تم طلب العمل الإضافي.");

    public static LocalText DeleteTitle { get; } = new("Delete this request?", "حذف هذا الطلب؟");

    public static LocalText DeleteText { get; } = new(
        "Minutes already worked in this time then wait for your approval.",
        "الدقائق التي عُملت في هذا الوقت تصبح بانتظار موافقتك.");

    public static LocalText Deleted { get; } = new("Request deleted.", "حُذف الطلب.");
}

/// <summary>Overtime (H1): the days with minutes outside the shift (approve or not) and the requests made beforehand.</summary>
public partial class OvertimePage : PageView
{
    private IReadOnlyList<EmployeeDto> employees = [];
    private IReadOnlyList<OvertimeDayDto> overtime = [];
    private bool filling;
    private int version;

    public OvertimePage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        employees = await Context.Api.GetEmployeesAsync(includeInactive: false, ct: cancellationToken).ConfigureAwait(true);
        FillStaff();
        await LoadAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        FillStaff();
        Show();
    }

    /// <summary>Smoke screenshots: last month's overtime (requested, approved and waiting days).</summary>
    internal async Task ShowLastMonthForSmokeAsync()
    {
        LastMonthButton.IsChecked = true;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: the requests made beforehand.</summary>
    internal async Task ShowRequestsForSmokeAsync()
    {
        Last30Button.IsChecked = true;
        RequestsTab.IsChecked = true;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: the new request dialog (not awaited: it stays open).</summary>
    internal void NewRequestForSmoke() => _ = NewRequestAsync();

    private void FillStaff()
    {
        filling = true;
        var staffId = Forms.Selected<object>(StaffFilter) as int?;
        StaffFilter.ItemsSource = new List<Choice> { new(null, HrText.AllStaff.For(Context.Language)) }
            .Concat(employees.OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture).Select(e => new Choice(e.Staff.Id, e.Staff.FullName)))
            .ToList();
        StaffFilter.SelectedItem = StaffFilter.Items.OfType<Choice>().FirstOrDefault(c => Equals(c.Value, staffId)) ?? StaffFilter.Items.OfType<Choice>().First();
        filling = false;
    }

    private (DateOnly From, DateOnly To) Range()
    {
        var date = Today;
        if (LastMonthButton.IsChecked == true)
        {
            var first = HrFormat.MonthStart(date).AddMonths(-1);
            return (first, HrFormat.MonthEnd(first));
        }

        // Requests for the coming days show too.
        return Last30Button.IsChecked == true ? (date.AddDays(-30), date.AddDays(14)) : (HrFormat.MonthStart(date), HrFormat.MonthEnd(date));
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var mine = ++version;
        var (from, to) = Range();
        var loaded = await Context.Api.GetOvertimeAsync(from, to, Forms.Selected<object>(StaffFilter) as int?, cancellationToken).ConfigureAwait(true);
        if (mine != version)
        {
            return;
        }

        overtime = loaded;
        Show();
    }

    private async Task ReloadAsync()
    {
        try
        {
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void Show()
    {
        var language = Context.Language;
        var waiting = overtime.Where(o => o.AwaitsDecision).ToList();
        WaitingText.Text = waiting.Count == 0
            ? OvertimeText.NothingWaiting.For(language)
            : BidiText.FixNumbers(
                OvertimeText.Waiting.Format(language, HrFormat.Days(waiting.Count, language), HrFormat.Minutes(waiting.Sum(o => o.UnpaidMinutes), language)),
                language);
        WaitingBanner.SetResourceReference(Border.BackgroundProperty, waiting.Count == 0 ? "Brush.GoodSoft" : "Brush.WarningSoft");
        WaitingBanner.SetResourceReference(Border.BorderBrushProperty, waiting.Count == 0 ? "Brush.GoodLine" : "Brush.WarningLine");

        var days = overtime
            .Where(o => o.RecordedMinutes > 0 || o.Date <= Today)
            .Where(o => WaitingBox.IsChecked != true || o.AwaitsDecision)
            .OrderByDescending(o => o.Date).ThenBy(o => o.StaffName, StringComparer.CurrentCulture)
            .Select(o => DayRow(o, language))
            .ToList();
        DaysGrid.ItemsSource = days;
        DaysEmpty.Visibility = days.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var requests = overtime
            .SelectMany(o => o.Requests)
            .GroupBy(r => r.Id).Select(g => g.First())
            .OrderByDescending(r => r.Date).ThenBy(r => r.From)
            .Select(r => new RequestRowView(
                r,
                HrFormat.DayMonth(r.Date, language),
                HrText.DayName(r.Date.DayOfWeek).For(language),
                r.StaffName,
                NameFlow(r.StaffName),
                HrFormat.TimeRange(r.From, r.To, language),
                HrFormat.Minutes((int)(r.To - r.From).TotalMinutes, language),
                string.IsNullOrWhiteSpace(r.Note) ? AdminText.Dash.For(language) : r.Note,
                OvertimeText.RequestBy.Format(language, r.RequestedBy)))
            .ToList();
        RequestsGrid.ItemsSource = requests;
        RequestsEmpty.Visibility = requests.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static FlowDirection NameFlow(string name) => BidiText.HasRtl(name) ? UiLanguage.Current.ToFlowDirection() : FlowDirection.LeftToRight;

    private static OvertimeRowView DayRow(OvertimeDayDto o, AppLanguage language)
    {
        var state = AttendanceLogic.StateOf(o);
        var (tone, text) = state switch
        {
            OvertimeState.Paid => (PillTone.Good, OvertimeText.StatePaid),
            OvertimeState.Waiting => (PillTone.Warning, OvertimeText.StateWaiting),
            OvertimeState.PartlyPaid => (PillTone.Info, OvertimeText.StatePartly),
            _ => (PillTone.Neutral, OvertimeText.StateRequested),
        };
        var approved = o.ApprovedAt is not null;
        return new OvertimeRowView(
            o,
            HrFormat.DayMonth(o.Date, language),
            HrText.DayName(o.Date.DayOfWeek).For(language),
            o.StaffName,
            NameFlow(o.StaffName),
            o.ShiftStart is { } s && o.ShiftEnd is { } e ? HrFormat.TimeRange(s, e, language) : HrText.DayOff.For(language),
            HrFormat.MinutesOrDash(o.RecordedMinutes, language),
            HrFormat.MinutesOrDash(o.PaidMinutes, language),
            PaidHow(o, language),
            text.For(language),
            tone,
            o.RecordedMinutes > 0 && !approved && o.UnpaidMinutes > 0 ? Visibility.Visible : Visibility.Collapsed,
            approved ? Visibility.Visible : Visibility.Collapsed);
    }

    /// <summary>"asked 2 h · approved 20 min": the parts that are not 0.</summary>
    private static string PaidHow(OvertimeDayDto o, AppLanguage language)
    {
        var parts = new List<string>();
        if (o.RequestedMinutes > 0)
        {
            parts.Add(OvertimeText.AskedValue.Format(language, HrFormat.Minutes(o.RequestedMinutes, language)));
        }

        if (o.ApprovedMinutes > 0)
        {
            parts.Add(OvertimeText.ApprovedValue.Format(language, HrFormat.Minutes(o.ApprovedMinutes, language)));
        }

        return BidiText.FixNumbers(string.Join(" · ", parts), language);
    }

    private async Task NewRequestAsync()
    {
        var language = Context.Language;
        var staff = Forms.Pick(
            HrText.Staff,
            employees.OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture).Select(e => new Choice(e.Staff.Id, e.Staff.FullName)),
            Forms.Selected<object>(StaffFilter) as int?);
        var date = Forms.Date(HrText.Date, Today);
        var from = Forms.Text(HrText.From, null, leftToRight: true, placeholder: "15:00", maxLength: 5);
        var to = Forms.Text(HrText.To, null, leftToRight: true, placeholder: "17:00", maxLength: 5);
        var note = Forms.Text(HrText.Note, null, maxLength: 200);

        // The shift's end is the usual start of overtime.
        void Prefill()
        {
            if (Forms.Selected<object>(staff.Box) is int id && employees.FirstOrDefault(e => e.Staff.Id == id)?.ShiftEnd is { } end && from.Box.Text.Length == 0)
            {
                from.Box.Text = HrFormat.Time(end);
            }
        }

        staff.Box.SelectionChanged += (_, _) => Prefill();
        Prefill();

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = OvertimeText.RequestTitle,
            Message = OvertimeText.RequestText,
            Content = Forms.Stack(staff.Field, Forms.Columns(date.Field, from.Field, to.Field), note.Field),
            PrimaryText = CommonText.Save,
            Width = 600,
            OnPrimary = async () =>
            {
                var staffId = Forms.Selected<object>(staff.Box) as int?;
                var (start, startError) = HrChecks.Time(from.Box.Text);
                var (end, endError) = HrChecks.Time(to.Box.Text);
                endError ??= start is { } a && end is { } b ? HrChecks.TimeRange(a, b) : null;
                staff.Field.Error = staffId is null ? HrText.StaffRequired.For(language) : null;
                date.Field.Error = date.Box.SelectedDate is null ? HrText.DateRequired.For(language) : null;
                from.Field.Error = startError?.For(language);
                to.Field.Error = endError?.For(language);
                if (staffId is not { } id || date.Box.SelectedDate is not { } d || start is not { } s || end is not { } e || endError is not null)
                {
                    return false;
                }

                try
                {
                    await Context.Api.CreateOvertimeRequestAsync(new CreateOvertimeRequest(id, DateOnly.FromDateTime(d), s, e, FormChecks.Optional(note.Box.Text)))
                        .ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    to.Field.Error = HrErrors.Describe(ex, language);
                    return false;
                }

                Context.Ui.Toast(OvertimeText.RequestSaved);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async void OnApproveClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: OvertimeRowView row })
        {
            return;
        }

        try
        {
            await Context.Api.ApproveOvertimeAsync(row.Day.StaffId, row.Day.Date, new ApproveOvertimeRequest()).ConfigureAwait(true);
            Context.Ui.Toast(OvertimeText.Approved);
        }
        catch (GymApiException ex)
        {
            Context.Ui.Toast(HrErrors.Describe(ex, Context.Language), ToastKind.Error);
        }
#pragma warning disable CA1031 // Any other failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnRemoveApprovalClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: OvertimeRowView row })
        {
            return;
        }

        try
        {
            await Context.Api.RemoveOvertimeApprovalAsync(row.Day.StaffId, row.Day.Date).ConfigureAwait(true);
            Context.Ui.Toast(OvertimeText.ApprovalRemoved);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnDeleteRequestClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: RequestRowView row }
            || !await Context.Ui.ConfirmAsync(OvertimeText.DeleteTitle, OvertimeText.DeleteText, HrText.Delete, danger: true).ConfigureAwait(true))
        {
            return;
        }

        try
        {
            await Context.Api.DeleteOvertimeRequestAsync(row.Request.Id).ConfigureAwait(true);
            Context.Ui.Toast(OvertimeText.Deleted);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    private async void OnNewRequestClick(object sender, RoutedEventArgs e) => await NewRequestAsync().ConfigureAwait(true);

    private void OnSectionChecked(object sender, RoutedEventArgs e)
    {
        if (DaysSection is null || RequestsSection is null)
        {
            return; // during InitializeComponent
        }

        var requests = RequestsTab.IsChecked == true;
        DaysSection.Visibility = requests ? Visibility.Collapsed : Visibility.Visible;
        RequestsSection.Visibility = requests ? Visibility.Visible : Visibility.Collapsed;
        WaitingBox.Visibility = requests ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnPeriodChecked(object sender, RoutedEventArgs e)
    {
        if (IsLoaded)
        {
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    private async void OnStaffFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!filling && IsLoaded)
        {
            await ReloadAsync().ConfigureAwait(true);
        }
    }

    private void OnWaitingChanged(object sender, RoutedEventArgs e)
    {
        if (DaysGrid is not null)
        {
            Show();
        }
    }

    /// <summary>A day with overtime.</summary>
    public sealed record OvertimeRowView(
        OvertimeDayDto Day,
        string Date,
        string Weekday,
        string Name,
        FlowDirection NameFlow,
        string Shift,
        string Recorded,
        string Paid,
        string How,
        string StatusText,
        PillTone Tone,
        Visibility ApproveVisibility,
        Visibility RemoveVisibility);

    /// <summary>An overtime request made beforehand.</summary>
    public sealed record RequestRowView(
        OvertimeRequestDto Request,
        string Date,
        string Weekday,
        string Name,
        FlowDirection NameFlow,
        string Times,
        string Length,
        string Note,
        string By);
}
