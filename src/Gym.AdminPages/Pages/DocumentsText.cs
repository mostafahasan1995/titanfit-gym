using Gym.UI;

namespace Gym.Admin.Pages;

// The strings of the documents & contracts pages (H3: templates, staff contracts, acceptances, the print preview), in
// English and Arabic (docs/PLAN.md, "How to add strings").

/// <summary>The sidebar group, the page names and the words the documents pages share.</summary>
public static class DocumentsText
{
    public static LocalText Group { get; } = new("Documents & contracts", "الوثائق والعقود");

    public static LocalText Templates { get; } = new("Templates", "النماذج");

    public static LocalText TemplatesTitle { get; } = new("Document templates", "نماذج الوثائق");

    public static LocalText Contracts { get; } = new("Staff contracts", "عقود الموظفين");

    public static LocalText Acceptances { get; } = new("Acceptances", "الموافقات");

    public static LocalText ClearSignature { get; } = new("Clear", "مسح");

    public static LocalText SignHere { get; } = new("Sign here with the mouse, a pen or a finger", "وقّع هنا بالفأرة أو القلم أو الإصبع");

    /// <summary>The Staff page's button (a person's contracts and acknowledgements).</summary>
    public static LocalText StaffButton { get; } = new("Contracts & documents", "العقود والوثائق");
}

/// <summary>The templates page: the editor, the preview, the history and the document settings.</summary>
public static class TemplatesText
{
    public static LocalText Settings { get; } = new("Document settings", "إعدادات الوثائق");

    public static LocalText TabArabic { get; } = new("Arabic", "عربي");

    public static LocalText TabEnglish { get; } = new("English", "إنجليزي");

    public static LocalText TabEdit { get; } = new("Edit", "تحرير");

    public static LocalText TabHistory { get; } = new("History", "السجل");

    public static LocalText Save { get; } = new("Save", "حفظ");

    public static LocalText Discard { get; } = new("Discard changes", "تجاهل التعديلات");

    public static LocalText PrintPdf { get; } = new("Print / PDF", "طباعة / PDF");

    public static LocalText DocumentName { get; } = new("Document title", "عنوان الوثيقة");

    public static LocalText ReadOnly { get; } = new(
        "You can read and print the templates. Editing them needs the Documents permission.",
        "يمكنك قراءة النماذج وطباعتها. تعديلها يحتاج صلاحية الوثائق.");

    public static LocalText LivePreview { get; } = new("Live preview", "معاينة مباشرة");

    public static LocalText PreviewHint { get; } = new(
        "As printed: the gym's details from Document settings, example names in the other blanks.",
        "كما ستُطبع: بيانات النادي من إعدادات الوثائق، وأسماء على سبيل المثال في باقي الفراغات.");

    public static LocalText PreviewHintUnsaved { get; } = new(
        "Your changes, not saved yet. Example names fill the blanks.",
        "تعديلاتك قبل الحفظ. الأسماء في الفراغات على سبيل المثال.");

    public static LocalText Unsaved { get; } = new(
        "Changes not saved yet: Save makes version {0}; the older versions stay in History.",
        "تعديلات غير محفوظة: الحفظ يُنشئ الإصدار {0}، وتبقى الإصدارات السابقة في السجل.");

    public static LocalText VersionLine { get; } = new("Version {0} · {1}", "الإصدار {0} · {1}");

    public static LocalText DefaultText { get; } = new("ready text", "النص الجاهز");

    public static LocalText EditedText { get; } = new("edited", "معدَّل");

    public static LocalText ForMembers { get; } = new("for members", "للمشتركين");

    public static LocalText ForStaff { get; } = new("for staff", "للموظفين");

    public static LocalText ForEveryone { get; } = new("for members and staff", "للمشتركين والموظفين");

    public static LocalText Bold { get; } = new("Bold", "عريض");

    public static LocalText BoldHint { get; } = new("Select words, then press Bold (they print in bold).", "حدّد كلمات ثم اضغط عريض (تُطبع بخط عريض).");

    public static LocalText Bullet { get; } = new("• Bullet", "• نقطة");

    public static LocalText BulletHint { get; } = new("The selected lines become a bullet list (or plain lines again).", "تصبح الأسطر المحددة قائمة نقاط (أو أسطرًا عادية من جديد).");

    public static LocalText InsertValue { get; } = new("Insert a value", "إدراج قيمة");

    public static LocalText HideValues { get; } = new("Hide the values", "إخفاء القيم");

