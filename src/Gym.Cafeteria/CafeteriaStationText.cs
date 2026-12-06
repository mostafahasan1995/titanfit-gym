using Gym.UI;

namespace Gym.Cafeteria;

/// <summary>
/// The Cafeteria strings of H2 stage 2 (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the stock count, the shift
/// closed offline, the payment method at checkout, the actions a login may not use.
/// </summary>
public static class CafeteriaStationText
{
    // Stock count

    public static LocalText StockCount { get; } = new("Stock count", "جرد المخزون");

    public static LocalText CurrentCount { get; } = new("Current count", "الجرد الحالي");

    public static LocalText PastCounts { get; } = new("Past counts", "عمليات الجرد السابقة");

    public static LocalText StartTitle { get; } = new("Start a stock count", "بدء جرد للمخزون");

    public static LocalText StartText { get; } = new(
        "The system's quantities are kept as they are now; then enter what you count, item by item. Sales go on meanwhile and still count.",
        "تُحفظ كميات النظام كما هي الآن، ثم أدخل ما تعدّه صنفًا صنفًا. يستمر البيع خلال الجرد ويُحتسب.");

    public static LocalText StartCount { get; } = new("Start count", "بدء الجرد");

    public static LocalText NoteOptional { get; } = new("Note (optional)", "ملاحظة (اختيارية)");

    public static LocalText NeedsServer { get; } = new(
        "Counting needs the server: start it when this PC is online. Selling goes on offline.",
        "يحتاج الجرد إلى الخادم: ابدأه عندما يكون هذا الجهاز متصلًا. البيع مستمر دون اتصال.");

    public static LocalText OfflineTitle { get; } = new("The server is not reachable", "الخادم غير متاح");

    public static LocalText StartedBy { get; } = new("Started {0} by {1}", "بدأ {0} بواسطة {1}");

    public static LocalText CountedOf { get; } = new("Counted {0} of {1}", "تم عدّ {0} من {1}");

    public static LocalText FilterAll { get; } = new("All", "الكل");

    public static LocalText FilterNotCounted { get; } = new("Not counted", "غير معدود");

    public static LocalText FilterDifferences { get; } = new("Differences", "الفروقات");

    public static LocalText ColumnSystem { get; } = new("System", "النظام");

    public static LocalText ColumnCounted { get; } = new("Counted", "المعدود");

    public static LocalText ColumnDifference { get; } = new("Difference", "الفرق");

    public static LocalText ColumnValue { get; } = new("Value", "القيمة");

    public static LocalText CountThisItem { get; } = new("Count this item", "عدّ هذا الصنف");

    public static LocalText InSystem { get; } = new("In the system: {0}", "في النظام: {0}");

    public static LocalText SaveNext { get; } = new("Save and next", "حفظ والتالي");

    public static LocalText MarkNotCounted { get; } = new("Mark as not counted", "تعليمه كغير معدود");

    public static LocalText ScanOrSearch { get; } = new("Scan a barcode or search", "امسح الباركود أو ابحث");

    public static LocalText ApplyCount { get; } = new("Apply count", "تطبيق الجرد");

    public static LocalText CancelCount { get; } = new("Cancel count", "إلغاء الجرد");

    public static LocalText ApplyTitle { get; } = new("Apply the count?", "تطبيق الجرد؟");

    public static LocalText ApplyText { get; } = new(
        "The differences become stock movements of the kind \"count adjustment\" with this note. Items not counted keep their stock.",
        "تتحول الفروقات إلى حركات مخزون من نوع «تسوية جرد» مع هذه الملاحظة. تبقى الأصناف غير المعدودة كما هي.");

    public static LocalText ApplySummary { get; } = new("Counted: {0} · with a difference: {1}", "المعدود: {0} · فيها فرق: {1}");

    public static LocalText ApplyNoteHint { get; } = new("e.g. Monthly count", "مثال: الجرد الشهري");

    public static LocalText Applied { get; } = new("The count was applied.", "تم تطبيق الجرد.");

    public static LocalText CancelTitle { get; } = new("Cancel this count?", "إلغاء هذا الجرد؟");

    public static LocalText CancelText { get; } = new(
        "The counted quantities are dropped and the stock stays as it is.",
        "تُحذف الكميات المعدودة ويبقى المخزون كما هو.");

    public static LocalText Cancelled { get; } = new("The count was cancelled.", "تم إلغاء الجرد.");

    public static LocalText StatusOpen { get; } = new("Open", "مفتوح");

    public static LocalText StatusApplied { get; } = new("Applied", "مطبّق");

    public static LocalText StatusCancelled { get; } = new("Cancelled", "ملغى");

    public static LocalText TotalDifference { get; } = new("Total difference", "إجمالي الفرق");

    public static LocalText NoCounts { get; } = new("No counts yet", "لا توجد عمليات جرد بعد");

    public static LocalText NoCountsText { get; } = new(
        "Start a count to compare the shelves with the system.",
        "ابدأ جردًا لمقارنة الرفوف مع النظام.");

    public static LocalText PickLine { get; } = new("Choose an item in the list or scan it.", "اختر صنفًا من القائمة أو امسحه.");

    public static LocalText AllCounted { get; } = new("Every item is counted. Apply the count when you are done.", "تم عدّ جميع الأصناف. طبّق الجرد عند الانتهاء.");

    public static LocalText HistoryLine { get; } = new("Counted: {0} · differences: {1}", "المعدود: {0} · الفروقات: {1}");

    public static LocalText MovementCount { get; } = new("Count adjustment", "تسوية جرد");

    public static LocalText ScanNotInCount { get; } = new("This barcode is not in the count.", "هذا الباركود غير موجود في الجرد.");

    // The shift closed offline (H2: the close goes through the outbox)

    public static LocalText ClosedOfflineSynced { get; } = new("Closed offline at {0} · synced at {1}", "أُغلقت دون اتصال الساعة {0} · وصلت للخادم {1}");

    public static LocalText ClosedOfflineWaiting { get; } = new("Closed offline at {0} · waiting to sync", "أُغلقت دون اتصال الساعة {0} · بانتظار المزامنة");

    public static LocalText ReportClosedOffline { get; } = new("Closed offline", "أُغلقت دون اتصال");

    public static LocalText ReportSyncedAt { get; } = new("Synced {0}", "وصلت للخادم {0}");

    public static LocalText ReportWaitingSync { get; } = new("Waiting to sync", "بانتظار المزامنة");

    // Checkout and permissions

    public static LocalText PaidBy { get; } = new("Paid by {0}: no cash to count.", "الدفع عبر {0}: لا نقد للعدّ.");

    public static LocalText TotalBy { get; } = new("Total · {0}", "المجموع · {0}");

    public static LocalText SaleDetailMethod { get; } = new("Receipt {0} · {1} · {2}", "إيصال رقم {0} · {1} · {2}");

    public static LocalText ActionNotAllowed { get; } = new(
        "Your permissions do not allow this. The manager can change them in the Admin app.",
        "صلاحياتك لا تسمح بذلك. يمكن للمدير تغييرها من تطبيق الإدارة.");
}
