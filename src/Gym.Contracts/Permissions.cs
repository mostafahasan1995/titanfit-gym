namespace Gym.Contracts;

/// <summary>
/// Every permission of the three apps (H2, docs/PLAN.md "Dynamic staff, lists and network (H2)"): opening each app and
/// its pages and operations. Each position has a set of them; a staff member may have his own overrides (grant or deny);
/// any name can be given to any position, finance included. A full administrator (role <see cref="StaffRole.Admin"/>, every
/// login of the built-in Administrator position) has all of them. The server checks them on every endpoint and on the
/// stations' operations, the stations on their copy (also offline).
/// </summary>
public static class PermissionNames
{
    // Opening the apps

    /// <summary>Sign in to the Reception app (and sync a Reception PC).</summary>
    public const string AppReception = "app.reception";

    /// <summary>Sign in to the Cafeteria app (and sync a Cafeteria PC).</summary>
    public const string AppCafeteria = "app.cafeteria";

    /// <summary>Sign in to the Admin app.</summary>
    public const string AppAdmin = "app.admin";

    // Reception (the eight H1 names keep their values)

    /// <summary>Check members in (Reception > Check-in).</summary>
    public const string CheckIn = "check-in";

    /// <summary>The Members page: search and member details (also the Admin app's members and their change log).</summary>
    public const string MembersView = "members.view";

    /// <summary>New member (with the first payment).</summary>
    public const string MembersCreate = "members.create";

    /// <summary>Renew a membership (take the payment).</summary>
    public const string MembersRenew = "members.renew";

    /// <summary>Change a member's data, phone, photo, fingerprints and custom fields.</summary>
    public const string MembersEdit = "members.edit";

    /// <summary>Show, print and reissue a member's QR code.</summary>
    public const string MembersQr = "members.qr";

    /// <summary>Delete a member (soft: hidden, history kept) and restore him (H2).</summary>
    public const string MembersDelete = "members.delete";

    /// <summary>Private trainers: the service payment, client links, trainer or regular.</summary>
    public const string PrivateTrainers = "private-trainers";

    /// <summary>The staff attendance kiosk at reception (every employee punches there, the receptionist too).</summary>
    public const string StaffAttendance = "staff-attendance";

    /// <summary>Open the reception box, count it and hand it over (A1).</summary>
    public const string ReceptionShift = "reception.shift";

    // Cafeteria

    /// <summary>Sell, open a shift, see one's own receipts and shifts.</summary>
    public const string CafeteriaSell = "cafeteria.sell";

    /// <summary>Close one's own shift (with the cash count).</summary>
    public const string CafeteriaShiftClose = "cafeteria.shift-close";

    /// <summary>Stock in, stock corrections, the movements.</summary>
    public const string CafeteriaStock = "cafeteria.stock";

    /// <summary>Stock counts: start, enter the counted quantities, apply (H2).</summary>
    public const string CafeteriaStockCount = "cafeteria.stock-count";

    /// <summary>Cafeteria items and categories (new, edit, prices).</summary>
    public const string CafeteriaItems = "cafeteria.items";

    /// <summary>Every cashier's sales and shifts (and closing another cashier's shift).</summary>
    public const string CafeteriaAllSales = "cafeteria.all-sales";

    /// <summary>Sell on account: a staff member or another person pays later (A1).</summary>
    public const string CafeteriaOnAccount = "cafeteria.on-account";

    /// <summary>Refund a sale at the till, from the box of the own open shift (A2). Off for every position until the manager gives it.</summary>
    public const string CafeteriaRefund = "cafeteria.refund";

    // Admin app

    /// <summary>The dashboard and the stations' alerts.</summary>
    public const string Dashboard = "dashboard";

    /// <summary>Plans and prices.</summary>
    public const string Plans = "plans";

    /// <summary>The subscriptions, attendance and sales reports.</summary>
    public const string Reports = "reports";

