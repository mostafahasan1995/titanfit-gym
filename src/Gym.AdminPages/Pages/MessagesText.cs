using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Pages;

/// <summary>The texts of the Messages pages (docs/PLAN.md "Messages").</summary>
public static class MessagesText
{
    // Pages.
    public static LocalText Group { get; } = new("Messages", "الرسائل");

    public static LocalText Send { get; } = new("Send a message", "إرسال رسالة");

    public static LocalText Templates { get; } = new("Message templates", "قوالب الرسائل");

    public static LocalText Automatic { get; } = new("Automatic messages", "رسائل تلقائية");

    public static LocalText Log { get; } = new("Message log", "سجل الرسائل");

    public static LocalText Settings { get; } = new("Message settings", "إعدادات الرسائل");

    // The line at the top of the pages.
    public static LocalText StatusOff { get; } = new(
        "Messages are switched off. Nothing is sent until they are switched on in Message settings.",
        "الرسائل متوقفة. لن يُرسل شيء حتى تشغّلها من إعدادات الرسائل.");

    public static LocalText StatusTest { get; } = new(
        "Test mode: everything runs and is written in the log, but nothing leaves this PC.",
        "وضع التجربة: كل شيء يعمل ويُكتب في السجل، لكن لا تخرج أي رسالة من الجهاز.");

    public static LocalText StatusNotSetUp { get; } = new(
        "The Syriatel user name, password or sender name is missing. Fill them in in Message settings.",
        "ينقص اسم المستخدم أو كلمة المرور أو اسم المرسل لدى سيريتل. أدخلها في إعدادات الرسائل.");

    public static LocalText StatusPaused { get; } = new(
        "Sending waits until {0}: {1}", "الإرسال متوقف مؤقتًا حتى {0}: {1}");

    public static LocalText StatusLow { get; } = new(
        "The balance is low: {0} left. Ask Syriatel to top it up.", "الرصيد منخفض، بقي {0}. اطلب من سيريتل تعبئته.");

    public static LocalText StatusReady { get; } = new("Messages are on. Balance: {0}", "الرسائل تعمل. الرصيد: {0}");

    public static LocalText StatusReadyNoBalance { get; } = new("Messages are on.", "الرسائل تعمل.");

    public static LocalText StatusWaiting { get; } = new("Waiting to be sent: {0}", "بانتظار الإرسال: {0}");

    // Send.
    public static LocalText Who { get; } = new("Who gets it?", "لمن الرسالة؟");

    public static LocalText AudienceAll { get; } = new("All members", "كل الأعضاء");

    public static LocalText AudienceActive { get; } = new("Active members", "اشتراكهم فعال");

    public static LocalText AudienceEndingSoon { get; } = new("Ending soon", "اشتراكهم ينتهي قريبًا");

    public static LocalText AudienceEnded { get; } = new("Ended and not renewed", "انتهى اشتراكهم ولم يجددوا");

    public static LocalText AudienceStillAttending { get; } = new("Ended but still attending", "انتهى اشتراكهم وما زالوا يحضرون");

    public static LocalText AudiencePlan { get; } = new("Members of one plan", "أصحاب خطة معينة");

    public static LocalText AudiencePicked { get; } = new("Members I choose", "أعضاء أختارهم بنفسي");

    public static LocalText WithinDays { get; } = new("Within how many days", "خلال كم يوم");

    public static LocalText EndedWithin { get; } = new("Ended in the last … days", "انتهى خلال آخر … يوم");

    public static LocalText EndedWithinHint { get; } = new("Empty: all of them", "اتركه فارغًا للجميع");

    public static LocalText Plan { get; } = new("Plan", "الخطة");

    public static LocalText ChooseMembers { get; } = new("Choose members", "اختر الأعضاء");

    public static LocalText ChosenMembers { get; } = new("Chosen members: {0}", "الأعضاء المختارون: {0}");

    public static LocalText PickHint { get; } = new("Search by name, phone or member number.", "ابحث بالاسم أو الهاتف أو رقم العضوية.");

