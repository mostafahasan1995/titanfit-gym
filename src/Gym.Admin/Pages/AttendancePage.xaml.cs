using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

public static class AttendanceText
{
    public static LocalText TabDays { get; } = new("Days", "الأيام");

    public static LocalText TabMonth { get; } = new("Month", "الشهر");

    public static LocalText TabCorrections { get; } = new("Corrections", "التصحيحات");

    public static LocalText AddPunch { get; } = new("Add punch", "إضافة بصمة");

    public static LocalText AddPunchThisDay { get; } = new("Add a punch this day", "إضافة بصمة لهذا اليوم");

    public static LocalText InNow { get; } = new("In now", "موجود الآن");

    public static LocalText NotHereYet { get; } = new("Expected, not here yet", "متوقَّع ولم يصل بعد");

    public static LocalText LateToday { get; } = new("Late today", "متأخر اليوم");

    public static LocalText MissingOutEarlier { get; } = new("No \"out\" on an earlier day", "بلا خروج في يوم سابق");

    public static LocalText LatestPunches { get; } = new("Latest punches", "آخر البصمات");

    public static LocalText Left { get; } = new("Came and left", "حضر وغادر");

    public static LocalText NobodyIn { get; } = new("Nobody is in right now.", "لا أحد موجود الآن.");

    public static LocalText EveryoneHere { get; } = new("Everyone expected today has come.", "وصل كل المتوقَّعين اليوم.");

    public static LocalText NobodyLate { get; } = new("Nobody was late today.", "لم يتأخر أحد اليوم.");

    public static LocalText NoMissingOut { get; } = new("Every earlier day has its \"out\".", "كل الأيام السابقة فيها تسجيل خروج.");

    public static LocalText NoPunchesToday { get; } = new("No punches yet today.", "لا بصمات اليوم بعد.");

    public static LocalText NobodyLeft { get; } = new("Nobody has left yet.", "لم يغادر أحد بعد.");

    public static LocalText InSince { get; } = new("In since {0} · {1}", "موجود منذ {0} · {1}");

    public static LocalText ShiftStarts { get; } = new("Shift {0}", "الوردية {0}");

    public static LocalText Overdue { get; } = new("Shift started", "بدأت الوردية");

    public static LocalText LateBy { get; } = new("Came {0} · shift {1}", "وصل {0} · الوردية {1}");

    public static LocalText MissingOutDetail { get; } = new("{0} · in {1}", "{0} · دخل {1}");

    public static LocalText LeftDetail { get; } = new("{0} · worked {1}", "{0} · عمل {1}");

    public static LocalText AddOut { get; } = new("Add the out", "إضافة الخروج");

    public static LocalText PunchDetail { get; } = new("{0} · {1}", "{0} · {1}");

    public static LocalText IssuesOnly { get; } = new("Issues only", "المشاكل فقط");

    public static LocalText InOut { get; } = new("In → out", "دخول ← خروج");

    public static LocalText InOutValue { get; } = new("{0} → {1}", "{0} ← {1}");

    public static LocalText WorkedValue { get; } = new("Worked {0}", "عمل {0}");

    public static LocalText NoIssuesTitle { get; } = new("No issues", "لا توجد مشاكل");

    public static LocalText Punches { get; } = new("Punches", "البصمات");

    public static LocalText NoPunches { get; } = new("No punches this day.", "لا بصمات في هذا اليوم.");

    public static LocalText Move { get; } = new("Move", "تعديل الوقت");

    public static LocalText Remove { get; } = new("Remove", "إلغاء");

    public static LocalText SelectDay { get; } = new("Choose a day", "اختر يومًا");

    public static LocalText SelectDayText { get; } = new("Its punches show here, to add, move or remove one.", "تظهر هنا بصماته لإضافة بصمة أو تعديلها أو إلغائها.");

    public static LocalText DayFigures { get; } = new(
        "Shift {0} · worked {1} · late {2} · early leave {3} · overtime {4}",
        "الوردية {0} · عمل {1} · تأخر {2} · خروج مبكر {3} · إضافي {4}");

    public static LocalText ManualNote { get; } = new("Note: {0} ({1})", "ملاحظة: {0} ({1})");

    public static LocalText MonthLabel { get; } = new("Month", "الشهر");

    public static LocalText MonthSummary { get; } = new(
        "{0} – {1} · {2} staff · {3} with fewer hours than the target",
        "{0} – {1} · {2} موظف · {3} بساعات أقل من المطلوب");

    public static LocalText WorkedTarget { get; } = new("Worked / target", "العمل / المطلوب");

    public static LocalText TargetValue { get; } = new("of {0}", "من {0}");

    public static LocalText LateEarly { get; } = new("Late / early", "تأخر / مبكر");

    public static LocalText EarlyValue { get; } = new("early {0}", "مبكر {0}");

    public static LocalText PaidValue { get; } = new("paid {0}", "مدفوع {0}");

    public static LocalText WaitingValue { get; } = new("waiting {0}", "بانتظار {0}");

    public static LocalText AbsenceLeave { get; } = new("Absent / leave", "غياب / إجازة");

    public static LocalText AbsencesValue { get; } = new("{0} absent · {1} unjustified", "{0} غياب · {1} بلا مبرر");

    public static LocalText LeaveValue { get; } = new("leave {0}", "إجازة {0}");

    public static LocalText Notices { get; } = new("Notice", "تنبيه");