    public static LocalText ToolbarHint { get; } = new(
        "One paragraph per line. A line starting with - is a bullet.",
        "كل سطر فقرة. السطر الذي يبدأ بـ - يصبح نقطة.");

    public static LocalText ChipsIntro { get; } = new(
        "Click a value to put it where the cursor is. It is filled in when the document is printed.",
        "اضغط قيمة لوضعها مكان المؤشر. تُملأ تلقائيًا عند طباعة الوثيقة.");

    public static LocalText ChipTip { get; } = new("{0} · for example: {1}", "{0} · مثال: {1}");

    public static LocalText UnknownValues { get; } = new(
        "These value names are not known and print as written: {0}",
        "أسماء القيم هذه غير معروفة وستُطبع كما هي: {0}");

    public static LocalText GroupGym { get; } = new("The gym", "النادي");

    public static LocalText GroupStaff { get; } = new("The employee", "الموظف");

    public static LocalText GroupContract { get; } = new("The contract", "العقد");

    public static LocalText GroupMember { get; } = new("The member", "المشترك");

    public static LocalText GroupGeneral { get; } = new("General", "عام");

    public static LocalText AddSection { get; } = new("Add section", "إضافة قسم");

    public static LocalText SectionTitleHint { get; } = new("Section title", "عنوان القسم");

    public static LocalText SectionBodyHint { get; } = new("The text of the section", "نص القسم");

    public static LocalText MoveUp { get; } = new("Move up", "نقل للأعلى");

    public static LocalText MoveDown { get; } = new("Move down", "نقل للأسفل");

    public static LocalText RemoveSection { get; } = new("Remove this section", "حذف هذا القسم");

    public static LocalText NamesRequired { get; } = new("Give the document a title in Arabic and in English.", "اكتب عنوان الوثيقة بالعربية وبالإنجليزية.");

    public static LocalText NameTooLong { get; } = new("The title is too long (128 characters at most).", "العنوان طويل جدًا (128 حرفًا كحد أقصى).");

    public static LocalText TextRequired { get; } = new("Each language needs at least one section.", "كل لغة تحتاج قسمًا واحدًا على الأقل.");

    public static LocalText TooLong { get; } = new(
        "The text is too long: up to 100 sections, a title up to 200 characters and a section up to 20,000.",
        "النص طويل جدًا: حتى 100 قسم، والعنوان حتى 200 حرف، والقسم حتى 20,000 حرف.");

    public static LocalText VersionNote { get; } = new("What changed? (optional)", "ما الذي تغيّر؟ (اختياري)");

    public static LocalText VersionNoteHint { get; } = new("Shown in the history, e.g. \"refunds within 3 days\".", "يظهر في السجل، مثل \"الاسترداد خلال 3 أيام\".");

    public static LocalText SaveTitle { get; } = new("Save {0}", "حفظ {0}");

    public static LocalText SaveMessage { get; } = new(
        "This becomes version {0}. Earlier versions stay in History, and contracts already signed keep their own text.",
        "سيصبح هذا الإصدار {0}. تبقى الإصدارات السابقة في السجل، والعقود الموقّعة تحتفظ بنصها.");

    public static LocalText Saved { get; } = new("Saved as version {0}.", "حُفظ كإصدار {0}.");

    public static LocalText HistoryHint { get; } = new(
        "Every save is kept. View an older version or bring it back as the newest one.",
        "كل حفظ محفوظ. اعرض إصدارًا سابقًا أو أعده ليصبح الأحدث.");

    public static LocalText View { get; } = new("View", "عرض");

    public static LocalText Restore { get; } = new("Restore", "استعادة");

    public static LocalText RestoreThis { get; } = new("Restore this version", "استعادة هذا الإصدار");

    public static LocalText CurrentVersion { get; } = new("In use", "المعتمد");

    public static LocalText VersionCaption { get; } = new("By {0} · {1}", "بواسطة {0} · {1}");

    public static LocalText SystemName { get; } = new("the system", "النظام");

    public static LocalText VersionTitle { get; } = new("{0} · {1}", "{0} · {1}");

    public static LocalText RestoreTitle { get; } = new("Restore an older version", "استعادة إصدار سابق");

    public static LocalText RestoreMessage { get; } = new(
        "The text of {0} becomes the newest version. Nothing is deleted: the history keeps every version.",
        "يصبح نص {0} هو الإصدار الأحدث. لا يُحذف شيء: يبقى كل إصدار في السجل.");

