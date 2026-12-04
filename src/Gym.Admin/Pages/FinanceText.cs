using Gym.UI;

namespace Gym.Admin.Pages;

// The strings of the finance pages (H1: penalties, bonuses and deductions, payroll and payslips, expenses, profit) and of
// the Permissions page, in English and Arabic (docs/PLAN.md, "How to add strings"). Finance is Admin only.

/// <summary>The sidebar group, the page names and the words the finance pages share.</summary>
public static class FinanceText
{
    public static LocalText Group { get; } = new("Finance", "المالية");

    public static LocalText Penalties { get; } = new("Penalties", "العقوبات");

    public static LocalText PayAdjustments { get; } = new("Bonuses & deductions", "المكافآت والخصومات");

    /// <summary>The sidebar label of Bonuses &amp; deductions (the English title does not fit the sidebar).</summary>
    public static LocalText PayAdjustmentsNav { get; } = new("Pay adjustments", "المكافآت والخصومات");

    public static LocalText Payroll { get; } = new("Payroll", "الرواتب");

    public static LocalText Expenses { get; } = new("Expenses", "المصاريف");

    public static LocalText Profit { get; } = new("Profit", "الأرباح");

    public static LocalText Permissions { get; } = new("Permissions", "الصلاحيات");

    public static LocalText ColumnStaff { get; } = new("Staff member", "الموظف");

    public static LocalText ColumnPosition { get; } = new("Position", "الوظيفة");

    public static LocalText ColumnAmount { get; } = new("Amount", "المبلغ");

    public static LocalText ColumnReason { get; } = new("Reason", "السبب");

    public static LocalText ColumnAddedBy { get; } = new("Added by", "أضافه");

    public static LocalText NoPosition { get; } = new("No position", "بلا وظيفة");

    public static LocalText Month { get; } = new("Month", "الشهر");

    public static LocalText Reason { get; } = new("Reason", "السبب");

    public static LocalText NoteOptional { get; } = new("Note (optional)", "ملاحظة (اختيارية)");

    public static LocalText AmountUsd { get; } = new("Amount (US dollars)", "المبلغ (بالدولار)");

    public static LocalText AmountSyp { get; } = new("Amount (Syrian pounds)", "المبلغ (بالليرة السورية)");

    /// <summary>"Amount (US dollars)" or "Amount (Syrian pounds)": an amount in the input currency.</summary>
    public static LocalText AmountLabel(Gym.Domain.Currency currency) => currency == Gym.Domain.Currency.Syp ? AmountSyp : AmountUsd;

    public static LocalText AmountAboveZero { get; } = new("Enter an amount above 0.", "أدخل مبلغًا أكبر من 0.");

    /// <summary>Under a dollar amount while typing: the pounds at the day's rate.</summary>
    public static LocalText SypEquivalent { get; } = new("≈ {0} at today's rate", "≈ {0} بسعر اليوم");

    public static LocalText Deleted { get; } = new("Deleted.", "تم الحذف.");

    /// <summary>"Admin · 3 Nov 2026".</summary>
    public static LocalText ByAndDate { get; } = new("{0} · {1}", "{0} · {1}");

    /// <summary>A link to another page, e.g. "Open Absences".</summary>
    public static LocalText OpenPage { get; } = new("Open {0}", "فتح {0}");

    public static LocalText MonthPaid { get; } = new("Paid", "مدفوع");

    public static LocalText MonthDraft { get; } = new("Draft", "مسودة");

    /// <summary>"Nov 2026 · Paid" in a month picker.</summary>
    public static LocalText MonthWithStatus { get; } = new("{0} · {1}", "{0} · {1}");

    public static LocalText PaidMonthLocked { get; } = new(
        "{0} is paid: its bonuses and deductions do not change any more.",
        "رواتب {0} مدفوعة: لم تعد مكافآتها وخصوماتها تتغيّر.");

    public static LocalText HoursMinutes { get; } = new("{0} h {1} min", "{0} س {1} د");

    public static LocalText HoursOnly { get; } = new("{0} h", "{0} س");

    public static LocalText MinutesOnly { get; } = new("{0} min", "{0} د");

    public static LocalText OnlyAdmins { get; } = new(
        "Finance is for admins only and can never be given to another role.",
        "المالية للمسؤولين فقط، ولا يمكن منحها لأي دور آخر.");
}

