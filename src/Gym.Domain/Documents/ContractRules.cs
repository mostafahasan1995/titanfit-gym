using System.Globalization;
using System.Text.RegularExpressions;

namespace Gym.Domain;

/// <summary>
/// The rules of the staff contracts (H3, docs/PLAN.md "Documents and contracts (H3)"), in one place for the server, the
/// sample and the screens. Nothing here blocks the manager: an expiring contract is a notice, never a refusal.
/// </summary>
public static class ContractRules
{
    public const int MaxMonths = 120;
    public const int MaxProbationMonths = 12;

    /// <summary>The notice before a contract's end (days), a setting (Documents settings).</summary>
    public const int DefaultNoticeDays = 30;

    public const int MaxNoticeDays = 365;

    /// <summary>The largest signature image (a PNG drawn on the screen).</summary>
    public const int MaxSignatureBytes = 200 * 1024;

    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>The last day: <paramref name="months"/> months from <paramref name="start"/>, the day before (12 months from 1 Jan end on 31 Dec).</summary>
    public static DateOnly EndDate(DateOnly start, int months) => start.AddMonths(months).AddDays(-1);

    /// <summary>The last day of the probation (null without one).</summary>
    public static DateOnly? ProbationEnd(DateOnly start, int probationMonths) =>
        probationMonths > 0 ? start.AddMonths(probationMonths).AddDays(-1) : null;

    /// <summary>Checks the length and the probation (<c>invalid_contract</c>): 1 to 120 months, 0 to 12 months of probation.</summary>
    public static void Check(int months, int probationMonths)
    {
        if (months is < 1 or > MaxMonths)
        {
            throw new DomainException("invalid_contract", $"A contract lasts 1 to {MaxMonths} months.");
        }

        if (probationMonths is < 0 or > MaxProbationMonths)
        {
            throw new DomainException("invalid_contract", $"The probation is 0 to {MaxProbationMonths} months.");
        }
    }

    /// <summary>
    /// The state of a contract on <paramref name="today"/>: a draft until signed; then terminated, renewed (a signed contract
    /// follows it), signed (not started), expired (after its end), expiring (its last <paramref name="noticeDays"/> days,
    /// the end day included) or active.
    /// </summary>
    public static ContractStatus StatusOf(ContractFacts contract, DateOnly today, int noticeDays)
    {
        if (!contract.Signed)
        {
            return ContractStatus.Draft;
        }

        if (contract.TerminatedOn is not null)
        {
            return ContractStatus.Terminated;
        }

        if (contract.HasSignedRenewal)
        {
            return ContractStatus.Renewed;
        }

        if (today < contract.Start)
        {
            return ContractStatus.Signed;
        }

        if (today > contract.End)
        {
            return ContractStatus.Expired;
        }

        return contract.End.DayNumber - today.DayNumber <= Math.Max(noticeDays, 0) ? ContractStatus.Expiring : ContractStatus.Active;
    }

    /// <summary>The days left to the end (0 on the last day, below 0 after it); null for a draft or a terminated contract.</summary>
    public static int? DaysLeft(ContractFacts contract, DateOnly today) =>
        contract.Signed && contract.TerminatedOn is null ? contract.End.DayNumber - today.DayNumber : null;

    /// <summary>The first day of a renewal: the day after the contract's end.</summary>
    public static DateOnly RenewalStart(DateOnly previousEnd) => previousEnd.AddDays(1);

    /// <summary>A PNG file (by its 8-byte header).</summary>
    public static bool IsPng(ReadOnlySpan<byte> bytes) => bytes.Length > PngHeader.Length && bytes[..PngHeader.Length].SequenceEqual(PngHeader);

    /// <summary>Checks a signature image: a PNG (<c>invalid_signature</c>) of at most 200 KB (<c>signature_too_large</c>).</summary>
    public static void CheckSignature(byte[]? png)
    {
        if (png is null)
        {
            return;
        }

        if (png.Length > MaxSignatureBytes)
        {
            throw new DomainException("signature_too_large", "A signature image can be at most 200 KB.");
        }

        if (!IsPng(png))
        {
            throw new DomainException("invalid_signature", "Send the signature as a PNG image.");
        }
    }

