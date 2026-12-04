using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Pages;

/// <summary>
/// The HR group (H1, docs/PLAN.md "HR, attendance and finance (H1)"): the sidebar entries and the words the HR pages
/// share (shifts, days, statuses, leave types, punch methods). Each HR page has its own strings class next to it.
/// </summary>
public static class HrText
{
    public static LocalText Group { get; } = new("HR", "الموارد البشرية");

    public static LocalText Positions { get; } = new("Positions & shifts", "الوظائف والورديات");

    public static LocalText Schedule { get; } = new("Work schedule", "جدول الدوام");

    public static LocalText Attendance { get; } = new("Staff attendance", "دوام الموظفين");

    public static LocalText Overtime { get; } = new("Overtime", "العمل الإضافي");

    public static LocalText Leave { get; } = new("Leave & absence", "الإجازات والغياب");

    // Units and amounts of time

    public static LocalText MinutesShort { get; } = new("{0} min", "{0} د");

    public static LocalText HoursShort { get; } = new("{0} h", "{0} س");

    public static LocalText HoursMinutes { get; } = new("{0} h {1} min", "{0} س {1} د");

    public static LocalText PerHour { get; } = new("{0} / hour", "{0} / ساعة");

    public static LocalText HoursPerMonth { get; } = new("{0} h / month", "{0} ساعة / شهر");

    public static LocalText LeaveDaysPerYear { get; } = new("{0} days / year", "{0} يوم / سنة");

    public static LocalText Times { get; } = new("×{0}", "×{0}");

    public static LocalText DayOne { get; } = new("1 day", "يوم واحد");

    public static LocalText DayTwo { get; } = new("2 days", "يومان");

    public static LocalText DaysFew { get; } = new("{0} days", "{0} أيام");

    public static LocalText DaysMany { get; } = new("{0} days", "{0} يومًا");

    public static LocalText DaysZero { get; } = new("0 days", "0 يوم");

    // Shifts and the schedule

    public static LocalText GroupTrainers { get; } = new("Trainers (3 shifts)", "المدربون (3 ورديات)");

    public static LocalText GroupStaff { get; } = new("Other staff (2 shifts)", "باقي الموظفين (ورديتان)");

    public static LocalText GroupTrainersShort { get; } = new("Trainers", "المدربون");

    public static LocalText GroupStaffShort { get; } = new("Other staff", "باقي الموظفين");

    public static LocalText DayOff { get; } = new("Day off", "عطلة");

    public static LocalText WeeklyDayOff { get; } = new("Weekly day off", "العطلة الأسبوعية");

    public static LocalText NoShift { get; } = new("No shift set", "بلا وردية");

    public static LocalText NoPosition { get; } = new("No position", "بلا وظيفة");

    public static LocalText NoDayOff { get; } = new("None", "بلا عطلة");

    public static LocalText Saturday { get; } = new("Saturday", "السبت");

    public static LocalText Sunday { get; } = new("Sunday", "الأحد");

    public static LocalText Monday { get; } = new("Monday", "الاثنين");

    public static LocalText Tuesday { get; } = new("Tuesday", "الثلاثاء");

    public static LocalText Wednesday { get; } = new("Wednesday", "الأربعاء");

    public static LocalText Thursday { get; } = new("Thursday", "الخميس");

    public static LocalText Friday { get; } = new("Friday", "الجمعة");

    public static LocalText SaturdayShort { get; } = new("Sat", "سبت");

    public static LocalText SundayShort { get; } = new("Sun", "أحد");

    public static LocalText MondayShort { get; } = new("Mon", "اثنين");

    public static LocalText TuesdayShort { get; } = new("Tue", "ثلاثاء");

    public static LocalText WednesdayShort { get; } = new("Wed", "أربعاء");

    public static LocalText ThursdayShort { get; } = new("Thu", "خميس");

    public static LocalText FridayShort { get; } = new("Fri", "جمعة");

    // Attendance days

    public static LocalText StatusPresent { get; } = new("Present", "حاضر");

    public static LocalText StatusMissingOut { get; } = new("Missing out", "بلا خروج");

    public static LocalText StatusAbsent { get; } = new("Absent", "غائب");

    public static LocalText StatusLeave { get; } = new("On leave", "في إجازة");

    public static LocalText StatusDayOff { get; } = new("Day off", "عطلة");

    public static LocalText StatusNotScheduled { get; } = new("Not scheduled", "غير مجدول");

    public static LocalText StatusUpcoming { get; } = new("Not yet", "لم يحن بعد");

    public static LocalText StatusNotEmployed { get; } = new("Not employed", "خارج فترة العمل");

    public static LocalText IssueLate { get; } = new("Late {0}", "تأخر {0}");