    public static LocalText FewerHours { get; } = new("Fewer hours", "ساعات أقل");

    public static LocalText ShortBy { get; } = new("{0} short", "ناقص {0}");

    public static LocalText OnTarget { get; } = new("On target", "ضمن المطلوب");

    public static LocalText MissingOutsValue { get; } = new("{0} days without an out", "{0} أيام بلا خروج");

    public static LocalText AbsentCount { get; } = new("{0} absent", "{0} غياب");

    public static LocalText UnjustifiedCount { get; } = new("{0} not justified", "{0} بلا مبرر");

    public static LocalText CorrectionsTitle { get; } = new("Corrections log", "سجل التصحيحات");

    public static LocalText CorrectionsHint { get; } = new(
        "Every punch added, moved or removed by hand, with the note. A removed punch is kept here.",
        "كل بصمة أُضيفت أو عُدّلت أو أُلغيت يدويًا مع ملاحظتها. البصمة الملغاة تبقى هنا.");

    public static LocalText When { get; } = new("When", "متى");

    public static LocalText Change { get; } = new("Change", "التغيير");

    public static LocalText Before { get; } = new("was {0}", "كانت {0}");

    public static LocalText After { get; } = new("now {0}", "صارت {0}");

    public static LocalText BeforeAfter { get; } = new("{0} → {1}", "{0} ← {1}");

    public static LocalText AddTitle { get; } = new("Add a punch", "إضافة بصمة");

    public static LocalText AddText { get; } = new(
        "For a forgotten scan, e.g. the missing \"out\". In or out is worked out from the day's punches in time order.",
        "لبصمة منسية، مثل الخروج الناقص. يُحدَّد الدخول أو الخروج من ترتيب بصمات اليوم.");

    public static LocalText MoveTitle { get; } = new("Move the punch of {0}", "تعديل وقت بصمة {0}");

    public static LocalText MoveText { get; } = new("Now: {0}", "الآن: {0}");

    public static LocalText VoidTitle { get; } = new("Remove the punch of {0}?", "إلغاء بصمة {0}؟");

    public static LocalText VoidText { get; } = new(
        "{0}. The punch stops counting; it stays in the corrections log.",
        "{0}. لا تُحتسب البصمة بعد الآن؛ وتبقى في سجل التصحيحات.");

    public static LocalText Added { get; } = new("Punch added.", "أُضيفت البصمة.");

    public static LocalText Moved { get; } = new("Punch moved.", "عُدّل وقت البصمة.");

    public static LocalText Removed { get; } = new("Punch removed.", "أُلغيت البصمة.");
}

/// <summary>A row of the today board (Action: e.g. "Add the out" for a missing out).</summary>
public sealed record BoardRow(
    string Name,
    FlowDirection NameFlow,
    string Detail,
    string Chip,
    PillTone Tone,
    Visibility ChipVisibility,
    string ActionText,
    Visibility ActionVisibility,
    AttendanceDayDto? Day);

/// <summary>Staff attendance (H1): today (live), days and corrections, month summary, corrections log.</summary>
public partial class AttendancePage : PageView
{
    private readonly DispatcherTimer refreshSoon;
    private IReadOnlyList<EmployeeDto> employees = [];
    private IReadOnlyList<AttendanceDayDto> days = [];
    private IReadOnlyList<OvertimeDayDto> daysOvertime = [];
    private AttendanceDayDto? selectedDay;
    private TodayBoard? board;
    private AttendanceTodayDto? today;
    private AttendanceMonthDto? month;
    private IReadOnlyList<OvertimeDayDto> monthOvertime = [];
    private IReadOnlyList<PunchCorrectionDto> corrections = [];
    private bool loadingToday;
    private bool fillingFilters;
    private int daysVersion;
    private int monthVersion;

