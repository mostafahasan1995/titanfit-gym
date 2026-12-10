using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;
using Microsoft.Win32;

namespace Gym.Admin.Pages;

public static class LeaveText
{
    public static LocalText TabLeave { get; } = new("Leave", "الإجازات");

    public static LocalText TabBalances { get; } = new("Balances", "الأرصدة");

    public static LocalText TabAbsences { get; } = new("Absences", "الغياب");

    public static LocalText AddLeave { get; } = new("Add leave", "إضافة إجازة");

    public static LocalText EditLeave { get; } = new("Edit leave", "تعديل الإجازة");

    public static LocalText ThisYear { get; } = new("This year", "هذه السنة");

    public static LocalText LastYear { get; } = new("Last year", "السنة الماضية");

    public static LocalText Last3Months { get; } = new("Last 3 months", "آخر 3 أشهر");

    public static LocalText NotReviewedOnly { get; } = new("Not reviewed only", "غير المراجَع فقط");

    public static LocalText Type { get; } = new("Type", "النوع");

    public static LocalText Dates { get; } = new("Days", "الأيام");

    public static LocalText DaysCount { get; } = new("{0} working days", "{0} من أيام العمل");

    public static LocalText AddedBy { get; } = new("Added by {0}", "أضافها {0}");

    public static LocalText Photo { get; } = new("Report photo", "صورة التقرير");

    public static LocalText NoLeaveTitle { get; } = new("No leave", "لا توجد إجازات");

    public static LocalText TypeLabel { get; } = new("Leave type", "نوع الإجازة");

    public static LocalText FirstDay { get; } = new("First day", "اليوم الأول");

    public static LocalText LastDay { get; } = new("Last day", "اليوم الأخير");

    public static LocalText Reason { get; } = new("Reason", "السبب");

    public static LocalText TypeHint { get; } = new("Annual and sick are paid; unpaid days are deducted.", "السنوية والمرضية مدفوعتان؛ أيام الإجازة بلا راتب تُخصم.");

    public static LocalText FromPosition { get; } = new("the position's days", "أيام الوظيفة");

    public static LocalText DaysNote { get; } = new(
        "Only his planned working days count (days off do not).",
        "تُحسب أيام عمله المخططة فقط (لا تُحسب أيام العطلة).");

    public static LocalText SickNeedsReason { get; } = new(
        "A sick leave needs a reason or a photo of the medical report.",
        "الإجازة المرضية تحتاج سببًا أو صورة التقرير الطبي.");

    public static LocalText AttachPhoto { get; } = new("Attach photo…", "إرفاق صورة…");

    public static LocalText PhotoChosen { get; } = new("New photo: {0}", "صورة جديدة: {0}");

    public static LocalText PhotoAttached { get; } = new("A photo of the report is attached.", "صورة التقرير مرفقة.");

    public static LocalText NoPhoto { get; } = new("No photo attached.", "لا توجد صورة مرفقة.");

    public static LocalText PhotoFilter { get; } = new("Photos (*.jpg; *.jpeg; *.png)|*.jpg;*.jpeg;*.png", "صور (*.jpg; *.jpeg; *.png)|*.jpg;*.jpeg;*.png");

    public static LocalText PhotoTitle { get; } = new("Medical report · {0}", "التقرير الطبي · {0}");

    public static LocalText PhotoMissing { get; } = new("The photo could not be loaded.", "تعذّر تحميل الصورة.");

    public static LocalText BalanceHint { get; } = new(
        "Annual leave {0}: {1} days ({2} + {3} extra), used {4}, left {5}. Going over is allowed.",
        "الإجازة السنوية {0}: {1} يومًا ({2} + {3} إضافية)، المستخدم {4}، المتبقي {5}. يُسمح بالتجاوز.");

    public static LocalText LeaveSaved { get; } = new("Leave saved.", "تم حفظ الإجازة.");

    public static LocalText PhotoUploadFailed { get; } = new("The leave is saved, but the photo was not: {0}", "حُفظت الإجازة لكن لم تُحفظ الصورة: {0}");

    public static LocalText DeleteTitle { get; } = new("Delete this leave?", "حذف هذه الإجازة؟");