    public static LocalText IssueEarly { get; } = new("Left early {0}", "خرج باكرًا {0}");

    public static LocalText IssueOvertime { get; } = new("Overtime {0}", "إضافي {0}");

    public static LocalText IssueOvertimeWaiting { get; } = new("Overtime waiting", "إضافي بانتظار القرار");

    // Leave

    public static LocalText LeaveAnnual { get; } = new("Annual leave", "إجازة سنوية");

    public static LocalText LeaveSick { get; } = new("Sick leave", "إجازة مرضية");

    public static LocalText LeaveUnpaid { get; } = new("Unpaid leave", "إجازة بلا راتب");

    // Punches

    public static LocalText PunchIn { get; } = new("In", "دخول");

    public static LocalText PunchOut { get; } = new("Out", "خروج");

    public static LocalText MethodQrCard { get; } = new("QR card", "بطاقة QR");

    public static LocalText MethodIdCard { get; } = new("ID card", "البطاقة الشخصية");

    public static LocalText MethodFingerprint { get; } = new("Fingerprint", "البصمة");

    public static LocalText MethodManual { get; } = new("Added by hand", "أُضيف يدويًا");

    public static LocalText CorrectionAdded { get; } = new("Punch added", "إضافة بصمة");

    public static LocalText CorrectionMoved { get; } = new("Punch moved", "تعديل وقت");

    public static LocalText CorrectionRemoved { get; } = new("Punch removed", "إلغاء بصمة");

    // Shared words of the HR pages

    public static LocalText Staff { get; } = new("Staff member", "الموظف");

    public static LocalText AllStaff { get; } = new("All staff", "كل الموظفين");

    public static LocalText Position { get; } = new("Position", "الوظيفة");

    public static LocalText Shift { get; } = new("Shift", "الوردية");

    public static LocalText Day { get; } = new("Day", "اليوم");

    public static LocalText Date { get; } = new("Date", "التاريخ");

    public static LocalText From { get; } = new("From", "من");

    public static LocalText To { get; } = new("To", "إلى");

    public static LocalText Time { get; } = new("Time", "الوقت");

    public static LocalText Note { get; } = new("Note", "ملاحظة");

    public static LocalText NoteRequired { get; } = new("Note (required)", "ملاحظة (إلزامية)");

    public static LocalText NoteRequiredHint { get; } = new(
        "Kept in the corrections log with your name.",
        "تُحفظ في سجل التصحيحات مع اسمك.");

    public static LocalText Status { get; } = new("Status", "الحالة");

    public static LocalText By { get; } = new("By", "بواسطة");

    public static LocalText ByName { get; } = new("by {0}", "بواسطة {0}");

    public static LocalText ThisMonth { get; } = new("This month", "هذا الشهر");

    public static LocalText LastMonth { get; } = new("Last month", "الشهر الماضي");

    public static LocalText ThisWeek { get; } = new("This week", "هذا الأسبوع");

    public static LocalText Last30Days { get; } = new("Last 30 days", "آخر 30 يومًا");

    public static LocalText Today { get; } = new("Today", "اليوم");

    public static LocalText Delete { get; } = new("Delete", "حذف");

    public static LocalText NothingToShow { get; } = new("Nothing to show for these days.", "لا شيء لعرضه في هذه الأيام.");

    public static LocalText Range { get; } = new("{0} – {1}", "{0} – {1}");

    public static LocalText ByAt { get; } = new("{0} · {1}", "{0} · {1}");

    // Form checks

    public static LocalText TimeInvalid { get; } = new("Enter a time like 07:00 or 17:30.", "أدخل وقتًا مثل 07:00 أو 17:30.");

    public static LocalText EndAfterStart { get; } = new("The end must be after the start (same day).", "يجب أن تكون النهاية بعد البداية (في اليوم نفسه).");

    public static LocalText MultiplierInvalid { get; } = new("Enter a multiplier above 0 and up to 10, e.g. 1 or 1.5.", "أدخل معاملًا أكبر من 0 وحتى 10، مثل 1 أو 1.5.");

    public static LocalText DateRequired { get; } = new("Pick a date.", "اختر تاريخًا.");

    public static LocalText ToBeforeFrom { get; } = new("The last day cannot be before the first day.", "لا يمكن أن يكون اليوم الأخير قبل اليوم الأول.");

    public static LocalText StaffRequired { get; } = new("Choose a staff member.", "اختر موظفًا.");

    public static LocalText NationalNoInvalid { get; } = new("The national number has 11 digits.", "الرقم الوطني من 11 رقمًا.");

