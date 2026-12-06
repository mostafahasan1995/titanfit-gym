using System.Globalization;
using System.Net;
using System.Text;

namespace Gym.Contracts;

/// <summary>What a document is printed from: the filled sections and the page details.</summary>
public sealed record DocumentPrintInput(
    string Code,
    string Title,
    DocumentLanguage Language,
    DocumentGymInfo Gym,
    IReadOnlyList<DocumentSection> Sections,
    IReadOnlyList<PrintSignatureDto> Signatures,
    string? Reference,
    string FooterText,
    bool Logo,
    string? Watermark,
    DateTime GeneratedAt);

/// <summary>
/// Builds the print model of a document (H3) and its archive files (HTML, plain text), the same on the server, the stations
/// and the sample. A body's lines are paragraphs; a line starting with "- " (or "• ") is a bullet; <c>**text**</c> is bold;
/// blank lines only separate.
/// </summary>
public static class DocumentRender
{
    /// <summary>The blocks of a section body.</summary>
    public static IReadOnlyList<PrintBlockDto> Blocks(string? body)
    {
        var blocks = new List<PrintBlockDto>();
        foreach (var raw in (body ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("• ", StringComparison.Ordinal))
            {
                blocks.Add(new PrintBlockDto(PrintBlockKind.Bullet, Runs(line[2..].TrimStart())));
            }
            else
            {
                blocks.Add(new PrintBlockDto(PrintBlockKind.Paragraph, Runs(line)));
            }
        }

        return blocks;
    }

    /// <summary>The runs of a line: the text between pairs of <c>**</c> is bold; a <c>**</c> without its pair stays as text.</summary>
    public static IReadOnlyList<PrintRunDto> Runs(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var parts = line.Split("**");
        var runs = new List<PrintRunDto>();
        var closed = parts.Length % 2 == 1; // an even count of markers
        for (var i = 0; i < parts.Length; i++)
        {
            var bold = i % 2 == 1;
            var text = parts[i];
            if (!closed && i == parts.Length - 1 && bold)
            {
                // The last marker has no pair: keep it as written, not bold.
                text = "**" + text;
                bold = false;
            }

            if (text.Length == 0)
            {
                continue;
            }

            if (runs.Count > 0 && runs[^1].Bold == bold)
            {
                runs[^1] = runs[^1] with { Text = runs[^1].Text + text };
            }
            else
            {
                runs.Add(new PrintRunDto(text, bold));
            }
        }

        return runs;
    }

    /// <summary>The print model of filled sections (numbered from 1).</summary>
    public static DocumentPrintDto Print(DocumentPrintInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var ar = input.Language == DocumentLanguage.Ar;
        var gym = input.Gym;
        var header = new PrintHeaderDto(
            gym.Name, string.IsNullOrWhiteSpace(gym.LegalName) ? null : gym.LegalName, gym.Address, gym.Phone, gym.RegistrationNo, input.Logo, input.Reference);
        var sections = input.Sections
            .Select((s, i) => new PrintSectionDto(i + 1, s.Title, Blocks(s.Body)))
            .ToList();
        return new DocumentPrintDto(
            input.Code,
            input.Title,
            input.Language,
            ar,
            header,
            sections,
            input.Signatures,
            new PrintFooterDto(input.FooterText, ar ? "صفحة {page} من {pages}" : "Page {page} of {pages}"),
            input.Watermark,
            input.GeneratedAt);
    }

    /// <summary>The label of a signature box and the words around it, in the document's language.</summary>
    public static string Label(string key, DocumentLanguage language)
    {
        var ar = language == DocumentLanguage.Ar;
        return key switch
        {
            Roles.Employee => ar ? "الموظف (الطرف الثاني)" : "Employee (second party)",
            Roles.Employer => ar ? "عن صاحب العمل (الطرف الأول)" : "For the employer (first party)",
            Roles.Member => ar ? "المشترك" : "Member",
            Roles.Staff => ar ? "الموظف" : "Employee",
            "signature" => ar ? "التوقيع" : "Signature",
            "date" => ar ? "التاريخ" : "Date",
            "name" => ar ? "الاسم" : "Name",
            "paper" => ar ? "وُقّع على الورق بتاريخ" : "Signed on paper on",
            "draft" => ar ? "مسودة" : "DRAFT",
            "version" => ar ? "الإصدار" : "Version",
            "contract" => ar ? "عقد رقم" : "Contract no.",
            "registration" => ar ? "سجل تجاري" : "Reg. no.",
            "phone" => ar ? "هاتف" : "Phone",
            _ => key,
        };
    }

