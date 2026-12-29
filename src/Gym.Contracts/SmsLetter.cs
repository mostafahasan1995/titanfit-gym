using System.Globalization;

namespace Gym.Contracts;

/// <summary>
/// The letter to Syriatel with the texts to approve, printed on the gym's paper to be stamped and signed. The same on the server
/// and in the sample; always in Arabic, as it goes to Syriatel.
/// </summary>
public static class SmsLetter
{
    public static DocumentPrintDto Print(
        DocumentGymInfo gym, string? sender, IReadOnlyList<SmsTemplateDto> templates, DateOnly today, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(gym);
        ArgumentNullException.ThrowIfNull(templates);
        var name = string.IsNullOrWhiteSpace(gym.LegalName) ? gym.Name : gym.LegalName;
        var intro = "السادة شركة سيريتل المحترمين،\n"
            + $"نرجو اعتماد القوالب التالية لإرسالها برسائل نصية قصيرة إلى مشتركي {name}"
            + (string.IsNullOrWhiteSpace(sender) ? "." : $" باسم المرسل **{sender}**.")
            + "\nالأرقام بين قوسين هي الأجزاء المتغيرة في كل رسالة.";
        List<DocumentSection> sections = [new("طلب اعتماد قوالب رسائل", intro)];
        sections.AddRange(templates.Select(t => new DocumentSection(
            t.Name,
            string.Join('\n', new[] { t.Text.ReplaceLineEndings(" ") }.Concat(SmsText.Blanks(t.Text).Select(n =>
                string.Create(CultureInfo.InvariantCulture, $"- ({n}): {BlankName(t.Blanks.FirstOrDefault(b => b.Number == n))}")))))));
        return DocumentRender.Print(new DocumentPrintInput(
            "sms-letter", "كتاب اعتماد قوالب الرسائل", DocumentLanguage.Ar, gym, sections,
            [new PrintSignatureDto(DocumentRender.Roles.Employer, "التوقيع والختم", gym.Manager)],
            SmsText.Date(today), gym.Name + " · كتاب اعتماد قوالب الرسائل", true, null, nowUtc));
    }

    private static string BlankName(SmsBlankDef? blank) => blank?.Source switch
    {
        SmsBlank.FirstName => "الاسم الأول للمشترك",
        SmsBlank.FullName => "الاسم الكامل للمشترك",
        SmsBlank.Plan => "مدة الاشتراك",
        SmsBlank.StartDate => "تاريخ بداية الاشتراك",
        SmsBlank.EndDate => "تاريخ نهاية الاشتراك",
        SmsBlank.DaysLeft => "عدد الأيام المتبقية",
        SmsBlank.GymName => "اسم النادي",
        _ => string.IsNullOrWhiteSpace(blank?.Label) ? "نص يُكتب عند الإرسال" : blank.Label,
    };
}