    public static LocalText RestoredNote { get; } = new("Restored from version {0}", "استعادة الإصدار {0}");

    public static LocalText Restored { get; } = new("Version {0} restored as version {1}.", "استُعيد الإصدار {0} كإصدار {1}.");

    public static LocalText RestoreDefault { get; } = new("Restore default", "استعادة النص الجاهز");

    public static LocalText RestoreDefaultTitle { get; } = new("Restore the ready text", "استعادة النص الجاهز");

    public static LocalText RestoreDefaultMessage { get; } = new(
        "\"{0}\" gets the ready text back as a new version. Your edits stay in History.",
        "ستعود \"{0}\" إلى النص الجاهز كإصدار جديد. تبقى تعديلاتك في السجل.");

    public static LocalText DefaultRestored { get; } = new("The ready text is back as version {0}.", "عاد النص الجاهز كإصدار {0}.");

    public static LocalText PrintsSaved { get; } = new(
        "Prints the saved version {0}. Save first to print your changes.",
        "تُطبع النسخة المحفوظة (الإصدار {0}). احفظ أولًا لطباعة تعديلاتك.");

    public static LocalText DiscardTitle { get; } = new("Discard the changes?", "تجاهل التعديلات؟");

    public static LocalText DiscardMessage { get; } = new(
        "The changes not saved yet are lost. The saved version stays as it is.",
        "ستضيع التعديلات غير المحفوظة. تبقى النسخة المحفوظة كما هي.");

    public static LocalText Optional { get; } = new("Optional", "اختياري");

    public static LocalText SettingsTitle { get; } = new("Document settings", "إعدادات الوثائق");

    public static LocalText SettingsMessage { get; } = new(
        "These details fill the documents' header and values such as the gym's address. Empty ones print as a line to fill in.",
        "تملأ هذه البيانات ترويسة الوثائق وقيمًا مثل عنوان النادي. الفارغ منها يُطبع سطرًا للتعبئة.");

    public static LocalText SettingGymName { get; } = new("Gym name", "اسم النادي");

    public static LocalText SettingLegalName { get; } = new("Legal (company) name", "الاسم القانوني (اسم الشركة)");

    public static LocalText SettingLegalNameHint { get; } = new("The name on contracts; empty = the gym name.", "الاسم في العقود؛ إن تُرك فارغًا يُستخدم اسم النادي.");

    public static LocalText SettingAddress { get; } = new("Address", "العنوان");

    public static LocalText SettingPhone { get; } = new("Phone", "الهاتف");

    public static LocalText SettingManager { get; } = new("Manager's name", "اسم المدير");

    public static LocalText SettingManagerHint { get; } = new("Signs the contracts for the gym.", "يوقّع العقود عن النادي.");

    public static LocalText SettingRegistration { get; } = new("Commercial registration number", "رقم السجل التجاري");

    public static LocalText SettingNoticeDays { get; } = new("Contract notice (days)", "التنبيه قبل انتهاء العقد (أيام)");

    public static LocalText SettingNoticeDaysHint { get; } = new(
        "A contract shows as Expiring this many days before its end (a notice only, 0 to 365).",
        "يظهر العقد «ينتهي قريبًا» قبل نهايته بهذا العدد من الأيام (تنبيه فقط، من 0 إلى 365).");

    public static LocalText SettingsSaved { get; } = new("Document settings saved.", "حُفظت إعدادات الوثائق.");
}

/// <summary>The A4 print preview, printing and the PDF.</summary>
public static class PrintText
{
    public static LocalText Print { get; } = new("Print", "طباعة");

    public static LocalText SavePdf { get; } = new("Save as PDF", "حفظ كملف PDF");

    public static LocalText SaveHtml { get; } = new("Save a web copy (HTML)", "حفظ نسخة ويب (HTML)");

    public static LocalText InArabic { get; } = new("Arabic", "بالعربية");

    public static LocalText InEnglish { get; } = new("English", "بالإنجليزية");

    public static LocalText WithLogo { get; } = new("Logo in the header", "الشعار في الترويسة");

    public static LocalText PreviewMessage { get; } = new(
        "A4 pages as they print. \"Save as PDF\" uses Windows' Microsoft Print to PDF and asks where to save the file.",
        "صفحات A4 كما ستُطبع. \"حفظ كملف PDF\" يستخدم طابعة Microsoft Print to PDF في ويندوز ويسألك أين تحفظ الملف.");

    public static LocalText PrintTitle { get; } = new("Print: {0}", "طباعة: {0}");