    /// <summary>The weekly report (revenue, expenses and profit against the week before; H2).</summary>
    public const string ReportsWeekly = "reports.weekly";

    /// <summary>The gym rules and the input currency (switching it converts every price).</summary>
    public const string Settings = "settings";

    /// <summary>Today's exchange rate and "Keep same rate".</summary>
    public const string ExchangeRate = "exchange-rate";

    /// <summary>Database backups.</summary>
    public const string Backups = "backups";

    /// <summary>The dynamic lists: pay item types, leave types, payment methods, custom fields (H2).</summary>
    public const string Lists = "lists";

    /// <summary>The positions' permission sets and the staff overrides.</summary>
    public const string Permissions = "permissions";

    /// <summary>
    /// The "Update to x.y.z" button of all three apps: one press moves the whole gym to the new release. Every position has
    /// it until the manager takes it away.
    /// </summary>
    public const string SystemUpdate = "system.update";

    // HR

    /// <summary>Staff, logins and passwords, ratings, HR data, photos (v0.8), attendance cards, staff fingers, staff custom fields.</summary>
    public const string Staff = "staff";

    /// <summary>Delete a staff member (soft: inactive, login revoked, history kept) and restore him (H2).</summary>
    public const string StaffDelete = "staff.delete";

    /// <summary>Positions (not their pay), work shifts, the gym hours.</summary>
    public const string Positions = "positions";

    /// <summary>Changing single days of the work schedule.</summary>
    public const string Schedule = "schedule";

    /// <summary>Staff attendance: punches, days, months, corrections.</summary>
    public const string Attendance = "attendance";

    /// <summary>Overtime requests and approvals.</summary>
    public const string Overtime = "overtime";

    /// <summary>Leave, balances, absences and their justification.</summary>
    public const string Leave = "leave";

    // Finance

    /// <summary>Salaries: the positions' pay terms, the staff pay extras, the recurring pay rules (H2).</summary>
    public const string FinancePay = "finance.pay";

    /// <summary>The penalties ladder.</summary>
    public const string FinancePenalties = "finance.penalties";

    /// <summary>One-off bonuses and deductions.</summary>
    public const string FinanceAdjustments = "finance.adjustments";

    /// <summary>The monthly payroll, paying it, the payslips.</summary>
    public const string FinancePayroll = "finance.payroll";

    /// <summary>Expenses and their categories.</summary>
    public const string FinanceExpenses = "finance.expenses";

    /// <summary>The profit report.</summary>
    public const string FinanceProfit = "finance.profit";

    // Accounting (A1)

    /// <summary>Every cash box: balances, statements, opening balances, handovers.</summary>
    public const string AccountingBoxes = "accounting.boxes";

    /// <summary>Moving money from one box to another.</summary>
    public const string AccountingTransfers = "accounting.transfers";

    /// <summary>Receipt and payment vouchers.</summary>
    public const string AccountingVouchers = "accounting.vouchers";

    /// <summary>Cancelling a voucher, transfer, bill or stock document, with a reason.</summary>
    public const string AccountingCancel = "accounting.cancel";

    /// <summary>Suppliers, their accounts and what we owe.</summary>
    public const string AccountingSuppliers = "accounting.suppliers";

    /// <summary>Purchase bills, returns and the purchases report.</summary>
    public const string AccountingPurchases = "accounting.purchases";

    /// <summary>What staff and other people owe us, and their statements.</summary>
    public const string AccountingDebts = "accounting.debts";

    /// <summary>Stock per warehouse, stock transfers, goods taken out (issue, waste).</summary>
    public const string AccountingWarehouses = "accounting.warehouses";

    /// <summary>Item cost estimates and margins.</summary>
    public const string AccountingCosts = "accounting.costs";

    /// <summary>Refunds of sales and subscriptions.</summary>
    public const string AccountingRefunds = "accounting.refunds";

