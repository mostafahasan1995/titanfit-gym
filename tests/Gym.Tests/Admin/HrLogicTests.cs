using System.Windows.Media;
using System.Windows.Media.Imaging;
using Gym.Admin;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Camera;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception.Logic;
using Gym.UI;

namespace Gym.Tests.Admin;

/// <summary>The Admin HR screens' logic (H1): formats, form checks, the today board, issues, overtime, the week, the QR card.</summary>
public sealed class HrLogicTests
{
    private static readonly DateOnly Friday = new(2026, 12, 4);

    private static string Plain(string text) => text.Replace(BidiText.Lrm.ToString(), "", StringComparison.Ordinal).Replace(BidiText.Rlm.ToString(), "", StringComparison.Ordinal);

    [Theory]
    [InlineData(0, "0 min", "0 د")]
    [InlineData(45, "45 min", "45 د")]
    [InlineData(65, "1 h 05 min", "1 س 05 د")]
    [InlineData(120, "2 h", "2 س")]
    [InlineData(450, "7 h 30 min", "7 س 30 د")]
    [InlineData(-25, "-25 min", "-25 د")]
    public void Minutes_read_as_hours_and_minutes(int minutes, string english, string arabic)
    {
        Assert.Equal(english, HrFormat.Minutes(minutes, AppLanguage.English));
        Assert.Equal(arabic, Plain(HrFormat.Minutes(minutes, AppLanguage.Arabic)));
        Assert.Contains(BidiText.Lrm, HrFormat.Minutes(minutes, AppLanguage.Arabic)); // numbers kept in order inside Arabic
    }

    [Fact]
    public void Zero_minutes_show_a_dash_where_asked()
    {
        Assert.Equal("—", HrFormat.MinutesOrDash(0, AppLanguage.English));
        Assert.Equal("15 min", HrFormat.MinutesOrDash(15, AppLanguage.English));
    }

    [Fact]
    public void The_week_starts_on_saturday()
    {
        Assert.Equal(new DateOnly(2026, 11, 28), HrFormat.WeekStart(Friday));
        Assert.Equal(new DateOnly(2026, 11, 28), HrFormat.WeekStart(new DateOnly(2026, 11, 28)));
        Assert.Equal(new DateOnly(2026, 12, 5), HrFormat.WeekStart(new DateOnly(2026, 12, 6)));
        var week = HrFormat.WeekDays(HrFormat.WeekStart(Friday));
        Assert.Equal(7, week.Count);
        Assert.Equal(DayOfWeek.Saturday, week[0].DayOfWeek);
        Assert.Equal(DayOfWeek.Friday, week[^1].DayOfWeek);
        Assert.Equal(DayOfWeek.Saturday, HrFormat.DaysSaturdayFirst[0]);
    }

    [Fact]
    public void Multipliers_hourly_rates_and_days_are_short()
    {
        Assert.Equal("×1.5", HrFormat.Multiplier(1.5m, AppLanguage.English));
        Assert.Equal("×1", HrFormat.Multiplier(1m, AppLanguage.English));
        Assert.Equal("1.25", HrFormat.MultiplierValue(1.25m));
        var terms = new PositionTermsDto(1, 1, new DateOnly(2026, 12, 1), 240m, Currency.Usd, 208, 1m, 14, "Admin", DateTime.UtcNow);
        Assert.Equal("$1.15 / hour", HrFormat.HourlyRate(terms, AppLanguage.English));
        var pounds = terms with { MonthlySalary = 2_080_000m, Currency = Currency.Syp };
        Assert.Equal("10,000 SYP / hour", HrFormat.HourlyRate(pounds, AppLanguage.English));
        Assert.Equal("14 days", HrFormat.Days(14, AppLanguage.English));
        Assert.Equal("يومان", HrFormat.Days(2, AppLanguage.Arabic));
        Assert.Equal("0 days", HrFormat.Days(0, AppLanguage.English));
        Assert.Contains(BidiText.Lrm, HrFormat.Days(-3, AppLanguage.Arabic)); // a balance below 0 keeps its minus in front
    }

    [Fact]
    public void Names_fall_back_to_the_other_language()
    {
        Assert.Equal("Chef", HrFormat.Name("Chef", "شيف", AppLanguage.English));
        Assert.Equal("شيف", HrFormat.Name("Chef", "شيف", AppLanguage.Arabic));
        Assert.Equal("Chef", HrFormat.Name("Chef", " ", AppLanguage.Arabic));
        Assert.Equal("07:00–12:00", HrFormat.TimeRange(new TimeOnly(7, 0), new TimeOnly(12, 0), AppLanguage.English));
    }