    public static LocalText PageCount { get; } = new("{0} · A4 paper", "{0} · ورق A4");

    public static LocalText PageOne { get; } = new("1 page", "صفحة واحدة");

    public static LocalText PageTwo { get; } = new("2 pages", "صفحتان");

    public static LocalText PagesFew { get; } = new("{0} pages", "{0} صفحات");

    public static LocalText PagesMany { get; } = new("{0} pages", "{0} صفحة");

    public static LocalText FillFor { get; } = new("Fill in for", "تعبئة باسم");

    public static LocalText FillNobody { get; } = new("Nobody (lines to fill by hand)", "لا أحد (أسطر للتعبئة يدويًا)");

    public static LocalText MemberSearch { get; } = new("Or a member", "أو مشترك");

    public static LocalText MemberSearchHint { get; } = new("Number or name, then Enter", "الرقم أو الاسم ثم Enter");

    public static LocalText MemberNotFound { get; } = new("No member found.", "لم يُعثر على مشترك.");

    public static LocalText NoPdfPrinter { get; } = new(
        "\"Microsoft Print to PDF\" is not installed on this PC: choose a PDF printer in the list.",
        "طابعة \"Microsoft Print to PDF\" غير مثبتة على هذا الجهاز: اختر طابعة PDF من القائمة.");

    public static LocalText PrintSent { get; } = new("Sent to the printer.", "أُرسلت إلى الطابعة.");

    public static LocalText PdfSent { get; } = new("Saving the PDF: choose the file in the Windows window.", "جارٍ حفظ ملف PDF: اختر مكان الملف في نافذة ويندوز.");

    public static LocalText PrintFailed { get; } = new("Could not print: {0}", "تعذّرت الطباعة: {0}");

    public static LocalText HtmlFilter { get; } = new("Web page", "صفحة ويب");

    public static LocalText HtmlSaved { get; } = new("Copy saved.", "حُفظت النسخة.");
}

/// <summary>The staff contracts page and its dialogs.</summary>
public static class ContractsText
{
    public static LocalText StatusDraft { get; } = new("Draft", "مسودة");

    public static LocalText StatusSigned { get; } = new("Signed", "موقّع");

    public static LocalText StatusActive { get; } = new("Active", "ساري");

    public static LocalText StatusExpiring { get; } = new("Expiring", "ينتهي قريبًا"); // short: it fits the state column at 1366x768

    public static LocalText StatusExpired { get; } = new("Expired", "منتهٍ");

    public static LocalText StatusRenewed { get; } = new("Renewed", "مُجدَّد");

    public static LocalText StatusTerminated { get; } = new("Terminated", "مُنهى مبكرًا");

    public static LocalText AllStates { get; } = new("All", "الكل");

    public static LocalText AllStaff { get; } = new("All staff", "كل الموظفين");

    public static LocalText StartsIn { get; } = new("Starts in {0}", "يبدأ بعد {0}");

    public static LocalText StartsOn { get; } = new("Starts on {0}", "يبدأ في {0}");

    public static LocalText DaysLeft { get; } = new("{0} left", "بقي {0}");

    public static LocalText EndsToday { get; } = new("Ends today", "ينتهي اليوم");

    public static LocalText EndsIn { get; } = new("Ends in {0}", "ينتهي بعد {0}");

    public static LocalText EndedAgo { get; } = new("Ended {0} ago", "انتهى منذ {0}");

    public static LocalText RenewedOn { get; } = new("Renewed · ended {0}", "مُجدَّد · انتهى في {0}");

    public static LocalText EndedEarly { get; } = new("Ended early on {0}", "أُنهي مبكرًا في {0}");

    public static LocalText NoPosition { get; } = new("No position", "بلا منصب");

    public static LocalText SignedOnScreen { get; } = new("Signed on the screen on {0}", "وُقّع على الشاشة في {0}");

    public static LocalText SignedOnPaper { get; } = new("Signed on paper on {0}", "وُقّع على الورق في {0}");

    public static LocalText NotSigned { get; } = new("Not signed yet", "لم يوقَّع بعد");

    public static LocalText MonthsRange { get; } = new("1 to 120 months.", "من شهر إلى 120 شهرًا.");

    public static LocalText ProbationRange { get; } = new("0 to 12 months.", "من 0 إلى 12 شهرًا.");

    public static LocalText EndsUnknown { get; } = new("Type the months to see the end day.", "اكتب عدد الأشهر لترى يوم الانتهاء.");

