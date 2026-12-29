using Gym.Contracts;
using Gym.UI;

namespace Gym.Admin.Pages;

// The strings of the Permissions page (H2: every permission per position and each person's own changes) and of the
// "Setup" sidebar group, in English and Arabic (docs/PLAN.md, "How to add strings").

/// <summary>The Permissions page (H2): positions, staff overrides, the catalog's groups.</summary>
public static class PermissionsText
{
    public static LocalText TabPositions { get; } = new("Positions", "الوظائف");

    public static LocalText TabStaff { get; } = new("Staff", "الموظفون");

    public static LocalText PositionsHint { get; } = new(
        "Each position has its permissions; its staff get them when they sign in.",
        "لكل وظيفة صلاحياتها؛ يحصل عليها موظفوها عند تسجيل الدخول.");

    public static LocalText StaffHint { get; } = new(
        "A person's own changes on top of his position: allow or deny single permissions.",
        "تعديلات خاصة بالشخص فوق صلاحيات وظيفته: سماح أو منع صلاحيات محددة.");

    public static LocalText PositionCaption { get; } = new("{0} staff · {1}", "عدد الموظفين {0} · {1}");

    public static LocalText Everything { get; } = new("Everything, always", "كل شيء، دائمًا");

    public static LocalText AdministratorNote { get; } = new(
        "The Administrator position has every permission, always, so nobody is ever locked out. Its switches cannot be changed.",
        "وظيفة المدير لها كل الصلاحيات دائمًا، فلا يُقفل أحد خارج النظام. لا يمكن تغيير مفاتيحها.");

    public static LocalText FullAdminNote { get; } = new(
        "A full administrator (Administrator position): everything, always. Own changes do not apply.",
        "مدير كامل الصلاحيات (وظيفة المدير): كل شيء دائمًا. لا تنطبق عليه التعديلات الخاصة.");

    public static LocalText OwnChanges { get; } = new("Own changes: {0}", "تعديلات خاصة: {0}");

    public static LocalText FollowsPosition { get; } = new("Follows his position", "يتبع وظيفته");

    public static LocalText NoPosition { get; } = new("No position", "بلا وظيفة");

    public static LocalText StaffCaption { get; } = new("{0} · {1}", "{0} · {1}");

    public static LocalText ChoicePosition { get; } = new("Position", "الوظيفة");

    public static LocalText ChoiceAllow { get; } = new("Allow", "سماح");

    public static LocalText ChoiceDeny { get; } = new("Deny", "منع");

    public static LocalText Allowed { get; } = new("Allowed", "مسموح");

    public static LocalText NotAllowed { get; } = new("Not allowed", "غير مسموح");

    public static LocalText FromPosition { get; } = new("from his position", "من وظيفته");

    public static LocalText GivenToHim { get; } = new("given to him", "ممنوحة له");

    public static LocalText TakenFromHim { get; } = new("taken from him", "مسحوبة منه");

    public static LocalText ResultLine { get; } = new("{0} · {1}", "{0} · {1}");

    public static LocalText AllowedCount { get; } = new("{0} of {1} allowed", "{0} من {1} مسموحة");

    public static LocalText GroupCount { get; } = new("{0} of {1}", "{0} من {1}");

    public static LocalText EffectiveTitle { get; } = new("Effective permissions", "الصلاحيات الفعلية");

    public static LocalText PositionLine { get; } = new("Position: {0}", "الوظيفة: {0}");

    public static LocalText Unsaved { get; } = new("Changes not saved yet.", "تغييرات غير محفوظة بعد.");

    public static LocalText SavedPosition { get; } = new(
        "Saved. Everyone in this position follows it at once (the station PCs after their next sync).",
        "تم الحفظ. يتبعها كل موظفي هذه الوظيفة فورًا (وأجهزة المحطات بعد المزامنة التالية).");

    public static LocalText SavedStaff { get; } = new(
        "Saved. This person's apps follow it at once (the station PCs after their next sync).",
        "تم الحفظ. تتبعها برامج هذا الشخص فورًا (وأجهزة المحطات بعد المزامنة التالية).");

    public static LocalText LastChange { get; } = new("Last change: {0}, {1}.", "آخر تعديل: {0}، {1}.");

