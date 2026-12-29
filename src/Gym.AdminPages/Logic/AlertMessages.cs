using System.Globalization;
using System.Net;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// The admin's alerts from the stations (Dashboard) and the member change log (Members), as staff messages in English and
/// Arabic (docs/PLAN.md, "Local-first storage and sync": the owner's conflict rules).
/// </summary>
public static class AlertMessages
{
    public static LocalText BannerTitle { get; } = new("{0} alerts from the stations", "{0} تنبيهات من المحطات");

    public static LocalText BannerOne { get; } = new("1 alert from the stations", "تنبيه واحد من المحطات");

    public static LocalText ShowAlerts { get; } = new("Show alerts", "عرض التنبيهات");

    public static LocalText AlertsTitle { get; } = new("Alerts from the stations", "تنبيهات من المحطات");

    public static LocalText AlertsText { get; } = new(
        "Things the server decided while syncing the Reception and Cafeteria PCs. Check each one, then mark it as seen.",
        "أمور قرّرها الخادم أثناء مزامنة أجهزة الاستقبال والكافتيريا. راجع كل واحد منها ثم علّمه كمقروء.");

    public static LocalText NoAlerts { get; } = new("No alerts.", "لا توجد تنبيهات.");

    public static LocalText Seen { get; } = new("Seen", "تمت المراجعة");

    public static LocalText RenewedTwiceTitle { get; } = new("Renewed on two PCs: {0}", "تجديد على جهازين: {0}");

    public static LocalText RenewedTwiceText { get; } = new(
        "Both payments count. The later one starts on {0} (the PC showed {1}).",
        "تُحتسب الدفعتان. الفترة اللاحقة تبدأ في {0} (أظهر الجهاز {1}).");

    public static LocalText EditConflictTitle { get; } = new("Edited on two PCs: {0}", "تعديل على جهازين: {0}");

    public static LocalText EditConflictText { get; } = new(
        "The last edit is kept; the other one is in the member's change log (Members > Change log).",
        "تم الإبقاء على آخر تعديل؛ التعديل الآخر في سجل تغييرات المشترك (المشتركون > سجل التغييرات).");

    public static LocalText NegativeStockTitle { get; } = new("Stock below zero: {0}", "مخزون تحت الصفر: {0}");

    public static LocalText NegativeStockText { get; } = new(
        "Sales made offline on two tills sold more than there was (stock {0}). Count it and correct the stock.",
        "مبيعات دون اتصال على صندوقين باعت أكثر من الموجود (المخزون {0}). عُدّ الكمية وصحّح المخزون.");

    public static LocalText RejectedTitle { get; } = new("Refused from {0}: {1}", "مرفوض من {0}: {1}");

    public static LocalText QrReplacedTitle { get; } = new("New QR code: {0}", "رمز QR جديد: {0}");

    public static LocalText QrReplacedText { get; } = new(
        "The QR code made offline was already in use: the member got a new one. Give him the new QR (Reception > Members).",
        "رمز QR الذي أُنشئ دون اتصال كان مستخدمًا: حصل المشترك على رمز جديد. أعطه الرمز الجديد (الاستقبال > المشتركون).");

    /// <summary>0 = the month (yyyy-MM).</summary>
    public static LocalText ClosedMonthTitle { get; } = new("Late work in a closed month: {0}", "عمل متأخر في شهر مغلق: {0}");

    /// <summary>0 = what was done, 1 = by whom.</summary>
    public static LocalText ClosedMonthText { get; } = new(
        "{0} by {1}, made without a connection, arrived after the month was closed. It was recorded; the month's figures changed.",
        "{0} من {1}: عمل تمّ دون اتصال ووصل بعد إغلاق الشهر. سُجّل، وتغيّرت أرقام الشهر.");

    public static LocalText LateSalesTitle { get; } = new(
        "Offline sales arrived after the shift was closed: {0}", "وصلت مبيعات دون اتصال بعد إغلاق الوردية: {0}");