    public static LocalText EndsOn { get; } = new("Ends on {0} ({1})", "ينتهي في {0} ({1})");

    public static LocalText ProbationUntil { get; } = new("probation until {0}", "التجربة حتى {0}");

    public static LocalText NoProbation { get; } = new("no probation", "بدون فترة تجربة");

    public static LocalText NewContract { get; } = new("New contract", "عقد جديد");

    public static LocalText ColumnContract { get; } = new("Contract", "العقد");

    public static LocalText ColumnPeriod { get; } = new("Period", "المدة");

    public static LocalText ColumnState { get; } = new("State", "الحالة");

    public static LocalText InArabic { get; } = new("Arabic", "بالعربية");

    public static LocalText InEnglish { get; } = new("English", "بالإنجليزية");

    public static LocalText Sign { get; } = new("Sign", "توقيع");

    public static LocalText Renew { get; } = new("Renew", "تجديد");

    public static LocalText EditDraft { get; } = new("Edit draft", "تعديل المسودة");

    public static LocalText OpenRenewal { get; } = new("Open the renewal", "فتح التجديد");

    public static LocalText Terminate { get; } = new("End early", "إنهاء مبكر");

    public static LocalText DeleteDraft { get; } = new("Delete draft", "حذف المسودة");

    public static LocalText EmptyTitle { get; } = new("No contracts here", "لا توجد عقود هنا");

    public static LocalText EmptyText { get; } = new("Make the first one with \"New contract\".", "أنشئ أول عقد من \"عقد جديد\".");

    public static LocalText EmptyFiltered { get; } = new("Nothing in this filter. Choose \"All\".", "لا شيء ضمن هذا الفلتر. اختر \"الكل\".");

    public static LocalText PickTitle { get; } = new("Pick a contract", "اختر عقدًا");

    public static LocalText PickText { get; } = new("Its details and actions show here.", "تظهر تفاصيله وإجراءاته هنا.");

    public static LocalText ExpiringNotice { get; } = new(
        "This contract ends soon. Renew it when you are ready (a notice only).",
        "هذا العقد ينتهي قريبًا. جدّده عندما تكون جاهزًا (تنبيه فقط).");

    public static LocalText ExpiredNotice { get; } = new(
        "This contract has ended and no renewal follows it (a notice only).",
        "انتهى هذا العقد ولا يوجد تجديد بعده (تنبيه فقط).");

    public static LocalText DraftNotice { get; } = new(
        "A draft: its values follow the staff data until it is signed. Check them, then sign on the screen or on paper.",
        "مسودة: قيمها تتبع بيانات الموظف حتى التوقيع. راجعها ثم وقّع على الشاشة أو على الورق.");

    public static LocalText FactStart { get; } = new("Starts", "البداية");

    public static LocalText FactEnd { get; } = new("Ends", "النهاية");

    public static LocalText FactProbation { get; } = new("Probation", "فترة التجربة");

    public static LocalText FactLanguage { get; } = new("Language", "اللغة");

    public static LocalText FactTemplate { get; } = new("Template", "النموذج");

    public static LocalText FactSigned { get; } = new("Signed", "التوقيع");

    public static LocalText FactEnded { get; } = new("Ended early", "الإنهاء المبكر");

    public static LocalText FactNote { get; } = new("Note", "ملاحظة");

    public static LocalText FactCreated { get; } = new("Made by", "أنشأه");

    public static LocalText RenewalOf { get; } = new("Renews {0}", "تجديد للعقد {0}");

    public static LocalText RenewedBy { get; } = new("Renewal: {0} · {1}", "التجديد: {0} · {1}");

    public static LocalText Signatures { get; } = new("Signatures", "التواقيع");

    public static LocalText EmployeeSignature { get; } = new("Employee", "الموظف");

    public static LocalText ManagerSignature { get; } = new("For the gym", "عن النادي");

    public static LocalText HisContracts { get; } = new("{0}: contracts", "عقود {0}");

    public static LocalText OnlyHis { get; } = new("Show only {0}'s contracts", "عرض عقود {0} فقط");

    public static LocalText NoContracts { get; } = new("No contracts yet.", "لا توجد عقود بعد.");

    public static LocalText OpenContracts { get; } = new("Open contracts", "فتح العقود");

    public static LocalText DeleteTitle { get; } = new("Delete the draft?", "حذف المسودة؟");

    public static LocalText DeleteMessage { get; } = new("Draft {0} of {1} is deleted. A signed contract is never deleted.", "ستُحذف المسودة {0} الخاصة بـ {1}. العقد الموقّع لا يُحذف أبدًا.");

