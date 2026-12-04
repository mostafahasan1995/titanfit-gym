using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

public static class PositionsText
{
    public static LocalText TabPositions { get; } = new("Positions", "الوظائف");

    public static LocalText TabShifts { get; } = new("Shifts & gym hours", "الورديات وساعات النادي");

    public static LocalText ListTitle { get; } = new("Positions", "الوظائف");

    public static LocalText CountText { get; } = new("{0} positions · {1} staff · {2} without a salary", "{0} وظيفة · {1} موظف · {2} بلا راتب محدد");

    public static LocalText AddPosition { get; } = new("Add position", "إضافة وظيفة");

    public static LocalText EditPosition { get; } = new("Edit position", "تعديل الوظيفة");

    public static LocalText ChangeTerms { get; } = new("Change pay terms", "تغيير شروط الأجر");

    public static LocalText ColumnPosition { get; } = new("Position", "الوظيفة");

    public static LocalText ColumnSalary { get; } = new("Monthly salary", "الراتب الشهري");

    public static LocalText ColumnHours { get; } = new("Hours", "الساعات");

    public static LocalText ColumnOvertime { get; } = new("Overtime", "الإضافي");

    public static LocalText ColumnLeave { get; } = new("Leave", "الإجازة");

    public static LocalText StaffCount { get; } = new("{0} · {1} staff", "{0} · {1} موظف");

    public static LocalText InactivePosition { get; } = new("{0} · inactive", "{0} · غير فعّالة");

    public static LocalText SalaryNotSet { get; } = new("Salary not set", "الراتب غير محدد");

    public static LocalText SalaryNotSetHint { get; } = new(
        "The salary is still 0. Set it with \"Change pay terms\"; the payroll shows a notice until then.",
        "الراتب ما زال 0. حدّده من «تغيير شروط الأجر»؛ تُظهر الرواتب تنبيهًا حتى ذلك الحين.");

    public static LocalText UpcomingShort { get; } = new("{1} from {0}", "{1} من {0}");

    public static LocalText OvertimeCaption { get; } = new("overtime {0}", "الإضافي {0}");

    public static LocalText UpcomingTitle { get; } = new("Upcoming change from {0}", "تغيير قادم اعتبارًا من {0}");

    public static LocalText TermsNow { get; } = new("Pay terms this month", "شروط الأجر لهذا الشهر");

    public static LocalText TermsDetails { get; } = new(
        "{0} · {1} · overtime {2} · annual leave {3}",
        "{0} · {1} · الإضافي {2} · الإجازة السنوية {3}");

    public static LocalText TermsSince { get; } = new("Since {0}", "منذ {0}");

    public static LocalText History { get; } = new("Pay terms history", "سجل شروط الأجر");

    public static LocalText HistoryBy { get; } = new("Set by {0} · {1}", "حدّدها {0} · {1}");

    public static LocalText NoTerms { get; } = new("No pay terms yet.", "لا توجد شروط أجر بعد.");

    public static LocalText PaidMonthsNote { get; } = new(
        "A change applies to every staff member in this position from the month you pick. Months already paid never change.",
        "يُطبَّق التغيير على كل موظفي هذه الوظيفة اعتبارًا من الشهر الذي تختاره. الأشهر المدفوعة لا تتغيّر أبدًا.");

    public static LocalText SelectPosition { get; } = new("Choose a position", "اختر وظيفة");

    public static LocalText SelectPositionText { get; } = new("Its pay terms and their history show here.", "تظهر هنا شروط أجرها وسجلها.");

    public static LocalText NameEn { get; } = new("Name (English)", "الاسم (بالإنجليزية)");

    public static LocalText NameAr { get; } = new("Name (Arabic)", "الاسم (بالعربية)");

    public static LocalText TypeLabel { get; } = new("Staff type", "نوع الموظف");

    public static LocalText TypeHint { get; } = new(
        "Sets the login role suggested for its staff; club trainers get the monthly ratings.",
        "يحدد الصلاحية المقترحة لحساب الدخول؛ مدربو النادي يحصلون على التقييم الشهري.");

    public static LocalText ShiftGroupLabel { get; } = new("Works the shifts of", "يعمل في ورديات");

    public static LocalText SortLabel { get; } = new("Order in lists", "الترتيب في القوائم");