    public static LocalText LateSalesText { get; } = new(
        "Till {0}: {1} sales, total {2}, made offline while the shift was open, came in after it was closed. They are recorded, in no shift; the count of the box already had their cash.",
        "الصندوق {0}: {1} مبيعات بمجموع {2}، تمّت دون اتصال أثناء الوردية ووصلت بعد إغلاقها. سُجّلت خارج أي وردية، ونقديتها موجودة أصلاً في جرد الصندوق.");

    /// <summary>0 = the box.</summary>
    public static LocalText CashAfterCountTitle { get; } = new("Cash arrived after the count: {0}", "وصلت نقدية بعد الجرد: {0}");

    /// <summary>0 = the station, 1 = the amount, 2 = when the box was counted.</summary>
    public static LocalText CashAfterCountText { get; } = new(
        "{0}: {1}, made without a connection before the count of {2}, came in after it. The counted cash already had it, so the box still holds what was counted.",
        "{0}: مبلغ {1} سُجّل دون اتصال قبل جرد {2} ووصل بعده. النقد المجرود يشمله أصلاً، لذلك بقي رصيد الصندوق كما جُرد.");

    /// <summary>0 = the staff member.</summary>
    public static LocalText BoxReplacedTitle { get; } = new("Another cash box was used: {0}", "استُخدم صندوق آخر: {0}");

    /// <summary>0 = the station, 1 = the box asked for, 2 = the box used.</summary>
    public static LocalText BoxReplacedText { get; } = new(
        "{0} asked for the box \"{1}\", which this login may not use. The money was recorded in \"{2}\".",
        "{0}: طُلب الصندوق «{1}» وهذا الحساب غير مسموح له به. سُجّل المبلغ في «{2}».");

    public static LocalText OtherTitle { get; } = new("Alert: {0}", "تنبيه: {0}");

    public static LocalText Where { get; } = new("{0} · {1} · {2}", "{0} · {1} · {2}");

    // The member change log

    public static LocalText ChangeLog { get; } = new("Change log", "سجل التغييرات");

    public static LocalText ChangeLogTitle { get; } = new("Change log: {0}", "سجل التغييرات: {0}");

    public static LocalText ChangeLogText { get; } = new(
        "Every edit of this member's data. When two PCs edit the same member, the last edit wins and the other stays here.",
        "كل تعديل على بيانات هذا المشترك. عند تعديل المشترك نفسه على جهازين يُعتمد آخر تعديل ويبقى الآخر هنا.");

    public static LocalText NoChanges { get; } = new("No edits yet.", "لا توجد تعديلات بعد.");

    public static LocalText OutcomeApplied { get; } = new("Applied", "مُعتمد");

    public static LocalText OutcomeOverwritten { get; } = new("Replaced by a later edit", "استُبدل بتعديل لاحق");

    public static LocalText OutcomeOverridden { get; } = new("Not applied: a later edit came first", "لم يُعتمد: سبقه تعديل لاحق");

    public static LocalText RenewalStartTitle { get; } = new("Renewal: the start day was chosen", "تجديد: اختيار يوم البداية");

    public static LocalText RenewalStartText { get; } = new(
        "Started on {0} instead of {1} · days attended without paying: {2}",
        "بدأ في {0} بدل {1} · أيام الدوام بلا دفع: {2}");

    public static LocalText NoFieldChanged { get; } = new("No field changed", "لم يتغير أي حقل");

    public static LocalText FieldFirstName { get; } = new("First name", "الاسم");

    public static LocalText FieldFatherName { get; } = new("Father's name", "اسم الأب");

    public static LocalText FieldLastName { get; } = new("Surname", "النسبة");

    public static LocalText FieldMotherName { get; } = new("Mother's name", "اسم الأم");

    public static LocalText FieldBirthDate { get; } = new("Birth date", "تاريخ الولادة");

    public static LocalText FieldBirthPlace { get; } = new("Birth place", "مكان الولادة");

    public static LocalText FieldNationalNo { get; } = new("National number", "الرقم الوطني");

    public static LocalText FieldPhone { get; } = new("Phone", "الهاتف");