    public static LocalText Deleted { get; } = new("Draft {0} deleted.", "حُذفت المسودة {0}.");

    public static LocalText PrintDraftNote { get; } = new(
        "A draft prints with the word DRAFT across the pages. Sign it to print the final copy.",
        "تُطبع المسودة وعليها كلمة مسودة. وقّعها لطباعة النسخة النهائية.");

    public static LocalText ContractTitle { get; } = new("Contract {0} · {1}", "العقد {0} · {1}");

    public static LocalText NoStaff { get; } = new("There is no active staff member.", "لا يوجد موظف فعّال.");

    public static LocalText FieldStaff { get; } = new("Staff member", "الموظف");

    public static LocalText FieldStart { get; } = new("Start day", "يوم البداية");

    public static LocalText FieldMonths { get; } = new("Length (months)", "المدة (أشهر)");

    public static LocalText FieldProbation { get; } = new("Probation (months)", "التجربة (أشهر)");

    public static LocalText ProbationHint { get; } = new("0 = none", "0 = بدون");

    public static LocalText FieldLanguage { get; } = new("Language", "اللغة");

    public static LocalText FieldNote { get; } = new("Note", "ملاحظة");

    public static LocalText FieldSignedOn { get; } = new("Signing day", "يوم التوقيع");

    public static LocalText FieldEndedOn { get; } = new("Last working day", "آخر يوم عمل");

    public static LocalText FieldReason { get; } = new("Reason", "السبب");

    public static LocalText FirstContract { get; } = new("His first contract: 3 months of probation are suggested.", "أول عقد له: يُقترح 3 أشهر تجربة.");

    public static LocalText LastContract { get; } = new("His latest contract: {0} · {1} · ends {2}", "آخر عقد له: {0} · {1} · ينتهي في {2}");

    public static LocalText NewTitle { get; } = new("New staff contract", "عقد موظف جديد");

    public static LocalText NewMessage { get; } = new(
        "A draft from the employment contract template, filled from the employee's data. You can check and change it before signing.",
        "مسودة من نموذج عقد العمل، تُملأ من بيانات الموظف. يمكنك مراجعتها وتعديلها قبل التوقيع.");

    public static LocalText CreateDraft { get; } = new("Create draft", "إنشاء المسودة");

    public static LocalText Created { get; } = new("Draft {0} created. Check its values, then sign.", "أُنشئت المسودة {0}. راجع قيمها ثم وقّع.");

    public static LocalText EditTitle { get; } = new("Edit draft {0} · {1}", "تعديل المسودة {0} · {1}");

    public static LocalText EditMessage { get; } = new(
        "The values come from today's data; type your own value to replace one. Signing freezes everything.",
        "القيم مأخوذة من بيانات اليوم؛ اكتب قيمتك لاستبدال أي منها. التوقيع يُجمّد كل شيء.");

    public static LocalText TabDates { get; } = new("Dates & values", "التواريخ والقيم");

    public static LocalText TabText { get; } = new("Contract text", "نص العقد");

    public static LocalText TabExtra { get; } = new("Extra clauses", "بنود إضافية");

    public static LocalText ValuesTitle { get; } = new("Values on this contract", "القيم في هذا العقد");

    public static LocalText ValuesHint { get; } = new(
        "Filled from the employee's data now. Leave a box empty to keep the data's value.",
        "مأخوذة من بيانات الموظف الآن. اترك الخانة فارغة لإبقاء القيمة من البيانات.");

    public static LocalText ValueNow { get; } = new("Now: {0}", "الآن: {0}");

    public static LocalText OwnValueHint { get; } = new("Your own value (optional)", "قيمتك الخاصة (اختياري)");

    public static LocalText NoValues { get; } = new("This contract's text uses no values that can be changed by hand.", "نص هذا العقد لا يستخدم قيمًا يمكن تغييرها يدويًا.");

    public static LocalText TextSource { get; } = new("The text comes from the template ({0})", "النص مأخوذ من النموذج ({0})");

    public static LocalText ReloadHint { get; } = new(
        "\"Reload text\" takes the template's current text again; your extra clauses and own values stay.",
        "\"إعادة تحميل النص\" تأخذ نص النموذج الحالي من جديد؛ تبقى بنودك الإضافية وقيمك الخاصة.");

    public static LocalText ReloadText { get; } = new("Reload text", "إعادة تحميل النص");