    public static LocalText What { get; } = new("The message", "الرسالة");

    public static LocalText ByTemplate { get; } = new("A template", "قالب");

    public static LocalText ByText { get; } = new("A free text", "نص حر");

    public static LocalText Template { get; } = new("Template", "القالب");

    public static LocalText NoTemplates { get; } = new("There is no template yet. Add one on the Message templates page.", "لا يوجد أي قالب بعد. أضف قالبًا من صفحة قوالب الرسائل.");

    public static LocalText FreeText { get; } = new("Text of the message", "نص الرسالة");

    public static LocalText When { get; } = new("When?", "متى؟");

    public static LocalText Now { get; } = new("Now", "الآن");

    public static LocalText Later { get; } = new("At a day and hour", "في يوم وساعة");

    public static LocalText Day { get; } = new("Day", "اليوم");

    public static LocalText Hour { get; } = new("Hour", "الساعة");

    public static LocalText NumbersFile { get; } = new("File of numbers", "ملف الأرقام");

    public static LocalText NumbersFileHint { get; } = new(
        "The numbers of these members in one file, for an advertisement on Syriatel's own site.",
        "أرقام هؤلاء الأعضاء في ملف واحد، لإرسال إعلان من موقع سيريتل نفسه.");

    public static LocalText NumbersSaved { get; } = new("The file is saved. Numbers in it: {0}", "تم حفظ الملف. عدد الأرقام فيه: {0}");

    public static LocalText ColumnNumber { get; } = new("Number", "الرقم");

    public static LocalText ColumnName { get; } = new("Name", "الاسم");

    public static LocalText Preview { get; } = new("Preview", "المعاينة");

    public static LocalText PreviewEmpty { get; } = new("Choose who gets it and what it says to see the message here.", "اختر لمن الرسالة وما نصها لتراها هنا.");

    public static LocalText CountMessages { get; } = new("Messages", "عدد الرسائل");

    public static LocalText CountParts { get; } = new("Taken off the balance", "تُخصم من الرصيد");

    public static LocalText CountBalance { get; } = new("Balance now", "الرصيد الحالي");

    public static LocalText SampleOf { get; } = new("To {0} · {1}", "إلى {0} · {1}");

    public static LocalText Length { get; } = new("{0} characters · {1}", "{0} حرف · {1}");

    public static LocalText OnePart { get; } = new("1 message", "رسالة واحدة");

    public static LocalText TwoParts { get; } = new("2 messages", "رسالتان");

    public static LocalText FewParts { get; } = new("{0} messages", "{0} رسائل");

    public static LocalText ManyParts { get; } = new("{0} messages", "{0} رسالة");

    public static LocalText NextSample { get; } = new("Next example", "المثال التالي");

    public static LocalText PreviousSample { get; } = new("Previous example", "المثال السابق");

    public static LocalText WithoutNumber { get; } = new("No valid mobile number: {0}", "بدون رقم موبايل صحيح: {0}");

    public static LocalText ShowThem { get; } = new("Show them", "اعرضهم");

    public static LocalText WithoutNumberTitle { get; } = new("Members without a valid mobile number", "أعضاء بدون رقم موبايل صحيح");

    public static LocalText WithoutNumberMessage { get; } = new(
        "They get nothing. Correct the number in the member's data, for example 09XXXXXXXX.",
        "هؤلاء لن تصلهم الرسالة. صحّح الرقم في بيانات العضو، مثل 09XXXXXXXX.");

    public static LocalText NoMessagesCount { get; } = new("Do not want messages: {0}", "لا يريدون رسائل: {0}");

    public static LocalText SameNumberCount { get; } = new("Share a number with another member: {0}", "رقمهم مشترك مع عضو آخر: {0}");

    public static LocalText StartsLater { get; } = new("Sending starts {0}, inside the allowed hours.", "يبدأ الإرسال {0}، ضمن الساعات المسموحة.");

    public static LocalText SendButton { get; } = new("Send", "إرسال");