    /// <summary>"Saturday" / "السبت".</summary>
    public static LocalText DayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Saturday => Saturday,
        DayOfWeek.Sunday => Sunday,
        DayOfWeek.Monday => Monday,
        DayOfWeek.Tuesday => Tuesday,
        DayOfWeek.Wednesday => Wednesday,
        DayOfWeek.Thursday => Thursday,
        _ => Friday,
    };

    /// <summary>"Sat" / "سبت".</summary>
    public static LocalText DayShort(DayOfWeek day) => day switch
    {
        DayOfWeek.Saturday => SaturdayShort,
        DayOfWeek.Sunday => SundayShort,
        DayOfWeek.Monday => MondayShort,
        DayOfWeek.Tuesday => TuesdayShort,
        DayOfWeek.Wednesday => WednesdayShort,
        DayOfWeek.Thursday => ThursdayShort,
        _ => FridayShort,
    };

    public static LocalText GroupName(ShiftGroup group) => group == ShiftGroup.Trainers ? GroupTrainers : GroupStaff;

    /// <summary>"Trainers" / "Other staff" (captions in tables).</summary>
    public static LocalText GroupShort(ShiftGroup group) => group == ShiftGroup.Trainers ? GroupTrainersShort : GroupStaffShort;

    public static LocalText LeaveName(LeaveType type) => type switch
    {
        LeaveType.Sick => LeaveSick,
        LeaveType.Unpaid => LeaveUnpaid,
        _ => LeaveAnnual,
    };

    public static LocalText StatusName(AttendanceDayStatus status) => status switch
    {
        AttendanceDayStatus.Present => StatusPresent,
        AttendanceDayStatus.MissingOut => StatusMissingOut,
        AttendanceDayStatus.Absent => StatusAbsent,
        AttendanceDayStatus.Leave => StatusLeave,
        AttendanceDayStatus.DayOff => StatusDayOff,
        AttendanceDayStatus.NotScheduled => StatusNotScheduled,
        AttendanceDayStatus.Upcoming => StatusUpcoming,
        _ => StatusNotEmployed,
    };

    public static LocalText MethodName(PunchMethod method) => method switch
    {
        PunchMethod.QrCard => MethodQrCard,
        PunchMethod.IdCard => MethodIdCard,
        PunchMethod.Fingerprint => MethodFingerprint,
        _ => MethodManual,
    };

    public static LocalText DirectionName(PunchDirection direction) => direction == PunchDirection.In ? PunchIn : PunchOut;

    public static LocalText CorrectionName(PunchCorrectionAction action) => action switch
    {
        PunchCorrectionAction.Added => CorrectionAdded,
        PunchCorrectionAction.Moved => CorrectionMoved,
        _ => CorrectionRemoved,
    };
}

/// <summary>Staff messages for the server's HR error codes; the others go to <see cref="Logic.AdminErrors"/>.</summary>
public static class HrErrors
{
    public static LocalText PayrollPaid { get; } = new(
        "That month's payroll is already paid; paid months never change. Pick a later month.",
        "رواتب ذلك الشهر مدفوعة، والأشهر المدفوعة لا تتغيّر. اختر شهرًا لاحقًا.");

    public static LocalText InvalidTerms { get; } = new(
        "Check the salary, the monthly hours, the overtime multiplier and the leave days.",
        "تحقّق من الراتب وساعات الشهر ومعامل الإضافي وأيام الإجازة.");

    public static LocalText InvalidGymHours { get; } = new("The gym must open before it closes.", "يجب أن يفتح النادي قبل أن يغلق.");

    public static LocalText InvalidTime { get; } = new("The end must be after the start.", "يجب أن تكون النهاية بعد البداية.");

    public static LocalText DuplicateNationalNo { get; } = new(
        "Another staff member has this national number.",
        "هذا الرقم الوطني مسجّل لموظف آخر.");

    public static LocalText NotAbsent { get; } = new("The staff member was not absent that day.", "لم يكن الموظف غائبًا في ذلك اليوم.");

    public static LocalText NoOvertime { get; } = new("No overtime was recorded that day.", "لم يُسجَّل عمل إضافي في ذلك اليوم.");

    public static LocalText InvalidPay { get; } = new(
        "Check the allowance, the overtime multiplier and the extra leave days.",
        "تحقّق من البدل ومعامل الإضافي وأيام الإجازة الإضافية.");

    public static LocalText NoteRequired { get; } = new("Write a note for this correction.", "اكتب ملاحظة لهذا التصحيح.");

    public static LocalText PunchNotFound { get; } = new("This punch is gone (removed or changed meanwhile).", "هذه البصمة لم تعد موجودة (أُلغيت أو تغيّرت).");

    public static LocalText AttachmentTooBig { get; } = new("The photo is larger than 5 MB.", "حجم الصورة أكبر من 5 ميغابايت.");

