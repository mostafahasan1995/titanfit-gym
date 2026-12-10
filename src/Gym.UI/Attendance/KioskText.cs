namespace Gym.UI.Attendance;

/// <summary>
/// The staff attendance kiosk's strings (H1): the Reception app's "Staff attendance" page and
/// <c>Gym.Admin.exe --attendance-kiosk</c> on the server PC.
/// </summary>
public static class KioskText
{
    public static LocalText Title { get; } = new("Staff attendance", "دوام الموظفين");

    public static LocalText WaitingTitle { get; } = new("Scan to clock in or out", "امسح لتسجيل الدخول أو الخروج");

    public static LocalText WaitingText { get; } = new(
        "Show your staff QR card, scan your ID card or place your finger on the reader.",
        "اعرض بطاقة الموظف أو امسح بطاقتك الشخصية أو ضع إصبعك على القارئ.");

    public static LocalText MethodQr { get; } = new("Staff QR card", "بطاقة الموظف");

    public static LocalText MethodId { get; } = new("ID card", "البطاقة الشخصية");

    public static LocalText MethodFinger { get; } = new("Fingerprint", "البصمة");

    public static LocalText MethodReady { get; } = new("Ready", "جاهز");

    public static LocalText ReaderNotConnected { get; } = new("Fingerprint reader not connected", "قارئ البصمة غير موصول");

    public static LocalText ReaderNotConnectedShort { get; } = new("Reader not connected", "القارئ غير موصول");

    public static LocalText ReaderReady { get; } = new("Fingerprint reader ready", "قارئ البصمة جاهز");

    public static LocalText ReaderError { get; } = new("Fingerprint reader error", "خطأ في قارئ البصمة");

    // v0.8: what the ZKTeco reader says when an enrolment does not work.

    public static LocalText ReaderBusy { get; } = new(
        "The fingerprint reader is in use by another TITANFIT window (the attendance kiosk). Close it and try again.",
        "قارئ البصمة مستخدم في نافذة أخرى من TITANFIT (جهاز الحضور). أغلقها ثم حاول مرة أخرى.");

    public static LocalText EnrollDifferentFinger { get; } = new(
        "The presses were not of the same finger. Start again and press the same finger 3 times.",
        "لم تكن الضغطات للإصبع نفسه. ابدأ من جديد وضع الإصبع نفسه 3 مرات.");

    public static LocalText EnrollMergeFailed { get; } = new(
        "The reader could not read this finger well enough. Clean the sensor and start again.",
        "لم يتمكن القارئ من قراءة هذا الإصبع جيدًا. نظّف سطح القارئ وابدأ من جديد.");

    /// <summary>The message for a reader exception (not connected, busy, a failed enrolment), or null for another one.</summary>
    public static LocalText? ReaderProblem(Exception error) => error switch
    {
        Hardware.FingerprintReaderNotConnectedException => ReaderNotConnected,
        Hardware.FingerprintReaderBusyException => ReaderBusy,
        Hardware.FingerprintEnrollmentException { Problem: Hardware.FingerprintEnrollmentProblem.DifferentFinger } => EnrollDifferentFinger,
        Hardware.FingerprintEnrollmentException => EnrollMergeFailed,
        _ => null,
    };

    public static LocalText FullScreen { get; } = new("Full screen", "ملء الشاشة");

    public static LocalText ExitFullScreen { get; } = new("Exit full screen (Esc)", "إنهاء ملء الشاشة (Esc)");

    // The result card

    public static LocalText In { get; } = new("IN", "دخول");

    public static LocalText Out { get; } = new("OUT", "خروج");

    public static LocalText InRecorded { get; } = new("Clocked in", "تم تسجيل الدخول");

    public static LocalText OutRecorded { get; } = new("Clocked out", "تم تسجيل الخروج");

    public static LocalText SamePunch { get; } = new("Already recorded", "مسجّل مسبقًا");

    public static LocalText SamePunchNote { get; } = new(
        "Scanned twice within 2 minutes: this is the same punch, nothing new was recorded.",
        "مسح مرتين خلال دقيقتين: هذا هو التسجيل نفسه، ولم يُسجَّل شيء جديد.");

    public static LocalText UnknownCard { get; } = new("Unknown card", "بطاقة غير معروفة");

    public static LocalText UnknownCardNote { get; } = new(
        "This card does not belong to any employee. Nothing was recorded. Ask the manager.",
        "هذه البطاقة لا تخص أي موظف. لم يُسجَّل شيء. راجع المدير.");

    public static LocalText StaffInactive { get; } = new("Employee inactive", "الموظف غير فعّال");

    public static LocalText StaffInactiveNote { get; } = new(
        "This employee is no longer active. Nothing was recorded. Ask the manager.",
        "هذا الموظف لم يعد فعّالًا. لم يُسجَّل شيء. راجع المدير.");

    /// <summary>{0} = "07:00–15:00".</summary>
    public static LocalText Shift { get; } = new("Shift {0}", "المناوبة {0}");

    public static LocalText NoShift { get; } = new("No shift today", "لا مناوبة اليوم");

    public static LocalText ShiftCaption { get; } = new("Shift", "المناوبة");

    public static LocalText TimeCaption { get; } = new("Time", "الوقت");

    public static LocalText WorkedCaption { get; } = new("Worked today", "مدة العمل اليوم");

    /// <summary>{0} = a duration ("25 min").</summary>
    public static LocalText LateNote { get; } = new("Late: {0} after the shift start", "تأخير: {0} بعد بداية المناوبة");

