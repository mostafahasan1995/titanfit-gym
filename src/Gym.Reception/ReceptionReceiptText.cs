using Gym.UI;

namespace Gym.Reception;

/// <summary>The strings of the payment receipt (v0.8: a membership or private training payment, printed in Syrian pounds).</summary>
public static class ReceptionReceiptText
{
    public static LocalText PrintReceipt { get; } = new("Receipt", "الإيصال");

    public static LocalText PrintReceiptHint { get; } = new(
        "The receipt of the selected payment (or the latest one), as it prints: in Syrian pounds.",
        "إيصال الدفعة المحددة (أو آخر دفعة) كما يُطبع: بالليرة السورية.");

    public static LocalText DialogTitle { get; } = new("Payment receipt", "إيصال الدفع");

    public static LocalText DialogText { get; } = new(
        "As it prints: amounts in Syrian pounds at the rate of the day of the payment.",
        "كما يُطبع: المبالغ بالليرة السورية بسعر صرف يوم الدفع.");

    public static LocalText Print { get; } = new("Print", "طباعة");

    public static LocalText Printed { get; } = new("The receipt was sent to the printer.", "أُرسل الإيصال إلى الطابعة.");

    public static LocalText SampleNotPrinted { get; } = new("Sample data: nothing is printed.", "بيانات تجريبية: لا تتم الطباعة.");

    public static LocalText NoPayments { get; } = new("This member has no payment yet.", "لا توجد دفعات لهذا المشترك بعد.");

    public static LocalText TitleMembership { get; } = new("Membership receipt", "إيصال اشتراك");

    public static LocalText TitlePrivate { get; } = new("Private training receipt", "إيصال تدريب خاص");

    public static LocalText Number { get; } = new("Payment no.", "رقم الدفعة");

    public static LocalText NumberPending { get; } = new("Saved on this PC (offline)", "محفوظة على هذا الجهاز (دون اتصال)");

    public static LocalText Date { get; } = new("Date", "التاريخ");

    public static LocalText ReceivedBy { get; } = new("Received by", "استلمها");

    public static LocalText MemberNo { get; } = new("Member no.", "رقم المشترك");

    public static LocalText Membership { get; } = new("Membership · {0}", "اشتراك · {0}");

    public static LocalText PrivateTraining { get; } = new("Private training · {0}", "تدريب خاص · {0}");

    public static LocalText From { get; } = new("From", "من");

    public static LocalText To { get; } = new("To (inclusive)", "حتى (ضمنًا)");

    public static LocalText Total { get; } = new("Total", "المجموع");

    public static LocalText Payment { get; } = new("Payment", "الدفع");

    public static LocalText CashUsd { get; } = new("Cash, US dollars", "نقدًا بالدولار");

    public static LocalText CashSyp { get; } = new("Cash, Syrian pounds", "نقدًا بالليرة السورية");

    public static LocalText Thanks { get; } = new("Thank you, see you at the gym", "شكرًا لكم، نراكم في النادي");
}