    public static LocalText ActiveLabel { get; } = new("Active (can be given to staff)", "فعّالة (يمكن إسنادها للموظفين)");

    public static LocalText TypeAppliesNote { get; } = new(
        "A new staff type applies to all the position's staff at once.",
        "نوع الموظف الجديد يُطبَّق على كل موظفي الوظيفة فورًا.");

    public static LocalText TermsTitle { get; } = new("Pay terms · {0}", "شروط الأجر · {0}");

    public static LocalText EffectiveMonth { get; } = new("From the month of", "اعتبارًا من شهر");

    public static LocalText SalaryLabelUsd { get; } = new("Monthly salary (US dollars)", "الراتب الشهري (بالدولار)");

    public static LocalText SalaryLabelSyp { get; } = new("Monthly salary (Syrian pounds)", "الراتب الشهري (بالليرة السورية)");

    public static LocalText MonthlyHours { get; } = new("Monthly hours", "ساعات العمل الشهرية");

    public static LocalText MonthlyHoursHint { get; } = new("208 for 8-hour shifts, 143 for trainers (26 days).", "208 لورديات 8 ساعات، 143 للمدربين (26 يومًا).");

    public static LocalText Multiplier { get; } = new("Overtime multiplier", "معامل العمل الإضافي");

    public static LocalText MultiplierHint { get; } = new("Overtime pays the hourly rate × this, e.g. 1 or 1.5.", "يُدفع الإضافي بأجر الساعة × هذا المعامل، مثل 1 أو 1.5.");

    public static LocalText AnnualLeave { get; } = new("Annual leave days", "أيام الإجازة السنوية");

    public static LocalText RatePreview { get; } = new("Hourly rate: {0}", "أجر الساعة: {0}");

    public static LocalText AppliesTo { get; } = new(
        "Applies to the {0} staff in this position from {1}. Months already paid keep their pay.",
        "يُطبَّق على {0} موظف في هذه الوظيفة اعتبارًا من {1}. الأشهر المدفوعة تحتفظ بأجرها.");

    public static LocalText ReplacesMonth { get; } = new(
        "This month already has terms; saving replaces them.",
        "لهذا الشهر شروط محددة؛ الحفظ يستبدلها.");

    public static LocalText TermsSaved { get; } = new("Pay terms saved.", "تم حفظ شروط الأجر.");

    public static LocalText ShiftsTitle { get; } = new("Work shifts", "ورديات العمل");

    public static LocalText ShiftsHint { get; } = new(
        "Trainers work 3 shifts, the other staff 2. A shift ends the same day.",
        "يعمل المدربون في 3 ورديات وباقي الموظفين في ورديتين. تنتهي الوردية في اليوم نفسه.");

    public static LocalText ColumnShift { get; } = new("Shift", "الوردية");

    public static LocalText ColumnTimes { get; } = new("Times", "الأوقات");

    public static LocalText ColumnStaff { get; } = new("Staff", "الموظفون");

    public static LocalText AddShift { get; } = new("Add shift", "إضافة وردية");

    public static LocalText EditShift { get; } = new("Edit shift", "تعديل الوردية");

    public static LocalText Starts { get; } = new("Starts", "تبدأ");

    public static LocalText Ends { get; } = new("Ends", "تنتهي");

    public static LocalText ShiftActive { get; } = new("Active", "فعّالة");

    public static LocalText ShiftChangeNote { get; } = new(
        "New times count from now on: late, early leave and overtime are worked out with the shift of each day.",
        "تُحتسب الأوقات الجديدة من الآن: التأخر والخروج المبكر والإضافي حسب وردية كل يوم.");

    public static LocalText OutsideGymHours { get; } = new(
        "Note: outside the gym hours ({0}).",
        "تنبيه: خارج ساعات النادي ({0}).");

    public static LocalText GymHours { get; } = new("Gym hours", "ساعات النادي");

    public static LocalText Opens { get; } = new("Opens", "يفتح");

    public static LocalText Closes { get; } = new("Closes", "يغلق");

    public static LocalText SaveGymHours { get; } = new("Save gym hours", "حفظ ساعات النادي");

    public static LocalText GymHoursSaved { get; } = new("Gym hours saved.", "تم حفظ ساعات النادي.");
}