    /// <summary>What each section brings in and what it costs.</summary>
    public const string AccountingSections = "accounting.sections";

    /// <summary>Closing a month and opening it again.</summary>
    public const string AccountingMonthClose = "accounting.month-close";

    /// <summary>The lists of sections, cash boxes and warehouses, and the staff sections.</summary>
    public const string AccountingSetup = "accounting.setup";

    // Documents (H3)

    /// <summary>The document templates (privacy policy, company policy, member terms, contract template): view, edit, print; the document settings; everyone's acceptances.</summary>
    public const string Documents = "documents";

    /// <summary>The staff contracts: create, edit a draft, sign, renew, end, print.</summary>
    public const string DocumentsContracts = "documents.contracts";

    // Messages

    /// <summary>Send messages to the members' phones, and their log.</summary>
    public const string MessagesSend = "messages.send";

    /// <summary>The messages' templates, automatic messages and settings (with Syriatel's user name and password).</summary>
    public const string MessagesManage = "messages.manage";

    /// <summary>The H1 Reception role's names, in the order the H1 Permissions page lists them (the compatibility endpoint).</summary>
    public static IReadOnlyList<string> Reception { get; } =
        [CheckIn, MembersView, MembersCreate, MembersRenew, MembersEdit, MembersQr, PrivateTrainers, StaffAttendance];

    /// <summary>What the Receptionist position gets (the migration and a new database): the Reception app and the H1 names.</summary>
    public static IReadOnlyList<string> ReceptionistDefaults { get; } = [AppReception, .. Reception, ReceptionShift, SystemUpdate];

    /// <summary>What the Cashier position gets (what the Cashier role could do before H2).</summary>
    public static IReadOnlyList<string> CashierDefaults { get; } =
        [AppCafeteria, CafeteriaSell, CafeteriaShiftClose, CafeteriaStock, CafeteriaItems, CafeteriaOnAccount, SystemUpdate];

    /// <summary>H1 compatibility (the H1 Permissions page until the stage 2 screen): the reception names the compatibility endpoint sets.</summary>
    public static bool IsGrantable(StaffRole role, string name) => role == StaffRole.Reception && Reception.Contains(name);

    /// <summary>H1 compatibility (the H1 Permissions page): whether the H1-shaped list allows a name for a role.</summary>
    public static bool Allows(StaffRole? role, IEnumerable<PermissionDto> permissions, string name)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        return role switch
        {
            StaffRole.Admin => true,
            StaffRole.Reception => Reception.Contains(name)
                && permissions.FirstOrDefault(p => p.Role == StaffRole.Reception && p.Name == name)?.Allowed != false,
            _ => false,
        };
    }

    /// <summary>Every name, in catalog order.</summary>
    public static IReadOnlyList<string> All => PermissionCatalog.Names;

    public static bool IsKnown(string? name) => name is not null && PermissionCatalog.ByName.ContainsKey(name);

    /// <summary>The name that opens an app ("reception", "cafeteria", "admin").</summary>
    public static string ForApp(PermissionApp app) => app switch
    {
        PermissionApp.Reception => AppReception,
        PermissionApp.Cafeteria => AppCafeteria,
        _ => AppAdmin,
    };
}

/// <summary>The app a permission belongs to (its page lives there).</summary>
public enum PermissionApp
{
    Reception = 0,
    Cafeteria = 1,
    Admin = 2,
}

/// <summary>One permission: its name, app, group ("Opening the apps", "Members", "HR", "Finance"...) and labels.</summary>
public sealed record PermissionInfo(string Name, PermissionApp App, string Group, string LabelEn, string LabelAr);

/// <summary>The catalog in the order the permissions screen lists them (groups in order, names in order).</summary>
public static class PermissionCatalog
{
    public const string GroupApps = "apps";
    public const string GroupReception = "reception";
    public const string GroupCafeteria = "cafeteria";
    public const string GroupAdmin = "admin";
    public const string GroupHr = "hr";
    public const string GroupFinance = "finance";
    public const string GroupAccounting = "accounting";
    public const string GroupDocuments = "documents";
    public const string GroupMessages = "messages";