    [Fact]
    public void The_week_grid_and_tables_use_short_times_and_days()
    {
        Assert.Equal("7–12", HrFormat.ShortRange(new TimeOnly(7, 0), new TimeOnly(12, 0), AppLanguage.English));
        Assert.Equal("12–17:30", HrFormat.ShortRange(new TimeOnly(12, 0), new TimeOnly(17, 30), AppLanguage.English));
        Assert.Equal("17:30–23", Plain(HrFormat.ShortRange(new TimeOnly(17, 30), new TimeOnly(23, 0), AppLanguage.Arabic)));
        Assert.Equal("4 Dec", HrFormat.DayMonth(Friday, AppLanguage.English));
        Assert.Equal("4 كانون الأول", HrFormat.DayMonth(Friday, AppLanguage.Arabic));
        Assert.Equal("Fri 4 Dec", HrFormat.DayHead(Friday, AppLanguage.English));
    }

    [Theory]
    [InlineData("7", 7, 0)]
    [InlineData("07:30", 7, 30)]
    [InlineData(" 1730 ", 17, 30)]
    [InlineData("17.30", 17, 30)]
    [InlineData("١٧:٣٠", 17, 30)]
    [InlineData("23:00", 23, 0)]
    [InlineData("0:05", 0, 5)]
    public void Times_are_read_in_any_common_form(string text, int hour, int minute)
    {
        var (value, error) = HrChecks.Time(text);
        Assert.Null(error);
        Assert.Equal(new TimeOnly(hour, minute), value);
    }

    [Theory]
    [InlineData("24:00")]
    [InlineData("7:60")]
    [InlineData("abc")]
    [InlineData("12345")]
    public void Wrong_times_are_explained(string text) => Assert.Equal(HrText.TimeInvalid, HrChecks.Time(text).Error);

    [Fact]
    public void A_time_range_ends_after_it_starts()
    {
        Assert.Equal(AdminText.Required, HrChecks.Time(" ").Error);
        Assert.Null(HrChecks.TimeRange(new TimeOnly(15, 0), new TimeOnly(23, 0)));
        Assert.Equal(HrText.EndAfterStart, HrChecks.TimeRange(new TimeOnly(15, 0), new TimeOnly(15, 0)));
        Assert.Equal(HrText.EndAfterStart, HrChecks.TimeRange(new TimeOnly(17, 30), new TimeOnly(7, 0)));
    }