    public static LocalText DeleteText { get; } = new(
        "Its days become planned working days again (an absence if nobody punched).",
        "تعود أيامها أيام عمل مخططة (وغيابًا إن لم تُسجَّل بصمة).");

    public static LocalText Deleted { get; } = new("Leave deleted.", "حُذفت الإجازة.");

    public static LocalText Entitled { get; } = new("Annual days", "الأيام السنوية");

    public static LocalText EntitledHow { get; } = new("{0} + {1} extra", "{0} + {1} إضافية");

    public static LocalText Used { get; } = new("Used", "المستخدم");

    public static LocalText LeftColumn { get; } = new("Left", "المتبقي");

    public static LocalText SickUnpaid { get; } = new("Sick / unpaid", "مرضية / بلا راتب");

    public static LocalText SickDays { get; } = new("sick {0}", "مرضية {0}");

    public static LocalText UnpaidDays { get; } = new("unpaid {0}", "بلا راتب {0}");

    public static LocalText Justification { get; } = new("Justification", "التبرير");

    public static LocalText Deduction { get; } = new("Deduction", "الخصم");

    public static LocalText Review { get; } = new("Review", "مراجعة");

    public static LocalText Justified { get; } = new("Justified", "مبرَّر");

    public static LocalText Unjustified { get; } = new("Not justified", "غير مبرَّر");

    public static LocalText NotReviewed { get; } = new("Not reviewed", "لم يُراجَع");

    public static LocalText PlannedShift { get; } = new("Planned {0}", "المخطط {0}");

    public static LocalText PenaltyNotice { get; } = new("On Penalties", "في العقوبات");

    public static LocalText NoAbsencesTitle { get; } = new("No absences", "لا يوجد غياب");

    public static LocalText AbsenceSummary { get; } = new(
        "{0} absences · {1} not reviewed · {2} not justified. A day not justified (also not reviewed yet) is deducted in the payroll and reminded on the Penalties page.",
        "{0} غياب · {1} لم يُراجَع · {2} غير مبرَّر. اليوم غير المبرَّر (وغير المراجَع بعد) يُخصم في الرواتب ويظهر تذكير به في صفحة العقوبات.");

    public static LocalText ReviewTitle { get; } = new("Absence · {1} · {0}", "غياب · {0} · {1}");

    public static LocalText ReviewText { get; } = new(
        "Planned {0}, no punch and no leave.",
        "كان مخططًا {0}، بلا بصمة ولا إجازة.");

    public static LocalText JustifiedOption { get; } = new("Justified: nothing is deducted", "مبرَّر: لا يُخصم شيء");

    public static LocalText UnjustifiedOption { get; } = new("Not justified: one day is deducted ({0})", "غير مبرَّر: يُخصم يوم واحد ({0})");

    public static LocalText UnjustifiedOptionNoAmount { get; } = new("Not justified: one day is deducted", "غير مبرَّر: يُخصم يوم واحد");

    public static LocalText ChooseOne { get; } = new("Choose justified or not justified.", "اختر مبرَّرًا أو غير مبرَّر.");

    public static LocalText UnjustifiedNotice { get; } = new(
        "The Penalties page shows a reminder for this absence; the next step is your decision.",
        "تُظهر صفحة العقوبات تذكيرًا بهذا الغياب؛ والخطوة التالية قرارك.");

    public static LocalText JustificationLabel { get; } = new("Justification or note", "التبرير أو ملاحظة");

    public static LocalText ReviewSaved { get; } = new("Absence reviewed.", "تمت مراجعة الغياب.");
}

/// <summary>Leave and absence (H1): leave (with the sick report photo), yearly balances, absences and their justification.</summary>
public partial class LeavePage : PageView
{
    private IReadOnlyList<EmployeeDto> employees = [];
    private IReadOnlyList<LeaveDto> leaves = [];
    private IReadOnlyList<LeaveBalanceDto> balances = [];
    private IReadOnlyList<AbsenceDto> absences = [];
    private bool filling;
    private int version;