    public static LocalText NeverChanged { get; } = new("No change yet.", "لا تعديلات بعد.");

    public static LocalText DiscardTitle { get; } = new("Discard the changes?", "تجاهل التغييرات؟");

    public static LocalText DiscardText { get; } = new(
        "The permissions you changed here are not saved yet.",
        "الصلاحيات التي غيّرتها هنا لم تُحفظ بعد.");

    public static LocalText Discard { get; } = new("Discard", "تجاهل");

    public static LocalText NoExplanation { get; } = new("No details.", "بلا تفاصيل.");

    public static LocalText NoStaff { get; } = new("No active staff yet.", "لا يوجد موظفون فعّالون بعد.");

    public static LocalText GroupApps { get; } = new("Opening the apps", "فتح البرامج");

    public static LocalText GroupReception { get; } = new("Reception", "الاستقبال");

    public static LocalText GroupCafeteria { get; } = new("Cafeteria", "الكافتيريا");

    public static LocalText GroupAdmin { get; } = new("Admin", "الإدارة");

    public static LocalText GroupHr { get; } = new("HR", "الموارد البشرية");

    public static LocalText GroupFinance { get; } = new("Finance", "المالية");

    public static LocalText GroupAccounting { get; } = new("Accounting", "المحاسبة");

    public static LocalText GroupDocuments { get; } = new("Documents", "الوثائق");

    public static LocalText GroupMessages { get; } = new("Messages", "الرسائل");
}

/// <summary>The one-line explanation of each permission on the Permissions page.</summary>
public static class PermissionHelp
{
    public static LocalText MessagesSend { get; } = new(
        "Send messages to the members' phones, send again or cancel them, and read the log.",
        "إرسال الرسائل إلى هواتف الأعضاء وإعادة إرسالها أو إلغاؤها، وقراءة السجل.");

    public static LocalText MessagesManage { get; } = new(
        "The templates, the automatic messages and the Syriatel account with its password.",
        "القوالب والرسائل التلقائية وحساب سيريتل مع كلمة المرور.");

    public static LocalText AppReception { get; } = new(
        "Sign in to the Reception app (and let a reception PC sync).", "تسجيل الدخول إلى برنامج الاستقبال (ومزامنة جهاز الاستقبال).");

    public static LocalText AppCafeteria { get; } = new("Sign in to the Cafeteria app at the till.", "تسجيل الدخول إلى برنامج الكافتيريا على جهاز البيع.");

    public static LocalText AppAdmin { get; } = new(
        "Sign in to this Admin app; each of its pages needs its own permission.", "تسجيل الدخول إلى برنامج الإدارة؛ كل صفحة فيه تحتاج صلاحيتها.");

    public static LocalText CheckIn { get; } = new(
        "Check members in at the door (camera, scanner or search).", "تسجيل دخول المشتركين عند الباب (الكاميرا أو القارئ أو البحث).");

    public static LocalText MembersView { get; } = new(
        "Search members and open their details; also the Members page here.", "البحث عن المشتركين وفتح تفاصيلهم؛ وصفحة المشتركين هنا أيضًا.");

    public static LocalText MembersCreate { get; } = new("Register a new member with the first payment.", "تسجيل مشترك جديد مع الدفعة الأولى.");

    public static LocalText MembersRenew { get; } = new("Renew a membership and take the payment.", "تجديد الاشتراك واستلام الدفعة.");

    public static LocalText MembersEdit { get; } = new(
        "Change a member's data, phone, photo, fingerprints and extra fields.", "تعديل بيانات المشترك وهاتفه وصورته وبصماته وحقوله الإضافية.");

    public static LocalText MembersQr { get; } = new("Show, print and reissue a member's QR code.", "عرض رمز QR للمشترك وطباعته وإصدار رمز جديد.");

    public static LocalText MembersDelete { get; } = new(
        "Delete a member (hidden, history kept) and restore him.", "حذف مشترك (يُخفى وتبقى سجلاته) واستعادته.");

    public static LocalText PrivateTrainers { get; } = new(
        "The private training payment, client links, trainer or regular member.", "دفعة التدريب الخاص، وربط المتدربين، وتحويل المشترك إلى مدرب أو عادي.");

    public static LocalText StaffAttendance { get; } = new(
        "The attendance screen at reception, where every employee punches in and out.", "شاشة الحضور في الاستقبال حيث يسجّل كل موظف دخوله وخروجه.");

