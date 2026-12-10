using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Pages;

/// <summary>The Staff page's HR strings (H1): position, shift, employment dates, pay extras, attendance card, fingerprints.</summary>
public static class StaffHrText
{
    public static LocalText TypeOther { get; } = new("Other job", "وظيفة أخرى");

    public static LocalText ColumnPosition { get; } = new("Position", "الوظيفة");

    public static LocalText PositionLabel { get; } = new("Position", "الوظيفة");

    public static LocalText PositionHint { get; } = new(
        "The salary, hours and leave days come from the position.",
        "الراتب والساعات وأيام الإجازة تأتي من الوظيفة.");

    public static LocalText ShiftLabel { get; } = new("Weekly shift", "الوردية الأسبوعية");

    public static LocalText DayOffLabel { get; } = new("Weekly day off", "العطلة الأسبوعية");

    public static LocalText NationalNoLabel { get; } = new("National number", "الرقم الوطني");

    public static LocalText NationalNoHint { get; } = new(
        "11 digits. Scanning the ID card at the attendance kiosk finds this person.",
        "11 رقمًا. مسح البطاقة الشخصية في جهاز الدوام يتعرّف على هذا الموظف.");

    public static LocalText HiredOnLabel { get; } = new("Hired on", "تاريخ التعيين");

    public static LocalText EndedOnLabel { get; } = new("Ended on (optional)", "تاريخ انتهاء العمل (اختياري)");

    public static LocalText EmploymentSection { get; } = new("Job and schedule", "الوظيفة والدوام");

    public static LocalText LoginSection { get; } = new("Sign-in", "تسجيل الدخول");

    public static LocalText ShiftDetail { get; } = new("Shift", "الوردية");

    public static LocalText DayOffDetail { get; } = new("Day off", "العطلة");

    public static LocalText HiredDetail { get; } = new("Hired", "التعيين");

    public static LocalText NationalDetail { get; } = new("National no.", "الرقم الوطني");

    public static LocalText EndedText { get; } = new("{0} · left {1}", "{0} · غادر {1}");

    public static LocalText Pay { get; } = new("Pay", "الأجر");

    public static LocalText PayExtras { get; } = new("Pay extras", "إضافات الأجر");

    public static LocalText PayExtrasTitle { get; } = new("Pay extras · {0}", "إضافات الأجر · {0}");

    public static LocalText SalaryFromPosition { get; } = new("{0} a month · from the position {1}", "{0} شهريًا · من وظيفة {1}");

    public static LocalText SalaryNotSet { get; } = new("Salary not set in the position {0}", "الراتب غير محدد في وظيفة {0}");

    public static LocalText NoPositionPay { get; } = new("No position: no salary yet.", "بلا وظيفة: لا راتب بعد.");

    public static LocalText SalaryReadOnly { get; } = new(
        "The salary is the position's; change it on Positions & shifts. Only these extras are this person's own.",
        "الراتب من الوظيفة؛ يُغيَّر من صفحة الوظائف والورديات. هذه الإضافات فقط خاصة بهذا الموظف.");

    public static LocalText AllowanceLabelUsd { get; } = new("Monthly allowance (US dollars)", "البدل الشهري (بالدولار)");

    public static LocalText AllowanceLabelSyp { get; } = new("Monthly allowance (Syrian pounds)", "البدل الشهري (بالليرة السورية)");

    public static LocalText OwnMultiplierLabel { get; } = new("Own overtime multiplier", "معامل إضافي خاص");

    public static LocalText OwnMultiplierHint { get; } = new("Empty: the position's ({0}).", "فارغ: معامل الوظيفة ({0}).");

    public static LocalText ExtraLeaveLabel { get; } = new("Extra annual leave days", "أيام إجازة سنوية إضافية");

    public static LocalText PayNoteLabel { get; } = new("Note", "ملاحظة");

    public static LocalText Allowance { get; } = new("Allowance {0}", "بدل {0}");

    public static LocalText OwnMultiplier { get; } = new("own overtime {0}", "إضافي خاص {0}");

    public static LocalText ExtraLeave { get; } = new("+{0} leave days", "+{0} أيام إجازة");

    public static LocalText NoExtras { get; } = new("No extras: the position's terms only.", "بلا إضافات: شروط الوظيفة فقط.");

    public static LocalText PaySaved { get; } = new("Pay extras saved.", "تم حفظ إضافات الأجر.");