    /// <summary>The contract number shown and printed: <c>C-00007</c>.</summary>
    public static string NumberOf(int id) => "C-" + id.ToString("D5", CultureInfo.InvariantCulture);
}

/// <summary>What a contract's state depends on (<see cref="ContractRules.StatusOf"/>).</summary>
public readonly record struct ContractFacts(DateOnly Start, DateOnly End, bool Signed, DateOnly? TerminatedOn = null, bool HasSignedRenewal = false);

/// <summary>
/// The placeholders in a document's text (H3): <c>{{key}}</c> (spaces inside allowed) is replaced by the key's value; a key
/// the system knows without a value (no address set yet, no salary) becomes a blank line to fill in on paper
/// (<see cref="Blank"/>); an unknown key stays as written, so the manager sees it.
/// </summary>
public static partial class DocumentText
{
    /// <summary>What a known placeholder without a value prints as (a line to write on).</summary>
    public const string Blank = "……………";

    /// <summary>Replaces the placeholders of <paramref name="text"/> with <paramref name="values"/> (see the class).</summary>
    public static string Resolve(string? text, IReadOnlyDictionary<string, string?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        return Placeholder().Replace(text, match =>
        {
            var key = match.Groups[1].Value;
            if (!values.TryGetValue(key, out var value))
            {
                return match.Value;
            }

            return string.IsNullOrWhiteSpace(value) ? Blank : value;
        });
    }

    /// <summary>The placeholder keys used in <paramref name="text"/>, in order of first use.</summary>
    public static IReadOnlyList<string> KeysIn(string? text) =>
        string.IsNullOrEmpty(text) ? [] : Placeholder().Matches(text).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>The sections with their placeholders replaced (titles and bodies).</summary>
    public static IReadOnlyList<DocumentSection> Resolve(IEnumerable<DocumentSection> sections, IReadOnlyDictionary<string, string?> values)
    {
        ArgumentNullException.ThrowIfNull(sections);
        return sections.Select(s => new DocumentSection(Resolve(s.Title, values), Resolve(s.Body, values))).ToList();
    }

    /// <summary>Every placeholder key used in the sections.</summary>
    public static IReadOnlyList<string> KeysIn(IEnumerable<DocumentSection> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        return sections.SelectMany(s => KeysIn(s.Title).Concat(KeysIn(s.Body))).Distinct(StringComparer.Ordinal).ToList();
    }

    public const int MaxSections = 100;
    public const int MaxTitleLength = 200;
    public const int MaxBodyLength = 20_000;

    /// <summary>
    /// Checks and tidies sections (<c>invalid_template</c>): at most 100, a title up to 200 characters, a body up to 20,000;
    /// titles and bodies trimmed, line ends as "\n", empty sections dropped.
    /// </summary>
    public static IReadOnlyList<DocumentSection> Clean(IReadOnlyList<DocumentSection>? sections)
    {
        if (sections is null)
        {
            return [];
        }

        if (sections.Count > MaxSections)
        {
            throw new DomainException("invalid_template", $"A document can have at most {MaxSections} sections.");
        }

        var cleaned = new List<DocumentSection>(sections.Count);
        foreach (var section in sections)
        {
            var title = (section?.Title ?? "").Trim();
            var body = (section?.Body ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
            if (title.Length > MaxTitleLength || body.Length > MaxBodyLength)
            {
                throw new DomainException("invalid_template", $"A section title can be at most {MaxTitleLength} characters and its text {MaxBodyLength}.");
            }

            if (title.Length > 0 || body.Length > 0)
            {
                cleaned.Add(new DocumentSection(title, body));
            }
        }

        return cleaned;
    }

    [GeneratedRegex(@"\{\{\s*([A-Za-z0-9_.]+)\s*\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();
}