    public static LocalText ConfirmTitle { get; } = new("Send the messages?", "إرسال الرسائل؟");

    public static LocalText ConfirmMessage { get; } = new(
        "To be sent: {0}. Taken off the balance: {1}.", "سيتم إرسال: {0}. يُخصم من الرصيد: {1}.");

    public static LocalText ConfirmTest { get; } = new(
        "Test mode: written in the log only: {0}. Nothing leaves this PC.", "وضع التجربة: يُكتب في السجل فقط: {0}. لن يخرج شيء من الجهاز.");

    public static LocalText ConfirmLow { get; } = new(
        "The balance is {0}, less than what this needs. Some messages will wait until it is topped up.",
        "الرصيد {0} وهو أقل من المطلوب. ستنتظر بعض الرسائل حتى تتم تعبئته.");

    public static LocalText Queued { get; } = new("On the way: {0}. Follow them in the message log.", "في الطريق: {0}. تابعها في سجل الرسائل.");

    public static LocalText QueuedTest { get; } = new("Test mode: written in the log: {0}.", "وضع التجربة: كُتب في السجل: {0}.");

    public static LocalText DayInvalid { get; } = new("Choose a day and an hour that are not over yet.", "اختر يومًا وساعة لم يمضيا بعد.");

    // Templates.
    public static LocalText TemplatesHint { get; } = new(
        "Syriatel approves each text once and gives it a code. Write the code here and the template is ready.",
        "توافق سيريتل على كل نص مرة واحدة وتعطيه رمزًا. اكتب الرمز هنا فيصبح القالب جاهزًا.");

    public static LocalText NewTemplate { get; } = new("New template", "قالب جديد");

    public static LocalText EditTemplate { get; } = new("Edit the template", "تعديل القالب");

    public static LocalText PrintLetter { get; } = new("Print the letter", "طباعة الكتاب");

    public static LocalText LetterMessage { get; } = new(
        "One page with the chosen texts, to be stamped and signed and given to Syriatel.",
        "ورقة واحدة فيها النصوص المختارة، تُختم وتُوقّع وتُسلّم إلى سيريتل.");

    public static LocalText LetterShow { get; } = new("Show the letter", "عرض الكتاب");

    public static LocalText TemplateName { get; } = new("Name", "اسم القالب");

    public static LocalText TemplateCode { get; } = new("Syriatel's template code", "رمز القالب من سيريتل");

    public static LocalText TemplateCodeHint { get; } = new("Empty until Syriatel gives it", "اتركه فارغًا حتى تعطيه سيريتل");

    public static LocalText NoCode { get; } = new("No code yet", "بدون رمز بعد");

    public static LocalText TemplateText { get; } = new("The approved text", "النص المعتمد");

    public static LocalText TemplateTextHint { get; } = new(
        "Exactly as Syriatel approved it. The parts that change are (1), (2), (3)…",
        "كما اعتمدته سيريتل تمامًا. الأجزاء المتغيرة هي (1) و(2) و(3)…");

    public static LocalText AddBlank { get; } = new("Add a blank", "أضف فراغًا");

    public static LocalText Blanks { get; } = new("What fills the blanks", "ما يُكتب مكان الفراغات");

    public static LocalText NoBlanks { get; } = new("This text has no blanks: everyone gets the same message.", "لا فراغات في هذا النص: تصل الرسالة نفسها إلى الجميع.");

    public static LocalText BlankLabel { get; } = new("What to type", "ماذا يُكتب");

    public static LocalText State { get; } = new("State", "الحالة");

    public static LocalText StateDate { get; } = new("Date", "التاريخ");

    public static LocalText Notes { get; } = new("Notes", "ملاحظات");

    public static LocalText Example { get; } = new("Example", "مثال");

    public static LocalText UsedByRule { get; } = new("Used by an automatic message", "تستخدمه رسالة تلقائية");

    public static LocalText DeleteTitle { get; } = new("Delete the template?", "حذف القالب؟");