    public static LocalText CafeteriaSell { get; } = new(
        "Sell at the till, open a shift, see one's own receipts and shifts.", "البيع وفتح وردية ورؤية إيصالاته وورديّاته.");

    public static LocalText CafeteriaShiftClose { get; } = new("Close one's own shift with the cash count.", "إغلاق ورديته مع عدّ النقد.");

    public static LocalText CafeteriaStock { get; } = new(
        "Take in deliveries, correct the stock, see the movements.", "إدخال البضاعة وتصحيح المخزون ورؤية الحركات.");

    public static LocalText CafeteriaStockCount { get; } = new(
        "Start a stock count, enter the counted quantities and apply the differences.", "بدء جرد وإدخال الكميات المعدودة وتطبيق الفروقات.");

    public static LocalText CafeteriaItems { get; } = new("Add and edit items, categories and prices.", "إضافة الأصناف والفئات والأسعار وتعديلها.");

    public static LocalText CafeteriaAllSales { get; } = new(
        "Every cashier's sales and shifts, and closing another cashier's shift.", "مبيعات وورديات كل الكاشيرية، وإغلاق وردية كاشير آخر.");

    public static LocalText Dashboard { get; } = new("The dashboard and the alerts from the stations.", "لوحة التحكم وتنبيهات الأجهزة.");

    public static LocalText Plans { get; } = new("Add and edit plans and their prices.", "إضافة الخطط وأسعارها وتعديلها.");

    public static LocalText Reports { get; } = new(
        "Subscriptions, attendance and sales reports, with CSV and print.", "تقارير الاشتراكات والحضور والمبيعات مع التصدير والطباعة.");

    public static LocalText ReportsWeekly { get; } = new(
        "Revenue, expenses and profit of a week against the week before.", "إيرادات الأسبوع ومصاريفه وربحه مقارنة بالأسبوع السابق.");

    public static LocalText Settings { get; } = new(
        "Gym rules, the gym name, the week's first day and the input currency.", "قواعد النادي واسمه وأول يوم في الأسبوع وعملة الإدخال.");

    public static LocalText ExchangeRate { get; } = new("Enter today's exchange rate or keep the last one.", "إدخال سعر صرف اليوم أو إبقاء السعر السابق.");

    public static LocalText Backups { get; } = new(
        "Back up now, the backup settings and the fingerprint key file.", "النسخ الاحتياطي الآن وإعداداته وملف مفتاح البصمات.");

    public static LocalText Lists { get; } = new(
        "Pay types, leave types, payment methods and custom fields.", "أنواع البدلات والحسميات وأنواع الإجازات وطرق الدفع والحقول الإضافية.");

    public static LocalText Permissions { get; } = new(
        "This page: the positions' permissions and each person's own changes.", "هذه الصفحة: صلاحيات الوظائف والتعديلات الخاصة بكل شخص.");

    public static LocalText SystemUpdate { get; } = new(
        "The update button in all apps: moves the server and every PC to the new version.",
        "زر التحديث في كل البرامج: ينقل الخادم وكل الأجهزة إلى النسخة الجديدة.");

    public static LocalText Staff { get; } = new(
        "Staff, logins, passwords, ratings, HR data, cards, fingerprints and extra fields.", "الموظفون وحسابات الدخول وكلمات المرور والتقييمات وبيانات الموارد البشرية والبطاقات والبصمات والحقول الإضافية.");

    public static LocalText StaffDelete { get; } = new(
        "Delete a staff member (sign-in stops, history kept) and restore him.", "حذف موظف (يتوقف دخوله وتبقى سجلاته) واستعادته.");

    public static LocalText Positions { get; } = new("Positions, work shifts and the gym hours.", "الوظائف والورديات وساعات النادي.");

    public static LocalText Schedule { get; } = new("Change single days of the work schedule.", "تغيير أيام محددة في جدول الدوام.");

    public static LocalText Attendance { get; } = new("Staff punches, days and months, and corrections.", "بصمات الموظفين وأيامهم وأشهرهم والتصحيحات.");

    public static LocalText Overtime { get; } = new("Overtime requests and approvals.", "طلبات العمل الإضافي والموافقة عليها.");

