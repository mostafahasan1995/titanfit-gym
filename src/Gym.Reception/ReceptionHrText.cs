using Gym.Domain;
using Gym.UI;

namespace Gym.Reception;

/// <summary>
/// The Reception app's strings of H1: permissions (what the manager allows reception), the members' fingerprints and the
/// check-in note about the reader. The staff attendance kiosk's own strings are in <c>Gym.UI.Attendance.KioskText</c>.
/// </summary>
public static class ReceptionHrText
{
    // Permissions (Admin > Permissions)

    public static LocalText NotAllowedTitle { get; } = new("Not allowed", "غير مسموح");

    /// <summary>{0} = the page ("Private trainers").</summary>
    public static LocalText NotAllowedText { get; } = new(
        "{0}: the manager has not allowed this for reception. Ask the manager to allow it in the Admin app (Permissions).",
        "{0}: لم يسمح المدير بهذا لموظفي الاستقبال. اطلب من المدير السماح به من تطبيق الإدارة (الصلاحيات).");

    public static LocalText ActionNotAllowed { get; } = new("Not allowed by the manager", "غير مسموح من المدير");

    /// <summary>The server or this PC refused with 403 <c>not_allowed</c> (the manager unticked it).</summary>
    public static LocalText ErrorNotAllowed { get; } = new(
        "Not allowed: the manager has not allowed this for reception. Ask the manager (Admin app, Permissions).",
        "غير مسموح: لم يسمح المدير بهذا لموظفي الاستقبال. راجع المدير (تطبيق الإدارة، الصلاحيات).");

    /// <summary><c>invalid_template</c>: the reader's template was refused (empty, too large or another format).</summary>
    public static LocalText ErrorInvalidTemplate { get; } = new(
        "The fingerprint was not read well. Enroll the finger again.",
        "لم تُقرأ البصمة جيدًا. سجّل الإصبع مرة أخرى.");

    public static LocalText SomeActionsNotAllowed { get; } = new(
        "Some actions are not allowed for reception (the manager decides in the Admin app).",
        "بعض الإجراءات غير مسموحة لموظفي الاستقبال (يحددها المدير من تطبيق الإدارة).");

    // Fingerprints of members

    public static LocalText Fingerprint { get; } = new("Fingerprint", "البصمة");

    public static LocalText NotEnrolled { get; } = new("Not enrolled", "غير مسجّلة");

    /// <summary>{0} = "Not enrolled" / "2 fingers enrolled".</summary>
    public static LocalText FingerprintLine { get; } = new("Fingerprint: {0}", "البصمة: {0}");

    public static LocalText FingerOne { get; } = new("1 finger enrolled", "إصبع واحد مسجّل");

    public static LocalText FingerTwo { get; } = new("2 fingers enrolled", "إصبعان مسجّلان");

    /// <summary>{0} = 3 to 10.</summary>
    public static LocalText FingersFew { get; } = new("{0} fingers enrolled", "{0} أصابع مسجّلة");

    public static LocalText Enroll { get; } = new("Enroll fingerprint", "تسجيل بصمة");

    public static LocalText ManageFingerprints { get; } = new("Fingerprints", "البصمات");

    public static LocalText EnrollTitle { get; } = new("Enroll a fingerprint", "تسجيل بصمة");

    public static LocalText EnrollText { get; } = new(
        "Choose the finger, then place it on the reader each time it asks (3 times).",
        "اختر الإصبع، ثم ضعه على القارئ كلما طلب ذلك (3 مرات).");

    public static LocalText Finger { get; } = new("Finger", "الإصبع");

    public static LocalText EnrollStart { get; } = new("Read the finger", "قراءة الإصبع");

    public static LocalText EnrollWaiting { get; } = new("Place the finger on the reader…", "ضع الإصبع على القارئ…");

    /// <summary>{0} = presses done, {1} = presses needed.</summary>
    public static LocalText EnrollProgress { get; } = new("Read {0} of {1}. Lift the finger and place it again.", "تمت القراءة {0} من {1}. ارفع الإصبع وضعه مرة أخرى.");

    public static LocalText Enrolled { get; } = new("Fingerprint enrolled.", "تم تسجيل البصمة.");

    /// <summary>{0} = the finger.</summary>
    public static LocalText EnrolledPending { get; } = new("{0}: read, saved with the member.", "{0}: تمت القراءة، وتُحفظ مع المشترك.");

    /// <summary>{0} = why.</summary>
    public static LocalText EnrollFailed { get; } = new("The fingerprint was not saved: {0}", "لم تُحفظ البصمة: {0}");

    public static LocalText EnrollNeedsServer { get; } = new(
        "Enrolling a fingerprint needs the server. Try again when this PC is online.",
        "تسجيل البصمة يحتاج إلى الخادم. حاول مرة أخرى عند الاتصال.");

    /// <summary>{0} = the date, {1} = who.</summary>
    public static LocalText EnrolledOn { get; } = new("Enrolled on {0} by {1}", "سُجّلت في {0} بواسطة {1}");

    public static LocalText RemoveFinger { get; } = new("Remove", "حذف");

    public static LocalText RemoveTitle { get; } = new("Remove this fingerprint?", "حذف هذه البصمة؟");

    public static LocalText RemoveText { get; } = new(
        "The member can no longer use this finger. It can be enrolled again later.",
        "لن يتمكن المشترك من استخدام هذا الإصبع بعد الآن. يمكن تسجيله مرة أخرى لاحقًا.");

    public static LocalText Removed { get; } = new("Fingerprint removed.", "تم حذف البصمة.");

    public static LocalText NoFingerprints { get; } = new("No fingerprint enrolled yet.", "لا توجد بصمات مسجّلة بعد.");

    // Check-in

    public static LocalText CheckInFingerprintWaiting { get; } = new("Fingerprint: waiting for the reader", "البصمة: بانتظار القارئ");

    public static LocalText CheckInFingerprintReady { get; } = new("Fingerprint reader ready", "قارئ البصمة جاهز");

    // The fingers (ISO/IEC 19794-2 positions)

    public static LocalText RightThumb { get; } = new("Right thumb", "إبهام اليد اليمنى");

    public static LocalText RightIndex { get; } = new("Right index finger", "سبابة اليد اليمنى");

    public static LocalText RightMiddle { get; } = new("Right middle finger", "وسطى اليد اليمنى");

    public static LocalText RightRing { get; } = new("Right ring finger", "بنصر اليد اليمنى");

    public static LocalText RightLittle { get; } = new("Right little finger", "خنصر اليد اليمنى");

    public static LocalText LeftThumb { get; } = new("Left thumb", "إبهام اليد اليسرى");

    public static LocalText LeftIndex { get; } = new("Left index finger", "سبابة اليد اليسرى");

    public static LocalText LeftMiddle { get; } = new("Left middle finger", "وسطى اليد اليسرى");

    public static LocalText LeftRing { get; } = new("Left ring finger", "بنصر اليد اليسرى");

    public static LocalText LeftLittle { get; } = new("Left little finger", "خنصر اليد اليسرى");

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

    /// <summary>"Not enrolled", "1 finger enrolled", "3 fingers enrolled" / Arabic counted forms.</summary>
    public static string Enrolment(int count, AppLanguage language) => count switch
    {
        <= 0 => NotEnrolled.For(language),
        1 => FingerOne.For(language),
        2 => FingerTwo.For(language),
        _ => FingersFew.Format(language, count),
    };
}