    public static LocalText AttendanceSection { get; } = new("Attendance", "الدوام");

    public static LocalText CardIssued { get; } = new("QR card issued", "بطاقة QR صادرة");

    public static LocalText NoCard { get; } = new("No QR card yet", "لا توجد بطاقة QR بعد");

    public static LocalText FingerprintsCount { get; } = new("Fingerprints: {0}", "البصمات: {0}");

    public static LocalText AttendanceCard { get; } = new("Attendance card", "بطاقة الدوام");

    public static LocalText Fingerprints { get; } = new("Fingerprints", "البصمات");

    public static LocalText CardTitle { get; } = new("Attendance card · {0}", "بطاقة الدوام · {0}");

    public static LocalText CardHelp { get; } = new(
        "Scan it at the staff attendance kiosk to punch in and out.",
        "امسحها في جهاز دوام الموظفين لتسجيل الدخول والخروج.");

    public static LocalText CardPrintTitle { get; } = new("Staff attendance card", "بطاقة دوام الموظف");

    /// <summary>v0.8: the line at the bottom of the printed card (the app login stays username + password).</summary>
    public static LocalText CardFooter { get; } = new(
        "For attendance only · scan it at the kiosk", "للحضور والانصراف فقط · امسحها في جهاز الدوام");

    // v0.8: the staff photo (webcam or file) in the details and on the card.

    public static LocalText AddPhoto { get; } = new("Add photo", "إضافة صورة");

    public static LocalText ChangePhoto { get; } = new("Change photo", "تغيير الصورة");

    public static LocalText RemovePhoto { get; } = new("Remove photo", "حذف الصورة");

    public static LocalText PhotoTitle { get; } = new("Photo · {0}", "الصورة · {0}");

    public static LocalText SavePhoto { get; } = new("Save photo", "حفظ الصورة");

    public static LocalText PhotoSaved { get; } = new("Photo saved. It shows on the staff card and at the attendance kiosk.", "حُفظت الصورة. تظهر على بطاقة الموظف وفي جهاز الدوام.");

    public static LocalText RemovePhotoTitle { get; } = new("Remove this photo?", "حذف هذه الصورة؟");

    public static LocalText RemovePhotoText { get; } = new(
        "The staff card and the attendance kiosk show the initials instead. You can add a photo again at any time.",
        "تظهر الأحرف الأولى من الاسم بدل الصورة على بطاقة الموظف وفي جهاز الدوام. يمكنك إضافة صورة في أي وقت.");

    public static LocalText PhotoRemoved { get; } = new("Photo removed.", "حُذفت الصورة.");

    public static LocalText PhotoHint { get; } = new(
        "Take it with the webcam or choose a JPEG or PNG file (up to 5 MB). It is cut to a square.",
        "التقطها بالكاميرا أو اختر ملف JPEG أو PNG (حتى 5 ميغابايت). تُقصّ على شكل مربع.");

    public static LocalText NoCardText { get; } = new(
        "This person has no attendance QR card yet. Issue one, then print it or send the image.",
        "ليس لهذا الموظف بطاقة دوام QR بعد. أصدر بطاقة ثم اطبعها أو أرسل صورتها.");

    public static LocalText IssueCard { get; } = new("Issue card", "إصدار بطاقة");

    public static LocalText ReissueCard { get; } = new("Issue a new card", "إصدار بطاقة جديدة");

    public static LocalText ReissueTitle { get; } = new("Issue a new attendance card?", "إصدار بطاقة دوام جديدة؟");

    public static LocalText ReissueText { get; } = new(
        "The old card stops working at once. Print or send the new one.",
        "تتوقف البطاقة القديمة عن العمل فورًا. اطبع البطاقة الجديدة أو أرسلها.");

    public static LocalText CardIssuedToast { get; } = new("New attendance card issued.", "صدرت بطاقة دوام جديدة.");

    public static LocalText CopyImage { get; } = new("Copy image", "نسخ الصورة");

    public static LocalText SaveImage { get; } = new("Save image", "حفظ الصورة");

    public static LocalText Print { get; } = new("Print", "طباعة");

    public static LocalText ImageCopied { get; } = new("Card image copied.", "نُسخت صورة البطاقة.");

    public static LocalText CopyFailed { get; } = new("Could not copy the image. Try again.", "تعذّر نسخ الصورة. حاول مرة أخرى.");