    public AttendancePage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        refreshSoon = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        refreshSoon.Tick += async (_, _) =>
        {
            refreshSoon.Stop();
            await RefreshAsync().ConfigureAwait(true);
        };
        Loaded += (_, _) => Context.Live.StaffPunched += OnStaffPunched;
        Unloaded += (_, _) =>
        {
            Context.Live.StaffPunched -= OnStaffPunched;
            refreshSoon.Stop();
        };
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        employees = await Context.Api.GetEmployeesAsync(includeInactive: false, ct: cancellationToken).ConfigureAwait(true);
        FillFilters();
        await LoadTodayAsync(cancellationToken).ConfigureAwait(true);
        if (DaysTab.IsChecked == true)
        {
            await LoadDaysAsync(cancellationToken).ConfigureAwait(true);
        }
        else if (MonthTab.IsChecked == true)
        {
            await LoadMonthAsync(cancellationToken).ConfigureAwait(true);
        }
        else if (CorrectionsTab.IsChecked == true)
        {
            await LoadCorrectionsAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    public override void OnLanguageChanged()
    {
        FillFilters();
        ShowToday();
        ShowDays();
        ShowMonth();
        ShowCorrections();
    }

    // Smoke screenshots

    /// <summary>The days of last month with issues only, the first missing out selected.</summary>
    internal async Task ShowIssuesForSmokeAsync()
    {
        IssuesBox.IsChecked = true;
        LastMonthButton.IsChecked = true;
        DaysTab.IsChecked = true;
        await LoadDaysAsync(CancellationToken.None).ConfigureAwait(true);
        SelectDay(days.FirstOrDefault(d => d.MissingOut) ?? days.FirstOrDefault());
    }

    /// <summary>Last month's summary per employee.</summary>
    internal async Task ShowMonthForSmokeAsync()
    {
        MonthTab.IsChecked = true;
        MonthPicker.SelectedIndex = Math.Min(1, MonthPicker.Items.Count - 1);
        await LoadMonthAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>The corrections log.</summary>
    internal async Task ShowCorrectionsForSmokeAsync()
    {
        CorrectionsTab.IsChecked = true;
        await LoadCorrectionsAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>The manual punch dialog for the latest missing out (not awaited: the dialog stays open).</summary>
    internal void AddPunchForSmoke()
    {
        var missing = board?.MissingOutEarlier.FirstOrDefault();
        _ = AddPunchAsync(missing, missing is null ? null : OutTime(missing));
    }

    /// <summary>The move dialog of a punch of the selected day.</summary>
    internal async Task MovePunchForSmokeAsync()
    {
        await ShowIssuesForSmokeAsync().ConfigureAwait(true);
        if (selectedDay?.Punches.FirstOrDefault() is { } punch)
        {
            _ = MoveAsync(punch);
        }
    }

    private void FillFilters()
    {
        var language = Context.Language;
        fillingFilters = true;
        var staffId = Forms.Selected<object>(StaffFilter) as int?;
        StaffFilter.ItemsSource = new List<Choice> { new(null, HrText.AllStaff.For(language)) }
            .Concat(employees.OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture).Select(e => new Choice(e.Staff.Id, e.Staff.FullName)))
            .ToList();
        StaffFilter.SelectedItem = StaffFilter.Items.OfType<Choice>().FirstOrDefault(c => Equals(c.Value, staffId)) ?? StaffFilter.Items.OfType<Choice>().First();

        var monthIndex = Math.Max(0, MonthPicker.SelectedIndex);
        var first = HrFormat.MonthStart(Today);
        MonthPicker.ItemsSource = Enumerable.Range(0, 12)
            .Select(i => first.AddMonths(-i))
            .Select(m => new Choice(m, DateText.Month(m.Year, m.Month, language)))
            .ToList();
        MonthPicker.SelectedIndex = monthIndex;
        fillingFilters = false;
    }

    // 1. Today

    private async Task LoadTodayAsync(CancellationToken cancellationToken)
    {
        var date = Today;
        var todayDays = await Context.Api.GetAttendanceDaysAsync(date, date, ct: cancellationToken).ConfigureAwait(true);
        var earlier = await Context.Api.GetAttendanceDaysAsync(date.AddDays(-31), date.AddDays(-1), issuesOnly: true, ct: cancellationToken).ConfigureAwait(true);
        today = await Context.Api.GetAttendanceTodayAsync(cancellationToken).ConfigureAwait(true);
        board = AttendanceLogic.Today(todayDays, earlier, date);
        ShowToday();
    }

    private void ShowToday()
    {
        if (board is not { } b)
        {
            return;
        }

        var language = Context.Language;
        var now = TimeOnly.FromDateTime(DateTime.Now);
        InNowCount.Text = NumberText.Format(b.InNow.Count);
        NotHereCount.Text = NumberText.Format(b.NotArrived.Count);
        LateCount.Text = NumberText.Format(b.Late.Count);
        MissingCount.Text = NumberText.Format(b.MissingOutEarlier.Count);

        Fill(InNowList, InNowEmpty, b.InNow.Select(d => Row(
            d,
            AttendanceText.InSince.Format(language, d.FirstIn is { } at ? HrFormat.LocalTime(LastIn(d) ?? at) : "", ShiftText(d, language)),
            d.LateMinutes > 0 ? HrText.IssueLate.Format(language, HrFormat.Minutes(d.LateMinutes, language)) : "",
            PillTone.Warning)));
        Fill(NotHereList, NotHereEmpty, b.NotArrived.Select(d => Row(
            d,
            AttendanceText.ShiftStarts.Format(language, ShiftText(d, language)),
            AttendanceLogic.IsOverdue(d, now) ? AttendanceText.Overdue.For(language) : "",
            PillTone.Bad)));
        Fill(LateList, LateEmpty, b.Late.Select(d => Row(
            d,
            AttendanceText.LateBy.Format(language, d.FirstIn is { } at ? HrFormat.LocalTime(at) : "", ShiftText(d, language)),
            HrText.IssueLate.Format(language, HrFormat.Minutes(d.LateMinutes, language)),
            PillTone.Warning)));
        Fill(MissingList, MissingEmpty, b.MissingOutEarlier.Select(d => Row(
            d,
            AttendanceText.MissingOutDetail.Format(language, DateText.ShortDate(d.Date, language), d.FirstIn is { } at ? HrFormat.LocalTime(LastIn(d) ?? at) : ""),
            "",
            PillTone.Bad,
            AttendanceText.AddOut.For(language))));
        Fill(LeftList, LeftEmpty, b.Left.Select(d => Row(
            d,
            AttendanceText.LeftDetail.Format(
                language,
                HrText.Range.Format(language, d.FirstIn is { } a ? HrFormat.LocalTime(a) : "", d.LastOut is { } o ? HrFormat.LocalTime(o) : ""),
                HrFormat.Minutes(d.WorkedMinutes, language)),
            d.EarlyLeaveMinutes > 0 ? HrText.IssueEarly.Format(language, HrFormat.Minutes(d.EarlyLeaveMinutes, language)) : "",
            PillTone.Warning)));
        Fill(RecentList, RecentEmpty, (today?.Recent ?? Array.Empty<PunchDto>()).Take(12).Select(p => new BoardRow(
            p.StaffName,
            NameFlow(p.StaffName),
            BidiText.FixNumbers(AttendanceText.PunchDetail.Format(language, HrFormat.LocalTime(p.At), HrText.MethodName(p.Method).For(language)), language),
            HrText.DirectionName(p.Direction).For(language),
            p.Direction == PunchDirection.In ? PillTone.Good : PillTone.Neutral,
            Visibility.Visible,
            "",
            Visibility.Collapsed,
            null)));
    }

    private static DateTime? LastIn(AttendanceDayDto day) => day.Punches.LastOrDefault(p => p.Direction == PunchDirection.In)?.At;

    /// <summary>A name with Arabic letters follows the page; any other is left-to-right (like <see cref="BidiText.SetText"/>).</summary>
    private static FlowDirection NameFlow(string name) => BidiText.HasRtl(name) ? UiLanguage.Current.ToFlowDirection() : FlowDirection.LeftToRight;

    private static string ShiftText(AttendanceDayDto day, AppLanguage language) =>
        day.ShiftStart is { } s && day.ShiftEnd is { } e ? HrFormat.TimeRange(s, e, language) : HrText.NoShift.For(language);

    private static BoardRow Row(AttendanceDayDto day, string detail, string chip, PillTone tone, string action = "") => new(
        day.StaffName,
        NameFlow(day.StaffName),
        BidiText.FixNumbers(detail, UiLanguage.Current),
        chip,
        tone,
        chip.Length == 0 ? Visibility.Collapsed : Visibility.Visible,
        action,
        action.Length == 0 ? Visibility.Collapsed : Visibility.Visible,
        day);

    private static void Fill(ItemsControl list, TextBlock empty, IEnumerable<BoardRow> rows)
    {
        var items = rows.ToList();
        list.ItemsSource = items;
        empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The time offered for a missing "out": the shift end, else one minute after the last punch.</summary>
    private static TimeOnly? OutTime(AttendanceDayDto day) =>
        day.ShiftEnd ?? (day.Punches.LastOrDefault() is { } last ? HrFormat.LocalTimeOf(last.At).AddMinutes(1) : null);

    private void OnStaffPunched(PunchDto punch) => Dispatcher.InvokeAsync(() =>
    {
        refreshSoon.Stop();
        refreshSoon.Start();
    });

    private async Task RefreshAsync()
    {
        if (loadingToday || !IsLoaded)
        {
            return;
        }

        loadingToday = true;
        try
        {
            await LoadTodayAsync(CancellationToken.None).ConfigureAwait(true);
            if (DaysTab.IsChecked == true)
            {
                await LoadDaysAsync(CancellationToken.None).ConfigureAwait(true);
            }
        }
#pragma warning disable CA1031 // A failed live refresh keeps the last board; the header shows the connection state.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
        finally
        {
            loadingToday = false;
        }
    }

    // 2. Days

    private (DateOnly From, DateOnly To) DaysRange()
    {
        var date = Today;
        if (LastMonthButton.IsChecked == true)
        {
            var first = HrFormat.MonthStart(date).AddMonths(-1);
            return (first, HrFormat.MonthEnd(first));
        }

        return MonthButton.IsChecked == true ? (HrFormat.MonthStart(date), date) : (HrFormat.WeekStart(date), date);
    }

    private async Task LoadDaysAsync(CancellationToken cancellationToken)
    {
        var mine = ++daysVersion;
        var (from, to) = DaysRange();
        var staffId = Forms.Selected<object>(StaffFilter) as int?;
        var loaded = await Context.Api.GetAttendanceDaysAsync(from, to, staffId, ct: cancellationToken).ConfigureAwait(true);
        var overtime = await Context.Api.GetOvertimeAsync(from, to, staffId, cancellationToken).ConfigureAwait(true);
        if (mine != daysVersion)
        {
            return; // a newer load (another period or staff member) is on its way
        }

        (days, daysOvertime) = (loaded, overtime);
        ShowDays();
    }

    private void ShowDays()
    {
        var language = Context.Language;
        var waiting = AttendanceLogic.Waiting(daysOvertime);
        var shown = days.Where(d => d.Status is not (AttendanceDayStatus.NotEmployed or AttendanceDayStatus.Upcoming) || d.Punches.Count > 0);
        if (IssuesBox.IsChecked == true)
        {
            shown = AttendanceLogic.IssuesOnly(shown, daysOvertime);
        }

        var rows = shown
            .OrderByDescending(d => d.Date).ThenBy(d => d.StaffName, StringComparer.CurrentCulture)
            .Select(d => DayRow(d, AttendanceLogic.IssuesOf(d, waiting.Contains((d.StaffId, d.Date))), language))
            .ToList();
        DaysGrid.ItemsSource = rows;
        DaysEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var keep = selectedDay is { } current ? rows.FirstOrDefault(r => r.Day.StaffId == current.StaffId && r.Day.Date == current.Date) : null;
        SelectDay(keep?.Day ?? rows.FirstOrDefault()?.Day);
    }

    private static DayRowView DayRow(AttendanceDayDto d, DayIssues issues, AppLanguage language)
    {
        var inText = d.FirstIn is { } a ? HrFormat.LocalTime(a) : AdminText.Dash.For(language);
        var outText = d.LastOut is { } o && !d.MissingOut ? HrFormat.LocalTime(o) : AdminText.Dash.For(language);
        var (tone, status) = StatusOf(d);
        return new DayRowView(
            d,
            HrFormat.DayMonth(d.Date, language),
            HrText.DayName(d.Date.DayOfWeek).For(language),
            d.StaffName,
            NameFlow(d.StaffName),
            ShiftText(d, language),
            d.Punches.Count == 0 ? AdminText.Dash.For(language) : BidiText.FixNumbers(AttendanceText.InOutValue.Format(language, inText, outText), language),
            d.WorkedMinutes > 0 ? HrFormat.Minutes(d.WorkedMinutes, language) : "",
            status.For(language),
            tone,
            IssuesText(d, issues, language));
    }

    private static (PillTone Tone, LocalText Text) StatusOf(AttendanceDayDto d)
    {
        if (d.Date == Today && d.Punches.Count % 2 == 1)
        {
            return (PillTone.Info, AttendanceText.InNow);
        }

        return d.Status switch
        {
            AttendanceDayStatus.Present => (PillTone.Good, HrText.StatusPresent),
            AttendanceDayStatus.MissingOut => (PillTone.Bad, HrText.StatusMissingOut),
            AttendanceDayStatus.Absent => (PillTone.Bad, HrText.StatusAbsent),
            AttendanceDayStatus.Leave => (PillTone.Gold, d.Leave is { } leave ? HrText.LeaveName(leave) : HrText.StatusLeave),
            _ => (PillTone.Neutral, HrText.StatusName(d.Status)),
        };
    }

    private static string IssuesText(AttendanceDayDto d, DayIssues issues, AppLanguage language)
    {
        var parts = new List<string>();
        if (issues.HasFlag(DayIssues.Late))
        {
            parts.Add(HrText.IssueLate.Format(language, HrFormat.Minutes(d.LateMinutes, language)));
        }

        if (issues.HasFlag(DayIssues.EarlyLeave))
        {
            parts.Add(HrText.IssueEarly.Format(language, HrFormat.Minutes(d.EarlyLeaveMinutes, language)));
        }

        if (issues.HasFlag(DayIssues.OvertimeWaiting))
        {
            parts.Add(HrText.IssueOvertimeWaiting.For(language));
        }
        else if (d.OvertimeMinutes > 0)
        {
            parts.Add(HrText.IssueOvertime.Format(language, HrFormat.Minutes(d.OvertimeMinutes, language)));
        }

        return BidiText.FixNumbers(string.Join(" · ", parts), language);
    }

    private void SelectDay(AttendanceDayDto? day)
    {
        selectedDay = day;
        if (DaysGrid.ItemsSource is IEnumerable<DayRowView> rows)
        {
            var row = day is null ? null : rows.FirstOrDefault(r => r.Day.StaffId == day.StaffId && r.Day.Date == day.Date);
            if (!ReferenceEquals(DaysGrid.SelectedItem, row))
            {
                DaysGrid.SelectedItem = row;
            }

            if (row is not null)
            {
                DaysGrid.ScrollIntoView(row);
            }
        }

        ShowDayDetail();
    }

    private void ShowDayDetail()
    {
        var day = selectedDay;
        NoDay.Visibility = day is null ? Visibility.Visible : Visibility.Collapsed;
        DayPanel.Visibility = day is null ? Visibility.Collapsed : Visibility.Visible;
        if (day is null)
        {
            return;
        }

        var language = Context.Language;
        BidiText.SetText(DayName, day.StaffName);
        DayDate.Text = DateText.LongDate(day.Date.ToDateTime(TimeOnly.MinValue), language);
        var (tone, status) = StatusOf(day);
        DayStatus.Tone = tone;
        DayStatus.Text = status.For(language);
        DayFigures.Text = BidiText.FixNumbers(
            AttendanceText.DayFigures.Format(
                language,
                ShiftText(day, language),
                HrFormat.Minutes(day.WorkedMinutes, language),
                HrFormat.MinutesOrDash(day.LateMinutes, language),
                HrFormat.MinutesOrDash(day.EarlyLeaveMinutes, language),
                HrFormat.MinutesOrDash(day.OvertimeMinutes, language)),
            language);
        var punches = day.Punches.OrderBy(p => p.At).Select(p => new PunchRowView(
            p,
            HrFormat.LocalTime(p.At),
            HrText.DirectionName(p.Direction).For(language),
            p.IsManual || p.Method == PunchMethod.Manual
                ? HrText.MethodName(PunchMethod.Manual).For(language)
                : BidiText.FixNumbers(AttendanceText.PunchDetail.Format(language, HrText.MethodName(p.Method).For(language), p.Station), language),
            p.Note is { Length: > 0 } note ? AttendanceText.ManualNote.Format(language, note, p.EnteredBy ?? "") : "",
            p.Note is { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed)).ToList();
        PunchList.ItemsSource = punches;
        NoPunches.Visibility = punches.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // 3. Month

    private async Task LoadMonthAsync(CancellationToken cancellationToken)
    {
        var chosen = Forms.Selected<DateOnly>(MonthPicker);
        if (chosen == default)
        {
            chosen = HrFormat.MonthStart(Today);
        }

        var mine = ++monthVersion;
        var loaded = await Context.Api.GetAttendanceMonthAsync(chosen.Year, chosen.Month, cancellationToken).ConfigureAwait(true);
        var overtime = await Context.Api.GetOvertimeAsync(loaded.From, loaded.To, ct: cancellationToken).ConfigureAwait(true);
        if (mine != monthVersion)
        {
            return;
        }

        (month, monthOvertime) = (loaded, overtime);
        ShowMonth();
    }

    private void ShowMonth()
    {
        if (month is not { } m)
        {
            return;
        }

        var language = Context.Language;
        MonthSummary.Text = BidiText.FixNumbers(
            AttendanceText.MonthSummary.Format(
                language,
                DateText.ShortDate(m.From, language),
                DateText.ShortDate(m.To, language),
                NumberText.Format(m.Rows.Count),
                NumberText.Format(m.Rows.Count(AttendanceLogic.FewerHours))),
            language);
        MonthGrid.ItemsSource = m.Rows.Select(r =>
        {
            var fewer = AttendanceLogic.FewerHours(r);
            var waitingMinutes = AttendanceLogic.WaitingMinutes(monthOvertime, r.StaffId);
            return new MonthRowView(
                r.StaffName,
                NameFlow(r.StaffName),
                HrFormat.Name(r.PositionNameEn, r.PositionNameAr, language) is { Length: > 0 } position ? position : HrText.NoPosition.For(language),
                HrFormat.Minutes(r.WorkedMinutes, language),
                BidiText.FixNumbers(AttendanceText.TargetValue.Format(language, HrFormat.Minutes(r.TargetMinutes, language)), language),
                HrFormat.MinutesOrDash(r.LateMinutes, language),
                r.EarlyLeaveMinutes > 0 ? BidiText.FixNumbers(AttendanceText.EarlyValue.Format(language, HrFormat.Minutes(r.EarlyLeaveMinutes, language)), language) : "",
                r.PaidOvertimeMinutes > 0
                    ? BidiText.FixNumbers(AttendanceText.PaidValue.Format(language, HrFormat.Minutes(r.PaidOvertimeMinutes, language)), language)
                    : AdminText.Dash.For(language),
                waitingMinutes > 0 ? BidiText.FixNumbers(AttendanceText.WaitingValue.Format(language, HrFormat.Minutes(waitingMinutes, language)), language) : "",
                r.Absences > 0 ? BidiText.FixNumbers(AttendanceText.AbsentCount.Format(language, NumberText.Format(r.Absences)), language) : AdminText.Dash.For(language),
                AbsenceCaption(r, language),
                (fewer ? AttendanceText.FewerHours : AttendanceText.OnTarget).For(language),
                fewer ? PillTone.Warning : PillTone.Good,
                NoticeCaption(r, fewer, language),
                fewer || r.MissingOuts > 0 ? Visibility.Visible : Visibility.Collapsed);
        }).ToList();
    }

    /// <summary>"1 not justified · leave 2 days" (the parts that are not 0).</summary>
    private static string AbsenceCaption(AttendanceMonthRowDto r, AppLanguage language)
    {
        var parts = new List<string>();
        if (r.UnjustifiedAbsences > 0)
        {
            parts.Add(AttendanceText.UnjustifiedCount.Format(language, NumberText.Format(r.UnjustifiedAbsences)));
        }

        if (r.LeaveDays > 0)
        {
            parts.Add(AttendanceText.LeaveValue.Format(language, HrFormat.Days(r.LeaveDays, language)));
        }

        return BidiText.FixNumbers(string.Join(" · ", parts), language);
    }

    /// <summary>"1 h 59 min short · 1 day without an out" (the parts that apply).</summary>
    private static string NoticeCaption(AttendanceMonthRowDto r, bool fewer, AppLanguage language)
    {
        var parts = new List<string>();
        if (fewer)
        {
            parts.Add(AttendanceText.ShortBy.Format(language, HrFormat.Minutes(r.ShortMinutes, language)));
        }

        if (r.MissingOuts > 0)
        {
            parts.Add(AttendanceText.MissingOutsValue.Format(language, NumberText.Format(r.MissingOuts)));
        }

        return BidiText.FixNumbers(string.Join(" · ", parts), language);
    }

    // 4. Corrections log

    private async Task LoadCorrectionsAsync(CancellationToken cancellationToken)
    {
        corrections = await Context.Api.GetPunchCorrectionsAsync(ct: cancellationToken).ConfigureAwait(true);
        ShowCorrections();
    }

    private void ShowCorrections()
    {
        var language = Context.Language;
        CorrectionsGrid.ItemsSource = corrections.Select(c => new CorrectionRowView(
            DateText.ShortDate(HrFormat.LocalDay(c.At), language),
            HrText.ByAt.Format(language, HrFormat.LocalTime(c.At), HrText.ByName.Format(language, c.By)),
            c.StaffName,
            NameFlow(c.StaffName),
            HrText.CorrectionName(c.Action).For(language),
            c.Action switch
            {
                PunchCorrectionAction.Added => PillTone.Good,
                PunchCorrectionAction.Moved => PillTone.Info,
                _ => PillTone.Bad,
            },
            BeforeAfter(c, language),
            c.Note)).ToList();
    }

    private static string BeforeAfter(PunchCorrectionDto c, AppLanguage language)
    {
        string When(DateTime at) => HrFormat.DayMonthTime(at, language);
        var text = c switch
        {
            { OldAt: { } old, NewAt: { } now } when HrFormat.LocalDay(old) == HrFormat.LocalDay(now) =>
                HrFormat.DayMonth(HrFormat.LocalDay(now), language) + " · "
                + AttendanceText.BeforeAfter.Format(language, HrFormat.LocalTime(old), HrFormat.LocalTime(now)),
            { OldAt: { } old, NewAt: { } now } => AttendanceText.BeforeAfter.Format(language, When(old), When(now)),
            { NewAt: { } added } => AttendanceText.After.Format(language, When(added)),
            { OldAt: { } removed } => AttendanceText.Before.Format(language, When(removed)),
            _ => "",
        };
        return BidiText.FixNumbers(text, language);
    }

    // Corrections

    private List<Choice> StaffChoices(AppLanguage language) =>
        [.. employees.OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture).Select(e => new Choice(e.Staff.Id, e.Staff.FullName))];

    private static (FormField Field, TextBox Box) NoteField(string? value = null) =>
        Forms.Text(HrText.NoteRequired, value, hint: HrText.NoteRequiredHint, maxLength: 300);

    /// <summary>Adds a punch (e.g. the missing "out") with a note.</summary>
    private async Task AddPunchAsync(AttendanceDayDto? day, TimeOnly? time)
    {
        var language = Context.Language;
        var staff = Forms.Pick(HrText.Staff, StaffChoices(language), day?.StaffId ?? selectedDay?.StaffId);
        var date = Forms.Date(HrText.Date, day?.Date ?? selectedDay?.Date ?? Today);
        var at = Forms.Text(HrText.Time, time is { } t ? HrFormat.Time(t) : null, leftToRight: true, placeholder: "15:00", maxLength: 5);
        var note = NoteField();
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = AttendanceText.AddTitle,
            Message = AttendanceText.AddText,
            Content = Forms.Stack(staff.Field, Forms.Columns(date.Field, at.Field), note.Field),
            PrimaryText = AttendanceText.AddPunch,
            Width = 560,
            OnPrimary = async () =>
            {
                var staffId = Forms.Selected<object>(staff.Box) as int?;
                var (value, timeError) = HrChecks.Time(at.Box.Text);
                var (text, noteError) = FormChecks.Required(note.Box.Text);
                staff.Field.Error = staffId is null ? HrText.StaffRequired.For(language) : null;
                date.Field.Error = date.Box.SelectedDate is null ? HrText.DateRequired.For(language) : null;
                at.Field.Error = timeError?.For(language);
                note.Field.Error = noteError?.For(language);
                if (staffId is not { } id || date.Box.SelectedDate is not { } d || value is not { } chosen || text is null)
                {
                    return false;
                }

                try
                {
                    await Context.Api.AddManualPunchAsync(new ManualPunchRequest(id, HrFormat.ToUtc(DateOnly.FromDateTime(d), chosen), text)).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    note.Field.Error = HrErrors.Describe(ex, language);
                    return false;
                }

                Context.Ui.Toast(AttendanceText.Added);
                await ReloadAfterCorrectionAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>Moves a punch to another time (same or another day) with a note.</summary>
    private async Task MoveAsync(PunchDto punch)
    {
        var language = Context.Language;
        var date = Forms.Date(HrText.Date, HrFormat.LocalDay(punch.At));
        var at = Forms.Text(HrText.Time, HrFormat.LocalTime(punch.At), leftToRight: true, maxLength: 5);
        var note = NoteField();
        var title = AttendanceText.MoveTitle.Format(language, punch.StaffName);
        var now = BidiText.FixNumbers(AttendanceText.MoveText.Format(language, DateText.DateAndTime(punch.At, language)), language);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = new LocalText(title, title),
            Message = new LocalText(now, now),
            Content = Forms.Stack(Forms.Columns(date.Field, at.Field), note.Field),
            PrimaryText = CommonText.Save,
            Width = 540,
            OnPrimary = async () =>
            {
                var (value, timeError) = HrChecks.Time(at.Box.Text);
                var (text, noteError) = FormChecks.Required(note.Box.Text);
                date.Field.Error = date.Box.SelectedDate is null ? HrText.DateRequired.For(language) : null;
                at.Field.Error = timeError?.For(language);
                note.Field.Error = noteError?.For(language);
                if (date.Box.SelectedDate is not { } d || value is not { } chosen || text is null)
                {
                    return false;
                }

                try
                {
                    await Context.Api.MovePunchAsync(punch.Id, new MovePunchRequest(HrFormat.ToUtc(DateOnly.FromDateTime(d), chosen), text)).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    note.Field.Error = HrErrors.Describe(ex, language);
                    return false;
                }

                Context.Ui.Toast(AttendanceText.Moved);
                await ReloadAfterCorrectionAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>Removes a punch (a wrong scan) with a note; it stays in the log.</summary>
    private async Task VoidAsync(PunchDto punch)
    {
        var language = Context.Language;
        var note = NoteField();
        var title = AttendanceText.VoidTitle.Format(language, punch.StaffName);
        var what = BidiText.FixNumbers(
            AttendanceText.VoidText.Format(
                language, DateText.DateAndTime(punch.At, language) + " · " + HrText.DirectionName(punch.Direction).For(language)),
            language);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = new LocalText(title, title),
            Message = new LocalText(what, what),
            Content = Forms.Stack(note.Field),
            PrimaryText = AttendanceText.Remove,
            Tone = DialogTone.Danger,
            OnPrimary = async () =>
            {
                var (text, noteError) = FormChecks.Required(note.Box.Text);
                note.Field.Error = noteError?.For(language);
                if (text is null)
                {
                    return false;
                }

                try
                {
                    await Context.Api.VoidPunchAsync(punch.Id, new VoidPunchRequest(text)).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    note.Field.Error = HrErrors.Describe(ex, language);
                    return false;
                }

                Context.Ui.Toast(AttendanceText.Removed);
                await ReloadAfterCorrectionAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async Task ReloadAfterCorrectionAsync()
    {
        try
        {
            await LoadTodayAsync(CancellationToken.None).ConfigureAwait(true);
            if (DaysTab.IsChecked == true)
            {
                await LoadDaysAsync(CancellationToken.None).ConfigureAwait(true);
            }
            else if (CorrectionsTab.IsChecked == true)
            {
                await LoadCorrectionsAsync(CancellationToken.None).ConfigureAwait(true);
            }
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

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
        if (TodaySection is null || DaysSection is null || MonthSection is null || CorrectionsSection is null)
        {
            return; // during InitializeComponent
        }

        TodaySection.Visibility = TodayTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        DaysSection.Visibility = DaysTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        MonthSection.Visibility = MonthTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        CorrectionsSection.Visibility = CorrectionsTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        AddPunchButton.Visibility = TodayTab.IsChecked == true || DaysTab.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        if (!IsLoaded)
        {
            return;
        }

        if (DaysTab.IsChecked == true)
        {
            await RunAsync(() => LoadDaysAsync(CancellationToken.None)).ConfigureAwait(true);
        }
        else if (MonthTab.IsChecked == true)
        {
            await RunAsync(() => LoadMonthAsync(CancellationToken.None)).ConfigureAwait(true);
        }
        else if (CorrectionsTab.IsChecked == true)
        {
            await RunAsync(() => LoadCorrectionsAsync(CancellationToken.None)).ConfigureAwait(true);
        }
        else
        {
            await RunAsync(() => LoadTodayAsync(CancellationToken.None)).ConfigureAwait(true);
        }
    }

    private async void OnDaysPeriodChecked(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && DaysTab?.IsChecked == true)
        {
            await RunAsync(() => LoadDaysAsync(CancellationToken.None)).ConfigureAwait(true);
        }
    }

    private async void OnStaffFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!fillingFilters && IsLoaded && DaysTab.IsChecked == true)
        {
            await RunAsync(() => LoadDaysAsync(CancellationToken.None)).ConfigureAwait(true);
        }
    }

    private void OnIssuesChanged(object sender, RoutedEventArgs e)
    {
        if (DaysGrid is not null)
        {
            ShowDays();
        }
    }

    private async void OnMonthChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!fillingFilters && IsLoaded && MonthTab.IsChecked == true)
        {
            await RunAsync(() => LoadMonthAsync(CancellationToken.None)).ConfigureAwait(true);
        }
    }

    private void OnDaySelected(object sender, SelectionChangedEventArgs e)
    {
        if (DaysGrid.SelectedItem is DayRowView row && !ReferenceEquals(row.Day, selectedDay))
        {
            selectedDay = row.Day;
            ShowDayDetail();
        }
    }

    private async void OnAddPunchClick(object sender, RoutedEventArgs e) => await AddPunchAsync(null, null).ConfigureAwait(true);

    private async void OnAddPunchThisDayClick(object sender, RoutedEventArgs e)
    {
        if (selectedDay is { } day)
        {
            await AddPunchAsync(day, day.Punches.Count % 2 == 1 ? OutTime(day) : day.ShiftStart).ConfigureAwait(true);
        }
    }

    private async void OnBoardActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: BoardRow { Day: { } day } })
        {
            await AddPunchAsync(day, OutTime(day)).ConfigureAwait(true);
        }
    }

    private async void OnMovePunchClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: PunchRowView row })
        {
            await MoveAsync(row.Punch).ConfigureAwait(true);
        }
    }