    public static LocalText DeleteMessage { get; } = new("The messages already sent with it stay in the log.", "تبقى الرسائل المرسلة به في السجل.");

    public static LocalText StopTitle { get; } = new("Stop using the template?", "إيقاف القالب؟");

    public static LocalText StopMessage { get; } = new(
        "It is not offered any more and an automatic message that uses it does not run. You can switch it back later.",
        "لن يظهر عند الإرسال، ولن تعمل الرسالة التلقائية التي تستخدمه. يمكنك إعادته لاحقًا.");

    public static LocalText Stop { get; } = new("Stop using it", "إيقاف");

    public static LocalText TemplateRequired { get; } = new("Write a name and a text.", "اكتب اسمًا ونصًا.");

    public static LocalText TemplateDraft { get; } = new("Draft", "مسودة");

    public static LocalText TemplateSent { get; } = new("Sent for approval", "بانتظار الموافقة");

    public static LocalText TemplateApproved { get; } = new("Approved", "معتمد");

    public static LocalText TemplateStopped { get; } = new("Stopped", "متوقف");

    public static LocalText BlankTyped { get; } = new("Text I type when sending", "نص أكتبه عند الإرسال");

    public static LocalText BlankFirstName { get; } = new("First name", "الاسم الأول");

    public static LocalText BlankFullName { get; } = new("Full name", "الاسم الكامل");

    public static LocalText BlankPlan { get; } = new("Length of the plan", "مدة الاشتراك");

    public static LocalText BlankStartDate { get; } = new("Start of the membership", "تاريخ بداية الاشتراك");

    public static LocalText BlankEndDate { get; } = new("End of the membership", "تاريخ نهاية الاشتراك");

    public static LocalText BlankDaysLeft { get; } = new("Days left", "عدد الأيام المتبقية");

    public static LocalText BlankGymName { get; } = new("Name of the gym", "اسم النادي");

    public static LocalText BlankNumber { get; } = new("Blank ({0})", "الفراغ ({0})");

    // Automatic.
    public static LocalText AutomaticHint { get; } = new(
        "Each one goes out once a day at its hour. If the PC was off then, it goes out later the same day. Nobody gets the same reminder twice for the same membership.",
        "تُرسل كل واحدة مرة في اليوم في ساعتها. إذا كان الجهاز مطفأً وقتها، تُرسل لاحقًا في اليوم نفسه. لا يصل التذكير نفسه مرتين للاشتراك نفسه.");

    public static LocalText RuleEndingSoon { get; } = new("Before the membership ends", "قبل انتهاء الاشتراك");

    public static LocalText RuleEndingSoonHint { get; } = new("A reminder to renew, some days before the end.", "تذكير بالتجديد قبل النهاية بأيام.");

    public static LocalText RuleStillAttending { get; } = new("Ended but still attending", "انتهى اشتراكه وما زال يحضر");

    public static LocalText RuleStillAttendingHint { get; } = new(
        "Only for those who still come without paying. Those who left the gym get nothing.",
        "فقط لمن ما زال يحضر دون تجديد. من ترك النادي لا يصله شيء.");

    public static LocalText RuleWelcome { get; } = new("Welcome", "ترحيب");

    public static LocalText RuleWelcomeHint { get; } = new("To a new member, after the first membership.", "للعضو الجديد بعد أول اشتراك.");

    public static LocalText RuleOn { get; } = new("On", "تعمل");

    public static LocalText DaysBefore { get; } = new("Days before the end", "كم يوم قبل النهاية");

    public static LocalText DaysAfter { get; } = new("Days after the end", "كم يوم بعد النهاية");

    public static LocalText DaysHint { get; } = new("More than one: 7, 3", "لأكثر من تذكير: 7، 3");

    public static LocalText CameWithin { get; } = new("Came in the last … days", "حضر خلال آخر … يوم");

    public static LocalText NoTemplateChosen { get; } = new("Choose a template", "اختر قالبًا");

    public static LocalText WhoToday { get; } = new("Who would get it today?", "لمن تُرسل اليوم؟");

