using Gym.Contracts;

namespace Gym.UI;

/// <summary>
/// The strings of the local-first stations (Reception, Cafeteria): the header status, the offline banner, the
/// needs-attention list, the offline login and the first sync of a new PC (docs/PLAN.md, "Local-first storage and sync").
/// </summary>
public static class SyncText
{
    // Header status

    public static LocalText Online { get; } = new("Online", "متصل");

    public static LocalText OnlinePending { get; } = new("Sending · {0} waiting", "جارٍ الإرسال · {0} بالانتظار");

    public static LocalText Offline { get; } = new("Offline", "غير متصل");

    public static LocalText OfflinePending { get; } = new("Offline · {0} waiting", "غير متصل · {0} بالانتظار");

    public static LocalText Syncing { get; } = new("Syncing…", "جارٍ المزامنة…");

    /// <summary>The chip for a moment after the changes waiting reached the server.</summary>
    public static LocalText Synced { get; } = new("Synced · online", "تمت المزامنة · متصل");

    public static LocalText NeedsAttentionChip { get; } = new("{0} need attention", "{0} بحاجة لمتابعة");

    public static LocalText SyncStatus { get; } = new("Sync with the server", "المزامنة مع الخادم");

    // Banners

    public static LocalText OfflineBanner { get; } = new(
        "Working offline: the server cannot be reached. Everything is saved on this PC and sent by itself when the connection is back.",
        "العمل بدون اتصال: لا يمكن الوصول إلى الخادم. كل شيء يُحفظ على هذا الجهاز ويُرسل تلقائيًا عند عودة الاتصال.");

    public static LocalText OfflineBannerPending { get; } = new(
        "Working offline: {0} changes are saved on this PC and will be sent by themselves when the connection is back.",
        "العمل بدون اتصال: {0} تغييرات محفوظة على هذا الجهاز وستُرسل تلقائيًا عند عودة الاتصال.");

    public static LocalText AttentionBanner { get; } = new(
        "The server refused {0} changes made on this PC. Check them.",
        "رفض الخادم {0} تغييرات تمت على هذا الجهاز. راجعها.");

    public static LocalText ShowList { get; } = new("Show the list", "عرض القائمة");

    // The needs-attention list

    public static LocalText AttentionTitle { get; } = new("Needs attention", "بحاجة لمتابعة");

    public static LocalText AttentionText { get; } = new(
        "The server refused these changes made on this PC (they are not saved on the server). Do them again if needed, then mark them as handled. The admin has an alert too.",
        "رفض الخادم هذه التغييرات التي تمت على هذا الجهاز (لم تُحفظ على الخادم). أعد تنفيذها إن لزم، ثم علّمها كمعالجة. لدى المدير تنبيه بها أيضًا.");

    public static LocalText AttentionEmpty { get; } = new("Nothing needs attention.", "لا شيء بحاجة لمتابعة.");

    public static LocalText MarkHandled { get; } = new("Handled", "تمت المعالجة");

    public static LocalText SyncNow { get; } = new("Sync now", "زامِن الآن");

    public static LocalText LastSync { get; } = new("Last sync: {0}", "آخر مزامنة: {0}");

    public static LocalText NeverSynced { get; } = new("Not synced yet", "لم تتم المزامنة بعد");

    public static LocalText MadeBy { get; } = new("{0} · {1}", "{0} · {1}");

    // What an operation was

    public static LocalText KindCheckIn { get; } = new("Check-in", "تسجيل دخول");

    public static LocalText KindMemberCreate { get; } = new("New member", "مشترك جديد");

    public static LocalText KindMemberUpdate { get; } = new("Member data", "بيانات مشترك");

    public static LocalText KindMemberRenew { get; } = new("Renewal", "تجديد");

    public static LocalText KindMemberQr { get; } = new("New QR code", "رمز QR جديد");

    public static LocalText KindMemberPhoto { get; } = new("Member photo", "صورة مشترك");

    public static LocalText KindTrainerLink { get; } = new("Link to a private trainer", "ربط بمدرب خاص");

    public static LocalText KindTrainerUnlink { get; } = new("Unlink from a private trainer", "فك الربط بمدرب خاص");

    public static LocalText KindTrainerService { get; } = new("Private training service", "خدمة التدريب الخاص");

    public static LocalText KindSale { get; } = new("Sale", "عملية بيع");

    public static LocalText KindStockIn { get; } = new("Stock in", "إدخال مخزون");

    public static LocalText KindStockAdjust { get; } = new("Stock correction", "تصحيح مخزون");

    public static LocalText KindShiftOpen { get; } = new("Shift opened", "فتح وردية");

    public static LocalText KindOther { get; } = new("Change", "تغيير");

    // Login and the first sync

    public static LocalText OfflineLoginUnavailable { get; } = new(
        "The server cannot be reached. Only staff who signed in on this PC before can sign in while offline.",
        "لا يمكن الوصول إلى الخادم. فقط الموظفون الذين سجّلوا الدخول على هذا الجهاز من قبل يمكنهم الدخول دون اتصال.");

    public static LocalText SignedInOffline { get; } = new(
        "Signed in offline: the work is saved on this PC and sent when the server is back.",
        "تم الدخول دون اتصال: يُحفظ العمل على هذا الجهاز ويُرسل عند عودة الخادم.");