    public static IReadOnlyList<PermissionInfo> All { get; } =
    [
        new(PermissionNames.AppReception, PermissionApp.Reception, GroupApps, "Open the Reception app", "فتح تطبيق الاستقبال"),
        new(PermissionNames.AppCafeteria, PermissionApp.Cafeteria, GroupApps, "Open the Cafeteria app", "فتح تطبيق الكافتيريا"),
        new(PermissionNames.AppAdmin, PermissionApp.Admin, GroupApps, "Open the Admin app", "فتح تطبيق الإدارة"),

        new(PermissionNames.CheckIn, PermissionApp.Reception, GroupReception, "Check members in", "تسجيل دخول المشتركين"),
        new(PermissionNames.MembersView, PermissionApp.Reception, GroupReception, "See members (search, details, change log)", "عرض المشتركين (بحث، تفاصيل، سجل التعديلات)"),
        new(PermissionNames.MembersCreate, PermissionApp.Reception, GroupReception, "Add new members", "إضافة مشتركين جدد"),
        new(PermissionNames.MembersRenew, PermissionApp.Reception, GroupReception, "Renew memberships (take payments)", "تجديد الاشتراكات (استلام الدفعات)"),
        new(PermissionNames.MembersEdit, PermissionApp.Reception, GroupReception, "Edit member data, photo, fingers and fields", "تعديل بيانات المشترك وصورته وبصماته وحقوله"),
        new(PermissionNames.MembersQr, PermissionApp.Reception, GroupReception, "Show, print and reissue member QR codes", "عرض رموز QR للمشتركين وطباعتها وإصدار جديد"),
        new(PermissionNames.MembersDelete, PermissionApp.Reception, GroupReception, "Delete and restore members", "حذف المشتركين واستعادتهم"),
        new(PermissionNames.PrivateTrainers, PermissionApp.Reception, GroupReception, "Private trainers and their clients", "المدربون الخاصون وعملاؤهم"),
        new(PermissionNames.StaffAttendance, PermissionApp.Reception, GroupReception, "Staff attendance kiosk at reception", "جهاز حضور الموظفين في الاستقبال"),
        new(PermissionNames.ReceptionShift, PermissionApp.Reception, GroupReception, "Open, count and hand over the reception cash box", "فتح صندوق الاستقبال وجرده وتسليمه"),

        new(PermissionNames.CafeteriaSell, PermissionApp.Cafeteria, GroupCafeteria, "Sell and open a shift", "البيع وفتح وردية"),
        new(PermissionNames.CafeteriaShiftClose, PermissionApp.Cafeteria, GroupCafeteria, "Close the shift", "إغلاق الوردية"),
        new(PermissionNames.CafeteriaStock, PermissionApp.Cafeteria, GroupCafeteria, "Stock in and stock corrections", "إدخال المخزون وتصحيحه"),
        new(PermissionNames.CafeteriaStockCount, PermissionApp.Cafeteria, GroupCafeteria, "Stock counts", "جرد المخزون"),
        new(PermissionNames.CafeteriaItems, PermissionApp.Cafeteria, GroupCafeteria, "Cafeteria items, categories and prices", "أصناف الكافتيريا وفئاتها وأسعارها"),
        new(PermissionNames.CafeteriaAllSales, PermissionApp.Cafeteria, GroupCafeteria, "Every cashier's sales and shifts", "مبيعات وورديات جميع الكاشيرية"),
        new(PermissionNames.CafeteriaOnAccount, PermissionApp.Cafeteria, GroupCafeteria, "Sell on account (pay later)", "البيع على الحساب (الدفع لاحقًا)"),
        new(PermissionNames.CafeteriaRefund, PermissionApp.Cafeteria, GroupCafeteria, "Refund a sale at the till", "إرجاع المبيعات من الكاشير"),

        new(PermissionNames.Dashboard, PermissionApp.Admin, GroupAdmin, "Dashboard and station alerts", "لوحة التحكم وتنبيهات الأجهزة"),
        new(PermissionNames.Plans, PermissionApp.Admin, GroupAdmin, "Plans and prices", "الخطط والأسعار"),
        new(PermissionNames.Reports, PermissionApp.Admin, GroupAdmin, "Reports (subscriptions, attendance, sales)", "التقارير (الاشتراكات، الحضور، المبيعات)"),
        new(PermissionNames.ReportsWeekly, PermissionApp.Admin, GroupAdmin, "Weekly report (revenue, expenses, profit)", "التقرير الأسبوعي (الإيرادات، المصاريف، الربح)"),
        new(PermissionNames.Settings, PermissionApp.Admin, GroupAdmin, "Gym rules and the input currency", "قواعد النادي وعملة الإدخال"),
        new(PermissionNames.ExchangeRate, PermissionApp.Admin, GroupAdmin, "Today's exchange rate", "سعر الصرف اليومي"),
        new(PermissionNames.Backups, PermissionApp.Admin, GroupAdmin, "Backups", "النسخ الاحتياطي"),
        new(PermissionNames.Lists, PermissionApp.Admin, GroupAdmin, "Lists (pay types, leave types, payment methods, custom fields)", "القوائم (أنواع البدلات والحسميات، أنواع الإجازات، طرق الدفع، الحقول الإضافية)"),
        new(PermissionNames.Permissions, PermissionApp.Admin, GroupAdmin, "Permissions of positions and staff", "صلاحيات المناصب والموظفين"),
        new(PermissionNames.SystemUpdate, PermissionApp.Admin, GroupAdmin, "Update the system (the update button)", "تحديث النظام (زر التحديث)"),

        new(PermissionNames.Staff, PermissionApp.Admin, GroupHr, "Staff, logins and ratings", "الموظفون وحسابات الدخول والتقييمات"),
        new(PermissionNames.StaffDelete, PermissionApp.Admin, GroupHr, "Delete and restore staff", "حذف الموظفين واستعادتهم"),
        new(PermissionNames.Positions, PermissionApp.Admin, GroupHr, "Positions, work shifts and gym hours", "المناصب والورديات وساعات النادي"),
        new(PermissionNames.Schedule, PermissionApp.Admin, GroupHr, "Work schedule", "جدول الدوام"),
        new(PermissionNames.Attendance, PermissionApp.Admin, GroupHr, "Staff attendance and corrections", "حضور الموظفين والتصحيحات"),
        new(PermissionNames.Overtime, PermissionApp.Admin, GroupHr, "Overtime", "العمل الإضافي"),
        new(PermissionNames.Leave, PermissionApp.Admin, GroupHr, "Leave and absences", "الإجازات والغياب"),

        new(PermissionNames.FinancePay, PermissionApp.Admin, GroupFinance, "Salaries, allowances and pay rules", "الرواتب والبدلات وقواعد الأجور"),
        new(PermissionNames.FinancePenalties, PermissionApp.Admin, GroupFinance, "Penalties", "العقوبات"),
        new(PermissionNames.FinanceAdjustments, PermissionApp.Admin, GroupFinance, "Bonuses and deductions", "المكافآت والحسميات"),
        new(PermissionNames.FinancePayroll, PermissionApp.Admin, GroupFinance, "Payroll and payslips", "كشف الرواتب وقسائم الراتب"),
        new(PermissionNames.FinanceExpenses, PermissionApp.Admin, GroupFinance, "Expenses", "المصاريف"),
        new(PermissionNames.FinanceProfit, PermissionApp.Admin, GroupFinance, "Profit", "الأرباح"),

        new(PermissionNames.AccountingBoxes, PermissionApp.Admin, GroupAccounting, "Cash boxes, balances and statements", "الصناديق وأرصدتها وكشوفها"),
        new(PermissionNames.AccountingTransfers, PermissionApp.Admin, GroupAccounting, "Transfers between cash boxes", "التحويل بين الصناديق"),
        new(PermissionNames.AccountingVouchers, PermissionApp.Admin, GroupAccounting, "Receipt and payment vouchers", "سندات القبض والدفع"),
        new(PermissionNames.AccountingCancel, PermissionApp.Admin, GroupAccounting, "Cancel vouchers, transfers, bills and stock documents", "إلغاء السندات والتحويلات والفواتير ومستندات المخزون"),
        new(PermissionNames.AccountingSuppliers, PermissionApp.Admin, GroupAccounting, "Suppliers and what we owe", "الموردون وما علينا لهم"),
        new(PermissionNames.AccountingPurchases, PermissionApp.Admin, GroupAccounting, "Purchase bills and returns", "فواتير الشراء والمرتجعات"),
        new(PermissionNames.AccountingDebts, PermissionApp.Admin, GroupAccounting, "What others owe us", "ما لنا على الآخرين"),
        new(PermissionNames.AccountingWarehouses, PermissionApp.Admin, GroupAccounting, "Warehouses: stock, transfers, issue and waste", "المستودعات: المخزون والنقل والإخراج والتالف"),
        new(PermissionNames.AccountingCosts, PermissionApp.Admin, GroupAccounting, "Item costs and margins", "تكلفة الأصناف وهامشها"),
        new(PermissionNames.AccountingRefunds, PermissionApp.Admin, GroupAccounting, "Refunds", "المبالغ المستردة"),
        new(PermissionNames.AccountingSections, PermissionApp.Admin, GroupAccounting, "Section income and costs", "دخل ومصروف الأقسام"),
        new(PermissionNames.AccountingMonthClose, PermissionApp.Admin, GroupAccounting, "Close and reopen a month", "إغلاق الشهر وإعادة فتحه"),
        new(PermissionNames.AccountingSetup, PermissionApp.Admin, GroupAccounting, "Sections, cash boxes and warehouses (setup)", "إعداد الأقسام والصناديق والمستودعات"),

        new(PermissionNames.Documents, PermissionApp.Admin, GroupDocuments, "Documents: templates, printing, acceptances", "الوثائق: النماذج والطباعة والموافقات"),
        new(PermissionNames.DocumentsContracts, PermissionApp.Admin, GroupDocuments, "Staff contracts", "عقود الموظفين"),

        new(PermissionNames.MessagesSend, PermissionApp.Admin, GroupMessages, "Send messages to members, and the log", "إرسال رسائل للمشتركين والسجل"),
        new(PermissionNames.MessagesManage, PermissionApp.Admin, GroupMessages, "Message templates, automatic messages and settings", "قوالب الرسائل والرسائل التلقائية وإعداداتها"),
    ];

