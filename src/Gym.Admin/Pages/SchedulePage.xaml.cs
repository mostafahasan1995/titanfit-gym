using System.Windows;
using System.Windows.Controls;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

public static class ScheduleText
{
    public static LocalText Hint { get; } = new(
        "Tap a day to change it. A changed day has a frame and its note.",
        "اضغط على يوم لتغييره. اليوم المعدَّل له إطار وتظهر ملاحظته.");

    public static LocalText StaffColumn { get; } = new("Staff", "الموظف");

    public static LocalText NoShiftGroup { get; } = new("No weekly shift set", "بلا وردية أسبوعية");

    public static LocalText Changed { get; } = new("Changed", "معدَّل");

    public static LocalText EmptyTitle { get; } = new("Nobody is scheduled this week", "لا أحد في جدول هذا الأسبوع");

    public static LocalText EmptyText { get; } = new(
        "Give the staff a position, a weekly shift and a day off on the Staff page.",
        "أعطِ الموظفين وظيفة ووردية أسبوعية وعطلة من صفحة الموظفين.");

    public static LocalText ChangeTitle { get; } = new("{0} · {1}", "{0} · {1}");

    public static LocalText WeeklyPlan { get; } = new("Weekly plan: {0}", "الخطة الأسبوعية: {0}");

    public static LocalText OnLeave { get; } = new("On leave this day: {0}", "في إجازة هذا اليوم: {0}");

    public static LocalText KeepWeekly { get; } = new("As the weekly plan", "حسب الخطة الأسبوعية");

    public static LocalText OtherShift { get; } = new("Another shift this day", "وردية أخرى هذا اليوم");

    public static LocalText DayOffThisDay { get; } = new("Day off this day", "عطلة هذا اليوم");

    public static LocalText ShiftRequired { get; } = new("Choose the shift.", "اختر الوردية.");

    public static LocalText DaySaved { get; } = new("The day is changed.", "تم تغيير اليوم.");

    public static LocalText DayCleared { get; } = new("The day is back to the weekly plan.", "عاد اليوم إلى الخطة الأسبوعية.");

    public static LocalText CustomTimesNote { get; } = new(
        "Late, early leave and overtime count from the shift of this day.",
        "يُحسب التأخر والخروج المبكر والإضافي حسب وردية هذا اليوم.");
}

/// <summary>Work schedule (H1): a week of all staff by shift; change single days.</summary>
public partial class SchedulePage : PageView
{
    private IReadOnlyList<EmployeeDto> employees = [];
    private IReadOnlyList<WorkShiftDto> shifts = [];
    private IReadOnlyList<ScheduleDayDto> days = [];
    private DateOnly weekStart = HrFormat.WeekStart(DateOnly.FromDateTime(DateTime.Now));

    public SchedulePage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        employees = await Context.Api.GetEmployeesAsync(includeInactive: false, ct: cancellationToken).ConfigureAwait(true);
        shifts = await Context.Api.GetWorkShiftsAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        await LoadWeekAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged() => ShowWeek();

    /// <summary>Smoke screenshots: the week of the first changed day ahead, with its change dialog open.</summary>
    internal async Task ShowOverrideForSmokeAsync(bool openDialog)
    {
        var ahead = await Context.Api.GetScheduleAsync(Today, Today.AddDays(21)).ConfigureAwait(true);
        if (ahead.FirstOrDefault(d => d.IsOverride) is not { } changed)
        {
            return;
        }

        weekStart = HrFormat.WeekStart(changed.Date);
        await LoadWeekAsync(CancellationToken.None).ConfigureAwait(true);
        if (openDialog && days.FirstOrDefault(d => d.StaffId == changed.StaffId && d.Date == changed.Date) is { } day)
        {
            _ = ChangeDayAsync(day);
        }
    }

    private async Task LoadWeekAsync(CancellationToken cancellationToken)
    {
        days = await Context.Api.GetScheduleAsync(weekStart, weekStart.AddDays(6), ct: cancellationToken).ConfigureAwait(true);
        ShowWeek();
    }