/// <summary>Messages for the server's finance error codes; the rest go to <c>AdminErrors</c>.</summary>
public static class FinanceErrorText
{
    public static LocalText PayrollPaid { get; } = new(
        "This month's payroll is paid: it does not change any more.",
        "رواتب هذا الشهر مدفوعة: لم تعد تتغيّر.");

    public static LocalText ExpenseFromPayroll { get; } = new(
        "This expense comes from a paid payroll: it changes only with the payroll.",
        "هذا المصروف من رواتب مدفوعة، ولا يتغيّر إلا معها.");

    public static LocalText ReasonRequired { get; } = new("Write the reason.", "اكتب السبب.");

    public static LocalText DeductionRequired { get; } = new("Give the amount or the days to deduct.", "حدّد المبلغ أو عدد الأيام للخصم.");

    public static LocalText InvalidAmount { get; } = new("Enter a valid amount (or days) above 0.", "أدخل مبلغًا (أو عدد أيام) صحيحًا أكبر من 0.");

    public static LocalText InvalidMonth { get; } = new("This month is not valid.", "هذا الشهر غير صالح.");

    public static LocalText InvalidRange { get; } = new("The period is too long. Pick a shorter one.", "الفترة طويلة جدًا. اختر فترة أقصر.");

    public static LocalText InvalidDates { get; } = new("Check the dates: the end is before the start.", "تحقّق من التواريخ: النهاية قبل البداية.");

    public static LocalText PayslipNotFound { get; } = new(
        "This staff member is not in that month's payroll.",
        "هذا الموظف غير موجود في رواتب ذلك الشهر.");

    public static LocalText InvalidPermission { get; } = new("This permission cannot be changed.", "لا يمكن تغيير هذه الصلاحية.");

    public static LocalText NotFound { get; } = new("It was deleted meanwhile. The list is loaded again.", "حُذف في هذه الأثناء. أُعيد تحميل القائمة.");
}

public static class PenaltiesText
{
    public static LocalText OverviewTitle { get; } = new("Penalties ladder", "سلّم العقوبات");

    public static LocalText OverviewHint { get; } = new(
        "Warning → second warning → deduction → final warning → dismissal. The system only suggests: you decide every step.",
        "إنذار ← إنذار ثانٍ ← خصم ← إنذار نهائي ← فصل. النظام يقترح فقط، وأنت تقرّر كل خطوة.");

    public static LocalText ColumnLast { get; } = new("Last step", "آخر خطوة");

    public static LocalText ColumnSuggested { get; } = new("Suggested next", "المقترح التالي");

    public static LocalText ColumnNotices { get; } = new("Reminders", "تنبيهات");

    public static LocalText StepWarning { get; } = new("Warning", "إنذار");

    public static LocalText StepSecondWarning { get; } = new("Second warning", "إنذار ثانٍ");

    public static LocalText StepDeduction { get; } = new("Deduction", "خصم");

    public static LocalText StepFinalWarning { get; } = new("Final warning", "إنذار نهائي");

    public static LocalText StepDismissal { get; } = new("Dismissal", "فصل");

    public static LocalText NoStep { get; } = new("None yet", "لا شيء بعد");

    public static LocalText NoSuggestion { get; } = new("None (dismissed)", "لا شيء (مفصول)");

    public static LocalText AbsenceOne { get; } = new("1 unjustified absence", "غياب واحد غير مبرر");

    public static LocalText AbsenceTwo { get; } = new("2 unjustified absences", "غيابان غير مبررين");

    public static LocalText AbsencesFew { get; } = new("{0} unjustified absences", "{0} غيابات غير مبررة");

    public static LocalText AbsencesMany { get; } = new("{0} unjustified absences", "{0} غيابًا غير مبرر");

    public static LocalText NoticeAbsence { get; } = new("Unjustified absence · {0}", "غياب غير مبرر · {0}");

    public static LocalText LadderTitle { get; } = new("On the ladder", "على السلّم");

    public static LocalText SuggestedTitle { get; } = new("Suggested next step", "الخطوة التالية المقترحة");

    public static LocalText SuggestedHint { get; } = new(
        "Only a suggestion: nothing happens until you record a step (any step).",
        "مجرد اقتراح: لا يحدث شيء حتى تسجّل خطوة (أي خطوة).");

    public static LocalText LastStepOn { get; } = new("Last step: {0} on {1}.", "آخر خطوة: {0} بتاريخ {1}.");

    public static LocalText NoticesTitle { get; } = new("Reminders since the last step", "تنبيهات منذ آخر خطوة");