    public static LocalText ReloadTitle { get; } = new("Take the template's text again?", "أخذ نص النموذج من جديد؟");

    public static LocalText ReloadMessage { get; } = new(
        "The contract's text becomes the template's current text. Edits made to this contract's text are replaced.",
        "يصبح نص العقد هو نص النموذج الحالي. تُستبدل التعديلات التي أجريتها على نص هذا العقد.");

    public static LocalText Reloaded { get; } = new("The text of the template ({0}) is in the draft.", "أصبح نص النموذج ({0}) في المسودة.");

    public static LocalText TextHint { get; } = new(
        "Only this contract changes; the template stays as it is.",
        "يتغير هذا العقد فقط؛ يبقى النموذج كما هو.");

    public static LocalText ExtraHint { get; } = new(
        "Clauses only for this employee, printed after the contract's sections.",
        "بنود خاصة بهذا الموظف، تُطبع بعد أقسام العقد.");

    public static LocalText SaveDraft { get; } = new("Save draft", "حفظ المسودة");

    public static LocalText DraftSaved { get; } = new("Draft {0} saved.", "حُفظت المسودة {0}.");

    public static LocalText OnScreen { get; } = new("Sign on the screen", "توقيع على الشاشة");

    public static LocalText OnPaper { get; } = new("Signed on paper", "وُقّع على الورق");

    public static LocalText PaperHint { get; } = new(
        "Print the contract, have both sides sign it, keep the paper in the employee's file, then record the day here.",
        "اطبع العقد ودع الطرفين يوقّعانه واحفظ الورقة في ملف الموظف، ثم سجّل يوم التوقيع هنا.");

    public static LocalText FrozenWarning { get; } = new(
        "Once signed, the contract's text and values are frozen: later changes to the template or to the staff data never change it.",
        "بعد التوقيع يُجمَّد نص العقد وقيمه: لا تغيّره أي تعديلات لاحقة على النموذج أو على بيانات الموظف.");

    public static LocalText SignTitle { get; } = new("Sign contract {0} · {1}", "توقيع العقد {0} · {1}");

    public static LocalText SignMessage { get; } = new("From {0} to {1} ({2}).", "من {0} إلى {1} ({2}).");

    public static LocalText SignContract { get; } = new("Sign contract", "توقيع العقد");

    public static LocalText Signed { get; } = new("Contract {0} signed. Its text is frozen.", "وُقّع العقد {0}. نصه الآن مُجمَّد.");

    public static LocalText RenewTitle { get; } = new("Renew {0} · {1}", "تجديد {0} · {1}");

    public static LocalText RenewMessage { get; } = new(
        "A new draft linked to this contract, from the template's current text. Its extra clauses and own values are carried over.",
        "مسودة جديدة مرتبطة بهذا العقد من نص النموذج الحالي. تُنقل البنود الإضافية والقيم الخاصة.");

    public static LocalText CreateRenewal { get; } = new("Create renewal", "إنشاء التجديد");

    public static LocalText RenewalCreated { get; } = new("Renewal {0} created as a draft.", "أُنشئ التجديد {0} كمسودة.");

    public static LocalText TerminateTitle { get; } = new("End {0} early · {1}", "إنهاء {0} مبكرًا · {1}");

    public static LocalText TerminateMessage { get; } = new(
        "The contract ends on the day you choose. It stays in the history with your note.",
        "ينتهي العقد في اليوم الذي تختاره. يبقى في السجل مع ملاحظتك.");

    public static LocalText Terminated { get; } = new("Contract {0} ended early.", "أُنهي العقد {0} مبكرًا.");

    public static LocalText ReminderTitle { get; } = new("Staff contracts to look at: {0}", "عقود موظفين تحتاج انتباهك: {0}");

    public static LocalText ReminderExpired { get; } = new("{0} ended", "{0} منتهية");

    public static LocalText ReminderMore { get; } = new("and {0} more", "و{0} غيرها");

    public static LocalText RenewalDraftReady { get; } = new("renewal draft ready", "مسودة التجديد جاهزة");
}

/// <summary>The acceptances page, the staff acknowledgement and the Staff page's documents window.</summary>
public static class AcceptancesText
{
    public static LocalText Everyone { get; } = new("All", "الكل");

    public static LocalText Members { get; } = new("Members", "المشتركون");

    public static LocalText Staff { get; } = new("Staff", "الموظفون");

    public static LocalText OlderOnly { get; } = new("Older versions only", "الإصدارات السابقة فقط");