    public LeavePage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        employees = await Context.Api.GetEmployeesAsync(includeInactive: false, ct: cancellationToken).ConfigureAwait(true);
        FillFilters();
        await LoadAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        FillFilters();
        Show();
    }

    // Smoke screenshots

    /// <summary>The sick leave with the photo of the report, shown.</summary>
    internal async Task ShowPhotoForSmokeAsync()
    {
        await ShowLeaveForSmokeAsync(l => l.HasAttachment).ConfigureAwait(true);
        if (leaves.FirstOrDefault(l => l.HasAttachment) is { } leave)
        {
            _ = ShowPhotoAsync(leave);
        }
    }

    /// <summary>The edit dialog of the sick leave with a photo.</summary>
    internal async Task EditSickForSmokeAsync()
    {
        await ShowLeaveForSmokeAsync(l => l.Type == LeaveType.Sick).ConfigureAwait(true);
        if (leaves.FirstOrDefault(l => l.Type == LeaveType.Sick) is { } leave)
        {
            _ = EditAsync(leave);
        }
    }

    /// <summary>The leave of this year (or of last month early in January) with one that matches.</summary>
    private async Task ShowLeaveForSmokeAsync(Func<LeaveDto, bool> match)
    {
        LeaveTab.IsChecked = true;
        PeriodA.IsChecked = true;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        if (!leaves.Any(match))
        {
            PeriodC.IsChecked = true;
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }
    }

    /// <summary>This year's balances.</summary>
    internal async Task ShowBalancesForSmokeAsync()
    {
        BalancesTab.IsChecked = true;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>The absences of the last 3 months.</summary>
    internal async Task ShowAbsencesForSmokeAsync()
    {
        AbsencesTab.IsChecked = true;
        PeriodC.IsChecked = true;
        await LoadAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>The review dialog of an absence not reviewed yet.</summary>
    internal async Task ReviewForSmokeAsync()
    {
        await ShowAbsencesForSmokeAsync().ConfigureAwait(true);
        if ((absences.FirstOrDefault(a => !a.IsReviewed) ?? absences.FirstOrDefault()) is { } absence)
        {
            _ = ReviewAsync(absence);
        }
    }

    private void FillFilters()
    {
        var language = Context.Language;
        filling = true;
        var staffId = Forms.Selected<object>(StaffFilter) as int?;
        StaffFilter.ItemsSource = new List<Choice> { new(null, HrText.AllStaff.For(language)) }
            .Concat(employees.OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture).Select(e => new Choice(e.Staff.Id, e.Staff.FullName)))
            .ToList();
        StaffFilter.SelectedItem = StaffFilter.Items.OfType<Choice>().FirstOrDefault(c => Equals(c.Value, staffId)) ?? StaffFilter.Items.OfType<Choice>().First();
        filling = false;
        LabelPeriods();
    }

    /// <summary>The period buttons of the part on screen.</summary>
    private void LabelPeriods()
    {
        var language = Context.Language;
        if (BalancesTab.IsChecked == true)
        {
            PeriodA.Content = LeaveText.ThisYear.For(language);
            PeriodB.Content = LeaveText.LastYear.For(language);
            PeriodC.Visibility = Visibility.Collapsed;
            if (PeriodC.IsChecked == true)
            {
                PeriodA.IsChecked = true;
            }
        }
        else if (AbsencesTab.IsChecked == true)
        {
            PeriodA.Content = HrText.ThisMonth.For(language);
            PeriodB.Content = HrText.LastMonth.For(language);
            PeriodC.Content = LeaveText.Last3Months.For(language);
            PeriodC.Visibility = Visibility.Visible;
        }
        else
        {
            PeriodA.Content = LeaveText.ThisYear.For(language);
            PeriodB.Content = HrText.ThisMonth.For(language);
            PeriodC.Content = HrText.LastMonth.For(language);
            PeriodC.Visibility = Visibility.Visible;
        }

        NotReviewedBox.Visibility = AbsencesTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AddLeaveButton.Visibility = LeaveTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Leave: this year, this month, last month. Absences: this month, last month, the last 3 months.</summary>
    private (DateOnly From, DateOnly To) Range()
    {
        var date = Today;
        var thisMonth = (HrFormat.MonthStart(date), HrFormat.MonthEnd(date));
        var lastMonth = (HrFormat.MonthStart(date).AddMonths(-1), HrFormat.MonthStart(date).AddDays(-1));
        if (AbsencesTab.IsChecked == true)
        {
            return PeriodB.IsChecked == true ? lastMonth : PeriodC.IsChecked == true ? (HrFormat.MonthStart(date).AddMonths(-2), date) : thisMonth;
        }

        return PeriodB.IsChecked == true ? thisMonth : PeriodC.IsChecked == true ? lastMonth : (new DateOnly(date.Year, 1, 1), new DateOnly(date.Year, 12, 31));
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var mine = ++version;
        var staffId = Forms.Selected<object>(StaffFilter) as int?;
        if (BalancesTab.IsChecked == true)
        {
            var year = PeriodB.IsChecked == true ? Today.Year - 1 : Today.Year;
            var loaded = await Context.Api.GetLeaveBalancesAsync(year, staffId, cancellationToken).ConfigureAwait(true);
            if (mine == version)
            {
                balances = loaded;
            }
        }
        else if (AbsencesTab.IsChecked == true)
        {
            // Today cannot be an absence yet: up to yesterday.
            var (from, to) = Range();
            var end = to < Today ? to : Today.AddDays(-1);
            var loaded = await Context.Api.GetAbsencesAsync(from, end, staffId, cancellationToken).ConfigureAwait(true);
            if (mine == version)
            {
                absences = loaded;
            }
        }
        else
        {
            var (from, to) = Range();
            var loaded = await Context.Api.GetLeavesAsync(from, to, staffId, cancellationToken).ConfigureAwait(true);
            if (mine == version)
            {
                leaves = loaded;
            }
        }

        if (mine == version)
        {
            Show();
        }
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

    private static FlowDirection NameFlow(string name) => BidiText.HasRtl(name) ? UiLanguage.Current.ToFlowDirection() : FlowDirection.LeftToRight;

    private void Show()
    {
        var language = Context.Language;

        var leaveRows = leaves.Select(l => new LeaveRowView(
            l,
            l.StaffName,
            NameFlow(l.StaffName),
            LeaveText.AddedBy.Format(language, l.CreatedBy),
            HrText.LeaveName(l.Type).For(language),
            l.Type switch
            {
                LeaveType.Sick => PillTone.Info,
                LeaveType.Unpaid => PillTone.Warning,
                _ => PillTone.Good,
            },
            string.IsNullOrWhiteSpace(l.Reason) ? "" : l.Reason,
            LeaveDays(l, language),
            BidiText.FixNumbers(LeaveText.DaysCount.Format(language, NumberText.Format(l.Days)), language),
            l.HasAttachment ? Visibility.Visible : Visibility.Collapsed)).ToList();
        LeaveGrid.ItemsSource = leaveRows;
        LeaveEmpty.Visibility = leaveRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        string DaysOrDash(int days) => days == 0 ? AdminText.Dash.For(language) : HrFormat.Days(days, language);
        BalancesGrid.ItemsSource = balances.Select(b => new BalanceRowView(
            b.StaffName,
            NameFlow(b.StaffName),
            HrFormat.Days(b.Entitled, language),
            b.ExtraDays > 0
                ? BidiText.FixNumbers(LeaveText.EntitledHow.Format(language, NumberText.Format(b.PositionDays), NumberText.Format(b.ExtraDays)), language)
                : LeaveText.FromPosition.For(language),
            DaysOrDash(b.AnnualUsed),
            HrFormat.Days(b.AnnualLeft, language),
            b.AnnualLeft < 0 ? PillTone.Warning : b.AnnualLeft == 0 ? PillTone.Neutral : PillTone.Good,
            b.SickDays > 0 ? LeaveText.SickDays.Format(language, HrFormat.Days(b.SickDays, language)) : AdminText.Dash.For(language),
            b.UnpaidDays > 0 ? LeaveText.UnpaidDays.Format(language, HrFormat.Days(b.UnpaidDays, language)) : "")).ToList();

        var shown = absences.Where(a => NotReviewedBox.IsChecked != true || !a.IsReviewed).ToList();
        AbsenceSummary.Text = BidiText.FixNumbers(
            LeaveText.AbsenceSummary.Format(
                language,
                NumberText.Format(absences.Count),
                NumberText.Format(absences.Count(a => !a.IsReviewed)),
                NumberText.Format(absences.Count(a => !a.IsJustified))),
            language);
        var absenceRows = shown.Select(a => AbsenceRow(a, language)).ToList();
        AbsencesGrid.ItemsSource = absenceRows;
        AbsencesEmpty.Visibility = absenceRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>"9 Dec" or "9 Dec – 10 Dec" (the year is the period's; another year is written out).</summary>
    private static string LeaveDays(LeaveDto l, AppLanguage language)
    {
        string Day(DateOnly d) => d.Year == Today.Year ? HrFormat.DayMonth(d, language) : DateText.ShortDate(d, language);
        return l.From == l.To ? Day(l.From) : BidiText.FixNumbers(HrText.Range.Format(language, Day(l.From), Day(l.To)), language);
    }

    private static (PillTone Tone, LocalText Text) AbsenceState(AbsenceDto a) =>
        !a.IsReviewed ? (PillTone.Warning, LeaveText.NotReviewed)
        : a.IsJustified ? (PillTone.Good, LeaveText.Justified)
        : (PillTone.Bad, LeaveText.Unjustified);

    private static AbsenceRowView AbsenceRow(AbsenceDto a, AppLanguage language)
    {
        var (tone, text) = AbsenceState(a);
        return new AbsenceRowView(
            a,
            DateText.ShortDate(a.Date, language),
            HrText.DayName(a.Date.DayOfWeek).For(language),
            a.StaffName,
            NameFlow(a.StaffName),
            BidiText.FixNumbers(LeaveText.PlannedShift.Format(language, HrFormat.Minutes(a.ScheduledMinutes, language)), language),
            text.For(language),
            tone,
            string.IsNullOrWhiteSpace(a.Justification) ? "" : a.Justification,
            a.IsJustified ? AdminText.Dash.For(language) : Money.Format(a.Currency, a.Deduction, language),
            a.IsJustified ? "" : LeaveText.PenaltyNotice.For(language));
    }

    private List<Choice> StaffChoices() =>
        [.. employees.OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture).Select(e => new Choice(e.Staff.Id, e.Staff.FullName))];

    private static List<Choice> TypeChoices(AppLanguage language) =>
        [.. new[] { LeaveType.Annual, LeaveType.Sick, LeaveType.Unpaid }.Select(t => new Choice(t, HrText.LeaveName(t).For(language)))];

    /// <summary>Adds or edits a leave; a sick leave may get a photo of the report (uploaded after saving).</summary>
    private async Task EditAsync(LeaveDto? leave)
    {
        var language = Context.Language;
        var staff = Forms.Pick(HrText.Staff, StaffChoices(), leave?.StaffId ?? Forms.Selected<object>(StaffFilter) as int?);
        var type = Forms.Pick(LeaveText.TypeLabel, TypeChoices(language), leave?.Type ?? LeaveType.Annual, LeaveText.TypeHint);
        var from = Forms.Date(LeaveText.FirstDay, leave?.From ?? Today);
        var to = Forms.Date(LeaveText.LastDay, leave?.To ?? Today);
        var reason = Forms.Text(LeaveText.Reason, leave?.Reason, maxLength: 300);
        var balance = Forms.Note("");
        balance.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
        var error = Forms.Note("");
        error.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Bad");
        error.Visibility = Visibility.Collapsed;

        // The report photo (sick leave): the file chosen is uploaded after the leave is saved.
        byte[]? photo = null;
        string? photoType = null;
        var photoState = Forms.Note((leave?.HasAttachment == true ? LeaveText.PhotoAttached : LeaveText.NoPhoto).For(language));
        var attach = new Button { Content = LeaveText.AttachPhoto.For(language), HorizontalAlignment = HorizontalAlignment.Left };
        attach.SetResourceReference(StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(attach, UiIcons.Camera);
        attach.Click += (_, _) =>
        {
            var dialog = new OpenFileDialog { Filter = LeaveText.PhotoFilter.For(language), Multiselect = false };
            var owner = Window.GetWindow(this);
            if ((owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner)) != true)
            {
                return;
            }

            try
            {
                var info = new FileInfo(dialog.FileName);
                var (contentType, photoError) = HrChecks.Photo(info.Name, info.Length);
                if (photoError is not null)
                {
                    error.Text = photoError.Value.For(language);
                    error.Visibility = Visibility.Visible;
                    return;
                }

                photo = File.ReadAllBytes(dialog.FileName);
                photoType = contentType;
                photoState.Text = LeaveText.PhotoChosen.Format(language, info.Name);
                error.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error.Text = ex.Message;
                error.Visibility = Visibility.Visible;
            }
        };
        var photoPanel = Forms.Stack(photoState, attach);

        void Update()
        {
            photoPanel.Visibility = Forms.Selected<LeaveType>(type.Box) == LeaveType.Sick ? Visibility.Visible : Visibility.Collapsed;
            _ = ShowBalanceAsync();
        }

        async Task ShowBalanceAsync()
        {
            balance.Text = "";
            if (Forms.Selected<LeaveType>(type.Box) != LeaveType.Annual || Forms.Selected<object>(staff.Box) is not int staffId)
            {
                return;
            }

            try
            {
                var year = (from.Box.SelectedDate ?? DateTime.Today).Year;
                var found = (await Context.Api.GetLeaveBalancesAsync(year, staffId).ConfigureAwait(true)).FirstOrDefault();
                if (found is { } b)
                {
                    balance.Text = BidiText.FixNumbers(
                        LeaveText.BalanceHint.Format(
                            language, NumberText.Format(year), NumberText.Format(b.Entitled), NumberText.Format(b.PositionDays), NumberText.Format(b.ExtraDays),
                            NumberText.Format(b.AnnualUsed), NumberText.Format(b.AnnualLeft)),
                        language);
                }
            }
#pragma warning disable CA1031 // The balance is a hint only: without it the form still works.
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }

        type.Box.SelectionChanged += (_, _) => Update();
        staff.Box.SelectionChanged += (_, _) => Update();
        Update();

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = leave is null ? LeaveText.AddLeave : LeaveText.EditLeave,
            Content = Forms.Stack(
                Forms.Columns(staff.Field, type.Field),
                Forms.Columns(from.Field, to.Field),
                Forms.Note(LeaveText.DaysNote.For(language)),
                balance,
                reason.Field,
                photoPanel,
                error),
            PrimaryText = CommonText.Save,
            Width = 620,
            OnPrimary = async () =>
            {
                error.Visibility = Visibility.Collapsed;
                var staffId = Forms.Selected<object>(staff.Box) as int?;
                var first = from.Box.SelectedDate is { } f ? DateOnly.FromDateTime(f) : (DateOnly?)null;
                var last = to.Box.SelectedDate is { } t ? DateOnly.FromDateTime(t) : (DateOnly?)null;
                var (fromError, toError) = HrChecks.DayRange(first, last);
                var leaveType = Forms.Selected<LeaveType>(type.Box);
                var sickError = HrChecks.SickLeave(leaveType, reason.Box.Text, photo is not null || leave?.HasAttachment == true);
                staff.Field.Error = staffId is null ? HrText.StaffRequired.For(language) : null;
                from.Field.Error = fromError?.For(language);
                to.Field.Error = toError?.For(language);
                reason.Field.Error = sickError?.For(language);
                if (staffId is not { } id || first is not { } a || last is not { } b || fromError is not null || toError is not null || sickError is not null)
                {
                    return false;
                }

                var request = new SaveLeaveRequest(id, leaveType, a, b, FormChecks.Optional(reason.Box.Text));
                LeaveDto saved;
                try
                {
                    saved = leave is null
                        ? await Context.Api.CreateLeaveAsync(request).ConfigureAwait(true)
                        : await Context.Api.UpdateLeaveAsync(leave.Id, request).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    error.Text = HrErrors.Describe(ex, language);
                    error.Visibility = Visibility.Visible;
                    return false;
                }

                if (photo is not null && photoType is not null)
                {
                    try
                    {
                        await Context.Api.UploadLeaveAttachmentAsync(saved.Id, photo, photoType).ConfigureAwait(true);
                    }
#pragma warning disable CA1031 // The leave is saved; the photo failure is reported and can be attached again.
                    catch (Exception ex)
#pragma warning restore CA1031
                    {
                        Context.Ui.Toast(LeaveText.PhotoUploadFailed.Format(language, HrErrors.Describe(ex, language)), ToastKind.Warning);
                    }
                }

                Context.Ui.Toast(LeaveText.LeaveSaved);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>The photo of the medical report.</summary>
    private async Task ShowPhotoAsync(LeaveDto leave)
    {
        var language = Context.Language;
        var bytes = await Context.Api.GetLeaveAttachmentAsync(leave.Id).ConfigureAwait(true);
        FrameworkElement content;
        if (Images.FromBytes(bytes, 900) is { } image)
        {
            var picture = new Image { Source = image, Stretch = Stretch.Uniform, MaxHeight = 420, HorizontalAlignment = HorizontalAlignment.Center };
            content = new Border { Child = picture, CornerRadius = new CornerRadius(12), ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Center };
        }
        else
        {
            content = Forms.Note(LeaveText.PhotoMissing.For(language));
        }

        var detail = Forms.Note(BidiText.FixNumbers(
            HrText.ByAt.Format(
                language,
                HrText.LeaveName(leave.Type).For(language),
                leave.From == leave.To ? DateText.ShortDate(leave.From, language) : HrFormat.DateRange(leave.From, leave.To, language)),
            language) + (string.IsNullOrWhiteSpace(leave.Reason) ? "" : " · " + leave.Reason));
        var title = LeaveText.PhotoTitle.Format(language, leave.StaffName);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = new LocalText(title, title),
            Content = Forms.Stack(detail, content),
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 640,
        }).ConfigureAwait(true);
    }

    /// <summary>Justified (nothing deducted) or not (one day deducted, a reminder on the Penalties page), with a note.</summary>
    private async Task ReviewAsync(AbsenceDto absence)
    {
        var language = Context.Language;
        var amount = absence.Deduction > 0 ? absence.Deduction : DayValue(absence);
        var (choices, options) = HrForms.Segmented("AbsenceReview", LeaveText.Justified, LeaveText.Unjustified);
        var (justified, unjustified) = (options[0], options[1]);
        var effect = Forms.Note("");
        if (absence.IsReviewed && absence.IsJustified)
        {
            justified.IsChecked = true;
        }
        else if (absence.IsReviewed)
        {
            unjustified.IsChecked = true;
        }

        var note = Forms.MultiLine(LeaveText.JustificationLabel, absence.Justification, 300);
        var notice = Forms.Note(LeaveText.UnjustifiedNotice.For(language));
        notice.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Warning");
        void Update()
        {
            notice.Visibility = justified.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
            effect.Text = justified.IsChecked == true ? LeaveText.JustifiedOption.For(language)
                : amount > 0 ? BidiText.FixNumbers(LeaveText.UnjustifiedOption.Format(language, Money.Format(absence.Currency, amount, language)), language)
                : LeaveText.UnjustifiedOptionNoAmount.For(language);
        }

        justified.Checked += (_, _) => Update();
        unjustified.Checked += (_, _) => Update();
        Update();
        var error = Forms.Note("");
        error.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Bad");
        error.Visibility = Visibility.Collapsed;

        var title = LeaveText.ReviewTitle.Format(language, absence.StaffName, DateText.ShortDate(absence.Date, language));
        var message = BidiText.FixNumbers(LeaveText.ReviewText.Format(language, HrFormat.Minutes(absence.ScheduledMinutes, language)), language);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = new LocalText(title, title),
            Message = new LocalText(message, message),
            Content = Forms.Stack(choices, effect, notice, note.Field, error),
            PrimaryText = CommonText.Save,
            Width = 580,
            OnPrimary = async () =>
            {
                if (justified.IsChecked != true && unjustified.IsChecked != true)
                {
                    error.Text = LeaveText.ChooseOne.For(language);
                    error.Visibility = Visibility.Visible;
                    return false;
                }

                try
                {
                    await Context.Api.SetAbsenceJustificationAsync(
                        absence.StaffId, absence.Date, new JustifyAbsenceRequest(justified.IsChecked == true, FormChecks.Optional(note.Box.Text))).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    error.Text = HrErrors.Describe(ex, language);
                    error.Visibility = Visibility.Visible;
                    return false;
                }

                Context.Ui.Toast(LeaveText.ReviewSaved);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>A justified absence shows 0 as its deduction; the dialog still shows what a day is worth (the others' rate).</summary>
    private decimal DayValue(AbsenceDto absence) =>
        absences.FirstOrDefault(a => a.StaffId == absence.StaffId && !a.IsJustified && a.ScheduledMinutes == absence.ScheduledMinutes)?.Deduction ?? 0m;

    private async Task RunAsync(Func<Task> work)
    {
        try
        {
            await work().ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private async void OnSectionChecked(object sender, RoutedEventArgs e)
    {
        if (LeaveSection is null || BalancesSection is null || AbsencesSection is null || PeriodA is null)
        {
            return; // during InitializeComponent
        }

        LeaveSection.Visibility = LeaveTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        BalancesSection.Visibility = BalancesTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AbsencesSection.Visibility = AbsencesTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        LabelPeriods();
        if (IsLoaded)
        {
            await RunAsync(() => LoadAsync(CancellationToken.None)).ConfigureAwait(true);
        }
    }

    private async void OnPeriodChecked(object sender, RoutedEventArgs e)
    {
        if (IsLoaded)
        {
            await RunAsync(() => LoadAsync(CancellationToken.None)).ConfigureAwait(true);
        }
    }

    private async void OnStaffFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!filling && IsLoaded)
        {
            await RunAsync(() => LoadAsync(CancellationToken.None)).ConfigureAwait(true);
        }
    }

    private void OnNotReviewedChanged(object sender, RoutedEventArgs e)
    {
        if (AbsencesGrid is not null)
        {
            Show();
        }
    }

    private async void OnAddLeaveClick(object sender, RoutedEventArgs e) => await EditAsync(null).ConfigureAwait(true);

    private async void OnEditLeaveClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: LeaveRowView row })
        {
            await EditAsync(row.Leave).ConfigureAwait(true);
        }
    }

    private async void OnLeaveDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (LeaveGrid.SelectedItem is LeaveRowView row)
        {
            await EditAsync(row.Leave).ConfigureAwait(true);
        }
    }

    private async void OnDeleteLeaveClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: LeaveRowView row }
            || !await Context.Ui.ConfirmAsync(LeaveText.DeleteTitle, LeaveText.DeleteText, HrText.Delete, danger: true).ConfigureAwait(true))
        {
            return;
        }

        await RunAsync(async () =>
        {
            await Context.Api.DeleteLeaveAsync(row.Leave.Id).ConfigureAwait(true);
            Context.Ui.Toast(LeaveText.Deleted);
            await LoadAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    private async void OnPhotoClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: LeaveRowView row })
        {
            await RunAsync(() => ShowPhotoAsync(row.Leave)).ConfigureAwait(true);
        }
    }

    private async void OnReviewClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: AbsenceRowView row })
        {
            await ReviewAsync(row.Absence).ConfigureAwait(true);
        }
    }

    private async void OnAbsenceDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (AbsencesGrid.SelectedItem is AbsenceRowView row)
        {
            await ReviewAsync(row.Absence).ConfigureAwait(true);
        }
    }

    /// <summary>A leave row.</summary>
    public sealed record LeaveRowView(
        LeaveDto Leave,
        string Name,
        FlowDirection NameFlow,
        string By,
        string TypeText,
        PillTone Tone,
        string Reason,
        string Dates,
        string Days,
        Visibility PhotoVisibility);

    /// <summary>A balance row.</summary>
    public sealed record BalanceRowView(
        string Name,
        FlowDirection NameFlow,
        string Entitled,
        string EntitledHow,
        string Used,
        string Left,
        PillTone LeftTone,
        string Sick,
        string Unpaid);

    /// <summary>An absence row.</summary>
    public sealed record AbsenceRowView(
        AbsenceDto Absence,
        string Date,
        string Weekday,
        string Name,
        FlowDirection NameFlow,
        string Planned,
        string StatusText,
        PillTone Tone,
        string Justification,
        string Deduction,
        string PenaltyNote);
}