    public static LocalText NoNotices { get; } = new("No reminders.", "لا توجد تنبيهات.");

    public static LocalText HistoryTitle { get; } = new("History", "السجل");

    public static LocalText NoHistory { get; } = new("No steps recorded yet.", "لا توجد خطوات مسجّلة بعد.");

    public static LocalText NoneSelected { get; } = new("Select a staff member in the list.", "اختر موظفًا من القائمة.");

    public static LocalText RecordStep { get; } = new("Record a step", "تسجيل خطوة");

    public static LocalText RecordTitle { get; } = new("Record a penalty step", "تسجيل خطوة عقوبة");

    public static LocalText RecordMessage { get; } = new(
        "The suggestion is preselected; you may pick any step.",
        "الخطوة المقترحة مختارة مسبقًا، ويمكنك اختيار أي خطوة.");

    public static LocalText StepLabel { get; } = new("Step", "الخطوة");

    public static LocalText SuggestedMark { get; } = new("{0} (suggested)", "{0} (مقترحة)");

    public static LocalText DeductBy { get; } = new("Deduct", "طريقة الخصم");

    public static LocalText ByAmount { get; } = new("An amount", "مبلغ");

    public static LocalText ByDays { get; } = new("Days of pay", "أيام من الأجر");

    public static LocalText DaysLabel { get; } = new("Days", "عدد الأيام");

    public static LocalText DaysInvalid { get; } = new("Enter the days, e.g. 1 or 0.5 (up to 31).", "أدخل عدد الأيام، مثل 1 أو 0.5 (حتى 31).");

    public static LocalText DeductionPreview { get; } = new("Takes {0} off the payroll of {1}.", "يُخصم {0} من رواتب {1}.");

    public static LocalText DayPay { get; } = new("One day's pay: {0}.", "أجر يوم واحد: {0}.");

    public static LocalText SalaryNotSet { get; } = new(
        "The salary of this position is not set, so a day's pay is 0.",
        "راتب هذه الوظيفة غير محدد، لذلك أجر اليوم 0.");

    public static LocalText DismissalNote { get; } = new(
        "A dismissal ends the employment: the staff member becomes inactive from this date and his login is removed.",
        "الفصل ينهي العمل: يصبح الموظف غير فعّال من هذا التاريخ ويُحذف حساب دخوله.");

    public static LocalText DismissTitle { get; } = new("Dismiss {0}?", "فصل {0}؟");

    public static LocalText DismissMessage { get; } = new(
        "This ends the employment on {0}: inactive, and no login any more. Deleting the step later does not bring him back (reactivate him in Staff).",
        "ينهي هذا العمل بتاريخ {0}: غير فعّال ولا حساب دخول بعد الآن. حذف الخطوة لاحقًا لا يعيده (أعد تفعيله من صفحة الموظفين).");

    public static LocalText Dismiss { get; } = new("Dismiss", "فصل");

    public static LocalText Recorded { get; } = new("Step recorded.", "تم تسجيل الخطوة.");

    public static LocalText DeleteTitle { get; } = new("Delete this step?", "حذف هذه الخطوة؟");

    public static LocalText DeleteMessage { get; } = new("{0} on {1} is removed from the history.", "تُحذف خطوة {0} بتاريخ {1} من السجل.");

    public static LocalText DeleteDismissalMessage { get; } = new(
        "{0} on {1} is removed from the history. The end of the employment stays: reactivate the staff member in Staff.",
        "تُحذف خطوة {0} بتاريخ {1} من السجل. يبقى انتهاء العمل: أعد تفعيل الموظف من صفحة الموظفين.");

    public static LocalText DeductedValue { get; } = new("Deducted {0}", "خُصم {0}");

    public static LocalText DeductedDays { get; } = new("{0} days of pay", "{0} أيام من الأجر");
}

public static class PayAdjustmentsText
{
    public static LocalText ListTitle { get; } = new("Bonuses and deductions", "المكافآت والخصومات");

    public static LocalText ListHint { get; } = new(
        "One-off amounts in the month's payroll. Penalty deductions are recorded on the Penalties page.",
        "مبالغ لمرة واحدة في رواتب الشهر. خصومات العقوبات تُسجَّل في صفحة العقوبات.");

    public static LocalText Add { get; } = new("Add", "إضافة");

    public static LocalText AddTitle { get; } = new("Bonus or deduction", "مكافأة أو خصم");

    public static LocalText AddMessage { get; } = new("For the payroll of {0}.", "لرواتب {0}.");