    public static LocalText TodayNobody { get; } = new("Nobody today.", "لا أحد اليوم.");

    public static LocalText TodayAlready { get; } = new("Got it already: {0}", "وصلتهم من قبل: {0}");

    public static LocalText TodayCount { get; } = new("Would get it today: {0}", "تصل اليوم إلى: {0}");

    public static LocalText TodayProblem { get; } = new("It does not go out as it is: {0}", "لن تُرسل على هذا الحال: {0}");

    public static LocalText SaveFirst { get; } = new("Save your changes first.", "احفظ التعديلات أولًا.");

    public static LocalText LastRun { get; } = new("Last run: {0}", "آخر مرة: {0}");

    public static LocalText DaysInvalid { get; } = new("Write numbers from {0} to {1}, with a comma between them.", "اكتب أرقامًا من {0} إلى {1} وبينها فاصلة.");

    // Log.
    public static LocalText AllStates { get; } = new("All states", "كل الحالات");

    public static LocalText AllKinds { get; } = new("All kinds", "كل الأنواع");

    public static LocalText SearchLog { get; } = new("Name or number", "الاسم أو الرقم");

    public static LocalText ColumnWhen { get; } = new("When", "الوقت");

    public static LocalText ColumnMember { get; } = new("Member", "العضو");

    public static LocalText ColumnText { get; } = new("Message", "الرسالة");

    public static LocalText ColumnParts { get; } = new("Parts", "الأجزاء");

    public static LocalText LogEmpty { get; } = new("No messages in these days", "لا رسائل في هذه الأيام");

    public static LocalText LogEmptyText { get; } = new("Every message is written here, test messages too.", "كل رسالة تُكتب هنا، حتى رسائل التجربة.");

    public static LocalText Details { get; } = new("Details", "التفاصيل");

    public static LocalText Resend { get; } = new("Send again", "إعادة الإرسال");

    public static LocalText CancelWaiting { get; } = new("Cancel", "إلغاء الإرسال");

    public static LocalText CancelAll { get; } = new("Cancel all that wait", "إلغاء كل المنتظرة");

    public static LocalText CancelAllTitle { get; } = new("Cancel all waiting messages?", "إلغاء كل الرسائل المنتظرة؟");

    public static LocalText CancelAllMessage { get; } = new("They stay in the log as cancelled and can be sent again from there.", "تبقى في السجل كرسائل ملغاة، ويمكن إعادة إرسالها منه.");

    public static LocalText CancelOneTitle { get; } = new("Cancel the chosen messages?", "إلغاء الرسائل المختارة؟");

    public static LocalText ResendTitle { get; } = new("Send the chosen messages again?", "إعادة إرسال الرسائل المختارة؟");

    public static LocalText ResendMessage { get; } = new("A new message is made for each of them: {0}", "تُنشأ رسالة جديدة لكل واحدة: {0}");

    public static LocalText ResendUnknown { get; } = new(
        "It is not known whether these left: {0}. They may arrive twice.", "لا نعرف إن كانت هذه الرسائل قد خرجت: {0}. قد تصل مرتين.");

    public static LocalText ResentDone { get; } = new("Sent again: {0}", "أُعيد إرسال: {0}");

    public static LocalText CancelledDone { get; } = new("Cancelled: {0}", "أُلغيت: {0}");

    public static LocalText CannotResend { get; } = new("Only failed, not delivered, unknown and cancelled messages can be sent again.", "يمكن إعادة إرسال الرسائل التي فشلت أو لم تصل أو أُلغيت أو لا نعرف حالتها فقط.");

    public static LocalText CannotCancel { get; } = new("Only waiting messages can be cancelled.", "يمكن إلغاء الرسائل المنتظرة فقط.");

    public static LocalText Totals { get; } = new("Totals", "المجاميع");

    public static LocalText ByDay { get; } = new("Per day", "لكل يوم");

    public static LocalText ByMonth { get; } = new("Per month", "لكل شهر");