    public static LocalText Leave { get; } = new("Leave, balances, absences and their review.", "الإجازات والأرصدة والغياب ومراجعته.");

    public static LocalText FinancePay { get; } = new(
        "Salaries: the positions' pay, own allowances and the recurring pay rules.", "الرواتب: أجور الوظائف والبدلات الخاصة وقواعد الأجور المتكررة.");

    public static LocalText FinancePenalties { get; } = new("The penalties ladder.", "سلّم العقوبات.");

    public static LocalText FinanceAdjustments { get; } = new("One-off bonuses and deductions.", "المكافآت والحسميات لمرة واحدة.");

    public static LocalText FinancePayroll { get; } = new("The monthly payroll, paying it, and the payslips.", "كشف الرواتب الشهري ودفعه وقسائم الراتب.");

    public static LocalText FinanceExpenses { get; } = new("Expenses and their categories.", "المصاريف وفئاتها.");

    public static LocalText FinanceProfit { get; } = new("The profit report.", "تقرير الأرباح.");

    public static LocalText Documents { get; } = new(
        "Document templates: view, edit, print; everyone's acceptances.", "نماذج الوثائق: عرض وتعديل وطباعة؛ وموافقات الجميع.");

    public static LocalText DocumentsContracts { get; } = new(
        "Staff contracts: create, sign, renew, end and print.", "عقود الموظفين: إنشاء وتوقيع وتجديد وإنهاء وطباعة.");

    public static LocalText AccountingBoxes { get; } = new("Every cash box: balances, statements, opening balances, handovers.", "كل الصناديق: الأرصدة والكشوف والأرصدة الافتتاحية والتسليم والاستلام.");

    public static LocalText AccountingTransfers { get; } = new("Moving money from one box to another.", "نقل المال من صندوق إلى آخر.");

    public static LocalText AccountingVouchers { get; } = new("Receipt and payment vouchers.", "سندات القبض والدفع وطباعتها.");

    public static LocalText AccountingCancel { get; } = new("Cancelling a voucher, transfer, bill or stock document, with a reason.", "إلغاء سند أو تحويل أو فاتورة أو مستند مخزون مع ذكر السبب.");

    public static LocalText AccountingSuppliers { get; } = new("Suppliers, their accounts and what we owe.", "الموردون وكشوف حساباتهم وما علينا لهم.");

    public static LocalText AccountingPurchases { get; } = new("Purchase bills, returns and the purchases report.", "فواتير الشراء والمرتجعات وتقرير المشتريات.");

    public static LocalText AccountingDebts { get; } = new("What staff and other people owe us, and their statements.", "ديون الموظفين والأشخاص وكشوف حساباتهم.");

    public static LocalText AccountingWarehouses { get; } = new("Stock per warehouse, stock transfers, goods taken out (issue, waste).", "المخزون في كل مستودع والنقل بين المستودعات والإخراج والتالف.");

    public static LocalText AccountingCosts { get; } = new("Item cost estimates and margins.", "تكلفة الأصناف التقديرية وهامش الربح التقديري.");

    public static LocalText AccountingRefunds { get; } = new("Refunds of sales and subscriptions.", "إرجاع مبيعات واشتراكات.");

    public static LocalText AccountingSections { get; } = new("What each section brings in and what it costs.", "دخل كل قسم ومصروفه.");

    public static LocalText AccountingMonthClose { get; } = new("Closing a month and opening it again.", "إغلاق الشهر وإعادة فتحه.");

    public static LocalText AccountingSetup { get; } = new("The lists of sections, cash boxes and warehouses, and the staff sections.", "إعداد الأقسام والصناديق والمستودعات وقسم كل موظف.");

    public static LocalText ReceptionShift { get; } = new("Open the reception cash box, count it and hand it over.", "فتح صندوق الاستقبال وجرده وتسليمه لموظف آخر.");

    public static LocalText CafeteriaRefund { get; } = new(
        "Give a customer's money back at the till, from the box of the own open shift. It does not show the other boxes.",
        "إرجاع المال للزبون من الكاشير، من صندوق ورديته المفتوحة. لا يُظهر الصناديق الأخرى.");

    public static LocalText CafeteriaOnAccount { get; } = new("Sell on account: a staff member or another person pays later.", "البيع على الحساب: موظف أو شخص آخر يدفع لاحقًا.");