    public static IReadOnlyList<string> Names { get; } = All.Select(p => p.Name).ToList();

    public static IReadOnlyDictionary<string, PermissionInfo> ByName { get; } = All.ToDictionary(p => p.Name, StringComparer.Ordinal);
}

/// <summary>A staff member's own override of one permission: granted (added to his position's set) or denied (taken off).</summary>
public sealed record PermissionOverrideDto(string Name, bool Granted, string? SetBy = null, DateTime? SetAt = null);

/// <summary>
/// The effective permissions of a login (<see cref="PermissionRules.Effective"/>): every catalog name for a full
/// administrator, otherwise the position's set ± his overrides. Comes with the login and from <c>GET /api/auth/access</c>.
/// </summary>
public sealed record AccessDto(bool IsAdministrator, IReadOnlyList<string> Permissions)
{
    public static AccessDto None { get; } = new(false, []);

    public static AccessDto Administrator { get; } = new(true, PermissionCatalog.Names);

    public bool Allows(string name) => IsAdministrator || Permissions.Contains(name, StringComparer.Ordinal);

    /// <summary>True when the login has any of the names.</summary>
    public bool AllowsAny(params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return IsAdministrator || names.Any(Allows);
    }

    public bool CanOpen(PermissionApp app) => Allows(PermissionNames.ForApp(app));
}

