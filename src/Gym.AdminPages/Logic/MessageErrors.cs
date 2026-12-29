using Gym.Client;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// What went wrong with a message, in plain words with what to do: the server's codes ("sms_off") and what Syriatel or the way
/// to it answered (<see cref="SmsError"/>).
/// </summary>
public static class MessageErrors
{
    // The server's codes.
    public static LocalText Off { get; } = new("Messages are switched off. Switch them on in Message settings.", "الرسائل متوقفة. شغّلها من إعدادات الرسائل.");

    public static LocalText RuleOff { get; } = new("This automatic message is off.", "هذه الرسالة التلقائية متوقفة.");

    public static LocalText NoText { get; } = new("The message has no text. Choose a template or write a text.", "الرسالة بلا نص. اختر قالبًا أو اكتب النص.");

    public static LocalText ValueMissing { get; } = new("One of the blanks is empty. Fill it in.", "أحد الفراغات فارغ. املأه أولًا.");

    public static LocalText FreeTextWay { get; } = new(
        "A free text cannot be sent now: the way of sending is \"approved templates\". Choose a template.",
        "لا يمكن إرسال نص حر الآن: طريقة الإرسال هي «قوالب معتمدة». اختر قالبًا.");

    public static LocalText TemplateNoCode { get; } = new(
        "This template has no code from Syriatel yet. Write it on the Message templates page.",
        "هذا القالب بلا رمز من سيريتل بعد. اكتب الرمز في صفحة قوالب الرسائل.");

    public static LocalText TemplateStopped { get; } = new("This template is stopped. Choose another one.", "هذا القالب متوقف. اختر غيره.");

    public static LocalText NoRecipients { get; } = new("There is nobody to send to. Choose other members.", "لا يوجد من يستلم الرسالة. غيّر الاختيار.");

    public static LocalText NoTemplate { get; } = new("Choose a template first.", "اختر قالبًا أولًا.");

    public static LocalText NoDays { get; } = new("Write at least one number of days.", "اكتب عدد أيام واحدًا على الأقل.");

    public static LocalText NoTemplates { get; } = new("Choose at least one template.", "اختر قالبًا واحدًا على الأقل.");

    public static LocalText BadMobile { get; } = new("This is not a Syrian mobile number.", "هذا ليس رقم موبايل سوري.");

    public static LocalText Gone { get; } = new("It was removed meanwhile. Open the page again.", "تم حذفه في هذه الأثناء. افتح الصفحة من جديد.");

    public static LocalText BadAddress { get; } = new("The address must begin with https:// and be only an address, without ? or #.", "يجب أن يبدأ العنوان بـ https:// وأن يكون عنوانًا فقط بدون ? أو #.");

    public static LocalText BadPage { get; } = new("One of the page names is empty or not valid.", "أحد أسماء الصفحات فارغ أو غير صحيح.");

    public static LocalText BadParameter { get; } = new("One of the parameter names is empty or not valid.", "أحد أسماء المعاملات فارغ أو غير صحيح.");

    public static LocalText BadSeparator { get; } = new("A separator is empty or too long, or the additional parameters are not valid.", "أحد الفواصل فارغ أو طويل، أو المعاملات الإضافية غير صحيحة.");

    public static LocalText BadPattern { get; } = new("The pattern of a good answer is not valid.", "نمط الجواب الناجح غير صحيح.");

    public static LocalText BadNumberSetting { get; } = new("One of the numbers in the advanced settings is too small or too big.", "أحد الأرقام في الإعدادات المتقدمة صغير جدًا أو كبير جدًا.");

    // Syriatel's sentences.
    public static LocalText MissingParameters { get; } = new(
        "Syriatel says that something is missing in the request. Send a photo of this answer to the programmer.",
        "تقول سيريتل إن الطلب ينقصه شيء. أرسل صورة هذا الجواب إلى المبرمج.");

    public static LocalText WrongLogin { get; } = new(
        "The user name or the password is wrong. Correct it in Message settings.", "اسم المستخدم أو كلمة المرور خطأ. صحّحها في إعدادات الرسائل.");

    public static LocalText NotActive { get; } = new("Syriatel has not switched the account on, or it is over. Call Syriatel.", "الحساب غير مفعّل لدى سيريتل أو انتهى. اتصل بسيريتل.");

    public static LocalText NoApiRight { get; } = new(
        "The account may not send from a program. Ask Syriatel to allow it (API).", "الحساب لا يحق له الإرسال من برنامج. اطلب من سيريتل تفعيل ذلك (API).");