    /// <summary>{0} = a duration.</summary>
    public static LocalText EarlyLeaveNote { get; } = new("Left early: {0} before the shift end", "خروج مبكر: {0} قبل نهاية المناوبة");

    /// <summary>{0} = a duration.</summary>
    public static LocalText OvertimeNote { get; } = new("Overtime today: {0} outside the shift", "عمل إضافي اليوم: {0} خارج المناوبة");

    public static LocalText NoShiftNote { get; } = new(
        "No shift today: the time is recorded as overtime.",
        "لا مناوبة اليوم: يُسجَّل الوقت عملًا إضافيًا.");

    // Problems the kiosk shows itself (nothing recorded)

    public static LocalText Unreadable { get; } = new("Card not read", "لم تُقرأ البطاقة");

    public static LocalText UnreadableNote { get; } = new(
        "Scan again, or use your staff QR card.",
        "امسح مرة أخرى، أو استخدم بطاقة الموظف.");

    public static LocalText MemberCard { get; } = new("Member card", "بطاقة عضو");

    public static LocalText MemberCardNote { get; } = new(
        "This is a member's QR code, not a staff card. Nothing was recorded.",
        "هذا رمز QR لعضو وليس بطاقة موظف. لم يُسجَّل شيء.");

    public static LocalText FingerNotRecognised { get; } = new("Fingerprint not recognised", "البصمة غير معروفة");

    public static LocalText FingerNotRecognisedNote { get; } = new(
        "Try again, or use your staff QR card or ID card.",
        "حاول مرة أخرى، أو استخدم بطاقة الموظف أو البطاقة الشخصية.");

    /// <summary>v0.8, at the member check-in: an unknown finger.</summary>
    public static LocalText FingerNotRecognisedCheckIn { get; } = new(
        "Try again, or use the member QR code or number.",
        "حاول مرة أخرى، أو استخدم رمز QR أو رقم المشترك.");

    public static LocalText NotAllowed { get; } = new("Not allowed", "غير مسموح");

    public static LocalText NotAllowedNote { get; } = new(
        "The manager has not allowed staff attendance on this desk. Nothing was recorded.",
        "لم يسمح المدير بتسجيل دوام الموظفين على هذا الجهاز. لم يُسجَّل شيء.");

    public static LocalText NotServerPc { get; } = new("Works on the server PC only", "يعمل على جهاز الخادم فقط");

    public static LocalText NotServerPcNote { get; } = new(
        "This attendance screen works without a login only on the server PC. On a reception PC, use the Staff attendance page of the Reception app.",
        "شاشة الدوام هذه تعمل دون تسجيل دخول على جهاز الخادم فقط. على جهاز الاستقبال استخدم صفحة دوام الموظفين في تطبيق الاستقبال.");

    public static LocalText ServerDown { get; } = new("The server is not answering", "الخادم لا يستجيب");

    public static LocalText ServerDownNote { get; } = new(
        "Nothing was recorded. Check that the TitanFit server is running on this PC, then try again.",
        "لم يُسجَّل شيء. تأكد من أن خادم TitanFit يعمل على هذا الجهاز، ثم حاول مرة أخرى.");

    public static LocalText ServerDownBanner { get; } = new(
        "Punches cannot be recorded until the server answers. Check that the TitanFit server is running on this PC.",
        "لا يمكن تسجيل الدخول والخروج حتى يستجيب الخادم. تأكد من أن خادم TitanFit يعمل على هذا الجهاز.");

    public static LocalText Failed { get; } = new("Not recorded", "لم يُسجَّل");

    public static LocalText TryAgain { get; } = new("Try again", "إعادة المحاولة");

    // Who is in now

    /// <summary>{0} = how many.</summary>
    public static LocalText InNow { get; } = new("In now · {0}", "موجودون الآن · {0}");

    /// <summary>Before today's list could be loaded.</summary>
    public static LocalText InNowTitle { get; } = new("In now", "موجودون الآن");

    /// <summary>{0} = "07:02".</summary>
    public static LocalText Since { get; } = new("Since {0}", "منذ {0}");

    public static LocalText NobodyIn { get; } = new("Nobody is clocked in right now.", "لا أحد مسجَّل دخوله الآن.");

    public static LocalText ListNotLoaded { get; } = new("Today's list could not be loaded.", "تعذّر تحميل قائمة اليوم.");

    // Durations

    public static LocalText MinuteOne { get; } = new("1 min", "دقيقة واحدة");

    public static LocalText MinuteTwo { get; } = new("2 min", "دقيقتان");

    /// <summary>3 to 10.</summary>
    public static LocalText MinutesFew { get; } = new("{0} min", "{0} دقائق");

    /// <summary>0, and 11 and up.</summary>
    public static LocalText MinutesMany { get; } = new("{0} min", "{0} دقيقة");

    public static LocalText HourOne { get; } = new("1 h", "ساعة واحدة");

    public static LocalText HourTwo { get; } = new("2 h", "ساعتان");

    /// <summary>3 to 10.</summary>
    public static LocalText HoursFew { get; } = new("{0} h", "{0} ساعات");

    /// <summary>11 and up.</summary>
    public static LocalText HoursMany { get; } = new("{0} h", "{0} ساعة");

    /// <summary>{0} = hours, {1} = minutes: "8 h 5 min".</summary>
    public static LocalText HoursAndMinutes { get; } = new("{0} {1}", "{0} و{1}");
}