    private async void OnVoidPunchClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: PunchRowView row })
        {
            await VoidAsync(row.Punch).ConfigureAwait(true);
        }
    }

    /// <summary>A row of the days list.</summary>
    public sealed record DayRowView(
        AttendanceDayDto Day,
        string Date,
        string Weekday,
        string Name,
        FlowDirection NameFlow,
        string Shift,
        string InOut,
        string Worked,
        string StatusText,
        PillTone Tone,
        string Issues);

    /// <summary>A punch of the selected day.</summary>
    public sealed record PunchRowView(PunchDto Punch, string Time, string Direction, string Method, string Note, Visibility NoteVisibility);

    /// <summary>A row of the month summary.</summary>
    public sealed record MonthRowView(
        string Name,
        FlowDirection NameFlow,
        string Position,
        string Worked,
        string Target,
        string Late,
        string Early,
        string OvertimePaid,
        string OvertimeWaiting,
        string Absences,
        string Leave,
        string Notice,
        PillTone NoticeTone,
        string MissingOuts,
        Visibility MissingVisibility);

    /// <summary>A row of the corrections log.</summary>
    public sealed record CorrectionRowView(
        string When,
        string By,
        string Name,
        FlowDirection NameFlow,
        string Action,
        PillTone Tone,
        string BeforeAfter,
        string Note);
}