    public static LocalText NotAllowed { get; } = new(
        "The account may not do this. Ask Syriatel about its rights.", "الحساب لا يحق له هذا الإجراء. اسأل سيريتل عن صلاحياته.");

    public static LocalText BadDate { get; } = new(
        "Syriatel did not accept the date. Send a photo of this answer to the programmer.", "لم تقبل سيريتل التاريخ. أرسل صورة هذا الجواب إلى المبرمج.");

    public static LocalText BadNumber { get; } = new(
        "Syriatel did not accept the mobile number. Correct it in the member's data.", "لم تقبل سيريتل رقم الموبايل. صحّحه في بيانات العضو.");

    public static LocalText WrongSender { get; } = new(
        "The sender name is not registered for this account. Write it in Message settings exactly as Syriatel gave it.",
        "اسم المرسل غير مسجل لهذا الحساب. اكتبه في إعدادات الرسائل كما أعطته سيريتل تمامًا.");

    public static LocalText OutsideHours { get; } = new(
        "Syriatel does not allow sending at this hour. The message waits and goes out later.", "لا تسمح سيريتل بالإرسال في هذه الساعة. ستنتظر الرسالة وتخرج لاحقًا.");

    public static LocalText NoBalance { get; } = new(
        "The balance is not enough. Ask Syriatel to top it up; the messages wait until then.", "الرصيد لا يكفي. اطلب من سيريتل تعبئته، والرسائل تنتظر حتى ذلك.");

    public static LocalText Internal { get; } = new(
        "There was a fault at Syriatel. If it comes again, give them the number in the answer.", "حدث خطأ لدى سيريتل. إذا تكرر، أعطهم الرقم الموجود في الجواب.");

    public static LocalText JobNotFound { get; } = new("Syriatel does not know this job number.", "لا تعرف سيريتل رقم العملية هذا.");

    public static LocalText AccountNotFound { get; } = new("Syriatel does not know this user name. Check it in Message settings.", "لا تعرف سيريتل اسم المستخدم هذا. تأكد منه في إعدادات الرسائل.");

    public static LocalText Unreadable { get; } = new(
        "Syriatel answered something unexpected. Send a photo of this answer to the programmer.", "وصل من سيريتل جواب غير متوقع. أرسل صورة هذا الجواب إلى المبرمج.");

    // The way there.
    public static LocalText NoConnection { get; } = new(
        "There is no connection to Syriatel. Check the internet; the messages wait and go out by themselves.",
        "لا يوجد اتصال بسيريتل. تأكد من الإنترنت، والرسائل تنتظر وتخرج وحدها.");

    public static LocalText Blocked { get; } = new(
        "Syriatel refused this internet address. It must be a Syrian one: switch the VPN off on this PC and try again.",
        "رفضت سيريتل عنوان الإنترنت هذا. يجب أن يكون سوريًا: أوقف الـ VPN على هذا الجهاز وحاول من جديد.");

    public static LocalText WrongAddress { get; } = new(
        "The page was not found at Syriatel. Check the address in the advanced settings.", "لم نجد الصفحة لدى سيريتل. تأكد من العنوان في الإعدادات المتقدمة.");

    public static LocalText Certificate { get; } = new(
        "The certificate of Syriatel's service is not trusted yet. Open Message settings, press \"Check the account\" and accept it once.",
        "شهادة خدمة سيريتل غير موثوقة بعد. افتح إعدادات الرسائل واضغط «فحص الحساب» ثم اقبلها مرة واحدة.");

    public static LocalText NoAnswer { get; } = new(
        "The message left but no answer came, so it is not known whether it was sent. It is not sent again by itself.",
        "خرجت الرسالة ولم يصل جواب، فلا نعرف إن كانت قد أُرسلت. لن يُعاد إرسالها تلقائيًا.");

    public static LocalText ServerError { get; } = new(
        "Syriatel's service had a fault, so it is not known whether the message was sent. It is not sent again by itself.",
        "حدث عطل في خدمة سيريتل، فلا نعرف إن كانت الرسالة قد أُرسلت. لن يُعاد إرسالها تلقائيًا.");

    // Our side.
    public static LocalText NotSetUp { get; } = new(
        "The user name, password or sender name is missing. Fill them in in Message settings.", "ينقص اسم المستخدم أو كلمة المرور أو اسم المرسل. أدخلها في إعدادات الرسائل.");