    /// <summary>The explanation of each catalog name.</summary>
    public static IReadOnlyDictionary<string, LocalText> ByName { get; } = new Dictionary<string, LocalText>(StringComparer.Ordinal)
    {
        [PermissionNames.AppReception] = AppReception,
        [PermissionNames.AppCafeteria] = AppCafeteria,
        [PermissionNames.AppAdmin] = AppAdmin,
        [PermissionNames.CheckIn] = CheckIn,
        [PermissionNames.MembersView] = MembersView,
        [PermissionNames.MembersCreate] = MembersCreate,
        [PermissionNames.MembersRenew] = MembersRenew,
        [PermissionNames.MembersEdit] = MembersEdit,
        [PermissionNames.MembersQr] = MembersQr,
        [PermissionNames.MembersDelete] = MembersDelete,
        [PermissionNames.PrivateTrainers] = PrivateTrainers,
        [PermissionNames.StaffAttendance] = StaffAttendance,
        [PermissionNames.CafeteriaSell] = CafeteriaSell,
        [PermissionNames.CafeteriaShiftClose] = CafeteriaShiftClose,
        [PermissionNames.CafeteriaStock] = CafeteriaStock,
        [PermissionNames.CafeteriaStockCount] = CafeteriaStockCount,
        [PermissionNames.CafeteriaItems] = CafeteriaItems,
        [PermissionNames.CafeteriaAllSales] = CafeteriaAllSales,
        [PermissionNames.Dashboard] = Dashboard,
        [PermissionNames.Plans] = Plans,
        [PermissionNames.Reports] = Reports,
        [PermissionNames.ReportsWeekly] = ReportsWeekly,
        [PermissionNames.Settings] = Settings,
        [PermissionNames.ExchangeRate] = ExchangeRate,
        [PermissionNames.Backups] = Backups,
        [PermissionNames.Lists] = Lists,
        [PermissionNames.Permissions] = Permissions,
        [PermissionNames.SystemUpdate] = SystemUpdate,
        [PermissionNames.Staff] = Staff,
        [PermissionNames.StaffDelete] = StaffDelete,
        [PermissionNames.Positions] = Positions,
        [PermissionNames.Schedule] = Schedule,
        [PermissionNames.Attendance] = Attendance,
        [PermissionNames.Overtime] = Overtime,
        [PermissionNames.Leave] = Leave,
        [PermissionNames.FinancePay] = FinancePay,
        [PermissionNames.FinancePenalties] = FinancePenalties,
        [PermissionNames.FinanceAdjustments] = FinanceAdjustments,
        [PermissionNames.FinancePayroll] = FinancePayroll,
        [PermissionNames.FinanceExpenses] = FinanceExpenses,
        [PermissionNames.FinanceProfit] = FinanceProfit,
        [PermissionNames.AccountingBoxes] = AccountingBoxes,
        [PermissionNames.AccountingTransfers] = AccountingTransfers,
        [PermissionNames.AccountingVouchers] = AccountingVouchers,
        [PermissionNames.AccountingCancel] = AccountingCancel,
        [PermissionNames.AccountingSuppliers] = AccountingSuppliers,
        [PermissionNames.AccountingPurchases] = AccountingPurchases,
        [PermissionNames.AccountingDebts] = AccountingDebts,
        [PermissionNames.AccountingWarehouses] = AccountingWarehouses,
        [PermissionNames.AccountingCosts] = AccountingCosts,
        [PermissionNames.AccountingRefunds] = AccountingRefunds,
        [PermissionNames.AccountingSections] = AccountingSections,
        [PermissionNames.AccountingMonthClose] = AccountingMonthClose,
        [PermissionNames.AccountingSetup] = AccountingSetup,
        [PermissionNames.ReceptionShift] = ReceptionShift,
        [PermissionNames.CafeteriaOnAccount] = CafeteriaOnAccount,
        [PermissionNames.CafeteriaRefund] = CafeteriaRefund,
        [PermissionNames.Documents] = Documents,
        [PermissionNames.DocumentsContracts] = DocumentsContracts,
        [PermissionNames.MessagesSend] = MessagesSend,
        [PermissionNames.MessagesManage] = MessagesManage,
    };
}
