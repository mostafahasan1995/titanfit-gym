using System.Net;
using System.Net.Http;
using Gym.Client;

namespace Gym.UI;

/// <summary>Turns an error from the API into a short message for the staff, in their language.</summary>
public static class ErrorText
{
    public static LocalText CannotReachServer { get; } = new(
        "Cannot reach the server. Check the network and the server PC.",
        "تعذّر الوصول إلى الخادم. تحقّق من الشبكة وجهاز الخادم.");

    public static LocalText TimedOut { get; } = new("The server took too long to answer.", "تأخر الخادم في الرد.");

    public static LocalText NotAllowed { get; } = new("You are not allowed to do this.", "ليست لديك صلاحية لهذا الإجراء.");

    public static LocalText NotFound { get; } = new("Not found. It may have been removed.", "غير موجود. ربما تمت إزالته.");

    public static LocalText Unexpected { get; } = new("Something went wrong: {0}", "حدث خطأ: {0}");

    public static LocalText InsufficientStock { get; } = new("Not enough stock.", "الكمية في المخزون غير كافية.");

    public static LocalText DuplicateNationalNo { get; } = new("A member with this national number already exists.", "يوجد مشترك بهذا الرقم الوطني.");

    public static LocalText DuplicateUsername { get; } = new("This username is already taken.", "اسم المستخدم مستخدم من قبل.");

    public static LocalText DuplicateBarcode { get; } = new("Another item has this barcode.", "يوجد صنف آخر بهذا الباركود.");

    public static LocalText NotAPrivateTrainer { get; } = new("This member is not a private trainer.", "هذا المشترك ليس مدربًا خاصًا.");

    public static LocalText WrongPassword { get; } = new("The current password is not right.", "كلمة المرور الحالية غير صحيحة.");

    public static LocalText CashTooLow { get; } = new("The cash received is less than the amount due.", "المبلغ المستلم أقل من المبلغ المطلوب.");

    public static LocalText EmptySale { get; } = new("Add at least one item.", "أضف صنفًا واحدًا على الأقل.");

    public static LocalText NoExchangeRate { get; } = new(
        "No exchange rate has been entered yet: take the payment in US dollars.",
        "لم يُدخَل سعر صرف بعد: اقبض المبلغ بالدولار.");

    public static LocalText InvalidExchangeRate { get; } = new(
        "Enter the exchange rate as the pounds for 1 dollar (more than 0).",
        "أدخل سعر الصرف بالليرة لكل 1 دولار (أكثر من 0).");

    public static LocalText ExchangeRateNotFound { get; } = new(
        "The exchange rate changed. Check the amount and try again.",
        "تغيّر سعر الصرف. تحقّق من المبلغ وأعد المحاولة.");

    public static LocalText ExchangeRateRequired { get; } = new(
        "Enter the exchange rate (pounds for 1 dollar) to convert the prices.",
        "أدخل سعر الصرف (الليرات لكل 1 دولار) لتحويل الأسعار.");

    public static LocalText CurrencyChanged { get; } = new(
        "The currency of the prices was changed meanwhile. The screen was loaded again: check and try again.",
        "تغيّرت عملة الأسعار في هذه الأثناء. أعيد تحميل الشاشة: تحقّق وأعد المحاولة.");

    public static LocalText CurrencyUnchanged { get; } = new("The prices are already in this currency.", "الأسعار بهذه العملة أصلًا.");

    public static LocalText PricesChanged { get; } = new(
        "The prices were just converted to another currency. Check the order and charge again.",
        "حُوّلت الأسعار للتو إلى عملة أخرى. تحقّق من الطلب ثم أعد القبض.");

    public static LocalText PageFailed { get; } = new("This screen could not load: {0}", "تعذّر تحميل هذه الشاشة: {0}");

    public static LocalText NeedsServer { get; } = new(
        "This needs the server, and it cannot be reached now. The rest works on this PC.",
        "هذا الإجراء يحتاج الخادم، ولا يمكن الوصول إليه الآن. باقي العمل يتم على هذا الجهاز.");

    public static LocalText MemberNotFound { get; } = new("This member does not exist (any more).", "هذا المشترك غير موجود.");

    public static LocalText ProductInactive { get; } = new("This item is not for sale.", "هذا الصنف غير متاح للبيع.");

    private static readonly Dictionary<string, LocalText> ByCode = new(StringComparer.Ordinal)
    {
        ["invalid_login"] = CommonText.WrongLogin,
        ["insufficient_stock"] = InsufficientStock,
        ["duplicate_national_no"] = DuplicateNationalNo,
        ["duplicate_username"] = DuplicateUsername,
        ["duplicate_barcode"] = DuplicateBarcode,
        ["not_a_private_trainer"] = NotAPrivateTrainer,
        ["wrong_password"] = WrongPassword,
        ["cash_received_too_low"] = CashTooLow,
        ["empty_sale"] = EmptySale,
        ["no_exchange_rate"] = NoExchangeRate,
        ["invalid_exchange_rate"] = InvalidExchangeRate,
        ["exchange_rate_not_found"] = ExchangeRateNotFound,
        ["exchange_rate_required"] = ExchangeRateRequired,
        ["currency_changed"] = CurrencyChanged,
        ["currency_unchanged"] = CurrencyUnchanged,
        ["prices_changed"] = PricesChanged,
        ["offline"] = NeedsServer,
        ["offline_login_unavailable"] = SyncText.OfflineLoginUnavailable,
        ["shift_close_offline"] = SyncText.ShiftCloseOffline,
        ["shift_close_pending"] = SyncText.ShiftClosePendingShort,
        ["member_not_found"] = MemberNotFound,
        ["product_inactive"] = ProductInactive,
    };

    /// <summary>The message for <paramref name="error"/> in <paramref name="language"/>.</summary>
    public static string Describe(Exception error, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error switch
        {
            GymApiException { Code: { } code } when ByCode.TryGetValue(code, out var text) => text.For(language),
            GymApiException { StatusCode: HttpStatusCode.Forbidden } => NotAllowed.For(language),
            GymApiException { StatusCode: HttpStatusCode.NotFound } => NotFound.For(language),
            GymApiException { StatusCode: HttpStatusCode.Unauthorized } => CommonText.SessionExpired.For(language),
            GymApiException api => api.Message,
            HttpRequestException => CannotReachServer.For(language),
            TaskCanceledException or TimeoutException => TimedOut.For(language),
            _ => Unexpected.Format(language, error.Message),
        };
    }

    /// <summary>
    /// v0.8 part 4: true when the error only means the server cannot be reached now (no answer, a time-out, the station's
    /// <c>offline</c>, a gateway error while it restarts), not that the server refused or failed. <paramref name="ct"/>: a
    /// cancellation of the caller's own is not one.
    /// </summary>
    public static bool IsConnectionFailure(Exception error, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error switch
        {
            GymApiException { Code: "offline" } => true,
            GymApiException { StatusCode: HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout } => true,
            GymApiException { StatusCode: HttpStatusCode.ServiceUnavailable, Code: null } => true,
            GymApiException => false,
            HttpRequestException or TimeoutException or System.Net.Sockets.SocketException or System.IO.IOException => true,
            OperationCanceledException => !ct.IsCancellationRequested,
            _ => false,
        };
    }

    /// <summary>True when the error only means "not logged in any more" (the shell already goes back to the login).</summary>
    public static bool IsSessionExpired(Exception error) =>
        error is GymApiException { StatusCode: HttpStatusCode.Unauthorized };
}