    public static LocalText KindLabel { get; } = new("Kind", "النوع");

    public static LocalText KindBonus { get; } = new("Bonus", "مكافأة");

    public static LocalText KindDeduction { get; } = new("Deduction", "خصم");

    public static LocalText TotalBonuses { get; } = new("Bonuses", "المكافآت");

    public static LocalText TotalDeductions { get; } = new("Deductions", "الخصومات");

    public static LocalText MonthTotals { get; } = new("Month totals", "إجماليات الشهر");

    public static LocalText EntryCount { get; } = new("Entries: {0}", "عدد القيود: {0}");

    public static LocalText Empty { get; } = new("No bonuses or deductions in this month.", "لا توجد مكافآت أو خصومات في هذا الشهر.");

    public static LocalText DeleteTitle { get; } = new("Delete this entry?", "حذف هذا القيد؟");

    public static LocalText DeleteMessage { get; } = new("{0} of {1} for {2}.", "{0} بمبلغ {1} لـ{2}.");

    public static LocalText HowTitle { get; } = new("How they are paid", "كيف تُدفع");

    public static LocalText HowText { get; } = new(
        "Each entry goes into the payroll of its month: bonuses add to the net, deductions take from it. Once the month is paid, its entries stay as they are.",
        "يدخل كل قيد في رواتب شهره: المكافآت تُضاف إلى الصافي والخصومات تُطرح منه. بعد دفع الشهر تبقى قيوده كما هي.");
}

public static class PayrollText
{
    public static LocalText MonthsTitle { get; } = new("Months", "الأشهر");

    public static LocalText MonthNet { get; } = new("Net {0}", "الصافي {0}");

    public static LocalText SheetTitle { get; } = new("Payroll · {0}", "الرواتب · {0}");

    public static LocalText DraftHint { get; } = new(
        "Draft: it follows every correction until you mark it paid.",
        "مسودة: تتغيّر مع كل تصحيح حتى تحدّدها كمدفوعة.");

    public static LocalText PaidHint { get; } = new(
        "Paid on {0} by {1} · recorded as a Salaries expense. It does not change any more.",
        "دُفعت بتاريخ {0} من قبل {1} · سُجّلت كمصروف رواتب، ولم تعد تتغيّر.");

    public static LocalText AmountsInUsd { get; } = new("Amounts in US dollars", "المبالغ بالدولار الأمريكي");

    public static LocalText AmountsInSyp { get; } = new("Amounts in Syrian pounds", "المبالغ بالليرة السورية");

    public static LocalText TotalStaff { get; } = new("Staff", "الموظفون");

    public static LocalText TotalGross { get; } = new("Gross", "الإجمالي");

    public static LocalText TotalDeductions { get; } = new("Deductions", "الخصومات");

    public static LocalText TotalNet { get; } = new("Net to pay", "الصافي للدفع");

    public static LocalText ColumnBase { get; } = new("Base", "الأساسي");

    public static LocalText ColumnAllowance { get; } = new("Allowance", "البدل");

    public static LocalText ColumnOvertime { get; } = new("Overtime", "الإضافي");

    public static LocalText ColumnBonuses { get; } = new("Bonuses", "المكافآت");

    public static LocalText ColumnDeductions { get; } = new("Deductions", "الخصومات");

    public static LocalText ColumnNet { get; } = new("Net", "الصافي");

    public static LocalText ColumnNotices { get; } = new("Notices", "ملاحظات");

    public static LocalText Notices { get; } = new("Notices ({0})", "ملاحظات ({0})");

    public static LocalText NoticesTitle { get; } = new("Check before paying", "راجع قبل الدفع");

    public static LocalText NoticesMessage { get; } = new(
        "Shown only: nothing blocks the payment. Open the page to correct the data; the draft follows at once.",
        "للعرض فقط: لا شيء يمنع الدفع. افتح الصفحة لتصحيح البيانات، وتتبعها المسودة فورًا.");

    public static LocalText NoNotices { get; } = new("No notices.", "لا توجد ملاحظات.");

    public static LocalText Payslip { get; } = new("Payslip", "قسيمة الراتب");

    public static LocalText MarkPaid { get; } = new("Mark as paid", "تحديد كمدفوعة");

    public static LocalText PayTitle { get; } = new("Mark {0} as paid?", "تحديد رواتب {0} كمدفوعة؟");