    public static LocalText ImageSaved { get; } = new("Card image saved.", "حُفظت صورة البطاقة.");

    public static LocalText SaveFailed { get; } = new("Could not save the image: {0}", "تعذّر حفظ الصورة: {0}");

    public static LocalText PngFilter { get; } = new("PNG image (*.png)|*.png", "صورة PNG (*.png)|*.png");

    public static LocalText PrintFailed { get; } = new("Could not print: {0}", "تعذّرت الطباعة: {0}");

    public static LocalText FingerprintsTitle { get; } = new("Fingerprints · {0}", "البصمات · {0}");

    public static LocalText NoFingerprints { get; } = new("No fingerprint enrolled yet.", "لا توجد بصمة مسجّلة بعد.");

    public static LocalText EnrolledBy { get; } = new("Enrolled {0} by {1}", "سُجّلت {0} بواسطة {1}");

    public static LocalText FingerLabel { get; } = new("Finger", "الإصبع");

    public static LocalText Enroll { get; } = new("Enroll finger", "تسجيل بصمة");

    public static LocalText EnrollHint { get; } = new(
        "Put the same finger on the reader 3 times. A finger enrolled again replaces the old one.",
        "ضع الإصبع نفسه على القارئ 3 مرات. تسجيل إصبع مرة أخرى يستبدل البصمة القديمة.");

    public static LocalText EnrollProgress { get; } = new("Press {0} of 3 done. Again, please.", "تمّت {0} من 3. ضع الإصبع مرة أخرى.");

    public static LocalText ReaderReady { get; } = new("Reader: {0}", "القارئ: {0}");

    public static LocalText ReaderError { get; } = new("The fingerprint reader is not working. Check its cable.", "قارئ البصمة لا يعمل. تحقّق من الكابل.");

    public static LocalText ReaderNotConnectedHint { get; } = new(
        "Plug in the ZKTeco reader (ZKTeco's driver must be installed on this PC). Until then staff punch with the QR card or the ID card.",
        "صِل قارئ ZKTeco (يجب تثبيت تعريف ZKTeco على هذا الجهاز). حتى ذلك الحين يسجّل الموظفون الدوام ببطاقة QR أو البطاقة الشخصية.");

    public static LocalText Enrolled { get; } = new("Fingerprint enrolled.", "سُجّلت البصمة.");

    public static LocalText DeleteFingerTitle { get; } = new("Delete this fingerprint?", "حذف هذه البصمة؟");

    public static LocalText DeleteFingerText { get; } = new(
        "This finger stops working at the kiosk. You can enroll it again.",
        "يتوقف هذا الإصبع عن العمل في جهاز الدوام. يمكن تسجيله مرة أخرى.");

    public static LocalText FingerDeleted { get; } = new("Fingerprint deleted.", "حُذفت البصمة.");

    public static LocalText RightThumb { get; } = new("Right thumb", "إبهام اليد اليمنى");

    public static LocalText RightIndex { get; } = new("Right index", "سبابة اليد اليمنى");

    public static LocalText RightMiddle { get; } = new("Right middle", "وسطى اليد اليمنى");

    public static LocalText RightRing { get; } = new("Right ring", "بنصر اليد اليمنى");

    public static LocalText RightLittle { get; } = new("Right little", "خنصر اليد اليمنى");

    public static LocalText LeftThumb { get; } = new("Left thumb", "إبهام اليد اليسرى");

    public static LocalText LeftIndex { get; } = new("Left index", "سبابة اليد اليسرى");

    public static LocalText LeftMiddle { get; } = new("Left middle", "وسطى اليد اليسرى");

    public static LocalText LeftRing { get; } = new("Left ring", "بنصر اليد اليسرى");

    public static LocalText LeftLittle { get; } = new("Left little", "خنصر اليد اليسرى");

    public static LocalText FingerName(FingerPosition finger) => finger switch
    {
        FingerPosition.RightThumb => RightThumb,
        FingerPosition.RightIndex => RightIndex,
        FingerPosition.RightMiddle => RightMiddle,
        FingerPosition.RightRing => RightRing,
        FingerPosition.RightLittle => RightLittle,
        FingerPosition.LeftThumb => LeftThumb,
        FingerPosition.LeftIndex => LeftIndex,
        FingerPosition.LeftMiddle => LeftMiddle,
        FingerPosition.LeftRing => LeftRing,
        _ => LeftLittle,
    };
}
