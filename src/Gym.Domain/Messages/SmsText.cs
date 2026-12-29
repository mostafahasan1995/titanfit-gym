using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Gym.Domain;

/// <summary>How long a text is as an SMS.</summary>
/// <param name="Characters">Counted as the network does: a letter outside the first Unicode plane or a sign like € counts 2.</param>
/// <param name="Parts">How many messages are deducted per number.</param>
/// <param name="IsUnicode">Arabic (or any character outside the Latin SMS alphabet): 70 / 67 characters per message, else 160 / 153.</param>
public readonly record struct SmsLength(int Characters, int Parts, bool IsUnicode)
{
    /// <summary>How many characters fit in the parts it has now.</summary>
    public int Room => IsUnicode
        ? Parts <= 1 ? SmsText.UnicodeSingle : Parts * SmsText.UnicodePart
        : Parts <= 1 ? SmsText.LatinSingle : Parts * SmsText.LatinPart;
}

/// <summary>Texts of messages: their length in parts, and the blanks <c>(1)</c>, <c>(2)</c>… of the templates.</summary>
public static partial class SmsText
{
    public const int UnicodeSingle = 70;
    public const int UnicodePart = 67;
    public const int LatinSingle = 160;
    public const int LatinPart = 153;

    /// <summary>The most characters a text may have (the database column); far more than anybody sends.</summary>
    public const int MaxLength = 1000;

    /// <summary>The most characters of one filled blank.</summary>
    public const int ValueMaxLength = 200;

    private const string Latin =
        "@£$¥èéùìòÇ\nØø\rÅåΔ_ΦΓΛΩΠΨΣΘΞÆæßÉ !\"#¤%&'()*+,-./0123456789:;<=>?¡ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÑÜ§¿abcdefghijklmnopqrstuvwxyzäöñüà";

    private const string LatinDouble = "^{}\\[~]|€\f";

    public static SmsLength Measure(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return new SmsLength(0, 0, false);
        }

        var latin = 0;
        foreach (var c in text)
        {
            if (Latin.Contains(c, StringComparison.Ordinal))
            {
                latin++;
            }
            else if (LatinDouble.Contains(c, StringComparison.Ordinal))
            {
                latin += 2;
            }
            else
            {
                return new SmsLength(text.Length, PartsOf(text.Length, UnicodeSingle, UnicodePart), true);
            }
        }

        return new SmsLength(latin, PartsOf(latin, LatinSingle, LatinPart), false);
    }

    /// <summary>The numbers of the blanks in a text, in order: <c>(1)</c> to <c>(99)</c>, also in Arabic digits.</summary>
    public static IReadOnlyList<int> Blanks(string? text) =>
        string.IsNullOrEmpty(text)
            ? []
            : BlankPattern().Matches(text).Select(NumberOf).Distinct().Order().ToList();

    /// <summary>The text with its blanks filled; a blank without a value stays as it is.</summary>
    public static string Fill(string text, IReadOnlyDictionary<int, string> values)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(values);
        return BlankPattern().Replace(text, m => values.TryGetValue(NumberOf(m), out var value) ? value : m.Value);
    }

    /// <summary>
    /// A value that can go into a blank: one line, without the separator of the list of values (it would shift the values
    /// after it), at most <see cref="ValueMaxLength"/> characters.
    /// </summary>
    public static string CleanValue(string? value, string separator = ";")
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var text = value;
        if (!string.IsNullOrEmpty(separator))
        {
            text = text.Replace(separator, " ", StringComparison.Ordinal);
        }

        var clean = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            var next = char.IsControl(c) || char.IsWhiteSpace(c) ? ' ' : c;
            if (next != ' ' || (clean.Length > 0 && clean[^1] != ' '))
            {
                clean.Append(next);
            }
        }

        var result = clean.ToString().Trim();
        return result.Length <= ValueMaxLength ? result : result[..ValueMaxLength].Trim();
    }

    /// <summary>"30 يومًا", for the plan blank (a plan has no name of its own, only its days).</summary>
    public static string ArabicDays(int days) => days switch
    {
        <= 0 => "0 يوم",
        1 => "يوم واحد",
        2 => "يومان",
        _ when days % 100 is >= 3 and <= 10 => string.Create(CultureInfo.InvariantCulture, $"{days} أيام"),
        _ when days % 100 is 0 or 1 or 2 => string.Create(CultureInfo.InvariantCulture, $"{days} يوم"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{days} يومًا"),
    };

    /// <summary>A day in a message: 25/12/2026, readable in both directions.</summary>
    public static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static int PartsOf(int characters, int single, int part) => characters <= single ? 1 : (characters + part - 1) / part;

    private static int NumberOf(Match match) => int.Parse(SearchText.NormalizeDigits(match.Groups[1].Value), CultureInfo.InvariantCulture);

    [GeneratedRegex("\\(\\s*([1-9\u0661-\u0669][0-9\u0660-\u0669]?)\\s*\\)", RegexOptions.CultureInvariant)]
    private static partial Regex BlankPattern();
}

/// <summary>Syrian mobile numbers. Kept as <c>09XXXXXXXX</c>; each call gets the form of the settings.</summary>
public static class SmsNumber
{
    /// <summary>
    /// <c>09XXXXXXXX</c> of a number written as 09…, 9639…, +963… or 00963…, with spaces, dashes or Arabic digits; null when it
    /// is not a Syrian mobile number.
    /// </summary>
    public static string? Normalize(string? phone)
    {
        var digits = SearchText.DigitsOnly(phone);
        if (digits.StartsWith("00963", StringComparison.Ordinal))
        {
            digits = digits[5..];
        }
        else if (digits.StartsWith("963", StringComparison.Ordinal))
        {
            digits = digits[3..];
        }
        else if (!digits.StartsWith("09", StringComparison.Ordinal))
        {
            return null;
        }

        // "+963 0944…" is written often: the zero is one too many.
        if (digits.StartsWith('0'))
        {
            digits = digits[1..];
        }

        return digits.Length == 9 && digits[0] == '9' ? "0" + digits : null;
    }

    public static string Format(string number, SmsNumberFormat format)
    {
        ArgumentNullException.ThrowIfNull(number);
        return format == SmsNumberFormat.International && number.StartsWith('0') ? "963" + number[1..] : number;
    }
}

/// <summary>Takes the password out of anything that is stored, shown or logged (the address of a call carries it).</summary>
public static class SmsRedaction
{
    public const string Mark = "***";

    public static string Clean(string? text, string? password)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(password))
        {
            return text ?? "";
        }

        string[] forms =
        [
            password,
            Uri.EscapeDataString(password),
            System.Net.WebUtility.UrlEncode(password),
            System.Net.WebUtility.HtmlEncode(password),
        ];
        foreach (var form in forms.Where(f => f.Length > 0).Distinct(StringComparer.Ordinal).OrderByDescending(f => f.Length))
        {
            text = text.Replace(form, Mark, StringComparison.OrdinalIgnoreCase);
        }

        return text;
    }
}