    public static LocalText PayMessage { get; } = new(
        "Net {0} for {1} staff. It is recorded as one expense in the Salaries category on the date below. A paid month never changes: its bonuses, deductions and corrections stay as they are.",
        "الصافي {0} لـ{1} موظفين. يُسجَّل كمصروف واحد في فئة الرواتب بالتاريخ أدناه. الشهر المدفوع لا يتغيّر أبدًا: تبقى مكافآته وخصوماته وتصحيحاته كما هي.");

    public static LocalText PaidOnLabel { get; } = new("Paid on", "تاريخ الدفع");

    public static LocalText PayNoticesWarning { get; } = new(
        "{0} notices are still open (shown only, they do not block).",
        "ما زالت {0} ملاحظات مفتوحة (للعرض فقط، لا تمنع الدفع).");

    public static LocalText PaidToast { get; } = new("{0} is paid and recorded as a Salaries expense.", "تم دفع رواتب {0} وتسجيلها كمصروف رواتب.");

    public static LocalText AlreadyPaid { get; } = new(
        "This month was already paid (on another PC). It is loaded again.",
        "رواتب هذا الشهر مدفوعة مسبقًا (من جهاز آخر). أُعيد تحميلها.");

    public static LocalText Empty { get; } = new("No staff in this month's payroll.", "لا يوجد موظفون في رواتب هذا الشهر.");

    public static LocalText PickRow { get; } = new("Select a staff member in the sheet first.", "اختر موظفًا من الكشف أولًا.");

    public static LocalText NoticeNoPosition { get; } = new("No position", "بلا وظيفة");

    public static LocalText NoticeSalaryNotSet { get; } = new("Salary not set", "الراتب غير محدد");

    public static LocalText NoticeFewerHours { get; } = new("Fewer hours than the target", "ساعات أقل من المطلوب");

    public static LocalText NoticeOvertime { get; } = new("Overtime awaits a decision", "عمل إضافي بانتظار القرار");

    public static LocalText NoticeMissingOut { get; } = new("Missing out punch", "خروج غير مسجّل");

    public static LocalText NoticeAbsence { get; } = new("Absence not reviewed", "غياب لم تتم مراجعته");

    public static LocalText NoticeStarted { get; } = new("Started mid-month", "بدأ خلال الشهر");

    public static LocalText NoticeEnded { get; } = new("Left mid-month", "غادر خلال الشهر");

    public static LocalText DeductionOneOff { get; } = new("One-off {0}", "لمرة واحدة {0}");

    public static LocalText DeductionPenalty { get; } = new("Penalty {0}", "عقوبة {0}");

    public static LocalText DeductionAbsence { get; } = new("Absence {0}", "غياب {0}");

    public static LocalText DeductionUnpaid { get; } = new("Unpaid leave {0}", "إجازة بلا راتب {0}");

    public static LocalText CsvTitle { get; } = new("Payroll sheet", "كشف الرواتب");

    public static LocalText CsvDaysEmployed { get; } = new("Days employed", "أيام العمل");

    public static LocalText CsvMonthlySalary { get; } = new("Monthly salary", "الراتب الشهري");

    public static LocalText CsvOvertimeMinutes { get; } = new("Overtime minutes", "دقائق العمل الإضافي");

    public static LocalText CsvOneOffDeductions { get; } = new("One-off deductions", "خصومات لمرة واحدة");

    public static LocalText CsvPenaltyDeductions { get; } = new("Penalty deductions", "خصومات العقوبات");

    public static LocalText CsvAbsenceDays { get; } = new("Unjustified absence days", "أيام الغياب غير المبرر");

    public static LocalText CsvAbsenceDeduction { get; } = new("Absence deduction", "خصم الغياب");

    public static LocalText CsvUnpaidDays { get; } = new("Unpaid leave days", "أيام الإجازة بلا راتب");

    public static LocalText CsvUnpaidDeduction { get; } = new("Unpaid leave deduction", "خصم الإجازة بلا راتب");

    public static LocalText CsvTotalDeductions { get; } = new("Total deductions", "إجمالي الخصومات");

    public static LocalText CsvWorkedHours { get; } = new("Worked hours", "ساعات العمل");

    public static LocalText CsvTargetHours { get; } = new("Target hours", "الساعات المطلوبة");

    public static LocalText CsvStatus { get; } = new("Status", "الحالة");
}

public static class PayslipText
{
    public static LocalText Title { get; } = new("Payslip", "قسيمة راتب");

    public static LocalText DialogTitle { get; } = new("Payslip · {0}", "قسيمة راتب · {0}");

