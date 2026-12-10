using System.Globalization;
using Gym.Admin.Pages;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>
/// The printed staff card (v0.8, owner decision 2): an ID-1 card (85.6 × 54 mm, like a bank card), landscape. A dark band
/// with TITANFIT and "Staff attendance card"; under it the photo (or the initials), the full name and the position, and the
/// attendance QR (<see cref="StaffCardQr"/>) with its code. Arabic is laid out right to left (the photo on the right, the
/// QR on the left; the QR itself is never mirrored). The card is for the attendance kiosk only: the apps' login stays
/// username + password. Sizes in WPF units (1/96 inch), so the print has the real size.
/// </summary>
public sealed record StaffCardLayout(
    double Width,
    double Height,
    bool RightToLeft,
    string Brand,
    string Title,
    string Name,
    double NameFontSize,
    string Position,
    double PositionFontSize,
    string Footer,
    bool HasPhoto,
    string Initials,
    string Code)
{
    /// <summary>The ID-1 card: 85.6 × 54 mm.</summary>
    public const double WidthMm = 85.6;

    public const double HeightMm = 54;

    /// <summary>The dark band at the top.</summary>
    public const double BandHeight = 30;

    /// <summary>The space between the card's edge and its content.</summary>
    public const double Padding = 10;

    public const double PhotoWidth = 70;

    public const double PhotoHeight = 88;

    /// <summary>The QR's side: about 22 mm, read easily by the kiosk's webcam and the USB scanner.</summary>
    public const double QrSide = 84;

    public const double Gap = 10;

    /// <summary>The name's width on the card (between the photo and the QR).</summary>
    public static double NameWidth => MmToDips(WidthMm) - 2 * Padding - PhotoWidth - QrSide - 2 * Gap;

    /// <summary>Millimetres to WPF units (1/96 inch).</summary>
    public static double MmToDips(double mm) => mm / 25.4 * 96;

    /// <summary>The card of a staff member in a language.</summary>
    public static StaffCardLayout For(string name, string position, bool hasPhoto, string code, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(code);
        var cleanName = Clean(name);
        var cleanPosition = Clean(position);
        var arabic = language == AppLanguage.Arabic;
        return new StaffCardLayout(
            MmToDips(WidthMm),
            MmToDips(HeightMm),
            arabic,
            "TITANFIT",
            StaffHrText.CardPrintTitle.For(language),
            cleanName,
            NameSize(cleanName),
            cleanPosition,
            cleanPosition.Length > 24 ? 9 : 10.5,
            StaffHrText.CardFooter.For(language),
            hasPhoto,
            InitialsOf(cleanName),
            code.Trim());
    }

    /// <summary>The name's font size: smaller for a long name, so it fits in two lines between the photo and the QR.</summary>
    public static double NameSize(string name) => (name ?? "").Length switch
    {
        <= 16 => 16,
        <= 24 => 14,
        <= 34 => 12.5,
        _ => 11,
    };

    /// <summary>
    /// The initials in the photo's place without a photo: "Maya Khoury" → "MK"; "خالد الأحمد" → "خ أ" (the article "ال" is
    /// skipped); empty → "?".
    /// </summary>
    public static string InitialsOf(string? name)
    {
        var words = Clean(name).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return "?";
        }

        var letters = words.Take(2)
            .Select(w => w.Length > 2 && w.StartsWith("ال", StringComparison.Ordinal) ? w[2..] : w)
            .Select(w => StringInfo.GetNextTextElement(w))
            .ToList();
        return letters.Any(BidiText.HasRtl) ? string.Join(" ", letters) : string.Concat(letters).ToUpperInvariant();
    }

    private static string Clean(string? text) => string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