    public static LocalText TotalSent { get; } = new("Sent", "أُرسلت");

    public static LocalText TotalPeriod { get; } = new("Period", "الفترة");

    public static LocalText JobNumber { get; } = new("Syriatel's job number", "رقم العملية لدى سيريتل");

    public static LocalText Answer { get; } = new("Syriatel's answer", "جواب سيريتل");

    public static LocalText CheckFailed { get; } = new("The check failed", "لم ينجح الفحص");

    public static LocalText SentBy { get; } = new("Sent by", "أرسلها");

    public static LocalText Kind { get; } = new("Kind", "النوع");

    public static LocalText CreatedAt { get; } = new("Written", "كُتبت");

    public static LocalText SentAt { get; } = new("Sent", "خرجت");

    public static LocalText NotBefore { get; } = new("Not before", "ليس قبل");

    public static LocalText StateAt { get; } = new("State since", "الحالة منذ");

    public static LocalText KindManual { get; } = new("Sent by hand", "إرسال يدوي");

    public static LocalText KindTrial { get; } = new("Trial message", "رسالة اختبار");

    public static LocalText StateWaiting { get; } = new("Waiting", "بانتظار الإرسال");

    public static LocalText StateSending { get; } = new("Being sent", "يتم إرسالها");

    public static LocalText StateSent { get; } = new("Sent", "أُرسلت");

    public static LocalText StateDelivered { get; } = new("Delivered", "وصلت");

    public static LocalText StateNotDelivered { get; } = new("Not delivered", "لم تصل");

    public static LocalText StateFailed { get; } = new("Failed", "فشلت");

    public static LocalText StateUnknown { get; } = new("Unknown", "غير معروفة");

    public static LocalText StateCancelled { get; } = new("Cancelled", "ملغاة");

    public static LocalText StateTest { get; } = new("Test", "تجربة");

    // Settings.
    public static LocalText Switches { get; } = new("On and off", "التشغيل");

    public static LocalText Enabled { get; } = new("Messages are on", "تشغيل الرسائل");

    public static LocalText EnabledHint { get; } = new("Off: nothing is sent, not even the automatic messages.", "عند الإيقاف لا يُرسل شيء، ولا حتى الرسائل التلقائية.");

    public static LocalText TestMode { get; } = new("Test mode", "وضع التجربة");

    public static LocalText TestModeHint { get; } = new(
        "Everything runs and is written in the log, but nothing leaves this PC. Switch it off when the account works.",
        "كل شيء يعمل ويُكتب في السجل، لكن لا تخرج أي رسالة من الجهاز. أوقفه عندما يصبح الحساب جاهزًا.");

    public static LocalText AccountPart { get; } = new("The Syriatel account", "حساب سيريتل");

    public static LocalText UserName { get; } = new("User name", "اسم المستخدم");

    public static LocalText Password { get; } = new("Password", "كلمة المرور");

    public static LocalText PasswordSet { get; } = new("It is set. Leave this empty to keep it.", "محفوظة. اترك الحقل فارغًا للإبقاء عليها.");

    public static LocalText PasswordNotSet { get; } = new("It is not set yet.", "غير محفوظة بعد.");

    public static LocalText PasswordLost { get; } = new(
        "The stored password came from another PC and cannot be read here. Enter it again.",
        "كلمة المرور المحفوظة من جهاز آخر ولا يمكن قراءتها هنا. أدخلها من جديد.");

    public static LocalText Sender { get; } = new("Sender name", "اسم المرسل");

    public static LocalText SenderHint { get; } = new("Exactly as Syriatel registered it", "كما سجّلته سيريتل تمامًا");

    public static LocalText WayLabel { get; } = new("Way of sending", "طريقة الإرسال");

    public static LocalText WayTemplate { get; } = new("Approved templates", "قوالب معتمدة");

    public static LocalText WayFreeText { get; } = new("Free text", "نص حر");

    public static LocalText AllowedFrom { get; } = new("Send from", "الإرسال من الساعة");