/// <summary>The rule of H2 (one place: the server, the stations and the sample use it).</summary>
public static class PermissionRules
{
    /// <summary>
    /// A full administrator (role <see cref="StaffRole.Admin"/>) has every name; otherwise the position's names plus his
    /// grants minus his denies, in catalog order. Unknown names are ignored.
    /// </summary>
    public static AccessDto Effective(StaffRole? role, IEnumerable<string> positionNames, IEnumerable<PermissionOverrideDto> overrides)
    {
        ArgumentNullException.ThrowIfNull(positionNames);
        ArgumentNullException.ThrowIfNull(overrides);
        if (role == StaffRole.Admin)
        {
            return AccessDto.Administrator;
        }

        var set = new HashSet<string>(positionNames, StringComparer.Ordinal);
        foreach (var o in overrides)
        {
            if (o.Granted)
            {
                set.Add(o.Name);
            }
            else
            {
                set.Remove(o.Name);
            }
        }

        return new AccessDto(false, PermissionCatalog.Names.Where(set.Contains).ToList());
    }
}

/// <summary>One position's permission set (<see cref="IsAdministrator"/>: the built-in Administrator, everything, read only).</summary>
public sealed record PositionPermissionsDto(
    int PositionId,
    string? Code,
    string NameEn,
    string NameAr,
    bool IsAdministrator,
    IReadOnlyList<string> Permissions,
    int StaffCount,
    string? UpdatedBy = null,
    DateTime? UpdatedAt = null);

