using System.Buffers;
using System.Security.Cryptography;

namespace Gym.Domain;

/// <summary>
/// The code on a staff member's attendance QR card: <c>TFS-</c> and 24 random Crockford base32 characters, like the member
/// QR (<see cref="MemberQrCode"/>, <c>TF1-</c>), so the kiosk tells a staff card from a member QR. It holds no personal
/// data; issuing a new card makes the old one invalid.
/// </summary>
public static class StaffCardCode
{
    public const string Prefix = "TFS-";
    public const int RandomLength = 24;
    public const int TotalLength = 28;

    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private static readonly SearchValues<char> AlphabetValues = SearchValues.Create(Alphabet);

    public static string Generate() => Prefix + RandomNumberGenerator.GetString(Alphabet, RandomLength);

    /// <summary>Trims and upper-cases a scanned code.</summary>
    public static string Normalize(string? code) => (code ?? "").Trim().ToUpperInvariant();

    /// <summary>True for a staff card code (after <see cref="Normalize"/>).</summary>
    public static bool IsWellFormed(string? code) =>
        code is { Length: TotalLength }
        && code.StartsWith(Prefix, StringComparison.Ordinal)
        && !code.AsSpan(Prefix.Length).ContainsAnyExcept(AlphabetValues);
}
