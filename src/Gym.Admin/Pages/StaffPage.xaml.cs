using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Hardware;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

public static class StaffText
{
    public static LocalText ListTitle { get; } = new("Staff", "الموظفون");

    public static LocalText CountText { get; } = new("Staff: {0} · Club trainers: {1}", "الموظفون: {0} · مدربو النادي: {1}");

    public static LocalText AddStaff { get; } = new("Add staff", "إضافة موظف");

    public static LocalText EditStaff { get; } = new("Edit staff member", "تعديل بيانات الموظف");

    public static LocalText ShowInactive { get; } = new("Show inactive", "إظهار غير الفعّالين");

    public static LocalText ColumnName { get; } = new("Name", "الاسم");

    public static LocalText ColumnJob { get; } = new("Job", "الوظيفة");

    public static LocalText ColumnLogin { get; } = new("Login", "حساب الدخول");

    public static LocalText ColumnPhone { get; } = new("Phone", "الهاتف");

    public static LocalText ColumnStatus { get; } = new("Status", "الحالة");

    public static LocalText TypeAdmin { get; } = new("Management", "الإدارة");

    public static LocalText TypeReception { get; } = new("Reception", "الاستقبال");

    public static LocalText TypeCashier { get; } = new("Cashier", "الكاشير");

    public static LocalText TypeClubTrainer { get; } = new("Club trainer", "مدرب النادي");

    public static LocalText NoLogin { get; } = new("No login", "بلا حساب دخول");

    public static LocalText NoPassword { get; } = new("no password yet", "بلا كلمة مرور بعد");

    public static LocalText LastLogin { get; } = new("Last sign-in", "آخر تسجيل دخول");

    public static LocalText Never { get; } = new("Never", "لم يسجّل الدخول بعد");

    public static LocalText Since { get; } = new("Added", "تاريخ الإضافة");

    public static LocalText ResetPassword { get; } = new("Reset password", "تعيين كلمة مرور");

    public static LocalText ResetTitle { get; } = new("New password for {0}", "كلمة مرور جديدة لـ {0}");

    public static LocalText NewPassword { get; } = new("New password", "كلمة المرور الجديدة");

    public static LocalText PasswordHint { get; } = new("6 to 128 characters.", "من 6 إلى 128 حرفًا.");

    public static LocalText PasswordChanged { get; } = new(
        "Password changed. This person's old sign-ins stop working.",
        "تم تغيير كلمة المرور. تتوقف جلسات الدخول القديمة لهذا الشخص.");

    public static LocalText Ratings { get; } = new("Monthly ratings", "التقييمات الشهرية");

    public static LocalText RateMonth { get; } = new("Rate a month", "تقييم شهر");

    public static LocalText NoRatings { get; } = new("No ratings yet. Rate this trainer's month.", "لا توجد تقييمات بعد. قيّم شهر هذا المدرب.");

    public static LocalText OnlyTrainers { get; } = new("Monthly ratings are for club trainers.", "التقييم الشهري لمدربي النادي فقط.");

    public static LocalText AverageText { get; } = new("Average {0} of 5 · {1}", "المتوسط {0} من 5 · {1}");

    public static LocalText RatedBy { get; } = new("{1} · rated by {0}", "{1} · قيّمه {0}");

    public static LocalText SelectSomeone { get; } = new("Choose a staff member", "اختر موظفًا");

    public static LocalText SelectSomeoneText { get; } = new("Their details and ratings show here.", "تظهر هنا بياناته وتقييماته.");

    public static LocalText PhoneLabel { get; } = new("Phone", "الهاتف");

    public static LocalText JobLabel { get; } = new("Job", "الوظيفة");

    public static LocalText ActiveLabel { get; } = new("Active", "فعّال");

    public static LocalText CanLogIn { get; } = new("Can sign in to the TITANFIT apps", "يمكنه الدخول إلى برامج TITANFIT");

    public static LocalText RoleLabel { get; } = new("Role", "الصلاحية");

    public static LocalText RoleHint { get; } = new(
        "Admin: everything. Reception: members and check-in. Cashier: cafeteria.",
        "المسؤول: كل شيء. الاستقبال: المشتركون والدخول. الكاشير: الكافتيريا.");

    public static LocalText SignOutNote { get; } = new(
        "Changing the login, role, password or active state signs this person out on every PC.",
        "تغيير حساب الدخول أو الصلاحية أو كلمة المرور أو حالة التفعيل يُخرج هذا الشخص من كل الأجهزة.");

    public static LocalText RateTitle { get; } = new("Rate {0}", "تقييم {0}");

    public static LocalText MonthLabel { get; } = new("Month", "الشهر");

    public static LocalText StarsLabel { get; } = new("Stars", "النجوم");

    public static LocalText StarsValue { get; } = new("{0} of 5 stars", "{0} من 5 نجوم");

    public static LocalText ReplaceHint { get; } = new(
        "This month already has a rating; saving replaces it.",
        "لهذا الشهر تقييم سابق؛ الحفظ يستبدله.");

    public static LocalText RatingSaved { get; } = new("Rating saved.", "تم حفظ التقييم.");
}

/// <summary>
/// Staff and ratings: the staff list with each person's position, the selected person's details, login, job and schedule
/// (H1), pay extras, attendance card and fingerprints, and the club trainers' ratings.
/// </summary>
public partial class StaffPage : PageView
{
    private IReadOnlyList<EmployeeDto> employees = [];
    private IReadOnlyList<PositionDto> positions = [];
    private IReadOnlyList<WorkShiftDto> shifts = [];
    private IReadOnlyList<RatingDto> ratings = [];
    private int? selectedId;
    private bool firstLoad = true;
    private bool showing;
    private int detailVersion;