    public static LocalText PreparingPc { get; } = new(
        "Preparing this PC: copying the data from the server (the first time only)…",
        "تجهيز هذا الجهاز: نسخ البيانات من الخادم (للمرة الأولى فقط)…");

    public static LocalText FirstSyncFailed { get; } = new(
        "This PC has no copy of the data yet and the server cannot be reached. Connect to the server once.",
        "لا توجد نسخة من البيانات على هذا الجهاز بعد ولا يمكن الوصول إلى الخادم. اتصل بالخادم مرة واحدة.");

    // Pending numbers

    public static LocalText MemberNoPending { get; } = new("No. pending", "الرقم قيد المزامنة");

    public static LocalText OfflineReceipt { get; } = new("{0} (offline)", "{0} (دون اتصال)");

    // Shift close

    public static LocalText ShiftCloseOffline { get; } = new(
        "A shift can be closed only while the server can be reached, so the cash count includes every sale.",
        "لا يمكن إغلاق الوردية إلا عند الاتصال بالخادم، حتى يشمل عدّ النقد كل المبيعات.");

    public static LocalText ShiftClosePendingShort { get; } = new(
        "Some sales of this PC are not sent yet. The shift can be closed when they are sent.",
        "بعض مبيعات هذا الجهاز لم تُرسل بعد. يمكن إغلاق الوردية بعد إرسالها.");

    public static LocalText ShiftClosePending { get; } = new(
        "{0} sales of this PC are not sent yet. The shift can be closed when they are sent.",
        "{0} عمليات بيع من هذا الجهاز لم تُرسل بعد. يمكن إغلاق الوردية بعد إرسالها.");

    /// <summary><c>not_allowed</c> (H1): the manager unticked this for the Reception role (Admin > Permissions).</summary>
    public static LocalText RefusedNotAllowed { get; } = new(
        "Not allowed: the manager has not allowed this for this login (Admin app, Permissions).",
        "غير مسموح: لم يسمح المدير بهذا لهذا الحساب (تطبيق الإدارة، الصلاحيات).");

    /// <summary><c>invalid_template</c> (H1): the fingerprint template was refused.</summary>
    public static LocalText RefusedInvalidTemplate { get; } = new(
        "The fingerprint was not read well. Enroll the finger again.",
        "لم تُقرأ البصمة جيدًا. سجّل الإصبع مرة أخرى.");

    /// <summary>
    /// Why the server refused a change, in the staff language: the known codes have their own message (a missing record:
    /// "Not found"); otherwise the server's English message, kept left to right inside Arabic text.
    /// </summary>
    public static string Refusal(string? code, string? message, AppLanguage language)
    {
        LocalText? h1 = code switch
        {
            "not_allowed" => RefusedNotAllowed,
            "invalid_template" => RefusedInvalidTemplate,
            _ => null,
        };
        if (h1 is { } known)
        {
            return known.For(language);
        }

        var status = code is not null && code.EndsWith("_not_found", StringComparison.Ordinal)
            ? System.Net.HttpStatusCode.NotFound
            : System.Net.HttpStatusCode.BadRequest;
        var text = ErrorText.Describe(new Gym.Client.GymApiException(status, code, message ?? code ?? ""), language);
        return language == AppLanguage.Arabic && !BidiText.HasRtl(text) ? BidiText.Ltr(text) : text;
    }

    /// <summary>The label of an operation kind (<see cref="SyncOpKinds"/>).</summary>
    public static LocalText KindLabel(string? kind) => kind switch
    {
        SyncOpKinds.CheckIn => KindCheckIn,
        SyncOpKinds.MemberCreate => KindMemberCreate,
        SyncOpKinds.MemberUpdate => KindMemberUpdate,
        SyncOpKinds.MemberRenew => KindMemberRenew,
        SyncOpKinds.MemberQr => KindMemberQr,
        SyncOpKinds.MemberPhoto => KindMemberPhoto,
        SyncOpKinds.TrainerLink => KindTrainerLink,
        SyncOpKinds.TrainerUnlink => KindTrainerUnlink,
        SyncOpKinds.TrainerService => KindTrainerService,
        SyncOpKinds.SaleCreate => KindSale,
        SyncOpKinds.StockIn => KindStockIn,
        SyncOpKinds.StockAdjust => KindStockAdjust,
        SyncOpKinds.ShiftOpen => KindShiftOpen,
        _ => KindOther,
    };

    /// <summary>
    /// The member number to show: "#00412", or "No. pending" for a member made offline on this PC (a provisional negative
    /// number, "#-00003": the server gives the real one on sync).
    /// </summary>
    public static string MemberNumberText(string? text, AppLanguage language) =>
        text is null || text.StartsWith("#-", StringComparison.Ordinal) ? MemberNoPending.For(language) : text;

    /// <summary>
    /// The receipt number to show: the official one ("1042"), or while a sale made offline waits for it, the station's own
    /// number printed on the receipt ("7KQ2-00042 (offline)").
    /// </summary>
    public static string ReceiptNumber(long number, string? localNumber, AppLanguage language) =>
        number > 0 || localNumber is null
            ? number.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : OfflineReceipt.Format(language, localNumber);
}