    public static LocalText Earnings { get; } = new("Earnings", "الاستحقاقات");

    public static LocalText Deductions { get; } = new("Deductions", "الاستقطاعات");

    public static LocalText BaseSalary { get; } = new("Base salary", "الراتب الأساسي");

    public static LocalText BaseDetail { get; } = new("{0} a month", "{0} شهريًا");

    public static LocalText BaseProrated { get; } = new("{0} of {1} days · {2} a month", "{0} من {1} يومًا · {2} شهريًا");

    public static LocalText Allowance { get; } = new("Allowance", "البدل الشهري");

    public static LocalText Overtime { get; } = new("Overtime", "العمل الإضافي");

    public static LocalText OvertimeDetail { get; } = new("{0} × {1}", "{0} × {1}");

    public static LocalText Bonuses { get; } = new("Bonuses", "المكافآت");

    public static LocalText OneOffDeductions { get; } = new("Deductions", "خصومات");

    public static LocalText PenaltyDeductions { get; } = new("Penalty deductions", "خصومات العقوبات");

    public static LocalText AbsenceDeduction { get; } = new("Unjustified absence", "غياب غير مبرر");

    public static LocalText UnpaidLeave { get; } = new("Unpaid leave", "إجازة بلا راتب");

    public static LocalText Gross { get; } = new("Total earnings", "إجمالي الاستحقاقات");

    public static LocalText TotalDeductions { get; } = new("Total deductions", "إجمالي الاستقطاعات");

    public static LocalText Net { get; } = new("Net pay", "صافي الراتب");

    public static LocalText NoDeductions { get; } = new("No deductions", "لا توجد استقطاعات");

    public static LocalText Details { get; } = new("Details", "التفاصيل");

    public static LocalText DetailBonus { get; } = new("Bonus: {0}", "مكافأة: {0}");

    public static LocalText DetailDeduction { get; } = new("Deduction: {0}", "خصم: {0}");

    public static LocalText DetailPenalty { get; } = new("{0}: {1}", "{0}: {1}");

    public static LocalText DetailUnpaidLeave { get; } = new("Unpaid leave, {0}", "إجازة بلا راتب، {0}");

    public static LocalText DetailOvertime { get; } = new("Overtime paid: {0}", "عمل إضافي مدفوع: {0}");

    public static LocalText Worked { get; } = new("Worked {0} of a {1} target.", "عمل {0} من أصل {1} مطلوبة.");

    public static LocalText DraftNote { get; } = new("Draft: the amounts can still change until the month is paid.", "مسودة: قد تتغيّر المبالغ حتى يُدفع الشهر.");

    public static LocalText PaidNote { get; } = new("Paid on {0}.", "دُفع بتاريخ {0}.");

    public static LocalText NetSyp { get; } = new("≈ {0} at $1 = {1}", "≈ {0} بسعر 1 دولار = {1}");

    public static LocalText Paper { get; } = new("Paper", "الورق");

    public static LocalText PrintLanguage { get; } = new("Language", "اللغة");

    public static LocalText InEnglish { get; } = new("English", "الإنجليزية");

    public static LocalText InArabic { get; } = new("Arabic", "العربية");

    public static LocalText ReceivedBy { get; } = new("Received by (signature)", "المستلم (التوقيع)");

    public static LocalText Notes { get; } = new("To check", "للمراجعة");
}

public static class ExpensesText
{
    public static LocalText ListTitle { get; } = new("Expenses", "المصاريف");

    public static LocalText Add { get; } = new("Add expense", "إضافة مصروف");

    public static LocalText Edit { get; } = new("Edit expense", "تعديل المصروف");

    public static LocalText Categories { get; } = new("Categories", "الفئات");

    public static LocalText Category { get; } = new("Category", "الفئة");

    public static LocalText AllCategories { get; } = new("All categories", "كل الفئات");

    public static LocalText LastThreeMonths { get; } = new("Last 3 months", "آخر 3 أشهر");

    public static LocalText ByCategory { get; } = new("By category", "حسب الفئة");

    public static LocalText ExpenseCount { get; } = new("Expenses: {0}", "عدد المصاريف: {0}");

    public static LocalText FromPayroll { get; } = new("From payroll", "من الرواتب");

    public static LocalText Empty { get; } = new("No expenses in this period.", "لا توجد مصاريف في هذه الفترة.");

    public static LocalText DeleteTitle { get; } = new("Delete this expense?", "حذف هذا المصروف؟");