    public StaffPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
    }

    /// <summary>
    /// The fingerprint reader at the admin desk (decision 8). Until the reader model is confirmed it is the "not connected"
    /// one: enrolment is off and the kiosk works with the QR card and the ID card.
    /// </summary>
    internal static IFingerprintReader FingerprintReader { get; set; } = NotConnectedFingerprintReader.Instance;

    private EmployeeDto? SelectedEmployee => employees.FirstOrDefault(e => e.Staff.Id == selectedId);

    private StaffDto? Selected => SelectedEmployee?.Staff;

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        employees = await Context.Api.GetEmployeesAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        positions = await Context.Api.GetPositionsAsync(includeInactive: true, ct: cancellationToken).ConfigureAwait(true);
        shifts = await Context.Api.GetWorkShiftsAsync(includeInactive: false, ct: cancellationToken).ConfigureAwait(true);
        if (firstLoad)
        {
            firstLoad = false;
            selectedId ??= (employees.FirstOrDefault(e => e.Staff.Type == StaffType.ClubTrainer && e.Staff.IsActive) ?? employees.FirstOrDefault())?.Staff.Id;
        }

        ShowList();
        await LoadRatingsAsync(cancellationToken).ConfigureAwait(true);
    }

    public override void OnLanguageChanged()
    {
        ShowList();
        ShowDetail();
    }

    /// <summary>"Management", "Reception", "Cashier", "Club trainer", "Other job" (the staff type; the position says more).</summary>
    public static LocalText JobName(StaffType type) => type switch
    {
        StaffType.Admin => StaffText.TypeAdmin,
        StaffType.Reception => StaffText.TypeReception,
        StaffType.Cashier => StaffText.TypeCashier,
        StaffType.ClubTrainer => StaffText.TypeClubTrainer,
        _ => StaffHrText.TypeOther,
    };

    /// <summary>The position's name, or the staff type when he has no position yet.</summary>
    public static string JobOf(EmployeeDto employee, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(employee);
        return employee.PositionId is null
            ? JobName(employee.Staff.Type).For(language)
            : HrFormat.Name(employee.PositionNameEn, employee.PositionNameAr, language);
    }

    private void ShowList()
    {
        var language = Context.Language;
        var showInactive = InactiveBox.IsChecked == true;
        CountText.Text = StaffText.CountText.Format(
            language,
            employees.Count(e => e.Staff.IsActive),
            employees.Count(e => e.Staff.IsActive && e.Staff.Type == StaffType.ClubTrainer));
        var order = positions.Select((p, i) => (p.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var rows = employees
            .Where(e => showInactive || e.Staff.IsActive || e.Staff.Id == selectedId)
            .OrderBy(e => e.Staff.IsActive ? 0 : 1)
            .ThenBy(e => e.PositionId is { } p && order.TryGetValue(p, out var index) ? index : int.MaxValue)
            .ThenBy(e => e.Staff.FullName, StringComparer.CurrentCulture)
            .Select(e => ToRow(e, language))
            .ToList();
        showing = true;
        StaffGrid.ItemsSource = rows;
        StaffGrid.SelectedItem = rows.FirstOrDefault(r => r.Staff.Id == selectedId);
        showing = false;
        if (StaffGrid.SelectedItem is StaffRow row)
        {
            StaffGrid.ScrollIntoView(row);
        }
    }

    private static StaffRow ToRow(EmployeeDto e, AppLanguage language)
    {
        var s = e.Staff;
        var hasLogin = s.Username is not null;
        return new StaffRow(
            s,
            s.FullName,
            JobOf(e, language),
            hasLogin ? s.Username! : StaffText.NoLogin.For(language),
            hasLogin ? FlowDirection.LeftToRight : language.ToFlowDirection(),
            hasLogin ? AppRoles.RoleName(s.Role).For(language) : "",
            hasLogin ? Visibility.Visible : Visibility.Collapsed,
            PhoneText.Format(s.Phone),
            (s.IsActive ? AdminText.Active : AdminText.Inactive).For(language),
            s.IsActive ? PillTone.Good : PillTone.Neutral);
    }

    private async Task LoadRatingsAsync(CancellationToken cancellationToken)
    {
        var mine = ++detailVersion;
        var person = Selected;
        IReadOnlyList<RatingDto> loaded = person is { Type: StaffType.ClubTrainer }
            ? await Context.Api.GetRatingsAsync(person.Id, cancellationToken).ConfigureAwait(true)
            : [];
        if (mine != detailVersion)
        {
            return;
        }

        ratings = loaded;
        ShowDetail();
    }

    private void ShowDetail()
    {
        var employee = SelectedEmployee;
        NoSelection.Visibility = employee is null ? Visibility.Visible : Visibility.Collapsed;
        DetailPanel.Visibility = employee is null ? Visibility.Collapsed : Visibility.Visible;
        if (employee is null)
        {
            return;
        }

        var person = employee.Staff;
        var language = Context.Language;
        BidiText.SetText(DetailName, person.FullName);
        DetailIcon.Data = person.Type == StaffType.ClubTrainer ? UiIcons.Dumbbell : UiIcons.User;
        DetailJob.Text = JobOf(employee, language);
        DetailStatus.Tone = person.IsActive ? PillTone.Good : PillTone.Neutral;
        DetailStatus.Text = (person.IsActive ? AdminText.Active : AdminText.Inactive).For(language);
        DetailPhone.Text = PhoneText.Format(person.Phone);
        if (person.Username is { } username)
        {
            DetailLogin.Text = username;
            DetailLogin.FlowDirection = FlowDirection.LeftToRight;
            var role = AppRoles.RoleName(person.Role).For(language);
            DetailRole.Text = person.CanLogIn || !person.IsActive ? role : role + " · " + StaffText.NoPassword.For(language);
            DetailRole.Visibility = Visibility.Visible;
            ResetButton.Visibility = Visibility.Visible;
        }
        else
        {
            DetailLogin.Text = StaffText.NoLogin.For(language);
            DetailLogin.ClearValue(FlowDirectionProperty);
            DetailRole.Visibility = Visibility.Collapsed;
            ResetButton.Visibility = Visibility.Collapsed;
        }

        DetailShift.Text = HrFormat.ShiftOf(employee, language);
        DetailDayOff.Text = HrFormat.DayOff(employee.DayOff, language);
        var hired = employee.HiredOn ?? DateOnly.FromDateTime(person.CreatedAt.ToLocalTime());
        DetailSince.Text = employee.EndedOn is { } ended
            ? StaffHrText.EndedText.Format(language, DateText.ShortDate(hired, language), DateText.ShortDate(ended, language))
            : DateText.ShortDate(hired, language);
        DetailNationalNo.Text = employee.NationalNo ?? AdminText.Dash.For(language);
        DetailLastLogin.Text = person.LastLoginAt is { } at ? DateText.DateAndTime(at, language) : StaffText.Never.For(language);

        ShowPay(employee, language);

        CardPill.Tone = employee.HasAttendanceCard ? PillTone.Good : PillTone.Neutral;
        CardPill.Text = (employee.HasAttendanceCard ? StaffHrText.CardIssued : StaffHrText.NoCard).For(language);
        FingerPill.Tone = employee.FingerprintCount > 0 ? PillTone.Info : PillTone.Neutral;
        FingerPill.Text = StaffHrText.FingerprintsCount.Format(language, NumberText.Format(employee.FingerprintCount));

        var trainer = person.Type == StaffType.ClubTrainer;
        RatingsSection.Visibility = trainer ? Visibility.Visible : Visibility.Collapsed;
        NotTrainerText.Visibility = trainer ? Visibility.Collapsed : Visibility.Visible;
        if (!trainer)
        {
            RatingsList.ItemsSource = null;
            return;
        }

        AverageText.Text = RatingMonths.Average(ratings) is { } average
            ? StaffText.AverageText.Format(language, average.ToString("0.0", CultureInfo.InvariantCulture), AdminText.Months(ratings.Count, language))
            : "";
        RatingsList.ItemsSource = ratings.Select(r => new RatingRow(
            DateText.Month(r.Year, r.Month, language),
            Enumerable.Range(1, StaffRating.MaxStars).Select(i => i <= r.Stars).ToList(),
            r.Note ?? "",
            string.IsNullOrWhiteSpace(r.Note) ? Visibility.Collapsed : Visibility.Visible,
            StaffText.RatedBy.Format(language, r.RatedBy, DateText.ShortDate(DateOnly.FromDateTime(r.UpdatedAt.ToLocalTime()), language))))
            .ToList();
        RatingsEmpty.Visibility = ratings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The salary line (from the position, read only) and the person's own extras.</summary>
    private void ShowPay(EmployeeDto employee, AppLanguage language)
    {
        PaySalary.Text = SalaryLine(employee, language);
        PayExtrasText.Text = ExtrasLine(employee, language);
    }

    private string SalaryLine(EmployeeDto employee, AppLanguage language)
    {
        var position = positions.FirstOrDefault(p => p.Id == employee.PositionId);
        if (position is null)
        {
            return StaffHrText.NoPositionPay.For(language);
        }

        var name = HrFormat.PositionName(position, language);
        return position.Terms is { SalaryNotSet: false } terms
            ? BidiText.FixNumbers(StaffHrText.SalaryFromPosition.Format(language, Money.Format(terms.Currency, terms.MonthlySalary, language), name), language)
            : StaffHrText.SalaryNotSet.Format(language, name);
    }

    private static string ExtrasLine(EmployeeDto employee, AppLanguage language)
    {
        var pay = employee.Pay;
        var parts = new List<string>();
        if (pay.MonthlyAllowance > 0)
        {
            parts.Add(StaffHrText.Allowance.Format(language, Money.Format(pay.Currency, pay.MonthlyAllowance, language)));
        }

        if (pay.OvertimeMultiplier is { } multiplier)
        {
            parts.Add(StaffHrText.OwnMultiplier.Format(language, HrFormat.Multiplier(multiplier, language)));
        }

        if (pay.ExtraLeaveDays > 0)
        {
            parts.Add(StaffHrText.ExtraLeave.Format(language, NumberText.Format(pay.ExtraLeaveDays)));
        }

        return parts.Count == 0 ? StaffHrText.NoExtras.For(language) : BidiText.FixNumbers(string.Join(" · ", parts), language);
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

    private static List<Choice> RoleChoices(AppLanguage language) =>
        [.. new[] { StaffRole.Reception, StaffRole.Cashier, StaffRole.Admin }.Select(r => new Choice(r, AppRoles.RoleName(r).For(language)))];

    private List<Choice> PositionChoices(AppLanguage language, int? current) =>
        [
            new(null, HrText.NoPosition.For(language)),
            .. positions.Where(p => p.IsActive || p.Id == current).Select(p => new Choice(p.Id, HrFormat.PositionName(p, language))),
        ];

    private List<Choice> ShiftChoices(AppLanguage language, ShiftGroup? group, int? current) =>
        [
            new(null, HrText.NoShift.For(language)),
            .. shifts.Where(s => group is null || s.Group == group || s.Id == current).Select(s => new Choice(s.Id, HrFormat.ShiftWithTimes(s, language))),
        ];

    private static List<Choice> DayOffChoices(AppLanguage language) =>
        [new(null, HrText.NoDayOff.For(language)), .. HrFormat.DaysSaturdayFirst.Select(d => new Choice(d, HrText.DayName(d).For(language)))];

    private static void SelectRole(ComboBox box, StaffRole? role)
    {
        box.SelectedItem = role is { } value ? box.Items.OfType<Choice>().FirstOrDefault(c => Equals(c.Value, value)) : null;
    }

    private static void SelectValue(ComboBox box, object? value)
    {
        box.SelectedItem = box.Items.OfType<Choice>().FirstOrDefault(c => Equals(c.Value, value)) ?? box.Items.OfType<Choice>().FirstOrDefault();
    }

    private static LocalText Named(LocalText text, string name) =>
        new(text.Format(AppLanguage.English, name), text.Format(AppLanguage.Arabic, name));

    private static TextBlock Section(LocalText title)
    {
        var block = new TextBlock { Text = title.Current, Margin = new Thickness(0, 6, 0, 0) };
        block.SetResourceReference(StyleProperty, "Text.Overline");
        return block;
    }

    private async Task EditAsync(EmployeeDto? employee)
    {
        var language = Context.Language;
        var person = employee?.Staff;
        var creating = person is null;
        var hadLogin = person?.Username is not null;
        var needsPassword = !hadLogin; // a new login gets its password here; an existing one uses "Reset password"

        var name = Forms.Text(CommonText.FullName, person?.FullName, maxLength: StaffMember.NameMaxLength);
        var phone = Forms.Text(StaffText.PhoneLabel, person?.Phone, leftToRight: true, maxLength: Member.PhoneMaxLength);
        var position = Forms.Pick(StaffHrText.PositionLabel, PositionChoices(language, employee?.PositionId), employee?.PositionId, StaffHrText.PositionHint);
        var active = Forms.Check(StaffText.ActiveLabel, person?.IsActive ?? true);
        active.VerticalAlignment = VerticalAlignment.Top; // level with the position box (the position has a hint below it)
        active.Margin = new Thickness(0, 38, 0, 0);
        var shift = Forms.Pick(StaffHrText.ShiftLabel, ShiftChoices(language, null, employee?.ShiftId), employee?.ShiftId);
        var dayOff = Forms.Pick(StaffHrText.DayOffLabel, DayOffChoices(language), employee?.DayOff);
        var nationalNo = Forms.Text(StaffHrText.NationalNoLabel, employee?.NationalNo, leftToRight: true, hint: StaffHrText.NationalNoHint, maxLength: 20);
        var hiredOn = Forms.Date(StaffHrText.HiredOnLabel, employee?.HiredOn ?? (creating ? DateOnly.FromDateTime(DateTime.Now) : null));
        var endedOn = Forms.Date(StaffHrText.EndedOnLabel, employee?.EndedOn);
        var canLogIn = Forms.Check(StaffText.CanLogIn, hadLogin);
        var username = Forms.Text(CommonText.Username, person?.Username, leftToRight: true, maxLength: StaffMember.UsernameMaxLength);
        var role = Forms.Pick(StaffText.RoleLabel, RoleChoices(language), null, StaffText.RoleHint);
        PositionDto? PositionOf(object? id) => id is int value ? positions.FirstOrDefault(p => p.Id == value) : null;
        StaffType TypeFor(PositionDto? chosen) => chosen?.StaffType ?? person?.Type ?? StaffType.Other;
        SelectRole(role.Box, person?.Role ?? StaffMember.DefaultRoleFor(TypeFor(PositionOf(employee?.PositionId))));
        var password = Forms.Password(CommonText.Password, StaffText.PasswordHint);
        var confirm = Forms.Password(CommonText.ConfirmPassword);

        var loginRows = new List<UIElement> { Forms.Columns(username.Field, role.Field) };
        if (needsPassword)
        {
            loginRows.Add(Forms.Columns(password.Field, confirm.Field));
        }

        var loginPanel = Forms.Stack([.. loginRows]);
        loginPanel.Visibility = hadLogin ? Visibility.Visible : Visibility.Collapsed;
        canLogIn.Checked += (_, _) => loginPanel.Visibility = Visibility.Visible;
        canLogIn.Unchecked += (_, _) => loginPanel.Visibility = Visibility.Collapsed;

        // Until the admin picks a role himself, it follows the position's staff type (a club trainer has no default role).
        // The shifts offered follow the position's shift group (trainers 3, the others 2).
        var roleChosen = person?.Role is not null;
        var settingRole = false;
        role.Box.SelectionChanged += (_, _) => roleChosen |= !settingRole;
        position.Box.SelectionChanged += (_, _) =>
        {
            var chosen = PositionOf(Forms.Selected<object>(position.Box));
            var keep = Forms.Selected<object>(shift.Box);
            shift.Box.ItemsSource = ShiftChoices(language, chosen?.ShiftGroup, keep as int?);
            SelectValue(shift.Box, keep);
            if (roleChosen)
            {
                return;
            }

            settingRole = true;
            SelectRole(role.Box, StaffMember.DefaultRoleFor(TypeFor(chosen)));
            settingRole = false;
        };
        if (PositionOf(employee?.PositionId) is { } current)
        {
            shift.Box.ItemsSource = ShiftChoices(language, current.ShiftGroup, employee?.ShiftId);
            SelectValue(shift.Box, employee?.ShiftId);
        }

        var error = Forms.Note("");
        error.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Bad");
        error.Visibility = Visibility.Collapsed;

        var parts = new List<UIElement>
        {
            Forms.Columns(name.Field, phone.Field),
            creating ? Forms.Columns(position.Field, new Border()) : Forms.Columns(position.Field, active),
            Section(StaffHrText.EmploymentSection),
            Forms.Columns(shift.Field, dayOff.Field),
            Forms.Columns(nationalNo.Field, hiredOn.Field),
            Forms.Columns(endedOn.Field, new Border()),
            Section(StaffHrText.LoginSection),
            canLogIn,
            loginPanel,
        };
        if (!creating)
        {
            parts.Add(Forms.Note(StaffText.SignOutNote.For(language)));
        }

        parts.Add(error);
        var saved = person;

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = creating ? StaffText.AddStaff : StaffText.EditStaff,
            Content = Forms.Stack([.. parts]),
            PrimaryText = CommonText.Save,
            Width = 680,
            OnPrimary = async () =>
            {
                error.Visibility = Visibility.Collapsed;
                var (fullName, nameError) = FormChecks.Required(name.Box.Text);
                name.Field.Error = nameError?.For(language);
                var (national, nationalError) = HrChecks.NationalNo(nationalNo.Box.Text);
                nationalNo.Field.Error = nationalError?.For(language);
                var hired = hiredOn.Box.SelectedDate is { } h ? DateOnly.FromDateTime(h) : (DateOnly?)null;
                var ended = endedOn.Box.SelectedDate is { } en ? DateOnly.FromDateTime(en) : (DateOnly?)null;
                endedOn.Field.Error = hired is { } from && ended is { } to && to < from ? HrText.ToBeforeFrom.For(language) : null;
                var chosenPosition = PositionOf(Forms.Selected<object>(position.Box));
                var job = TypeFor(chosenPosition);
                var login = canLogIn.IsChecked == true;
                string? user = null;
                StaffRole? chosenRole = null;
                string? newPassword = null;
                var ok = nameError is null && nationalError is null && endedOn.Field.Error is null;
                username.Field.Error = null;
                role.Field.Error = null;
                password.Field.Error = null;
                confirm.Field.Error = null;
                if (login)
                {
                    var (userValue, userError) = FormChecks.Required(username.Box.Text);
                    username.Field.Error = userError?.For(language);
                    user = userValue;
                    chosenRole = role.Box.SelectedItem is Choice { Value: StaffRole r } ? r : null;
                    role.Field.Error = chosenRole is null ? AdminErrors.RoleRequired.For(language) : null;
                    ok &= userError is null && chosenRole is not null;
                    if (needsPassword && saved?.Username is null)
                    {
                        newPassword = password.Box.Password;
                        if (newPassword.Length is < StaffMember.PasswordMinLength or > StaffMember.PasswordMaxLength)
                        {
                            password.Field.Error = AdminErrors.InvalidPassword.For(language);
                            ok = false;
                        }
                        else if (newPassword != confirm.Box.Password)
                        {
                            confirm.Field.Error = CommonText.PasswordsDiffer.For(language);
                            ok = false;
                        }
                    }
                }

                if (!ok || fullName is null)
                {
                    return false;
                }

                try
                {
                    if (saved is null)
                    {
                        saved = await Context.Api.CreateStaffAsync(new CreateStaffRequest(
                            fullName, job, FormChecks.Optional(phone.Box.Text), user, newPassword, chosenRole, chosenPosition?.Id)).ConfigureAwait(true);
                    }
                    else
                    {
                        var hadLoginBefore = saved.Username is not null;
                        saved = await Context.Api.UpdateStaffAsync(saved.Id, new UpdateStaffRequest(
                            fullName, job, active.IsChecked == true, FormChecks.Optional(phone.Box.Text), user, chosenRole, chosenPosition?.Id)).ConfigureAwait(true);
                        if (login && newPassword is not null && !hadLoginBefore)
                        {
                            await Context.Api.ResetStaffPasswordAsync(saved.Id, newPassword).ConfigureAwait(true);
                        }
                    }

                    await Context.Api.UpdateEmploymentAsync(saved.Id, new UpdateEmploymentRequest(
                        chosenPosition?.Id,
                        Forms.Selected<object>(shift.Box) as int?,
                        Forms.Selected<object>(dayOff.Box) as DayOfWeek?,
                        national,
                        hired,
                        ended)).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    var message = HrErrors.Describe(ex, language);
                    switch (ex.Code)
                    {
                        case "invalid_username" or "duplicate_username" or "username_required":
                            username.Field.Error = message;
                            break;
                        case "invalid_password":
                            password.Field.Error = message;
                            break;
                        case "role_required":
                            role.Field.Error = message;
                            break;
                        case "duplicate_national_no":
                            nationalNo.Field.Error = message;
                            break;
                        default:
                            error.Text = message;
                            error.Visibility = Visibility.Visible;
                            break;
                    }

                    if (saved is not null)
                    {
                        selectedId = saved.Id;
                    }

                    return false;
                }

                Context.Ui.Toast(AdminText.Saved);
                selectedId = saved.Id;
                await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>The employee's own pay extras; the salary is shown read only (it is the position's).</summary>
    private async Task EditPayAsync(EmployeeDto employee)
    {
        var language = Context.Language;
        var currency = ExchangeRates.Current.InputCurrency;
        var pay = employee.Pay;
        var position = positions.FirstOrDefault(p => p.Id == employee.PositionId);
        var positionMultiplier = HrFormat.Multiplier(position?.Terms?.OvertimeMultiplier ?? HrDefaults.OvertimeMultiplier, language);

        var salary = Forms.Note(SalaryLine(employee, language));
        salary.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Gold");
        salary.FontSize = 15;
        var allowance = Forms.Text(
            currency == Currency.Syp ? StaffHrText.AllowanceLabelSyp : StaffHrText.AllowanceLabelUsd,
            pay.MonthlyAllowance > 0 && pay.Currency == currency ? Money.FormatAmount(currency, pay.MonthlyAllowance) : "0",
            leftToRight: true,
            maxLength: 15);
        var multiplier = Forms.Text(
            StaffHrText.OwnMultiplierLabel,
            pay.OvertimeMultiplier is { } own ? HrFormat.MultiplierValue(own) : null,
            leftToRight: true,
            hint: new LocalText(
                StaffHrText.OwnMultiplierHint.Format(AppLanguage.English, positionMultiplier),
                StaffHrText.OwnMultiplierHint.Format(AppLanguage.Arabic, positionMultiplier)),
            maxLength: 5);
        var extraDays = Forms.Text(StaffHrText.ExtraLeaveLabel, pay.ExtraLeaveDays.ToString(CultureInfo.InvariantCulture), leftToRight: true, maxLength: 3);
        var note = Forms.Text(StaffHrText.PayNoteLabel, pay.Note, maxLength: 200);

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = Named(StaffHrText.PayExtrasTitle, employee.Staff.FullName),
            Content = Forms.Stack(
                salary,
                Forms.Note(StaffHrText.SalaryReadOnly.For(language)),
                Forms.Columns(allowance.Field, multiplier.Field),
                Forms.Columns(extraDays.Field, new Border()),
                note.Field),
            PrimaryText = CommonText.Save,
            Tone = DialogTone.Gold,
            Width = 620,
            OnPrimary = async () =>
            {
                var (amount, amountError) = FormChecks.Amount(allowance.Box.Text, currency);
                var (times, multiplierError) = HrChecks.Multiplier(multiplier.Box.Text, optional: true);
                var (days, daysError) = FormChecks.WholeNumber(extraDays.Box.Text, 0, 366);
                allowance.Field.Error = amountError?.For(language);
                multiplier.Field.Error = multiplierError?.For(language);
                extraDays.Field.Error = daysError?.For(language);
                if (amount is not { } a || multiplierError is not null || days is not { } d)
                {
                    return false;
                }

                try
                {
                    await Context.Api.SetStaffPayAsync(employee.Staff.Id, new SaveStaffPayRequest(a, times, d, FormChecks.Optional(note.Box.Text)))
                        .ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    allowance.Field.Error = HrErrors.Describe(ex, language);
                    return false;
                }

                Context.Ui.Toast(StaffHrText.PaySaved);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    /// <summary>The attendance QR card: shown with Copy image, Save image and Print; issue one (or a new one).</summary>
    private async Task ShowCardAsync(EmployeeDto employee)
    {
        var language = Context.Language;
        var card = await Context.Api.GetAttendanceCardAsync(employee.Staff.Id).ConfigureAwait(true);
        var view = new StaffCardView(Context.Ui);
        var none = Forms.Note(StaffHrText.NoCardText.For(language));
        var help = Forms.Note(StaffHrText.CardHelp.For(language));
        help.TextAlignment = TextAlignment.Center;
        var position = JobOf(employee, language);
        void Show(AttendanceCardDto? shown)
        {
            view.Visibility = shown is null ? Visibility.Collapsed : Visibility.Visible;
            help.Visibility = view.Visibility;
            none.Visibility = shown is null ? Visibility.Visible : Visibility.Collapsed;
            if (shown is not null)
            {
                view.Show(employee.Staff.Id, employee.Staff.FullName, position, shown.Code);
            }
        }

        Show(card);
        var issue = new Button
        {
            Content = (card is null ? StaffHrText.IssueCard : StaffHrText.ReissueCard).For(language),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0),
        };
        issue.SetResourceReference(StyleProperty, card is null ? "Button.Primary" : "Button.Ghost");
        ThemeAssist.SetIcon(issue, UiIcons.Renew);
        Responsive.SetScrollsWithContent(issue, true);
        issue.Click += async (_, _) =>
        {
            if (card is not null
                && !await Context.Ui.ConfirmAsync(StaffHrText.ReissueTitle, StaffHrText.ReissueText, StaffHrText.ReissueCard, danger: true).ConfigureAwait(true))
            {
                return;
            }

            try
            {
                card = await Context.Api.IssueAttendanceCardAsync(employee.Staff.Id).ConfigureAwait(true);
                Show(card);
                issue.Content = StaffHrText.ReissueCard.For(language);
                issue.SetResourceReference(StyleProperty, "Button.Ghost");
                Context.Ui.Toast(StaffHrText.CardIssuedToast);
                await ReloadAsync().ConfigureAwait(true);
            }
#pragma warning disable CA1031 // Any failure is shown as a toast; the dialog stays open.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Context.Ui.ShowError(ex);
            }
        };

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = Named(StaffHrText.CardTitle, employee.Staff.FullName),
            Content = Forms.Stack(none, view, help, issue),
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 560,
        }).ConfigureAwait(true);
    }

    /// <summary>The enrolled fingerprints (delete), and enrolment with the reader (off while it is not connected).</summary>
    private async Task ShowFingerprintsAsync(EmployeeDto employee)
    {
        var language = Context.Language;
        var reader = FingerprintReader;
        var list = new StackPanel();
        var empty = Forms.Note(StaffHrText.NoFingerprints.For(language));

        async Task LoadAsync()
        {
            var fingers = await Context.Api.GetStaffFingerprintsAsync(employee.Staff.Id).ConfigureAwait(true);
            list.Children.Clear();
            empty.Visibility = fingers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var enrolled in fingers.OrderBy(f => f.Finger))
            {
                list.Children.Add(FingerRow(enrolled));
            }
        }

        Border FingerRow(FingerprintDto enrolled)
        {
            var delete = new Button { Content = HrText.Delete.For(language), Tag = enrolled, VerticalAlignment = VerticalAlignment.Center };
            delete.SetResourceReference(StyleProperty, "Button.Ghost");
            ThemeAssist.SetIcon(delete, UiIcons.Trash);
            delete.Click += async (_, _) =>
            {
                if (!await Context.Ui.ConfirmAsync(StaffHrText.DeleteFingerTitle, StaffHrText.DeleteFingerText, HrText.Delete, danger: true).ConfigureAwait(true))
                {
                    return;
                }

                try
                {
                    await Context.Api.DeleteFingerprintAsync(enrolled.Id).ConfigureAwait(true);
                    Context.Ui.Toast(StaffHrText.FingerDeleted);
                    await LoadAsync().ConfigureAwait(true);
                    await ReloadAsync().ConfigureAwait(true);
                }
#pragma warning disable CA1031 // Any failure is shown as a toast; the dialog stays open.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    Context.Ui.ShowError(ex);
                }
            };
            DockPanel.SetDock(delete, Dock.Right);
            var title = new TextBlock { Text = StaffHrText.FingerName(enrolled.Finger).For(language) };
            title.SetResourceReference(StyleProperty, "Text.Strong");
            var detail = new TextBlock
            {
                Text = BidiText.FixNumbers(
                    StaffHrText.EnrolledBy.Format(language, DateText.ShortDate(DateOnly.FromDateTime(enrolled.EnrolledAt.ToLocalTime()), language), enrolled.EnrolledBy),
                    language),
                TextWrapping = TextWrapping.Wrap,
            };
            detail.SetResourceReference(StyleProperty, "Text.Caption");
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(title);
            text.Children.Add(detail);
            var icon = new Gym.UI.Controls.Icon { Data = HrIcons.Fingerprint, Size = 22, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            icon.SetResourceReference(Gym.UI.Controls.Icon.ForegroundProperty, "Brush.Accent");
            DockPanel.SetDock(icon, Dock.Left);
            var row = new DockPanel();
            row.Children.Add(delete);
            row.Children.Add(icon);
            row.Children.Add(text);
            var border = new Border { Child = row, Padding = new Thickness(12, 6, 6, 6), Margin = new Thickness(0, 0, 0, 8) };
            border.SetResourceReference(StyleProperty, "Card.Inset");
            return border;
        }

        await LoadAsync().ConfigureAwait(true);

        var connected = reader.State == FingerprintReaderState.Ready;
        var finger = Forms.Pick(
            StaffHrText.FingerLabel,
            Enum.GetValues<FingerPosition>().Select(f => new Choice(f, StaffHrText.FingerName(f).For(language))),
            FingerPosition.RightIndex);
        finger.Box.IsEnabled = connected;
        var enroll = new Button { Content = StaffHrText.Enroll.For(language), IsEnabled = connected, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 2) };
        enroll.SetResourceReference(StyleProperty, "Button.Secondary");
        ThemeAssist.SetIcon(enroll, HrIcons.Fingerprint);
        var state = Forms.Note(reader.State switch
        {
            FingerprintReaderState.Ready => StaffHrText.ReaderReady.Format(language, reader.Name),
            FingerprintReaderState.Error => StaffHrText.ReaderError.For(language),
            _ => HrErrors.ReaderNotConnected.For(language) + ". " + StaffHrText.ReaderNotConnectedHint.For(language),
        });
        state.SetResourceReference(TextBlock.ForegroundProperty, connected ? "Brush.Good" : "Brush.Warning");
        var progress = Forms.Note("");
        enroll.Click += async (_, _) =>
        {
            enroll.IsEnabled = false;
            try
            {
                var done = new Progress<int>(presses => progress.Text = StaffHrText.EnrollProgress.Format(language, presses));
                var enrollment = await reader.EnrollAsync(done).ConfigureAwait(true);
                await Context.Api.EnrollStaffFingerprintAsync(
                    employee.Staff.Id,
                    new EnrollFingerprintRequest(Forms.Selected<FingerPosition>(finger.Box), enrollment.Format, enrollment.Template, enrollment.Device))
                    .ConfigureAwait(true);
                progress.Text = "";
                Context.Ui.Toast(StaffHrText.Enrolled);
                await LoadAsync().ConfigureAwait(true);
                await ReloadAsync().ConfigureAwait(true);
            }
            catch (FingerprintReaderNotConnectedException)
            {
                Context.Ui.Toast(HrErrors.ReaderNotConnected, ToastKind.Warning);
            }
#pragma warning disable CA1031 // Any reader or server failure is shown as a toast; the dialog stays open.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Context.Ui.ShowError(ex);
            }
            finally
            {
                enroll.IsEnabled = reader.State == FingerprintReaderState.Ready;
            }
        };

        var enrollRow = Forms.Columns(finger.Field, enroll);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = Named(StaffHrText.FingerprintsTitle, employee.Staff.FullName),
            Content = Forms.Stack(list, empty, enrollRow, state, Forms.Note(StaffHrText.EnrollHint.For(language)), progress),
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 600,
        }).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: the edit dialog of the chosen person (not awaited: the dialog stays open).</summary>
    internal void EditSelectedForSmoke()
    {
        if (SelectedEmployee is { } employee)
        {
            _ = EditAsync(employee);
        }
    }

    /// <summary>Smoke screenshots: the rating dialog of the chosen club trainer.</summary>
    internal void RateSelectedForSmoke()
    {
        if (Selected is { Type: StaffType.ClubTrainer } person)
        {
            _ = RateAsync(person);
        }
    }

    /// <summary>Smoke screenshots: a person with pay extras of his own, and the pay extras dialog.</summary>
    internal async Task PayForSmokeAsync()
    {
        await SelectForSmokeAsync(e => e.Pay.MonthlyAllowance > 0).ConfigureAwait(true);
        if (SelectedEmployee is { } employee)
        {
            _ = EditPayAsync(employee);
        }
    }

    /// <summary>Smoke screenshots: the attendance card of a person who has one.</summary>
    internal async Task CardForSmokeAsync()
    {
        await SelectForSmokeAsync(e => e.HasAttendanceCard && e.Staff.IsActive).ConfigureAwait(true);
        if (SelectedEmployee is { } employee)
        {
            _ = ShowCardAsync(employee);
        }
    }

    /// <summary>Smoke screenshots: the fingerprints of a person with enrolled fingers (the reader is not connected).</summary>
    internal async Task FingerprintsForSmokeAsync()
    {
        await SelectForSmokeAsync(e => e.FingerprintCount > 1).ConfigureAwait(true);
        if (SelectedEmployee is { } employee)
        {
            _ = ShowFingerprintsAsync(employee);
        }
    }

    /// <summary>Smoke screenshots: the details of a non-trainer with his position, shift and pay (e.g. a supervisor).</summary>
    internal Task ShowOtherJobForSmokeAsync() => SelectForSmokeAsync(e => e.Staff.Type == StaffType.Other && e.Pay.MonthlyAllowance > 0);

    private async Task SelectForSmokeAsync(Func<EmployeeDto, bool> match)
    {
        selectedId = employees.FirstOrDefault(match)?.Staff.Id ?? selectedId;
        ShowList();
        await LoadRatingsAsync(CancellationToken.None).ConfigureAwait(true);
    }

    private async Task ResetPasswordAsync(StaffDto person)
    {
        var language = Context.Language;
        var password = Forms.Password(StaffText.NewPassword, StaffText.PasswordHint);
        var confirm = Forms.Password(CommonText.ConfirmPassword);
        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = Named(StaffText.ResetTitle, person.FullName),
            Content = Forms.Stack(password.Field, confirm.Field, Forms.Note(StaffText.SignOutNote.For(language))),
            PrimaryText = CommonText.Save,
            OnPrimary = async () =>
            {
                var value = password.Box.Password;
                password.Field.Error = value.Length is < StaffMember.PasswordMinLength or > StaffMember.PasswordMaxLength
                    ? AdminErrors.InvalidPassword.For(language)
                    : null;
                confirm.Field.Error = password.Field.Error is null && value != confirm.Box.Password ? CommonText.PasswordsDiffer.For(language) : null;
                if (password.Field.Error is not null || confirm.Field.Error is not null)
                {
                    return false;
                }

                try
                {
                    await Context.Api.ResetStaffPasswordAsync(person.Id, value).ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    password.Field.Error = AdminErrors.Describe(ex, language);
                    return false;
                }

                Context.Ui.Toast(StaffText.PasswordChanged);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async Task RateAsync(StaffDto trainer)
    {
        var language = Context.Language;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var history = ratings;
        var month = Forms.Pick(
            StaffText.MonthLabel,
            RatingMonths.Recent(today).Select(m => new Choice(m, DateText.Month(m.Year, m.Month, language))),
            RatingMonths.Default(today));

        var stars = 0;
        var buttons = new List<Button>();
        var starsRow = new StackPanel { Orientation = Orientation.Horizontal };
        var starsText = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
        starsText.SetResourceReference(StyleProperty, "Text.Caption");
        void Paint()
        {
            foreach (var button in buttons)
            {
                var on = (int)button.Tag <= stars;
                button.SetResourceReference(ForegroundProperty, on ? "Brush.Gold" : "Brush.TextSecondary");
                button.SetResourceReference(BorderBrushProperty, on ? "Brush.GoldLine" : "Brush.Line");
            }

            starsText.Text = stars == 0 ? "" : StaffText.StarsValue.Format(language, stars);
        }

        for (var i = StaffRating.MinStars; i <= StaffRating.MaxStars; i++)
        {
            var value = i;
            var button = new Button { Tag = value, Margin = new Thickness(value == StaffRating.MinStars ? 0 : 6, 0, 0, 0) };
            button.SetResourceReference(StyleProperty, "Button.Icon");
            ThemeAssist.SetIcon(button, UiIcons.Star);
            AutomationProperties.SetName(button, StaffText.StarsValue.Format(language, value));
            button.Click += (_, _) =>
            {
                stars = value;
                Paint();
            };
            buttons.Add(button);
            starsRow.Children.Add(button);
        }

        starsRow.Children.Add(starsText);
        var starsField = Forms.Field(StaffText.StarsLabel, starsRow, null);
        var note = Forms.MultiLine(AdminText.Note, null, StaffRating.NoteMaxLength);
        var replaceHint = Forms.Note(StaffText.ReplaceHint.For(language));
        replaceHint.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Warning");

        RatingMonth Chosen() => month.Box.SelectedItem is Choice { Value: RatingMonth m } ? m : RatingMonths.Default(today);
        void Prefill()
        {
            var existing = RatingMonths.Find(history, Chosen());
            stars = existing?.Stars ?? 0;
            note.Box.Text = existing?.Note ?? "";
            replaceHint.Visibility = existing is null ? Visibility.Collapsed : Visibility.Visible;
            starsField.Error = null;
            Paint();
        }

        month.Box.SelectionChanged += (_, _) => Prefill();
        Prefill();

        await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = Named(StaffText.RateTitle, trainer.FullName),
            Content = Forms.Stack(month.Field, replaceHint, starsField, note.Field),
            PrimaryText = CommonText.Save,
            Tone = DialogTone.Gold,
            OnPrimary = async () =>
            {
                if (stars is < StaffRating.MinStars or > StaffRating.MaxStars)
                {
                    starsField.Error = AdminErrors.InvalidStars.For(language);
                    return false;
                }

                var chosen = Chosen();
                try
                {
                    await Context.Api.SetRatingAsync(trainer.Id, chosen.Year, chosen.Month, new SetRatingRequest(stars, FormChecks.Optional(note.Box.Text)))
                        .ConfigureAwait(true);
                }
                catch (GymApiException ex)
                {
                    starsField.Error = AdminErrors.Describe(ex, language);
                    return false;
                }

                Context.Ui.Toast(StaffText.RatingSaved);
                await ReloadAsync().ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    private async void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (showing)
        {
            return;
        }

        selectedId = (StaffGrid.SelectedItem as StaffRow)?.Staff.Id;
        try
        {
            ShowDetail();
            await LoadRatingsAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private void OnInactiveChanged(object sender, RoutedEventArgs e) => ShowList();

    private async void OnAddClick(object sender, RoutedEventArgs e) => await EditAsync(null).ConfigureAwait(true);

    private async void OnEditClick(object sender, RoutedEventArgs e)
    {
        if (SelectedEmployee is { } employee)
        {
            await EditAsync(employee).ConfigureAwait(true);
        }
    }

    private async void OnGridDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (StaffGrid.SelectedItem is StaffRow row && employees.FirstOrDefault(x => x.Staff.Id == row.Staff.Id) is { } employee)
        {
            await EditAsync(employee).ConfigureAwait(true);
        }
    }

    private async void OnResetClick(object sender, RoutedEventArgs e)
    {
        if (Selected is { Username: not null } person)
        {
            await ResetPasswordAsync(person).ConfigureAwait(true);
        }
    }

    private async void OnRateClick(object sender, RoutedEventArgs e)
    {
        if (Selected is { Type: StaffType.ClubTrainer } trainer)
        {
            await RateAsync(trainer).ConfigureAwait(true);
        }
    }

    private async void OnPayClick(object sender, RoutedEventArgs e)
    {
        if (SelectedEmployee is { } employee)
        {
            await EditPayAsync(employee).ConfigureAwait(true);
        }
    }

    private async void OnCardClick(object sender, RoutedEventArgs e)
    {
        if (SelectedEmployee is not { } employee)
        {
            return;
        }

        try
        {
            await ShowCardAsync(employee).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    private async void OnFingerprintsClick(object sender, RoutedEventArgs e)
    {
        if (SelectedEmployee is not { } employee)
        {
            return;
        }

        try
        {
            await ShowFingerprintsAsync(employee).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Any failure is shown as a toast; the page stays usable.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.ShowError(ex);
        }
    }

    /// <summary>H3: the person's contracts and the policies he acknowledged (the contracts page opens from there).</summary>
    private async void OnDocumentsClick(object sender, RoutedEventArgs e)
    {
        if (Selected is { } person)
        {
            await StaffDocuments.ShowAsync(this, Context, person).ConfigureAwait(true);
        }
    }

    /// <summary>Smoke screenshots (H3): the documents window of the person with the most contracts.</summary>
    internal async Task DocumentsForSmokeAsync()
    {
        var counts = (await Context.Api.GetStaffContractsAsync().ConfigureAwait(true)).GroupBy(c => c.StaffId).ToDictionary(g => g.Key, g => g.Count());
        var most = counts.Count == 0 ? 0 : counts.Values.Max();
        await SelectForSmokeAsync(e => counts.GetValueOrDefault(e.Staff.Id) == most && most > 0).ConfigureAwait(true);
        if (Selected is { } person)
        {
            _ = StaffDocuments.ShowAsync(this, Context, person);
        }
    }

    /// <summary>A row of the staff list (Job: the position's name).</summary>
    public sealed record StaffRow(
        StaffDto Staff,
        string Name,
        string Job,
        string Login,
        FlowDirection LoginFlow,
        string Role,
        Visibility RoleVisibility,
        string Phone,
        string StatusText,
        PillTone Tone);

    /// <summary>A month in the ratings history: 5 stars (true = given).</summary>
    public sealed record RatingRow(string MonthText, IReadOnlyList<bool> Stars, string Note, Visibility NoteVisibility, string ByText);
}