    public static LocalText FieldNotes { get; } = new("Notes", "ملاحظات");

    public static LocalText FieldType { get; } = new("Type", "النوع");

    /// <summary>The title and the explanation of an alert in <paramref name="language"/>.</summary>
    public static (string Title, string Text) Describe(AlertDto alert, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(alert);
        var member = alert.MemberName is { } name
            ? (alert.MemberNo is > 0 ? $"{name} (#{alert.MemberNo.Value.ToString("D5", CultureInfo.InvariantCulture)})" : name)
            : "";
        var product = (language == AppLanguage.Arabic ? alert.ProductNameAr : alert.ProductNameEn) ?? "";
        var details = Details(alert.Detail);
        switch (alert.Kind)
        {
            case AlertKinds.RenewedTwice:
                return (RenewedTwiceTitle.Format(language, member),
                    RenewedTwiceText.Format(language, Day(details.GetValueOrDefault("start"), language), Day(details.GetValueOrDefault("shown"), language)));
            case AlertKinds.MemberEditConflict:
                return (EditConflictTitle.Format(language, member), EditConflictText.For(language));
            case AlertKinds.NegativeStock:
                return (NegativeStockTitle.Format(language, product), NegativeStockText.Format(language, details.GetValueOrDefault("stock") ?? "?"));
            case AlertKinds.QrCodeReplaced:
                return (QrReplacedTitle.Format(language, member), QrReplacedText.For(language));
            case AlertKinds.SalesAfterShiftClose:
            {
                var count = int.TryParse(details.GetValueOrDefault("count"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
                var total = decimal.TryParse(details.GetValueOrDefault("total"), NumberStyles.Number, CultureInfo.InvariantCulture, out var sum) ? sum : 0m;
                var currency = Enum.TryParse<Currency>(details.GetValueOrDefault("currency"), out var c) ? c : Currency.Usd;
                var till = alert.Station ?? "?";
                if (language == AppLanguage.Arabic && !BidiText.HasRtl(till))
                {
                    till = BidiText.Ltr(till);
                }

                return (LateSalesTitle.Format(language, alert.StaffName ?? "?"),
                    LateSalesText.Format(language, till, count.ToString(CultureInfo.InvariantCulture), Money.Format(currency, total, language)));
            }
            case AlertKinds.CashAfterCount:
            {
                var amount = decimal.TryParse(details.GetValueOrDefault("amount"), NumberStyles.Number, CultureInfo.InvariantCulture, out var late) ? late : 0m;
                var currency = Enum.TryParse<Currency>(details.GetValueOrDefault("currency"), out var c) ? c : Currency.Usd;
                var counted = DateTime.TryParse(
                    details.GetValueOrDefault("counted"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at)
                    ? DateText.DateAndTime(at, language)
                    : "?";
                return (CashAfterCountTitle.Format(language, BoxName(details, "box", language)),
                    CashAfterCountText.Format(language, StationOf(alert, language), Money.Format(currency, amount, language), counted));
            }
            case AlertKinds.CashBoxReplaced:
                return (BoxReplacedTitle.Format(language, alert.StaffName ?? "?"),
                    BoxReplacedText.Format(language, StationOf(alert, language), BoxName(details, "box", language), BoxName(details, "used", language)));
            case AlertKinds.LateInClosedMonth:
                return (ClosedMonthTitle.Format(language, details.GetValueOrDefault("month") ?? "?"),
                    ClosedMonthText.Format(language, SyncText.KindLabel(alert.OpKind).For(language), alert.StaffName ?? "?"));
            case AlertKinds.OperationRejected:
                var what = SyncText.KindLabel(alert.OpKind).For(language);
                var error = SyncText.Refusal(alert.Code, alert.Detail, language);
                // A station name such as "Reception 2" stays left to right inside the Arabic sentence.
                var station = alert.Station ?? "?";
                if (language == AppLanguage.Arabic && !BidiText.HasRtl(station))
                {
                    station = BidiText.Ltr(station);
                }

                return (RejectedTitle.Format(language, station, what), string.IsNullOrEmpty(member) ? error : $"{member} · {error}");
            default:
                return (OtherTitle.Format(language, alert.Kind), alert.Detail ?? "");
        }
    }

    private static string BoxName(IReadOnlyDictionary<string, string> details, string key, AppLanguage language) =>
        details.GetValueOrDefault(language == AppLanguage.Arabic ? key + "Ar" : key) ?? details.GetValueOrDefault(key) ?? "?";

    /// <summary>A station name such as "Cafeteria 2" stays left to right inside an Arabic sentence.</summary>
    private static string StationOf(AlertDto alert, AppLanguage language)
    {
        var station = alert.Station ?? "?";
        return language == AppLanguage.Arabic && !BidiText.HasRtl(station) ? BidiText.Ltr(station) : station;
    }

    /// <summary>"Reception 2 · Rana · 1 Dec 2026 10:15".</summary>
    public static string Origin(AlertDto alert, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(alert);
        return Where.Format(language, alert.Station ?? "", alert.StaffName ?? "", DateText.DateAndTime(alert.At, language));
    }

    public static string Outcome(string outcome, AppLanguage language) => outcome switch
    {
        "Overwritten" => OutcomeOverwritten.For(language),
        "Overridden" => OutcomeOverridden.For(language),
        _ => OutcomeApplied.For(language),
    };

    /// <summary>The fields an edit changed, "Phone: 0944… → 0955…" (or the values it set when there is no "before").</summary>
    public static IReadOnlyList<string> ChangedFields(MemberChangeDto change, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(change);
        string? YesNo(bool? value) => value is null ? null : (value.Value ? CommonText.Yes : CommonText.No).For(language);
        if (change.RenewalStart is { } start)
        {
            return
            [
                RenewalStartText.Format(
                    language, DateText.ShortDate(start.Start, language), DateText.ShortDate(start.Rule, language), NumberText.Format(start.UnpaidDays)),
            ];
        }

        var now = change.Values;
        var before = change.Previous;
        var fields = new (LocalText Label, string? After, string? Before)[]
        {
            (FieldFirstName, now.FirstName, before?.FirstName),
            (FieldFatherName, now.FatherName, before?.FatherName),
            (FieldLastName, now.LastName, before?.LastName),
            (FieldMotherName, now.MotherName, before?.MotherName),
            (FieldBirthDate, now.BirthDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), before?.BirthDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            (FieldBirthPlace, now.BirthPlace, before?.BirthPlace),
            (FieldNationalNo, now.NationalNo, before?.NationalNo),
            (FieldPhone, now.Phone, before?.Phone),
            (FieldNotes, now.Notes, before?.Notes),
            (FieldType, now.Type.ToString(), before?.Type.ToString()),
            (Pages.MessagesText.NoMessages, now.NoMessages is null ? null : YesNo(now.NoMessages), now.NoMessages is null ? null : YesNo(before?.NoMessages)),
        };
        // From the old value to the new one, in the reading direction (right to left in Arabic).
        var arrow = language == AppLanguage.Arabic ? "←" : "→";
        var lines = new List<string>();
        foreach (var (label, after, old) in fields)
        {
            if (before is null)
            {
                if (change.Outcome == "Overridden" && !string.IsNullOrEmpty(after))
                {
                    lines.Add($"{label.For(language)}: {after}");
                }
            }
            else if (!string.Equals(after ?? "", old ?? "", StringComparison.Ordinal))
            {
                lines.Add($"{label.For(language)}: {(string.IsNullOrEmpty(old) ? "—" : old)} {arrow} {(string.IsNullOrEmpty(after) ? "—" : after)}");
            }
        }

        return lines.Count > 0 ? lines : new List<string> { NoFieldChanged.For(language) };
    }

    private static Dictionary<string, string> Details(string? detail) =>
        (detail ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0], StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First()[1], StringComparer.Ordinal);

    private static string Day(string? isoDay, AppLanguage language) =>
        DateOnly.TryParseExact(isoDay, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? DateText.ShortDate(day, language)
            : "?";
}
