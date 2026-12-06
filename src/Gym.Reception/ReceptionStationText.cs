using Gym.UI;

namespace Gym.Reception;

/// <summary>
/// The Reception strings of H2 / H3 stage 2 (docs/PLAN.md "Dynamic staff, lists and network (H2)" and "Documents and
/// contracts (H3)"): the deleted member (check-in card, Members page), the custom fields, the membership terms.
/// </summary>
public static class ReceptionStationText
{
    // Deleted members (soft delete)

    public static LocalText HeadlineDeleted { get; } = new("Member deleted", "عضو محذوف");

    public static LocalText StatusDeleted { get; } = new("Deleted", "محذوف");

    public static LocalText NoteDeleted { get; } = new(
        "This member was deleted. Restore him to let him in.",
        "هذا العضو محذوف. استعِده للسماح له بالدخول.");

    public static LocalText NoteDeletedAskManager { get; } = new(
        "This member was deleted. Ask a manager to restore him.",
        "هذا العضو محذوف. اطلب من المدير استعادته.");

    public static LocalText DeletedLine { get; } = new("Deleted on {0} by {1}", "حُذف بتاريخ {0} بواسطة {1}");

    public static LocalText DeletedLineNote { get; } = new("Deleted on {0} by {1} · {2}", "حُذف بتاريخ {0} بواسطة {1} · {2}");

    public static LocalText DeletedOn { get; } = new("Deleted on {0}", "حُذف بتاريخ {0}");

    public static LocalText Restore { get; } = new("Restore member", "استعادة العضو");

    public static LocalText Restored { get; } = new("{0} was restored.", "تمت استعادة {0}.");

    public static LocalText FilterDeleted { get; } = new("Deleted", "المحذوفون");

    public static LocalText DeleteMember { get; } = new("Delete", "حذف");

    public static LocalText DeleteTitle { get; } = new("Delete this member?", "حذف هذا العضو؟");

    public static LocalText DeleteText { get; } = new(
        "The member is hidden from the searches and refused at check-in. His payments and check-ins stay in every report, and he can be restored at any time.",
        "سيُخفى العضو من نتائج البحث ويُرفض دخوله. تبقى دفعاته وزياراته في كل التقارير، ويمكن استعادته في أي وقت.");

    public static LocalText DeleteNote { get; } = new("Note (optional)", "ملاحظة (اختيارية)");

    public static LocalText DeleteNoteHint { get; } = new("Why, e.g. a duplicate registration.", "السبب، مثل تسجيل مكرر.");

    public static LocalText DeleteConfirm { get; } = new("Delete member", "حذف العضو");

    public static LocalText DeletedToast { get; } = new("{0} was deleted.", "تم حذف {0}.");

    public static LocalText DeletedActionsOff { get; } = new(
        "A deleted member cannot be renewed or changed. Restore him first.",
        "لا يمكن تجديد اشتراك عضو محذوف أو تعديل بياناته. استعِده أولًا.");

    public static LocalText NoDeleted { get; } = new("No deleted members", "لا يوجد أعضاء محذوفون");

    // Custom fields (the manager's own member fields, Admin > Lists)

    public static LocalText MoreDetails { get; } = new("More details", "تفاصيل إضافية");

    public static LocalText MoreDetailsHint { get; } = new(
        "Optional. The manager chooses these fields in the Admin app.",
        "اختيارية. يحدد المدير هذه الحقول من تطبيق الإدارة.");

    public static LocalText EditDetails { get; } = new("Edit details", "تعديل التفاصيل");

    public static LocalText DetailsSaved { get; } = new("Details saved.", "تم حفظ التفاصيل.");

    public static LocalText FieldNumberInvalid { get; } = new("Type a number.", "اكتب رقمًا.");

    public static LocalText FieldDateInvalid { get; } = new("Type a day as day/month/year.", "اكتب التاريخ بالشكل يوم/شهر/سنة.");

    public static LocalText FieldChoiceInvalid { get; } = new("Choose one of the options.", "اختر أحد الخيارات.");

    public static LocalText FieldTooLong { get; } = new("At most 500 characters.", "500 حرف على الأكثر.");

    // Membership terms (H3)

    public static LocalText TermsTitle { get; } = new("Membership terms", "شروط العضوية");

    public static LocalText TermsStepText { get; } = new(
        "Read the terms with the member. Ticking and signing are optional: the member is already saved.",
        "اقرأ الشروط مع العضو. وضع الإشارة والتوقيع اختياريان: العضو محفوظ مسبقًا.");

    public static LocalText TermsRenewText { get; } = new(
        "The renewal is saved. The terms changed since the member last accepted them: read them with him if he wishes.",
        "تم حفظ التجديد. تغيّرت الشروط منذ آخر موافقة للعضو: اقرأها معه إن رغب.");

    public static LocalText TermsOtherText { get; } = new(
        "The member's terms: print them to sign on paper, or record his acceptance here.",
        "شروط العضو: اطبعها ليوقّع عليها ورقيًا، أو سجّل موافقته هنا.");

    public static LocalText TermsVersion { get; } = new("Version {0}", "الإصدار {0}");

    public static LocalText TermsAcceptedCheck { get; } = new(
        "The member read and accepted the membership terms and the privacy policy",
        "قرأ العضو شروط العضوية وسياسة الخصوصية ووافق عليها");

    public static LocalText SignatureLabel { get; } = new("Member's signature (optional)", "توقيع العضو (اختياري)");

    public static LocalText SignatureHint { get; } = new(
        "Sign above the line with the mouse, a pen or a finger.",
        "وقّع فوق الخط بالفأرة أو القلم أو الإصبع.");

    public static LocalText RecordAcceptance { get; } = new("Record acceptance", "تسجيل الموافقة");

    public static LocalText Skip { get; } = new("Skip", "تخطٍّ");

    public static LocalText TickFirst { get; } = new("Tick the box first, or press Skip.", "ضع إشارة في المربع أولًا أو اضغط تخطٍّ.");

    public static LocalText AcceptanceRecorded { get; } = new("The acceptance was recorded.", "تم تسجيل الموافقة.");

    public static LocalText PrintTerms { get; } = new("Print to sign", "طباعة للتوقيع");

    public static LocalText TermsPrinted { get; } = new("The terms were sent to the printer.", "أُرسلت الشروط إلى الطابعة.");

    public static LocalText PrintFailed { get; } = new("Printing failed: {0}", "تعذّرت الطباعة: {0}");

    public static LocalText TermsNotAccepted { get; } = new("Terms not accepted yet", "لم يوافق على الشروط بعد");

    public static LocalText TermsAccepted { get; } = new("Terms accepted · version {0} on {1}", "وافق على الشروط · الإصدار {0} بتاريخ {1}");

    public static LocalText TermsOlder { get; } = new(
        "Accepted version {0} on {1} · the terms are now version {2}",
        "وافق على الإصدار {0} بتاريخ {1} · الشروط الآن بالإصدار {2}");

    public static LocalText TermsButton { get; } = new("Terms", "الشروط");

    public static LocalText TermsUnavailable { get; } = new(
        "The membership terms are not on this PC yet (they come with the next sync).",
        "شروط العضوية غير موجودة على هذا الجهاز بعد (تصل مع المزامنة التالية).");
}