    private async Task ReloadWeekAsync()
    {
        try
        {
            await LoadWeekAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private static void SetColumns(Grid grid)
    {
        grid.ColumnDefinitions.Clear();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star), MinWidth = 104 });
        for (var i = 0; i < 7; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 64 });
        }
    }

    private void ShowWeek()
    {
        var language = Context.Language;
        var week = HrFormat.WeekDays(weekStart);
        WeekText.Text = HrFormat.DateRange(week[0], week[^1], language);

        HeadGrid.Children.Clear();
        SetColumns(HeadGrid);
        var staffHead = Caption(ScheduleText.StaffColumn.For(language));
        staffHead.VerticalAlignment = VerticalAlignment.Bottom;
        HeadGrid.Children.Add(staffHead);
        for (var i = 0; i < 7; i++)
        {
            var head = new TextBlock
            {
                Text = HrFormat.DayHead(week[i], language),
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 0, 2, 0),
            };
            head.SetResourceReference(StyleProperty, week[i] == Today ? "Text.Strong" : "Text.Caption");
            if (week[i] == Today)
            {
                head.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
            }

            Grid.SetColumn(head, i + 1);
            HeadGrid.Children.Add(head);
        }

        WeekGrid.Children.Clear();
        WeekGrid.RowDefinitions.Clear();
        SetColumns(WeekGrid);
        var groups = AttendanceLogic.Week(days, employees, shifts, weekStart);
        EmptyWeek.Visibility = groups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var row = 0;
        foreach (var group in groups)
        {
            var title = group.Shift is { } shift ? HrFormat.ShiftWithTimes(shift, language) : ScheduleText.NoShiftGroup.For(language);
            var header = new TextBlock { Text = title, Margin = new Thickness(4, row == 0 ? 2 : 14, 0, 4) };
            header.SetResourceReference(StyleProperty, "Text.Overline");
            AddRow(header, 0, 8);
            foreach (var person in group.Rows)
            {
                var name = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 6, 0),
                    TextWrapping = TextWrapping.Wrap,
                    TextTrimming = TextTrimming.None,
                    FontSize = 14,
                };
                name.SetResourceReference(StyleProperty, "Text.Strong");
                BidiText.SetText(name, person.Name);
                name.HorizontalAlignment = HorizontalAlignment.Left;
                WeekGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Grid.SetRow(name, row);
                WeekGrid.Children.Add(name);
                for (var i = 0; i < 7; i++)
                {
                    var cell = Cell(person.Days[i], language);
                    Grid.SetRow(cell, row);
                    Grid.SetColumn(cell, i + 1);
                    WeekGrid.Children.Add(cell);
                }

                row++;
            }
        }

        void AddRow(UIElement element, int column, int span)
        {
            WeekGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            Grid.SetColumnSpan(element, span);
            WeekGrid.Children.Add(element);
            row++;
        }
    }

    private static TextBlock Caption(string text)
    {
        var block = new TextBlock { Text = text, Margin = new Thickness(4, 0, 0, 0) };
        block.SetResourceReference(StyleProperty, "Text.Caption");
        return block;
    }

    /// <summary>A day tile: the shift times, "Day off" or the leave; a changed day has an accent frame and its note.</summary>
    private FrameworkElement Cell(ScheduleDayDto? day, AppLanguage language)
    {
        if (day is null)
        {
            return new Border();
        }

        var main = new TextBlock { TextAlignment = TextAlignment.Center, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
        var sub = new TextBlock { TextAlignment = TextAlignment.Center, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
        main.SetResourceReference(StyleProperty, "Text.Strong");
        sub.SetResourceReference(StyleProperty, "Text.Caption");
        main.FontSize = 13;
        sub.FontSize = 11;
        var button = new Button { Tag = day, Content = new StackPanel { Children = { main, sub } } };
        button.SetResourceReference(StyleProperty, "ScheduleCell");
        if (day.Leave is { } leave)
        {
            main.Text = HrText.LeaveName(leave).For(language);
            sub.Text = day.Start is { } s && day.End is { } e ? HrFormat.TimeRange(s, e, language) : "";
            button.SetResourceReference(BackgroundProperty, "Brush.GoldSoft");
            button.SetResourceReference(BorderBrushProperty, "Brush.GoldLine");
        }
        else if (day.IsDayOff || day.ShiftId is null)
        {
            main.Text = (day.IsDayOff ? HrText.DayOff : HrText.NoShift).For(language);
            main.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextSecondary");
            button.SetResourceReference(BackgroundProperty, "Brush.Panel");
        }
        else
        {
            main.Text = day.Start is { } s && day.End is { } e ? HrFormat.TimeRange(s, e, language) : HrFormat.Name(day.ShiftNameEn, day.ShiftNameAr, language);
            sub.Text = HrFormat.Name(day.ShiftNameEn, day.ShiftNameAr, language);
        }

        if (day.IsOverride)
        {
            button.SetResourceReference(BorderBrushProperty, "Brush.Accent");
            button.BorderThickness = new Thickness(2);
            sub.Text = string.IsNullOrWhiteSpace(day.Note) ? ScheduleText.Changed.For(language) : day.Note;
            sub.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Accent");
            button.ToolTip = day.Note;
        }

        if (day.Date == Today)
        {
            button.BorderThickness = new Thickness(2);
            if (!day.IsOverride && day.Leave is null)
            {
                button.SetResourceReference(BorderBrushProperty, "Brush.AccentLine");
            }
        }

        button.Click += OnCellClick;
        return button;
    }

    private async Task ChangeDayAsync(ScheduleDayDto day)
    {
        var language = Context.Language;
        var employee = employees.FirstOrDefault(e => e.Staff.Id == day.StaffId);
        var weekly = employee is null ? null : WeeklyPlan(employee, day.Date, language);
        var keep = new RadioButton { Content = ScheduleText.KeepWeekly.For(language), GroupName = "ScheduleDay", Margin = new Thickness(0, 0, 0, 8) };
        var other = new RadioButton { Content = ScheduleText.OtherShift.For(language), GroupName = "ScheduleDay", Margin = new Thickness(0, 0, 0, 8) };
        var off = new RadioButton { Content = ScheduleText.DayOffThisDay.For(language), GroupName = "ScheduleDay" };
        var active = shifts.Where(s => s.IsActive || s.Id == day.ShiftId).ToList();
        var group = employee?.ShiftId is { } weeklyShift ? shifts.FirstOrDefault(s => s.Id == weeklyShift)?.Group : null;
        var shift = Forms.Pick(
            HrText.Shift,
            active.OrderBy(s => group is { } g && s.Group != g ? 1 : 0).Select(s => new Choice(s.Id, HrFormat.ShiftWithTimes(s, language))),
            day.IsOverride && !day.IsDayOff ? day.ShiftId : null);
        var note = Forms.Text(HrText.Note, day.IsOverride ? day.Note : null, maxLength: 200);
        if (!day.IsOverride)
        {
            keep.IsChecked = true;
        }
        else if (day.IsDayOff)
        {
            off.IsChecked = true;
        }
        else
        {
            other.IsChecked = true;
        }

        void Update() => shift.Field.Visibility = other.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        keep.Checked += (_, _) => Update();
        other.Checked += (_, _) => Update();
        off.Checked += (_, _) => Update();
        Update();

        var choices = new StackPanel();
        choices.Children.Add(keep);
        choices.Children.Add(other);
        choices.Children.Add(off);
        var parts = new List<UIElement>();
        if (weekly is not null)
        {
            parts.Add(Forms.Note(weekly));
        }

        if (day.Leave is { } leave)
        {
            var leaveNote = Forms.Note(ScheduleText.OnLeave.Format(language, HrText.LeaveName(leave).For(language)));
            leaveNote.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Gold");
            parts.Add(leaveNote);
        }

        parts.Add(choices);
        parts.Add(shift.Field);
        parts.Add(note.Field);
        parts.Add(Forms.Note(ScheduleText.CustomTimesNote.For(language)));

        var title = ScheduleText.ChangeTitle.Format(language, day.StaffName, DateText.LongDate(day.Date.ToDateTime(TimeOnly.MinValue), language));
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = new LocalText(title, title),
            Content = Forms.Stack([.. parts]),
            PrimaryText = CommonText.Save,
            Width = 560,
            OnPrimary = async () =>
            {
                try
                {
                    if (keep.IsChecked == true)
                    {
                        if (day.IsOverride)
                        {
                            await Context.Api.ClearScheduleDayAsync(day.StaffId, day.Date).ConfigureAwait(true);
                            Context.Ui.Toast(ScheduleText.DayCleared);
                        }
                    }
                    else
                    {
                        var shiftId = Forms.Selected<object>(shift.Box) as int?;
                        if (other.IsChecked == true && shiftId is null)
                        {
                            shift.Field.Error = ScheduleText.ShiftRequired.For(language);
                            return false;
                        }

                        await Context.Api.SetScheduleDayAsync(
                            day.StaffId,
                            day.Date,
                            new SetScheduleDayRequest(off.IsChecked == true ? null : shiftId, off.IsChecked == true, FormChecks.Optional(note.Box.Text)))
                            .ConfigureAwait(true);
                        Context.Ui.Toast(ScheduleText.DaySaved);
                    }
                }
                catch (GymApiException ex)
                {
                    shift.Field.Error = HrErrors.Describe(ex, language);
                    return false;
                }

                await ReloadWeekAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>"Weekly plan: Staff – morning · 07:00–15:00" or "Weekly plan: Day off".</summary>
    private string WeeklyPlan(EmployeeDto employee, DateOnly date, AppLanguage language)
    {
        string plan;
        if (employee.DayOff == date.DayOfWeek)
        {
            plan = HrText.DayOff.For(language);
        }
        else if (shifts.FirstOrDefault(s => s.Id == employee.ShiftId) is { } shift)
        {
            plan = HrFormat.ShiftWithTimes(shift, language);
        }
        else
        {
            plan = HrText.NoShift.For(language);
        }

        return ScheduleText.WeeklyPlan.Format(language, plan);
    }

    private async void OnCellClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ScheduleDayDto day })
        {
            await ChangeDayAsync(day).ConfigureAwait(true);
        }
    }

    private async void OnPreviousClick(object sender, RoutedEventArgs e)
    {
        weekStart = weekStart.AddDays(-7);
        await ReloadWeekAsync().ConfigureAwait(true);
    }

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        weekStart = weekStart.AddDays(7);
        await ReloadWeekAsync().ConfigureAwait(true);
    }

    private async void OnThisWeekClick(object sender, RoutedEventArgs e)
    {
        weekStart = HrFormat.WeekStart(Today);
        await ReloadWeekAsync().ConfigureAwait(true);
    }
}