    public static LocalText DeleteMessage { get; } = new("{0} · {1} on {2}.", "{0} · {1} بتاريخ {2}.");

    public static LocalText MixedNote { get; } = new(
        "Amounts recorded in the other currency (before a currency switch) are totalled on their own.",
        "المبالغ المسجّلة بالعملة الأخرى (قبل تحويل العملة) تُجمع وحدها.");

    public static LocalText CategoriesTitle { get; } = new("Expense categories", "فئات المصاريف");

    public static LocalText CategoriesMessage { get; } = new(
        "Salaries is filled by the payroll. An inactive category is hidden when adding an expense; its expenses stay.",
        "فئة الرواتب تُملأ من الرواتب. الفئة غير الفعّالة تختفي عند إضافة مصروف، وتبقى مصاريفها.");

    public static LocalText AddCategory { get; } = new("Add category", "إضافة فئة");

    public static LocalText Rename { get; } = new("Rename", "إعادة تسمية");

    public static LocalText NewCategoryTitle { get; } = new("New category", "فئة جديدة");

    public static LocalText RenameTitle { get; } = new("Rename category", "إعادة تسمية الفئة");

    public static LocalText NameEn { get; } = new("Name in English", "الاسم بالإنجليزية");

    public static LocalText NameAr { get; } = new("Name in Arabic", "الاسم بالعربية");

    public static LocalText Deactivate { get; } = new("Deactivate", "إيقاف");

    public static LocalText Activate { get; } = new("Activate", "تفعيل");

    public static LocalText Automatic { get; } = new("Filled by the payroll", "تُملأ من الرواتب");

    public static LocalText PayrollHint { get; } = new(
        "The Salaries expense of a paid payroll changes only with the payroll.",
        "مصروف الرواتب الناتج عن رواتب مدفوعة لا يتغيّر إلا معها.");
}

public static class ProfitText
{
    public static LocalText Title { get; } = new("Profit report", "تقرير الأرباح");

    public static LocalText LastSixMonths { get; } = new("Last 6 months", "آخر 6 أشهر");

    public static LocalText ThisYear { get; } = new("This year", "هذه السنة");

    public static LocalText Revenue { get; } = new("Revenue", "الإيرادات");

    public static LocalText Expenses { get; } = new("Expenses", "المصاريف");

    public static LocalText Profit { get; } = new("Profit", "الربح");

    public static LocalText Loss { get; } = new("Loss", "الخسارة");

    public static LocalText Subscriptions { get; } = new("Subscriptions", "الاشتراكات");

    public static LocalText PrivateTraining { get; } = new("Private training", "التدريب الخاص");

    public static LocalText Cafeteria { get; } = new("Cafeteria", "الكافتيريا");

    public static LocalText ByMonth { get; } = new("By month", "حسب الشهر");

    public static LocalText RevenueTable { get; } = new("Revenue", "الإيرادات");

    public static LocalText ExpensesByCategory { get; } = new("Expenses by category", "المصاريف حسب الفئة");

    public static LocalText Formula { get; } = new("Revenue − expenses = profit", "الإيرادات − المصاريف = الربح");

    public static LocalText ColumnSource { get; } = new("Source", "المصدر");

    public static LocalText ColumnMonth { get; } = new("Month", "الشهر");

    public static LocalText ColumnCategory { get; } = new("Category", "الفئة");

    public static LocalText ColumnCount { get; } = new("Count", "العدد");

    public static LocalText TotalRevenue { get; } = new("Total revenue", "إجمالي الإيرادات");

    public static LocalText TotalExpenses { get; } = new("Total expenses", "إجمالي المصاريف");

    public static LocalText NoExpenses { get; } = new("No expenses", "لا توجد مصاريف");

    public static LocalText ConvertedNote { get; } = new(
        "In today's currency; amounts from before a currency switch are converted like the other reports.",
        "بعملة اليوم؛ المبالغ السابقة لتحويل العملة محوّلة كما في التقارير الأخرى.");
}

public static class PermissionsText
{
    public static LocalText Title { get; } = new("Reception permissions", "صلاحيات الاستقبال");

    public static LocalText Hint { get; } = new(
        "What the Reception role may do. Everything is allowed until you switch it off. Admins can always do everything.",
        "ما يُسمح لدور الاستقبال بفعله. كل شيء مسموح حتى توقفه. المسؤول يستطيع دائمًا فعل كل شيء.");