    public static LocalText PasswordLost { get; } = new(
        "The stored password cannot be read on this PC. Enter it again in Message settings.", "لا يمكن قراءة كلمة المرور المحفوظة على هذا الجهاز. أدخلها من جديد في إعدادات الرسائل.");

    public static LocalText TooLate { get; } = new("Its day was over before it could be sent.", "انتهى يومها قبل أن نتمكن من إرسالها.");

    public static LocalText SameNumber { get; } = new("The same text went to this number already, for another member.", "وصل النص نفسه إلى هذا الرقم من قبل، لعضو آخر.");

    public static LocalText Interrupted { get; } = new(
        "The program stopped while this message was being sent, so it is not known whether it left.", "توقف البرنامج أثناء إرسال هذه الرسالة، فلا نعرف إن كانت قد خرجت.");

    public static LocalText ByHand { get; } = new("Cancelled by hand.", "أُلغيت يدويًا.");

    public static LocalText Restored { get; } = new(
        "A backup was restored while it was waiting. It was cancelled so that nobody gets a message twice.",
        "تمت استعادة نسخة احتياطية وهي تنتظر، فأُلغيت حتى لا تصل رسالة مرتين.");

    private static readonly Dictionary<string, LocalText> ByCode = new(StringComparer.Ordinal)
    {
        ["sms_off"] = Off,
        ["sms_rule_off"] = RuleOff,
        ["sms_no_text"] = NoText,
        ["sms_value_missing"] = ValueMissing,
        ["sms_free_text_way"] = FreeTextWay,
        ["sms_template_no_code"] = TemplateNoCode,
        ["sms_template_stopped"] = TemplateStopped,
        ["sms_no_recipients"] = NoRecipients,
        ["sms_not_set_up"] = NotSetUp,
        ["sms_no_template"] = NoTemplate,
        ["sms_no_days"] = NoDays,
        ["sms_no_templates"] = NoTemplates,
        ["sms_bad_mobile"] = BadMobile,
        ["sms_template_not_found"] = Gone,
        ["sms_rule_not_found"] = Gone,
        ["sms_bad_address"] = BadAddress,
        ["sms_bad_page"] = BadPage,
        ["sms_bad_parameter"] = BadParameter,
        ["sms_bad_separator"] = BadSeparator,
        ["sms_bad_pattern"] = BadPattern,
        ["sms_bad_number"] = BadNumberSetting,
    };

    /// <summary>The codes with a text of their own (the unit tests compare them with the server's).</summary>
    public static IReadOnlyCollection<string> Codes => ByCode.Keys;

    public static LocalText? ForCode(string? code) => code is not null && ByCode.TryGetValue(code, out var text) ? text : null;

    /// <summary>A code of the server in words; an unknown one as it is.</summary>
    public static string OfCode(string code, AppLanguage language) => ForCode(code)?.For(language) ?? code;

    public static LocalText Of(SmsError error) => error switch
    {
        SmsError.MissingParameters => MissingParameters,
        SmsError.WrongLogin => WrongLogin,
        SmsError.NotActive => NotActive,
        SmsError.NoApiRight => NoApiRight,
        SmsError.NotAllowed => NotAllowed,
        SmsError.BadDate => BadDate,
        SmsError.BadNumber => BadNumber,
        SmsError.WrongSender => WrongSender,
        SmsError.OutsideHours => OutsideHours,
        SmsError.NoBalance => NoBalance,
        SmsError.Internal => Internal,
        SmsError.JobNotFound => JobNotFound,
        SmsError.AccountNotFound => AccountNotFound,
        SmsError.Unreadable => Unreadable,
        SmsError.NoConnection => NoConnection,
        SmsError.Blocked => Blocked,
        SmsError.WrongAddress => WrongAddress,
        SmsError.Certificate => Certificate,
        SmsError.NoAnswer => NoAnswer,
        SmsError.ServerError => ServerError,
        SmsError.NotSetUp => NotSetUp,
        SmsError.PasswordLost => PasswordLost,
        SmsError.NoTemplateCode => TemplateNoCode,
        SmsError.TooLate => TooLate,
        SmsError.SameNumber => SameNumber,
        SmsError.Interrupted => Interrupted,
        SmsError.ByHand => ByHand,
        SmsError.Restored => Restored,
        _ => Unreadable,
    };

    /// <summary>A message code's text, else the shared ones.</summary>
    public static string Describe(Exception error, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error is GymApiException { Code: { } code } && ForCode(code) is { } text ? text.For(language) : H2Errors.Describe(error, language);
    }
}
