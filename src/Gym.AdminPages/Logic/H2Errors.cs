using Gym.Client;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>The messages for the server's H2 error codes (permissions, soft delete, lists, pay rules, custom fields).</summary>
public static class H2Errors
{
    public static LocalText AdministratorHasAll { get; } = new(
        "The Administrator position always has every permission.", "وظيفة المدير لها كل الصلاحيات دائمًا.");

    public static LocalText InvalidPermission { get; } = new(
        "A permission is not known to the server. Open the page again.", "إحدى الصلاحيات غير معروفة لدى الخادم. افتح الصفحة من جديد.");

    public static LocalText BuiltInType { get; } = new(
        "A built-in row keeps its rules: it can be renamed, but not changed in this way.", "السطر المدمج يحتفظ بقواعده: يمكن تغيير اسمه فقط.");

    public static LocalText InvalidPayRule { get; } = new(
        "Check the rule: an amount above 0 or a percent up to 100, who it is for, and the months.",
        "تحقّق من القاعدة: مبلغ أكبر من 0 أو نسبة حتى 100، ولمن هي، والأشهر.");

    public static LocalText InvalidCustomField { get; } = new(
        "Check the field: both labels, and at least one choice for a choice field. Members and staff fields cannot be swapped.",
        "تحقّق من الحقل: الاسمان، وخيار واحد على الأقل لحقل الاختيار. لا يمكن تحويل حقل المشتركين إلى حقل موظفين.");

    public static LocalText InvalidFieldValue { get; } = new(
        "A field value does not fit its kind (a number, a date or one of its choices).", "قيمة أحد الحقول لا تناسب نوعه (رقم أو تاريخ أو أحد خياراته).");

    public static LocalText NotFound { get; } = new("It was removed meanwhile. Open the page again.", "تم حذفه في هذه الأثناء. افتح الصفحة من جديد.");

    public static LocalText PaymentMethodNotFound { get; } = new(
        "That payment method no longer exists. Choose another one.", "طريقة الدفع هذه لم تعد موجودة. اختر غيرها.");

    private static readonly Dictionary<string, LocalText> ByCode = new(StringComparer.Ordinal)
    {
        ["administrator_has_all"] = AdministratorHasAll,
        ["invalid_permission"] = InvalidPermission,
        ["built_in_type"] = BuiltInType,
        ["invalid_pay_rule"] = InvalidPayRule,
        ["invalid_custom_field"] = InvalidCustomField,
        ["invalid_field_value"] = InvalidFieldValue,
        ["payment_method_not_found"] = PaymentMethodNotFound,
        ["pay_item_type_not_found"] = NotFound,
        ["leave_type_not_found"] = NotFound,
        ["custom_field_not_found"] = NotFound,
        ["pay_rule_not_found"] = NotFound,
    };

    /// <summary>An H2 code's message, else the finance and Admin ones, else the shared ones.</summary>
    public static string Describe(Exception error, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error is GymApiException { Code: { } code } && ByCode.TryGetValue(code, out var text)
            ? text.For(language)
            : FinanceForms.Describe(error, language);
    }
}