    [Theory]
    [InlineData("1", "1")]
    [InlineData("1.5", "1.5")]
    [InlineData("١٫٥", "1.5")]
    [InlineData("×1.25", "1.25")]
    [InlineData("10", "10")]
    public void Overtime_multipliers_are_read(string text, string expected)
    {
        var (value, error) = HrChecks.Multiplier(text);
        Assert.Null(error);
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), value);
    }

    [Fact]
    public void Wrong_or_empty_multipliers()
    {
        Assert.Equal(HrText.MultiplierInvalid, HrChecks.Multiplier("0").Error);
        Assert.Equal(HrText.MultiplierInvalid, HrChecks.Multiplier("10.5").Error);
        Assert.Equal(HrText.MultiplierInvalid, HrChecks.Multiplier("one").Error);
        Assert.Equal(AdminText.Required, HrChecks.Multiplier("").Error);
        var (none, noError) = HrChecks.Multiplier("", optional: true); // the employee's own multiplier: empty = the position's
        Assert.Null(none);
        Assert.Null(noError);
    }

    [Fact]
    public void The_national_number_is_empty_or_11_digits()
    {
        Assert.Null(HrChecks.NationalNo(" ").Value);
        Assert.Null(HrChecks.NationalNo(" ").Error);
        Assert.Equal("01020011223", HrChecks.NationalNo(" 01020011223 ").Value);
        Assert.Null(HrChecks.NationalNo(" 01020011223 ").Error);
        Assert.Equal("01020011223", HrChecks.NationalNo("٠١٠٢٠٠١١٢٢٣").Value);
        Assert.Equal(HrText.NationalNoInvalid, HrChecks.NationalNo("12345").Error);
        Assert.Equal(HrText.NationalNoInvalid, HrChecks.NationalNo("0102001122A").Error);
    }

    [Fact]
    public void Leave_days_and_the_sick_leave_reason_or_photo()
    {
        var same = HrChecks.DayRange(Friday, Friday);
        Assert.Null(same.FromError);
        Assert.Null(same.ToError);
        Assert.Equal(HrText.ToBeforeFrom, HrChecks.DayRange(Friday, Friday.AddDays(-1)).ToError);
        Assert.Equal(HrText.DateRequired, HrChecks.DayRange(null, Friday).FromError);
        Assert.Equal(HrText.DateRequired, HrChecks.DayRange(Friday, null).ToError);

        Assert.Equal(LeaveText.SickNeedsReason, HrChecks.SickLeave(LeaveType.Sick, " ", hasPhoto: false));
        Assert.Null(HrChecks.SickLeave(LeaveType.Sick, "Flu", hasPhoto: false));
        Assert.Null(HrChecks.SickLeave(LeaveType.Sick, null, hasPhoto: true));
        Assert.Null(HrChecks.SickLeave(LeaveType.Annual, null, hasPhoto: false));
        Assert.Null(HrChecks.SickLeave(LeaveType.Unpaid, null, hasPhoto: false));
    }

    [Fact]
    public void Report_photos_are_jpeg_or_png_up_to_5_MB()
    {
        Assert.Equal("image/jpeg", HrChecks.Photo("report.JPG", 300_000).ContentType);
        Assert.Null(HrChecks.Photo("report.JPG", 300_000).Error);
        Assert.Equal("image/png", HrChecks.Photo("scan.png", HrChecks.MaxPhotoBytes).ContentType);
        Assert.Equal(HrErrors.AttachmentTooBig, HrChecks.Photo("scan.png", HrChecks.MaxPhotoBytes + 1).Error);
        Assert.Equal(HrErrors.AttachmentType, HrChecks.Photo("report.pdf", 1000).Error);
    }

    [Fact]
    public void Pay_changes_start_from_last_month_up_to_a_year_ahead()
    {
        var months = HrChecks.EffectiveMonths(Friday);

        Assert.Equal(new DateOnly(2026, 11, 1), months[0]);
        Assert.Equal(new DateOnly(2026, 12, 1), months[1]);
        Assert.Equal(new DateOnly(2027, 12, 1), months[^1]);
        Assert.All(months, m => Assert.Equal(1, m.Day));
    }

    [Theory]
    [InlineData("45", 45)]
    [InlineData("1:30", 90)]
    [InlineData("٩٠", 90)]
    public void Minutes_are_read_from_a_form(string text, int expected) => Assert.Equal(expected, HrChecks.Minutes(text, 600).Value);

    [Fact]
    public void A_day_shows_its_issues()
    {
        var late = Day(AttendanceDayStatus.Present, late: 20, early: 10);
        Assert.Equal(DayIssues.Late | DayIssues.EarlyLeave, AttendanceLogic.IssuesOf(late));
        Assert.Equal(DayIssues.MissingOut, AttendanceLogic.IssuesOf(Day(AttendanceDayStatus.MissingOut, missingOut: true)));
        Assert.Equal(DayIssues.Absent, AttendanceLogic.IssuesOf(Day(AttendanceDayStatus.Absent)));
        Assert.Equal(DayIssues.OvertimeWaiting, AttendanceLogic.IssuesOf(Day(AttendanceDayStatus.Present), overtimeWaiting: true));
        Assert.Equal(DayIssues.None, AttendanceLogic.IssuesOf(Day(AttendanceDayStatus.Present)));
        Assert.Equal(DayIssues.None, AttendanceLogic.IssuesOf(Day(AttendanceDayStatus.Leave)));
    }

    [Fact]
    public void Issues_only_keeps_late_early_missing_absent_and_waiting_overtime()
    {
        var waitingDay = Day(AttendanceDayStatus.Present, staffId: 7, date: Friday.AddDays(-1));
        var days = new[]
        {
            Day(AttendanceDayStatus.Present),
            Day(AttendanceDayStatus.Present, late: 5),
            Day(AttendanceDayStatus.Absent, staffId: 3),
            waitingDay,
            Day(AttendanceDayStatus.DayOff, staffId: 4),
        };
        var overtime = new[] { Overtime(7, Friday.AddDays(-1), recorded: 40, requested: 0, approved: 0) };

        var issues = AttendanceLogic.IssuesOnly(days, overtime);

        Assert.Equal(3, issues.Count);
        Assert.Contains(waitingDay, issues);
        Assert.DoesNotContain(issues, d => d.Status == AttendanceDayStatus.DayOff);
    }

    [Fact]
    public void The_today_board_sorts_people_in_late_expected_and_gone()
    {
        var today = Friday;
        var inNow = Day(AttendanceDayStatus.Present, staffId: 1, date: today, punches: 1, late: 12);
        var gone = Day(AttendanceDayStatus.Present, staffId: 2, date: today, punches: 2);
        var expected = Day(AttendanceDayStatus.Upcoming, staffId: 3, date: today);
        var off = Day(AttendanceDayStatus.DayOff, staffId: 4, date: today) with { ShiftStart = null, ShiftEnd = null };
        var earlier = new[]
        {
            Day(AttendanceDayStatus.MissingOut, staffId: 5, date: today.AddDays(-2), punches: 1, missingOut: true),
            Day(AttendanceDayStatus.Absent, staffId: 6, date: today.AddDays(-1)),
        };

        var board = AttendanceLogic.Today([inNow, gone, expected, off], earlier, today);

        Assert.Equal(new[] { 1 }, board.InNow.Select(d => d.StaffId));
        Assert.Equal(new[] { 1 }, board.Late.Select(d => d.StaffId));
        Assert.Equal(new[] { 3 }, board.NotArrived.Select(d => d.StaffId));
        Assert.Equal(new[] { 2 }, board.Left.Select(d => d.StaffId));
        Assert.Equal(new[] { 5 }, board.MissingOutEarlier.Select(d => d.StaffId));
        Assert.True(AttendanceLogic.IsOverdue(expected, new TimeOnly(7, 30)));
        Assert.False(AttendanceLogic.IsOverdue(expected, new TimeOnly(6, 50)));
    }

    [Fact]
    public void Fewer_hours_is_a_notice_and_overtime_has_a_state()
    {
        var row = new AttendanceMonthRowDto(1, "Sara", "Receptionist", "موظف استقبال", 9_600, 9_000, 30, 0, 60, 20, 20, 1, 1, 0, 0);
        Assert.True(AttendanceLogic.FewerHours(row));
        Assert.Equal(600, row.ShortMinutes);
        Assert.False(AttendanceLogic.FewerHours(row with { WorkedMinutes = 9_600 }));
        Assert.False(AttendanceLogic.FewerHours(row with { TargetMinutes = 0, WorkedMinutes = 0 }));

        Assert.Equal(OvertimeState.Requested, AttendanceLogic.StateOf(Overtime(1, Friday, 0, 0, 0)));
        Assert.Equal(OvertimeState.Paid, AttendanceLogic.StateOf(Overtime(1, Friday, 120, 120, 0)));
        Assert.Equal(OvertimeState.Waiting, AttendanceLogic.StateOf(Overtime(1, Friday, 40, 0, 0)));
        Assert.Equal(OvertimeState.PartlyPaid, AttendanceLogic.StateOf(Overtime(1, Friday, 40, 0, 20, approvedAt: DateTime.UtcNow)));
        var month = new[] { Overtime(1, Friday, 40, 0, 0), Overtime(1, Friday.AddDays(-1), 30, 10, 0), Overtime(2, Friday, 50, 0, 0) };
        Assert.Equal(60, AttendanceLogic.WaitingMinutes(month, 1));
    }

    [Fact]
    public async Task The_week_groups_the_staff_by_their_shift_with_the_days_changed()
    {
        var api = new SampleGymApi(Friday);
        var start = HrFormat.WeekStart(Friday.AddDays(2));
        var days = await api.GetScheduleAsync(start, start.AddDays(6));
        var shifts = await api.GetWorkShiftsAsync();

        var groups = AttendanceLogic.Week(days, await api.GetEmployeesAsync(includeInactive: false), shifts, start);

        var order = groups.Select(g => shifts.Select(s => s.Id).ToList().IndexOf(g.Shift!.Id)).ToList();
        Assert.True(groups.Count >= 4);
        Assert.Equal(order.Order(), order); // in the shifts' order (trainers first)
        Assert.DoesNotContain(-1, order);
        Assert.All(groups, g => Assert.All(g.Rows, r => Assert.Equal(7, r.Days.Count)));
        Assert.Contains(groups.SelectMany(g => g.Rows).SelectMany(r => r.Days), d => d is { IsOverride: true });
        Assert.Contains(groups.SelectMany(g => g.Rows).SelectMany(r => r.Days), d => d is { IsDayOff: true });
    }

    [Fact]
    public void Staff_of_other_jobs_are_not_club_trainers()
    {
        Assert.Equal(StaffHrText.TypeOther, StaffPage.JobName(StaffType.Other));
        Assert.Equal(StaffText.TypeClubTrainer, StaffPage.JobName(StaffType.ClubTrainer));
        var staff = new StaffDto(11, "ليلى عثمان", null, StaffType.Other, true, null, null, false, DateTime.UtcNow, null, 6);
        var employee = new EmployeeDto(
            staff, 6, "Supervisor", "مشرف", null, null, null, null, null, null, null, null, null, false, 0, new StaffPayDto(0, Currency.Usd, null, 0));
        Assert.Equal("Supervisor", StaffPage.JobOf(employee, AppLanguage.English));
        Assert.Equal("مشرف", StaffPage.JobOf(employee, AppLanguage.Arabic));
        Assert.Equal("Other job", StaffPage.JobOf(employee with { PositionId = null }, AppLanguage.English));
    }

    [Fact]
    public void The_HR_pages_form_the_staff_group_with_the_contracts()
    {
        // v0.8 (owner, 2026-12-09): Staff, Positions, Shifts / schedule, Attendance (+ overtime), Leave, Contracts.
        var pages = AdminApp.Definition.Pages;
        var hr = pages.Select((p, i) => (p, i)).Where(x => x.p.Group == AdminNav.Staff).Select(x => x.i).ToList();

        Assert.Equal(new[] { "staff", "positions", "schedule", "attendance", "overtime", "leave", AdminDocuments.ContractsId }, hr.Select(i => pages[i].Id));
        Assert.Equal(hr.Count, hr[^1] - hr[0] + 1); // one run, so the group header shows once
        Assert.Equal(pages.Count, pages.Select(p => p.Id).Distinct().Count());
        Assert.All(AdminHr.SmokeStates, s => Assert.Contains(pages, p => p.Id == s.PageId));
    }

    [Theory]
    [InlineData("payroll_paid")]
    [InlineData("duplicate_national_no")]
    [InlineData("invalid_range")]
    [InlineData("no_attendance_card")]
    [InlineData("not_absent")]
    [InlineData("overlapping_leave")]
    public void Server_HR_errors_have_their_own_messages(string code)
    {
        var error = new Gym.Client.GymApiException(System.Net.HttpStatusCode.Conflict, code, "server text");

        Assert.NotEqual("server text", HrErrors.Describe(error, AppLanguage.English));
        Assert.DoesNotContain("server text", HrErrors.Describe(error, AppLanguage.Arabic), StringComparison.Ordinal);
        Assert.Equal(
            Gym.Admin.Logic.AdminErrors.LastAdmin.En,
            HrErrors.Describe(new Gym.Client.GymApiException(System.Net.HttpStatusCode.Conflict, "last_admin", "x"), AppLanguage.English));
    }

    [Fact]
    public void The_staff_QR_card_reads_back_as_the_same_code()
    {
        var code = StaffCardCode.Generate();
        var png = StaffCardQr.CreatePng(code);

        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());
        Assert.Equal("TITANFIT-staff-12.png", StaffCardQr.FileName(12));
        var decoded = RunOnSta(() =>
        {
            using var stream = new MemoryStream(png);
            var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            var gray = new FormatConvertedBitmap(frame, PixelFormats.Gray8, null, 0);
            var pixels = new byte[gray.PixelWidth * gray.PixelHeight];
            gray.CopyPixels(pixels, gray.PixelWidth, 0);
            return new QrDecoder(tryHarder: true).DecodeGray(pixels, gray.PixelWidth, gray.PixelHeight);
        });
        Assert.Equal(code, decoded);
    }

    private static AttendanceDayDto Day(
        AttendanceDayStatus status, int staffId = 1, DateOnly? date = null, int punches = 0, int late = 0, int early = 0, bool missingOut = false)
    {
        var day = date ?? Friday.AddDays(-3);
        var list = Enumerable.Range(0, punches)
            .Select(i => new PunchDto(i + 1, staffId, "S" + staffId, day.ToDateTime(new TimeOnly(7 + i, 0), DateTimeKind.Utc), i % 2 == 0 ? PunchDirection.In : PunchDirection.Out, PunchMethod.QrCard, "Reception 1"))
            .ToList();
        return new AttendanceDayDto(
            staffId, "S" + staffId, day, status, 4, new TimeOnly(7, 0), new TimeOnly(15, 0), 480,
            list.FirstOrDefault()?.At, list.Count >= 2 ? list[^1].At : null, punches >= 2 ? 60 : 0, late, early, 0, missingOut, null, null, list);
    }

    private static OvertimeDayDto Overtime(int staffId, DateOnly date, int recorded, int requested, int approved, DateTime? approvedAt = null) =>
        new(staffId, "S" + staffId, date, new TimeOnly(7, 0), new TimeOnly(15, 0), recorded, requested, approved, [], approvedAt is null ? null : "Admin", approvedAt);

    private static T RunOnSta<T>(Func<T> work)
    {
        T result = default!;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = work();
            }
#pragma warning disable CA1031 // Rethrown below on the test thread.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            throw new InvalidOperationException("The STA work failed.", error);
        }

        return result;
    }
}