    public static LocalText AllDocuments { get; } = new("All documents", "كل الوثائق");

    public static LocalText RecordStaff { get; } = new("Staff acknowledgement", "إقرار موظف");

    public static LocalText ColumnPerson { get; } = new("Person", "الشخص");

    public static LocalText ColumnDocument { get; } = new("Document", "الوثيقة");

    public static LocalText ColumnWhen { get; } = new("Accepted", "تاريخ الموافقة");

    public static LocalText ColumnSignature { get; } = new("Signed", "توقيع");

    public static LocalText KindMember { get; } = new("Member", "مشترك");

    public static LocalText KindStaff { get; } = new("Staff", "موظف");

    public static LocalText VersionNumber { get; } = new("Version {0}", "الإصدار {0}");

    public static LocalText CurrentVersion { get; } = new("Current", "الحالي");

    public static LocalText OlderVersion { get; } = new("Older version", "إصدار سابق");

    public static LocalText OlderHint { get; } = new(
        "The text changed since: Reception can ask again at the next renewal (never required).",
        "تغيّر النص منذ ذلك الحين: يمكن للاستقبال الطلب مجددًا عند التجديد القادم (غير إلزامي).");

    public static LocalText AtRegistration { get; } = new("At registration", "عند التسجيل");

    public static LocalText AtRenewal { get; } = new("At renewal", "عند التجديد");

    public static LocalText AtOther { get; } = new("Recorded separately", "مسجّل بشكل منفصل");

    public static LocalText Count { get; } = new("{0} acceptances", "عدد الموافقات: {0}");

    public static LocalText OlderCount { get; } = new("{0} of an older version", "{0} لإصدار سابق");

    public static LocalText NeverRequired { get; } = new("Recorded, never required.", "تُسجَّل ولا تُفرض أبدًا.");

    public static LocalText EmptyTitle { get; } = new("No acceptances here", "لا توجد موافقات هنا");

    public static LocalText EmptyText { get; } = new(
        "Reception records them at registration and renewal; staff acknowledgements are recorded here.",
        "يسجّلها الاستقبال عند التسجيل والتجديد، وتُسجَّل إقرارات الموظفين من هنا.");

    public static LocalText PickTitle { get; } = new("Pick an acceptance", "اختر موافقة");

    public static LocalText PickText { get; } = new("Its details, signature and print show here.", "تظهر تفاصيلها وتوقيعها وطباعتها هنا.");

    public static LocalText FactWhen { get; } = new("When", "متى");

    public static LocalText FactHow { get; } = new("How", "كيف");

    public static LocalText FactLanguage { get; } = new("Language", "اللغة");

    public static LocalText FactStation { get; } = new("Recorded on", "سُجّلت على");

    public static LocalText FactBy { get; } = new("Recorded by", "سجّلها");

    public static LocalText Signature { get; } = new("Signature", "التوقيع");

    public static LocalText NoSignature { get; } = new("No signature was drawn (none is needed).", "لم يُرسم توقيع (غير مطلوب).");

    public static LocalText NotYet { get; } = new("Not yet", "ليس بعد");

    public static LocalText AcceptedOn { get; } = new("{0} on {1}", "{0} في {1}");

    public static LocalText OlderOn { get; } = new("Older: {0} on {1}", "سابق: {0} في {1}");

    public static LocalText Acknowledgements { get; } = new("Policies acknowledged", "السياسات التي أقرّ بها");

    public static LocalText StaffDocumentsTitle { get; } = new("{0}: contracts and documents", "{0}: العقود والوثائق");

    public static LocalText RecordAcknowledgement { get; } = new("Record acknowledgement", "تسجيل إقرار");

    public static LocalText RecordTitle { get; } = new("Staff acknowledgement", "إقرار موظف");

    public static LocalText RecordMessage { get; } = new(
        "Records that the staff member read and acknowledged the document's current version. A signature is optional.",
        "يسجّل أن الموظف قرأ الإصدار الحالي من الوثيقة وأقرّ به. التوقيع اختياري.");

    public static LocalText FieldStaff { get; } = new("Staff member", "الموظف");

    public static LocalText FieldDocument { get; } = new("Document", "الوثيقة");

    public static LocalText SignatureOptional { get; } = new("Signature (optional)", "التوقيع (اختياري)");

    public static LocalText Record { get; } = new("Record", "تسجيل");

    public static LocalText Recorded { get; } = new("Acknowledgement recorded.", "سُجّل الإقرار.");
}