    /// <summary>
    /// The signature boxes of a template's print: an employment contract has the employee and the employer; any other
    /// document the subject's (member or staff member, with the acceptance's image and day), or a blank one by its audience.
    /// </summary>
    public static IReadOnlyList<PrintSignatureDto> SignaturesFor(
        string code, DocumentAudience audience, DocumentContext context, DocumentLanguage language, byte[]? image = null, DateOnly? signedOn = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (code == DocumentCodes.EmploymentContract)
        {
            return ContractSignatures(context, language, null, null, null, false);
        }

        if (context.Member is { } member)
        {
            return [new(Roles.Member, Label(Roles.Member, language), member.Name, image, signedOn)];
        }

        if (context.Staff is { } staff)
        {
            return [new(Roles.Staff, Label(Roles.Staff, language), staff.Name, image, signedOn)];
        }

        return audience switch
        {
            DocumentAudience.Members => [new(Roles.Member, Label(Roles.Member, language), null)],
            DocumentAudience.Staff => [new(Roles.Staff, Label(Roles.Staff, language), null)],
            _ => [],
        };
    }

    /// <summary>The two boxes of a contract: the employee and the employer (the manager), with the images drawn and the day signed.</summary>
    public static IReadOnlyList<PrintSignatureDto> ContractSignatures(
        DocumentContext context, DocumentLanguage language, byte[]? employee, byte[]? employer, DateOnly? signedOn, bool onPaper)
    {
        ArgumentNullException.ThrowIfNull(context);
        return
        [
            new(Roles.Employee, Label(Roles.Employee, language), context.Staff?.Name, employee, signedOn, onPaper),
            new(Roles.Employer, Label(Roles.Employer, language), context.Gym.Manager, employer, signedOn, onPaper),
        ];
    }

    /// <summary>The roles of the signature boxes.</summary>
    public static class Roles
    {
        public const string Employee = "employee";
        public const string Employer = "employer";
        public const string Member = "member";
        public const string Staff = "staff";
    }

    /// <summary>A standalone HTML page of the document (A4, right to left for Arabic; signature images inline).</summary>
    public static string Html(DocumentPrintDto print)
    {
        ArgumentNullException.ThrowIfNull(print);
        var lang = print.Language == DocumentLanguage.Ar ? "ar" : "en";
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html>\n<html lang=\"").Append(lang).Append("\" dir=\"").Append(print.RightToLeft ? "rtl" : "ltr").Append("\">\n<head>\n<meta charset=\"utf-8\">\n<title>")
            .Append(E(print.Title)).Append("</title>\n<style>\n")
            .Append("@page { size: A4; margin: 18mm 16mm; }\n")
            .Append("body { font-family: 'Segoe UI', Tahoma, Arial, sans-serif; font-size: 11pt; line-height: 1.6; color: #111; margin: 0; }\n")
            .Append("header { border-bottom: 2px solid #0F2731; padding-bottom: 6pt; margin-bottom: 12pt; }\n")
            .Append("header .gym { font-size: 14pt; font-weight: bold; } header .meta { font-size: 9pt; color: #444; }\n")
            .Append("h1 { font-size: 17pt; margin: 6pt 0 10pt; } h2 { font-size: 12pt; margin: 12pt 0 4pt; }\n")
            .Append("p { margin: 0 0 5pt; } ul { margin: 0 0 6pt; padding-inline-start: 18pt; }\n")
            .Append(".signatures { display: flex; gap: 24pt; margin-top: 28pt; } .signatures > div { flex: 1; border-top: 1px solid #333; padding-top: 6pt; min-height: 70pt; }\n")
            .Append(".signatures img { max-height: 60pt; max-width: 100%; } .watermark { color: #b00; font-weight: bold; letter-spacing: 2pt; }\n")
            .Append("footer { margin-top: 24pt; border-top: 1px solid #ccc; font-size: 8.5pt; color: #555; padding-top: 4pt; }\n")
            .Append("</style>\n</head>\n<body>\n<header>\n<div class=\"gym\">").Append(E(print.Header.LegalName ?? print.Header.GymName)).Append("</div>\n");
        var meta = new[]
            {
                print.Header.Address,
                print.Header.Phone is { Length: > 0 } phone ? Label("phone", print.Language) + ": " + phone : null,
                print.Header.RegistrationNo is { Length: > 0 } reg ? Label("registration", print.Language) + ": " + reg : null,
                print.Header.Reference,
            }
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .ToList();
        if (meta.Count > 0)
        {
            html.Append("<div class=\"meta\">").Append(E(string.Join(" · ", meta))).Append("</div>\n");
        }

        html.Append("</header>\n");
        if (print.Watermark is { Length: > 0 } watermark)
        {
            html.Append("<div class=\"watermark\">").Append(E(watermark)).Append("</div>\n");
        }

        html.Append("<h1>").Append(E(print.Title)).Append("</h1>\n");
        foreach (var section in print.Sections)
        {
            html.Append("<section>\n<h2>").Append(section.Number.ToString(CultureInfo.InvariantCulture)).Append(". ").Append(E(section.Title)).Append("</h2>\n");
            var inList = false;
            foreach (var block in section.Blocks)
            {
                if (block.Kind == PrintBlockKind.Bullet && !inList)
                {
                    html.Append("<ul>\n");
                    inList = true;
                }
                else if (block.Kind != PrintBlockKind.Bullet && inList)
                {
                    html.Append("</ul>\n");
                    inList = false;
                }

                html.Append(block.Kind == PrintBlockKind.Bullet ? "<li>" : "<p>").Append(RunsHtml(block.Runs)).Append(block.Kind == PrintBlockKind.Bullet ? "</li>\n" : "</p>\n");
            }

            if (inList)
            {
                html.Append("</ul>\n");
            }

            html.Append("</section>\n");
        }