    public static LocalText AllowedTo { get; } = new("until", "حتى الساعة");

    public static LocalText BalanceWarning { get; } = new("Warn when the balance is below", "نبّهني عندما يقل الرصيد عن");

    public static LocalText BalanceWarningHint { get; } = new("0 = no warning", "0 = بدون تنبيه");

    public static LocalText Advanced { get; } = new("Advanced", "إعدادات متقدمة");

    public static LocalText AdvancedHint { get; } = new(
        "Only if Syriatel says that something is different. The values here are the ones from its guide.",
        "فقط إذا قالت سيريتل إن شيئًا ما مختلف. القيم هنا مأخوذة من دليلها.");

    public static LocalText ShowAdvanced { get; } = new("Show the advanced settings", "إظهار الإعدادات المتقدمة");

    public static LocalText HideAdvanced { get; } = new("Hide the advanced settings", "إخفاء الإعدادات المتقدمة");

    public static LocalText ResetAdvanced { get; } = new("Back to the original values", "إعادة القيم الأصلية");

    public static LocalText BaseAddress { get; } = new("Address of Syriatel's service", "عنوان خدمة سيريتل");

    public static LocalText BaseAddressHint { get; } = new(
        "Another address asks for the password and the certificate again.", "تغيير العنوان يتطلب إدخال كلمة المرور وقبول الشهادة من جديد.");

    public static LocalText Pages { get; } = new("Page names", "أسماء الصفحات");

    public static LocalText PageSend { get; } = new("Free text", "النص الحر");

    public static LocalText PageTemplate { get; } = new("Template", "القالب");

    public static LocalText PageAccount { get; } = new("Account", "الحساب");

    public static LocalText PageJob { get; } = new("State of a message", "حالة الرسالة");

    public static LocalText Parameters { get; } = new("Parameter names", "أسماء المعاملات");

    public static LocalText ParameterUser { get; } = new("User name", "اسم المستخدم");

    public static LocalText ParameterPassword { get; } = new("Password", "كلمة المرور");

    public static LocalText ParameterSender { get; } = new("Sender", "المرسل");

    public static LocalText ParameterTo { get; } = new("Number", "الرقم");

    public static LocalText ParameterText { get; } = new("Text", "النص");

    public static LocalText ParameterJobName { get; } = new("Job name (may be empty)", "اسم العملية (يمكن تركه فارغًا)");

    public static LocalText ParameterCode { get; } = new("Template code", "رمز القالب");

    public static LocalText ParameterValues { get; } = new("Values of the blanks", "قيم الفراغات");

    public static LocalText ParameterAccount { get; } = new("Account to check", "الحساب المطلوب فحصه");

    public static LocalText ParameterJob { get; } = new("Job number", "رقم العملية");

    public static LocalText ExtraParameters { get; } = new("More parameters (name=value&name=value)", "معاملات إضافية (name=value&name=value)");

    public static LocalText Formats { get; } = new("Numbers and answers", "الأرقام والأجوبة");

    public static LocalText TemplateNumbers { get; } = new("Numbers with a template", "شكل الرقم مع القالب");

    public static LocalText TextNumbers { get; } = new("Numbers with a free text", "شكل الرقم مع النص الحر");

    public static LocalText ValueSeparator { get; } = new("Between the values", "الفاصل بين القيم");

    public static LocalText NumberSeparator { get; } = new("Between the numbers", "الفاصل بين الأرقام");

    public static LocalText GoodAnswer { get; } = new("How a good answer looks (pattern)", "شكل الجواب الناجح (نمط)");

    public static LocalText NumbersPerCall { get; } = new("Most numbers in one free text", "أكبر عدد أرقام في النص الحر");

    public static LocalText AddressLength { get; } = new("Longest address", "أطول عنوان");

    public static LocalText TimeoutSeconds { get; } = new("Wait for an answer (seconds)", "انتظار الجواب (ثانية)");

    public static LocalText PauseMilliseconds { get; } = new("Pause between messages (ms)", "الوقفة بين الرسائل (ميلي ثانية)");