    public static LocalText AttachmentType { get; } = new("Use a JPEG or PNG photo.", "استخدم صورة JPEG أو PNG.");

    public static LocalText ReaderNotConnected { get; } = new("Fingerprint reader not connected", "قارئ البصمة غير موصول");

    public static LocalText InvalidNationalNo { get; } = new("The national number has 11 digits.", "الرقم الوطني من 11 رقمًا.");

    public static LocalText DuplicateCardCode { get; } = new("This card code is already in use. Issue a new card.", "رمز البطاقة هذا مستخدم. أصدر بطاقة جديدة.");

    public static LocalText NoAttendanceCard { get; } = new("This person has no attendance card yet. Issue one.", "ليس لهذا الموظف بطاقة دوام بعد. أصدر بطاقة.");

    public static LocalText InvalidDates { get; } = new("Check the days: the last day cannot be before the first.", "تحقّق من الأيام: لا يمكن أن يكون اليوم الأخير قبل الأول.");

    public static LocalText InvalidMinutes { get; } = new("Check the minutes.", "تحقّق من الدقائق.");

    public static LocalText InvalidRange { get; } = new("The period is too long. Pick at most 3 months.", "الفترة طويلة جدًا. اختر 3 أشهر على الأكثر.");

    public static LocalText InvalidMonth { get; } = new("Pick a valid month.", "اختر شهرًا صحيحًا.");

    public static LocalText InvalidTemplate { get; } = new("The reader sent an unreadable fingerprint. Try the finger again.", "أرسل القارئ بصمة غير مقروءة. أعد المحاولة بالإصبع.");

    public static LocalText NotAllowed { get; } = new("This login may not do this.", "حساب الدخول هذا لا يملك هذه الصلاحية.");

    public static LocalText NoAttachment { get; } = new("This leave has no photo.", "لا توجد صورة لهذه الإجازة.");

    public static LocalText InvalidAmount { get; } = new("Check the amount.", "تحقّق من المبلغ.");

    public static LocalText OverlappingLeave { get; } = new(
        "These days overlap another leave of this staff member. Change or delete that leave first.",
        "هذه الأيام تتداخل مع إجازة أخرى لهذا الموظف. عدّل تلك الإجازة أو احذفها أولًا.");

    public static LocalText Gone { get; } = new(
        "This was changed or removed meanwhile. The page shows the latest data now.",
        "تغيّر هذا أو حُذف في الأثناء. تعرض الصفحة الآن آخر البيانات.");

    private static readonly Dictionary<string, LocalText> ByCode = new(StringComparer.Ordinal)
    {
        ["payroll_paid"] = PayrollPaid,
        ["invalid_terms"] = InvalidTerms,
        ["invalid_gym_hours"] = InvalidGymHours,
        ["invalid_time"] = InvalidTime,
        ["duplicate_national_no"] = DuplicateNationalNo,
        ["not_absent"] = NotAbsent,
        ["no_overtime"] = NoOvertime,
        ["invalid_pay"] = InvalidPay,
        ["note_required"] = NoteRequired,
        ["punch_not_found"] = PunchNotFound,
        ["attachment_too_large"] = AttachmentTooBig,
        ["invalid_attachment"] = AttachmentType,
        ["fingerprint_reader_not_connected"] = ReaderNotConnected,
        ["invalid_national_no"] = InvalidNationalNo,
        ["duplicate_card_code"] = DuplicateCardCode,
        ["no_attendance_card"] = NoAttendanceCard,
        ["invalid_dates"] = InvalidDates,
        ["invalid_minutes"] = InvalidMinutes,
        ["invalid_range"] = InvalidRange,
        ["invalid_month"] = InvalidMonth,
        ["invalid_template"] = InvalidTemplate,
        ["not_allowed"] = NotAllowed,
        ["no_attachment"] = NoAttachment,
        ["photo_too_large"] = AttachmentTooBig,
        ["unsupported_photo_type"] = AttachmentType,
        ["invalid_amount"] = InvalidAmount,
        ["overlapping_leave"] = OverlappingLeave,
        ["staff_not_found"] = Gone,
        ["position_not_found"] = Gone,
        ["work_shift_not_found"] = Gone,
        ["leave_not_found"] = Gone,
        ["overtime_request_not_found"] = Gone,
        ["fingerprint_not_found"] = Gone,
    };

    /// <summary>The message for an HR error code, then the Admin and shared ones.</summary>
    public static string Describe(Exception error, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error is Gym.Client.GymApiException { Code: { } code } && ByCode.TryGetValue(code, out var text)
            ? text.For(language)
            : Logic.AdminErrors.Describe(error, language);
    }
}