    public static LocalText CheckIn { get; } = new("Check-in", "تسجيل الدخول");

    public static LocalText CheckInHint { get; } = new("Check members in at the reception desk.", "تسجيل دخول المشتركين في مكتب الاستقبال.");

    public static LocalText MembersView { get; } = new("Members: search and details", "المشتركون: البحث والتفاصيل");

    public static LocalText MembersViewHint { get; } = new("Search members and open their details.", "البحث عن المشتركين وفتح تفاصيلهم.");

    public static LocalText MembersCreate { get; } = new("New members", "مشتركون جدد");

    public static LocalText MembersCreateHint { get; } = new("Register a new member with the first payment.", "تسجيل مشترك جديد مع الدفعة الأولى.");

    public static LocalText MembersRenew { get; } = new("Renewals", "التجديد");

    public static LocalText MembersRenewHint { get; } = new("Renew a membership and take the payment.", "تجديد الاشتراك واستلام الدفعة.");

    public static LocalText MembersEdit { get; } = new("Edit members", "تعديل المشتركين");

    public static LocalText MembersEditHint { get; } = new(
        "Change a member's data, phone, photo and fingerprints.",
        "تعديل بيانات المشترك وهاتفه وصورته وبصماته.");

    public static LocalText MembersQr { get; } = new("Member QR codes", "رموز QR للمشتركين");

    public static LocalText MembersQrHint { get; } = new("Show, print and reissue a member's QR code.", "عرض رمز QR للمشترك وطباعته وإصدار رمز جديد.");

    public static LocalText PrivateTrainers { get; } = new("Private trainers", "المدربون الخاصون");

    public static LocalText PrivateTrainersHint { get; } = new(
        "The private training payment, client links, trainer or regular member.",
        "دفعة التدريب الخاص، وربط المتدربين، وتحويل المشترك إلى مدرب أو عادي.");

    public static LocalText StaffAttendance { get; } = new("Staff attendance", "حضور الموظفين");

    public static LocalText StaffAttendanceHint { get; } = new(
        "The attendance screen at reception: every employee punches in and out there, the receptionist too.",
        "شاشة الحضور في الاستقبال: يسجّل فيها كل موظف دخوله وخروجه، وموظف الاستقبال أيضًا.");

    public static LocalText Allowed { get; } = new("Allowed", "مسموح");

    public static LocalText NotAllowed { get; } = new("Not allowed", "غير مسموح");

    public static LocalText AllowedCount { get; } = new("{0} of {1} allowed", "{0} من {1} مسموحة");

    public static LocalText Unsaved { get; } = new("Changes not saved yet.", "تغييرات غير محفوظة بعد.");

    public static LocalText Saved { get; } = new(
        "Permissions saved. The reception PCs follow them after their next sync.",
        "تم حفظ الصلاحيات. تتبعها أجهزة الاستقبال بعد المزامنة التالية.");

    public static LocalText FinanceTitle { get; } = new("Finance is Admin only", "المالية للمسؤول فقط");

    public static LocalText FinanceNote { get; } = new(
        "Salaries, deductions, bonuses, payroll, expenses and profit are for admins only. They are not on this list: they can never be given to the Reception role or to any other role.",
        "الرواتب والخصومات والمكافآت وكشوف الرواتب والمصاريف والأرباح للمسؤولين فقط. ليست في هذه القائمة: لا يمكن منحها لدور الاستقبال ولا لأي دور آخر.");

    public static LocalText Salaries { get; } = new("Salaries", "الرواتب");

    public static LocalText Deductions { get; } = new("Deductions", "الخصومات");

    public static LocalText Bonuses { get; } = new("Bonuses", "المكافآت");

    public static LocalText PayrollSheets { get; } = new("Payroll", "كشوف الرواتب");

    public static LocalText ExpensesArea { get; } = new("Expenses", "المصاريف");

    public static LocalText ProfitArea { get; } = new("Profit", "الأرباح");

    public static LocalText LastChange { get; } = new("Last change: {0}, {1}.", "آخر تعديل: {0}، {1}.");

    public static LocalText NeverChanged { get; } = new(
        "No change yet: everything is allowed (the default).",
        "لا تعديلات بعد: كل شيء مسموح (الافتراضي).");

    public static LocalText OtherRoles { get; } = new(
        "Cashiers use the Cafeteria app only; admins can always do everything.",
        "الكاشير يستخدم برنامج الكافتيريا فقط، والمسؤول يستطيع دائمًا فعل كل شيء.");
}