    public static LocalText AccountState { get; } = new("State of the account", "حالة الحساب");

    public static LocalText NeverChecked { get; } = new("Not checked yet.", "لم يُفحص بعد.");

    public static LocalText CheckedAt { get; } = new("Checked {0}", "آخر فحص {0}");

    public static LocalText Check { get; } = new("Check the account", "فحص الحساب");

    public static LocalText Checking { get; } = new("Asking Syriatel…", "جارٍ سؤال سيريتل…");

    public static LocalText CheckOk { get; } = new("The account works.", "الحساب يعمل.");

    public static LocalText AccountBalance { get; } = new("Balance", "الرصيد");

    public static LocalText AccountExpiry { get; } = new("Valid until", "صالح حتى");

    public static LocalText AccountHours { get; } = new("Hours Syriatel allows", "الساعات المسموحة لدى سيريتل");

    public static LocalText AccountApi { get; } = new("May send from a program", "يحق له الإرسال من برنامج");

    public static LocalText AccountActive { get; } = new("Active", "فعال");

    public static LocalText Trial { get; } = new("Send a trial message", "إرسال رسالة اختبار");

    public static LocalText TrialMessage { get; } = new("One message to one number, with the data of an invented member.", "رسالة واحدة إلى رقم واحد، ببيانات عضو وهمي.");

    public static LocalText TrialNumber { get; } = new("Mobile number", "رقم الموبايل");

    public static LocalText TrialNumberInvalid { get; } = new("Write a Syrian mobile number, for example 09XXXXXXXX.", "اكتب رقم موبايل سوري، مثل 09XXXXXXXX.");

    public static LocalText TrialNeedsOn { get; } = new("Switch the messages on first.", "شغّل الرسائل أولًا.");

    public static LocalText CertificateTitle { get; } = new("Trust this certificate?", "الوثوق بهذه الشهادة؟");

    public static LocalText CertificateNew { get; } = new(
        "Windows does not know who signed the certificate of Syriatel's service. That is possible with Syriatel. Accept it only on the gym's own internet, without a VPN. From then on only this certificate is trusted.",
        "لا يعرف ويندوز الجهة التي وقّعت شهادة خدمة سيريتل، وهذا وارد مع سيريتل. اقبلها فقط وأنت على إنترنت النادي وبدون VPN. بعدها لن يُوثق إلا بهذه الشهادة.");

    public static LocalText CertificateChanged { get; } = new(
        "This is a different certificate from the one that was accepted before. Ask Syriatel whether it changed it before you accept it.",
        "هذه الشهادة مختلفة عن التي قبلتها سابقًا. اسأل سيريتل إن كانت قد غيّرتها قبل أن تقبلها.");

    public static LocalText CertificateAccept { get; } = new("Trust it", "أثق بها");

    public static LocalText CertificateShow { get; } = new("Look at the certificate", "عرض الشهادة");

    public static LocalText CertificateLook { get; } = new(
        "The certificate of Syriatel's service is not trusted yet. Look at it and accept it once.",
        "شهادة خدمة سيريتل غير موثوقة بعد. اعرضها واقبلها مرة واحدة.");

    public static LocalText CertificateFingerprint { get; } = new("Fingerprint of the certificate", "بصمة الشهادة");

    public static LocalText CertificateAccepted { get; } = new("The certificate is accepted. Check the account again.", "تم قبول الشهادة. افحص الحساب من جديد.");

    public static LocalText CertificateSince { get; } = new("Certificate accepted {0}", "قُبلت الشهادة {0}");

    public static LocalText HoursHint { get; } = new("The same hour twice = all day", "الساعة نفسها مرتين = طوال اليوم");

    // Members.
    public static LocalText NoMessages { get; } = new("Does not want messages", "لا يريد استلام رسائل");

    public static LocalText NoMessagesOn { get; } = new("Yes", "نعم");

    public static LocalText NoMessagesOff { get; } = new("No", "لا");
}