/// <summary>Replaces a position's set (unknown names: <c>invalid_permission</c>; the Administrator's: <c>administrator_has_all</c>).</summary>
public sealed record SetPositionPermissionsRequest(IReadOnlyList<string> Permissions);

/// <summary>A staff member's permissions: his position's set, his overrides and the effective result.</summary>
public sealed record StaffPermissionsDto(
    int StaffId,
    string StaffName,
    int? PositionId,
    string? PositionNameEn,
    string? PositionNameAr,
    StaffRole? Role,
    IReadOnlyList<string> PositionPermissions,
    IReadOnlyList<PermissionOverrideDto> Overrides,
    AccessDto Effective);

/// <summary>Replaces a staff member's overrides (a name may appear once; unknown names: <c>invalid_permission</c>).</summary>
public sealed record SetStaffPermissionsRequest(IReadOnlyList<PermissionOverrideDto> Overrides);

/// <summary>H1 shape (compatibility until the stage 2 screen): whether the Receptionist position has a reception permission.</summary>
public sealed record PermissionDto(StaffRole Role, string Name, bool Allowed, string? UpdatedBy = null, DateTime? UpdatedAt = null);

public sealed record PermissionSetting(string Name, bool Allowed);

/// <summary>H1 shape: ticks or unticks reception permissions of the Receptionist position (only <see cref="StaffRole.Reception"/> and <see cref="PermissionNames.Reception"/> names).</summary>
public sealed record SetPermissionsRequest(StaffRole Role, IReadOnlyList<PermissionSetting> Permissions);

/// <summary>One audited action (H2): a delete, a restore or a permission change, who did it, when and where, the note.</summary>
public sealed record AuditEntryDto(
    long Id,
    DateTime At,
    int? StaffId,
    string? StaffName,
    string Action,
    string Entity,
    string EntityId,
    string? Station,
    string? Note,
    string? Detail);

/// <summary>Deletes a member or a staff member (soft; H2). The note is optional.</summary>
public sealed record DeleteRequest(string? Note = null);