        if (print.Signatures.Count > 0)
        {
            html.Append("<div class=\"signatures\">\n");
            foreach (var signature in print.Signatures)
            {
                html.Append("<div><strong>").Append(E(signature.Label)).Append("</strong><br>");
                if (signature.Name is { Length: > 0 } name)
                {
                    html.Append(E(Label("name", print.Language))).Append(": ").Append(E(name)).Append("<br>");
                }

                if (signature.Image is { Length: > 0 } image)
                {
                    html.Append("<img alt=\"").Append(E(Label("signature", print.Language))).Append("\" src=\"data:image/png;base64,").Append(Convert.ToBase64String(image)).Append("\"><br>");
                }
                else
                {
                    html.Append(E(Label("signature", print.Language))).Append(": ").Append(E(DocumentText.Blank)).Append("<br>");
                }

                if (signature.SignedOn is { } day)
                {
                    html.Append(E(signature.OnPaper ? Label("paper", print.Language) : Label("date", print.Language))).Append(": ").Append(E(DocumentPlaceholders.Date(day)));
                }
                else
                {
                    html.Append(E(Label("date", print.Language))).Append(": ").Append(E(DocumentText.Blank));
                }

                html.Append("</div>\n");
            }

            html.Append("</div>\n");
        }

        html.Append("<footer>").Append(E(print.Footer.Text)).Append("</footer>\n</body>\n</html>\n");
        return html.ToString();
    }

    /// <summary>The document as plain text (for an archive or a quick look).</summary>
    public static string Text(DocumentPrintDto print)
    {
        ArgumentNullException.ThrowIfNull(print);
        var text = new StringBuilder();
        text.Append(print.Header.LegalName ?? print.Header.GymName).Append('\n');
        foreach (var line in new[] { print.Header.Address, print.Header.Phone, print.Header.RegistrationNo, print.Header.Reference })
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                text.Append(line).Append('\n');
            }
        }

        text.Append('\n');
        if (print.Watermark is { Length: > 0 } watermark)
        {
            text.Append("[").Append(watermark).Append("]\n");
        }

        text.Append(print.Title).Append("\n\n");
        foreach (var section in print.Sections)
        {
            text.Append(section.Number.ToString(CultureInfo.InvariantCulture)).Append(". ").Append(section.Title).Append('\n');
            foreach (var block in section.Blocks)
            {
                text.Append(block.Kind == PrintBlockKind.Bullet ? "  • " : "").Append(block.Text).Append('\n');
            }

            text.Append('\n');
        }

        foreach (var signature in print.Signatures)
        {
            text.Append(signature.Label).Append(": ").Append(signature.Name ?? DocumentText.Blank);
            if (signature.SignedOn is { } day)
            {
                text.Append(" — ").Append(signature.OnPaper ? Label("paper", print.Language) + " " : "").Append(DocumentPlaceholders.Date(day));
            }

            text.Append('\n');
        }

        text.Append('\n').Append(print.Footer.Text).Append('\n');
        return text.ToString();
    }

    /// <summary>The archive file: HTML (UTF-8) or text (UTF-8 with a byte order mark, for Notepad).</summary>
    public static byte[] Export(DocumentPrintDto print, DocumentExportFormat format) => format == DocumentExportFormat.Text
        ? [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Text(print))]
        : Encoding.UTF8.GetBytes(Html(print));

    public static string ContentType(DocumentExportFormat format) =>
        format == DocumentExportFormat.Text ? "text/plain; charset=utf-8" : "text/html; charset=utf-8";

    /// <summary>A file name: the code, the reference (contract number or version) and the language, e.g. <c>employment_contract-C-00007-ar.html</c>.</summary>
    public static string FileName(DocumentPrintDto print, DocumentExportFormat format)
    {
        ArgumentNullException.ThrowIfNull(print);
        var reference = new string((print.Header.Reference ?? "").Where(c => char.IsAsciiLetterOrDigit(c) || c == '-').ToArray());
        var name = print.Code + (reference.Length > 0 ? "-" + reference : "") + "-" + (print.Language == DocumentLanguage.Ar ? "ar" : "en");
        return name + (format == DocumentExportFormat.Text ? ".txt" : ".html");
    }

    private static string RunsHtml(IReadOnlyList<PrintRunDto> runs) =>
        string.Concat(runs.Select(r => r.Bold ? "<strong>" + E(r.Text) + "</strong>" : E(r.Text)));

    private static string E(string? text) => WebUtility.HtmlEncode(text ?? "");
}