/// <summary>Positions and shifts (H1): positions with their pay terms and history, work shifts, gym hours.</summary>
public partial class PositionsPage : PageView
{
    private IReadOnlyList<PositionDto> positions = [];
    private IReadOnlyList<WorkShiftDto> shifts = [];
    private IReadOnlyList<PositionTermsDto> history = [];
    private HrSettingsDto? gymHours;
    private int? selectedId;
    private bool showing;
    private int detailVersion;

    public PositionsPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    private PositionDto? Selected => positions.FirstOrDefault(p => p.Id == selectedId);

    private DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        positions = await Context.Api.GetPositionsAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        shifts = await Context.Api.GetWorkShiftsAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        gymHours = await Context.Api.GetHrSettingsAsync(cancellationToken).ConfigureAwait(true);
        selectedId ??= positions.FirstOrDefault()?.Id;
        ShowPositions();
        ShowShifts();
        ShowGymHours();
        await LoadHistoryAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        ShowPositions();
        ShowShifts();
        ShowDetail();
    }

    /// <summary>Smoke screenshots: a position with an upcoming change (the cleaners' new salary next month).</summary>
    internal async Task ShowUpcomingForSmokeAsync()
    {
        PositionsTab.IsChecked = true;
        selectedId = positions.FirstOrDefault(p => p.UpcomingTerms is not null)?.Id ?? selectedId;
        ShowPositions();
        await LoadHistoryAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: the pay terms dialog of a position without a salary yet (not awaited: it stays open).</summary>
    internal async Task TermsForSmokeAsync()
    {
        PositionsTab.IsChecked = true;
        selectedId = positions.FirstOrDefault(p => p.SalaryNotSet)?.Id ?? selectedId;
        ShowPositions();
        await LoadHistoryAsync(CancellationToken.None).ConfigureAwait(true);
        if (Selected is { } position)
        {
            _ = EditTermsAsync(position);
        }
    }

    /// <summary>Smoke screenshots: the shifts and the gym hours.</summary>
    internal void ShowShiftsForSmoke() => ShiftsTab.IsChecked = true;

    /// <summary>Smoke screenshots: the edit dialog of the first trainers' shift.</summary>
    internal void EditShiftForSmoke()
    {
        ShiftsTab.IsChecked = true;
        if (shifts.FirstOrDefault() is { } shift)
        {
            _ = EditShiftAsync(shift);
        }
    }

    private void ShowPositions()
    {
        var language = Context.Language;
        CountText.Text = PositionsText.CountText.Format(
            language, positions.Count(p => p.IsActive), positions.Where(p => p.IsActive).Sum(p => p.StaffCount), positions.Count(p => p.IsActive && p.SalaryNotSet));
        var rows = positions
            .OrderBy(p => p.IsActive ? 0 : 1).ThenBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => ToRow(p, language))
            .ToList();
        showing = true;
        PositionsGrid.ItemsSource = rows;
        PositionsGrid.SelectedItem = rows.FirstOrDefault(r => r.Position.Id == selectedId);
        showing = false;
        if (PositionsGrid.SelectedItem is PositionRow row)
        {
            PositionsGrid.ScrollIntoView(row);
        }
    }

    private static PositionRow ToRow(PositionDto p, AppLanguage language)
    {
        var terms = p.Terms;
        var group = HrText.GroupShort(p.ShiftGroup).For(language);
        var detail = PositionsText.StaffCount.Format(language, group, NumberText.Format(p.StaffCount));
        if (!p.IsActive)
        {
            detail = PositionsText.InactivePosition.Format(language, detail);
        }

        return new PositionRow(
            p,
            HrFormat.PositionName(p, language),
            BidiText.FixNumbers(detail, language),
            terms is null ? "" : Money.Format(terms.Currency, terms.MonthlySalary, language),
            p.SalaryNotSet ? Visibility.Collapsed : Visibility.Visible,
            PositionsText.SalaryNotSet.For(language),
            p.SalaryNotSet ? Visibility.Visible : Visibility.Collapsed,
            terms is null ? AdminText.Dash.For(language) : BidiText.FixNumbers(HrText.HoursShort.Format(language, NumberText.Format(terms.MonthlyHours)), language),
            terms is null || terms.SalaryNotSet ? "" : HrFormat.HourlyRate(terms, language),
            terms is null ? "" : PositionsText.OvertimeCaption.Format(language, HrFormat.Multiplier(terms.OvertimeMultiplier, language)),
            terms is null ? AdminText.Dash.For(language) : HrFormat.Days(terms.AnnualLeaveDays, language),
            p.UpcomingTerms is { } next
                ? BidiText.FixNumbers(
                    PositionsText.UpcomingShort.Format(
                        language,
                        DateText.Month(next.EffectiveMonth.Year, next.EffectiveMonth.Month, language),
                        next.SalaryNotSet ? PositionsText.SalaryNotSet.For(language) : Money.Format(next.Currency, next.MonthlySalary, language)),
                    language)
                : "",
            p.UpcomingTerms is null ? Visibility.Collapsed : Visibility.Visible);
    }

    private async Task LoadHistoryAsync(CancellationToken cancellationToken)
    {
        var mine = ++detailVersion;
        IReadOnlyList<PositionTermsDto> loaded = Selected is { } position
            ? await Context.Api.GetPositionTermsAsync(position.Id, cancellationToken).ConfigureAwait(true)
            : [];
        if (mine != detailVersion)
        {
            return;
        }

        history = loaded;
        ShowDetail();
    }

    private static string TermsLine(PositionTermsDto terms, AppLanguage language) => BidiText.FixNumbers(
        PositionsText.TermsDetails.Format(
            language,
            HrText.HoursPerMonth.Format(language, NumberText.Format(terms.MonthlyHours)),
            terms.SalaryNotSet ? PositionsText.SalaryNotSet.For(language) : HrFormat.HourlyRate(terms, language),
            HrFormat.Multiplier(terms.OvertimeMultiplier, language),
            HrFormat.Days(terms.AnnualLeaveDays, language)),
        language);

    private void ShowDetail()
    {
        var position = Selected;
        NoSelection.Visibility = position is null ? Visibility.Visible : Visibility.Collapsed;
        DetailPanel.Visibility = position is null ? Visibility.Collapsed : Visibility.Visible;
        if (position is null)
        {
            return;
        }

        var language = Context.Language;
        DetailName.Text = HrFormat.PositionName(position, language);
        DetailGroup.Text = BidiText.FixNumbers(
            PositionsText.StaffCount.Format(language, HrText.GroupName(position.ShiftGroup).For(language), NumberText.Format(position.StaffCount)), language);
        var now = position.Terms;
        NowSalary.Text = now is null || now.SalaryNotSet ? "" : Money.Format(now.Currency, now.MonthlySalary, language);
        NowSalary.Visibility = now is null || now.SalaryNotSet ? Visibility.Collapsed : Visibility.Visible;
        NotSetPill.Visibility = position.SalaryNotSet ? Visibility.Visible : Visibility.Collapsed;
        NotSetHint.Visibility = position.SalaryNotSet ? Visibility.Visible : Visibility.Collapsed;
        NowDetails.Text = now is null
            ? PositionsText.NoTerms.For(language)
            : TermsLine(now, language) + "\n" + PositionsText.TermsSince.Format(language, DateText.Month(now.EffectiveMonth.Year, now.EffectiveMonth.Month, language));

        if (position.UpcomingTerms is { } next)
        {
            UpcomingCard.Visibility = Visibility.Visible;
            UpcomingTitle.Text = PositionsText.UpcomingTitle.Format(language, DateText.Month(next.EffectiveMonth.Year, next.EffectiveMonth.Month, language));
            UpcomingDetails.Text = (next.SalaryNotSet ? PositionsText.SalaryNotSet.For(language) : Money.Format(next.Currency, next.MonthlySalary, language))
                + "\n" + TermsLine(next, language);
        }
        else
        {
            UpcomingCard.Visibility = Visibility.Collapsed;
        }

        HistoryList.ItemsSource = history
            .Select(t => new TermsRow(
                DateText.Month(t.EffectiveMonth.Year, t.EffectiveMonth.Month, language),
                t.SalaryNotSet ? PositionsText.SalaryNotSet.For(language) : Money.Format(t.Currency, t.MonthlySalary, language),
                TermsLine(t, language),
                PositionsText.HistoryBy.Format(language, t.SetBy, DateText.ShortDate(DateOnly.FromDateTime(t.SetAt.ToLocalTime()), language))))
            .ToList();
    }

    private void ShowShifts()
    {
        var language = Context.Language;
        ShiftsGrid.ItemsSource = shifts
            .Select(s => new ShiftRow(
                s,
                HrFormat.ShiftName(s, language),
                HrText.GroupName(s.Group).For(language),
                HrFormat.TimeRange(s.Start, s.End, language),
                HrFormat.Minutes(s.Minutes, language),
                NumberText.Format(s.StaffCount),
                (s.IsActive ? AdminText.Active : AdminText.Inactive).For(language)))
            .ToList();
    }

    private void ShowGymHours()
    {
        if (gymHours is { } hours)
        {
            OpensBox.Text = HrFormat.Time(hours.GymOpensAt);
            ClosesBox.Text = HrFormat.Time(hours.GymClosesAt);
        }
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

    private static List<Choice> TypeChoices(AppLanguage language) =>
        [.. new[] { StaffType.Other, StaffType.ClubTrainer, StaffType.Reception, StaffType.Cashier, StaffType.Admin }
            .Select(t => new Choice(t, StaffPage.JobName(t).For(language)))];

    private static List<Choice> GroupChoices(AppLanguage language) =>
        [new(ShiftGroup.Staff, HrText.GroupStaff.For(language)), new(ShiftGroup.Trainers, HrText.GroupTrainers.For(language))];

    private async Task EditPositionAsync(PositionDto? position)
    {
        var language = Context.Language;
        var nameEn = Forms.Text(PositionsText.NameEn, position?.NameEn, leftToRight: true, maxLength: 60);
        var nameAr = Forms.Text(PositionsText.NameAr, position?.NameAr, maxLength: 60);
        nameAr.Box.FlowDirection = FlowDirection.RightToLeft;
        var type = Forms.Pick(PositionsText.TypeLabel, TypeChoices(language), position?.StaffType ?? StaffType.Other, PositionsText.TypeHint);
        var group = Forms.Pick(PositionsText.ShiftGroupLabel, GroupChoices(language), position?.ShiftGroup ?? ShiftGroup.Staff);
        var sort = Forms.Text(
            PositionsText.SortLabel,
            (position?.SortOrder ?? (positions.Count == 0 ? 1 : positions.Max(p => p.SortOrder) + 1)).ToString(CultureInfo.InvariantCulture),
            leftToRight: true,
            maxLength: 4);
        var active = Forms.Check(PositionsText.ActiveLabel, position?.IsActive ?? true);
        var parts = new List<UIElement> { Forms.Columns(nameEn.Field, nameAr.Field), Forms.Columns(type.Field, group.Field), Forms.Columns(sort.Field, new Border()), active };
        if (position is not null)
        {
            parts.Add(Forms.Note(PositionsText.TypeAppliesNote.For(language)));
        }

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = position is null ? PositionsText.AddPosition : PositionsText.EditPosition,
            Content = Forms.Stack([.. parts]),
            PrimaryText = CommonText.Save,
            Width = 620,
            OnPrimary = async () =>
            {
                var (en, enError) = FormChecks.Required(nameEn.Box.Text);
                var (ar, arError) = FormChecks.Required(nameAr.Box.Text);
                var (order, orderError) = FormChecks.WholeNumber(sort.Box.Text, 0, 999);
                nameEn.Field.Error = enError?.For(language);
                nameAr.Field.Error = arError?.For(language);
                sort.Field.Error = orderError?.For(language);
                if (en is null || ar is null || order is not { } sortOrder)
                {
                    return false;
                }

                var request = new SavePositionRequest(
                    en, ar, Forms.Selected<StaffType>(type.Box), Forms.Selected<ShiftGroup>(group.Box), sortOrder, active.IsChecked == true);
                PositionDto saved;
                try
                {
                    saved = position is null
                        ? await Context.Api.CreatePositionAsync(request).ConfigureAwait(true)
                        : await Context.Api.UpdatePositionAsync(position.Id, request).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    Context.Ui.Toast(HrErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                Context.Ui.Toast(AdminText.Saved);
                selectedId = saved.Id;
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async Task EditTermsAsync(PositionDto position)
    {
        var language = Context.Language;
        var currency = ExchangeRates.Current.InputCurrency;
        var basis = position.UpcomingTerms ?? position.Terms;
        var months = HrChecks.EffectiveMonths(Today);
        var thisMonth = HrFormat.MonthStart(Today);
        var month = Forms.Pick(
            PositionsText.EffectiveMonth,
            months.Select(m => new Choice(m, DateText.Month(m.Year, m.Month, language))),
            position.UpcomingTerms?.EffectiveMonth ?? thisMonth);
        var salary = Forms.Text(
            currency == Currency.Syp ? PositionsText.SalaryLabelSyp : PositionsText.SalaryLabelUsd,
            basis is null || basis.SalaryNotSet || basis.Currency != currency ? null : Money.FormatAmount(currency, basis.MonthlySalary),
            leftToRight: true,
            maxLength: 15);
        var hours = Forms.Text(
            PositionsText.MonthlyHours,
            (basis?.MonthlyHours ?? (position.ShiftGroup == ShiftGroup.Trainers ? HrDefaults.MonthlyHoursTrainers : HrDefaults.MonthlyHoursStaff))
                .ToString(CultureInfo.InvariantCulture),
            leftToRight: true,
            hint: PositionsText.MonthlyHoursHint,
            maxLength: 3);
        var multiplier = Forms.Text(
            PositionsText.Multiplier, HrFormat.MultiplierValue(basis?.OvertimeMultiplier ?? HrDefaults.OvertimeMultiplier), leftToRight: true,
            hint: PositionsText.MultiplierHint, maxLength: 5);
        var leave = Forms.Text(
            PositionsText.AnnualLeave, (basis?.AnnualLeaveDays ?? HrDefaults.AnnualLeaveDays).ToString(CultureInfo.InvariantCulture), leftToRight: true,
            maxLength: 3);
        var preview = Forms.Note("");
        preview.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Gold");
        var applies = Forms.Note("");
        var replaces = Forms.Note(PositionsText.ReplacesMonth.For(language));
        replaces.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Warning");

        void Update()
        {
            var chosen = Forms.Selected<DateOnly>(month.Box);
            applies.Text = BidiText.FixNumbers(
                PositionsText.AppliesTo.Format(language, NumberText.Format(position.StaffCount), DateText.Month(chosen.Year, chosen.Month, language)), language);
            replaces.Visibility = history.Any(t => t.EffectiveMonth == chosen) ? Visibility.Visible : Visibility.Collapsed;
            var (amount, _) = FormChecks.Amount(salary.Box.Text, currency);
            var (h, _) = FormChecks.WholeNumber(hours.Box.Text, 1, 744);
            preview.Text = amount is { } a && h is { } perMonth && a > 0
                ? PositionsText.RatePreview.Format(language, HrFormat.HourlyRate(
                    new PositionTermsDto(0, position.Id, chosen, a, currency, perMonth, 1m, 0, "", DateTime.UtcNow), language))
                : "";
        }

        month.Box.SelectionChanged += (_, _) => Update();
        salary.Box.TextChanged += (_, _) => Update();
        hours.Box.TextChanged += (_, _) => Update();
        Update();

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = new LocalText(
                PositionsText.TermsTitle.Format(AppLanguage.English, HrFormat.PositionName(position, AppLanguage.English)),
                PositionsText.TermsTitle.Format(AppLanguage.Arabic, HrFormat.PositionName(position, AppLanguage.Arabic))),
            Content = Forms.Stack(
                month.Field,
                replaces,
                Forms.Columns(salary.Field, hours.Field),
                Forms.Columns(multiplier.Field, leave.Field),
                preview,
                applies),
            PrimaryText = CommonText.Save,
            Tone = DialogTone.Gold,
            Width = 620,
            OnPrimary = async () =>
            {
                var (amount, amountError) = FormChecks.Amount(salary.Box.Text, currency);
                var (h, hoursError) = FormChecks.WholeNumber(hours.Box.Text, 1, 744);
                var (m, multiplierError) = HrChecks.Multiplier(multiplier.Box.Text);
                var (days, leaveError) = FormChecks.WholeNumber(leave.Box.Text, 0, 366);
                salary.Field.Error = amountError?.For(language);
                hours.Field.Error = hoursError?.For(language);
                multiplier.Field.Error = multiplierError?.For(language);
                leave.Field.Error = leaveError?.For(language);
                if (amount is not { } a || h is not { } perMonth || m is not { } times || days is not { } leaveDays)
                {
                    return false;
                }

                try
                {
                    await Context.Api.SetPositionTermsAsync(
                        position.Id, new SetPositionTermsRequest(Forms.Selected<DateOnly>(month.Box), a, perMonth, times, leaveDays)).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    salary.Field.Error = HrErrors.Describe(ex, language);
                    return false;
                }

                Context.Ui.Toast(PositionsText.TermsSaved);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async Task EditShiftAsync(WorkShiftDto? shift)
    {
        var language = Context.Language;
        var nameEn = Forms.Text(PositionsText.NameEn, shift?.NameEn, leftToRight: true, maxLength: 60);
        var nameAr = Forms.Text(PositionsText.NameAr, shift?.NameAr, maxLength: 60);
        nameAr.Box.FlowDirection = FlowDirection.RightToLeft;
        var group = Forms.Pick(PositionsText.ShiftGroupLabel, GroupChoices(language), shift?.Group ?? ShiftGroup.Staff);
        var start = Forms.Text(PositionsText.Starts, shift is null ? null : HrFormat.Time(shift.Start), leftToRight: true, placeholder: "07:00", maxLength: 5);
        var end = Forms.Text(PositionsText.Ends, shift is null ? null : HrFormat.Time(shift.End), leftToRight: true, placeholder: "15:00", maxLength: 5);
        var sort = Forms.Text(
            PositionsText.SortLabel,
            (shift?.SortOrder ?? (shifts.Count == 0 ? 1 : shifts.Max(s => s.SortOrder) + 1)).ToString(CultureInfo.InvariantCulture),
            leftToRight: true,
            maxLength: 4);
        var active = Forms.Check(PositionsText.ShiftActive, shift?.IsActive ?? true);
        active.VerticalAlignment = VerticalAlignment.Bottom;
        active.Margin = new Thickness(0, 0, 0, 12);
        var outside = Forms.Note("");
        outside.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Warning");
        outside.Visibility = Visibility.Collapsed;

        void Check()
        {
            var (s, _) = HrChecks.Time(start.Box.Text);
            var (e, _) = HrChecks.Time(end.Box.Text);
            var outsideHours = gymHours is { } hours && ((s is { } a && a < hours.GymOpensAt) || (e is { } b && b > hours.GymClosesAt));
            outside.Visibility = outsideHours ? Visibility.Visible : Visibility.Collapsed;
            if (gymHours is { } gym)
            {
                outside.Text = BidiText.FixNumbers(PositionsText.OutsideGymHours.Format(language, HrFormat.TimeRange(gym.GymOpensAt, gym.GymClosesAt, language)), language);
            }
        }

        start.Box.TextChanged += (_, _) => Check();
        end.Box.TextChanged += (_, _) => Check();
        Check();

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = shift is null ? PositionsText.AddShift : PositionsText.EditShift,
            Content = Forms.Stack(
                Forms.Columns(nameEn.Field, nameAr.Field),
                Forms.Columns(start.Field, end.Field),
                outside,
                Forms.Columns(group.Field, sort.Field),
                active,
                Forms.Note(PositionsText.ShiftChangeNote.For(language))),
            PrimaryText = CommonText.Save,
            Width = 600,
            OnPrimary = async () =>
            {
                var (en, enError) = FormChecks.Required(nameEn.Box.Text);
                var (ar, arError) = FormChecks.Required(nameAr.Box.Text);
                var (s, startError) = HrChecks.Time(start.Box.Text);
                var (e, endError) = HrChecks.Time(end.Box.Text);
                var (order, orderError) = FormChecks.WholeNumber(sort.Box.Text, 0, 999);
                endError ??= s is { } a && e is { } b ? HrChecks.TimeRange(a, b) : null;
                nameEn.Field.Error = enError?.For(language);
                nameAr.Field.Error = arError?.For(language);
                start.Field.Error = startError?.For(language);
                end.Field.Error = endError?.For(language);
                sort.Field.Error = orderError?.For(language);
                if (en is null || ar is null || s is not { } from || e is not { } to || endError is not null || order is not { } sortOrder)
                {
                    return false;
                }

                var request = new SaveWorkShiftRequest(en, ar, Forms.Selected<ShiftGroup>(group.Box), from, to, sortOrder, active.IsChecked == true);
                try
                {
                    _ = shift is null
                        ? await Context.Api.CreateWorkShiftAsync(request).ConfigureAwait(true)
                        : await Context.Api.UpdateWorkShiftAsync(shift.Id, request).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    end.Field.Error = HrErrors.Describe(ex, language);
                    return false;
                }

                Context.Ui.Toast(AdminText.Saved);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async void OnSaveGymHoursClick(object sender, RoutedEventArgs e)
    {
        var language = Context.Language;
        var (opens, opensError) = HrChecks.Time(OpensBox.Text);
        var (closes, closesError) = HrChecks.Time(ClosesBox.Text);
        closesError ??= opens is { } a && closes is { } b ? HrChecks.TimeRange(a, b) : null;
        OpensField.Error = opensError?.For(language);
        ClosesField.Error = closesError?.For(language);
        if (opens is not { } from || closes is not { } to || closesError is not null)
        {
            return;
        }

        try
        {
            gymHours = await Context.Api.UpdateHrSettingsAsync(new HrSettingsDto(from, to)).ConfigureAwait(true);
            ShowGymHours();
            Context.Ui.Toast(PositionsText.GymHoursSaved);
        }
        catch (GymApiException ex)
        {
            ClosesField.Error = HrErrors.Describe(ex, language);
        }
#pragma warning disable CA1031 // Any other failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void OnSectionChecked(object sender, RoutedEventArgs e)
    {
        if (PositionsSection is null || ShiftsSection is null)
        {
            return; // during InitializeComponent
        }

        var shiftsPart = ShiftsTab.IsChecked == true;
        PositionsSection.Visibility = shiftsPart ? Visibility.Collapsed : Visibility.Visible;
        ShiftsSection.Visibility = shiftsPart ? Visibility.Visible : Visibility.Collapsed;
        AddPositionButton.Visibility = shiftsPart ? Visibility.Collapsed : Visibility.Visible;
        AddShiftButton.Visibility = shiftsPart ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnPositionSelected(object sender, SelectionChangedEventArgs e)
    {
        if (showing)
        {
            return;
        }

        selectedId = (PositionsGrid.SelectedItem as PositionRow)?.Position.Id;
        try
        {
            ShowDetail();
            await LoadHistoryAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private async void OnPositionDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PositionsGrid.SelectedItem is PositionRow row)
        {
            await EditPositionAsync(row.Position).ConfigureAwait(true);
        }
    }

    private async void OnAddPositionClick(object sender, RoutedEventArgs e) => await EditPositionAsync(null).ConfigureAwait(true);

    private async void OnEditPositionClick(object sender, RoutedEventArgs e)
    {
        if (Selected is { } position)
        {
            await EditPositionAsync(position).ConfigureAwait(true);
        }
    }

    private async void OnTermsClick(object sender, RoutedEventArgs e)
    {
        if (Selected is { } position)
        {
            await EditTermsAsync(position).ConfigureAwait(true);
        }
    }

    private async void OnAddShiftClick(object sender, RoutedEventArgs e) => await EditShiftAsync(null).ConfigureAwait(true);

    private async void OnEditShiftClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ShiftRow row })
        {
            await EditShiftAsync(row.Shift).ConfigureAwait(true);
        }
    }

    private async void OnShiftDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ShiftsGrid.SelectedItem is ShiftRow row)
        {
            await EditShiftAsync(row.Shift).ConfigureAwait(true);
        }
    }

    /// <summary>A row of the positions list.</summary>
    public sealed record PositionRow(
        PositionDto Position,
        string Name,
        string Detail,
        string Salary,
        Visibility SalaryVisibility,
        string NotSetText,
        Visibility NotSetVisibility,
        string Hours,
        string Rate,
        string Multiplier,
        string Leave,
        string Upcoming,
        Visibility UpcomingVisibility);

    /// <summary>A month of the pay terms history.</summary>
    public sealed record TermsRow(string Month, string Salary, string Details, string By);

    /// <summary>A row of the shifts list.</summary>
    public sealed record ShiftRow(WorkShiftDto Shift, string Name, string Group, string Times, string Length, string Staff, string State);
}
