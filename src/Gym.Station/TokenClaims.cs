using System.Text;
using System.Text.Json;

namespace Gym.Station;

/// <summary>Reads a claim of the server's access token (a JWT) on the station: no check of the signature, the server does that.</summary>
internal static class TokenClaims
{
    /// <summary>The claim with the staff member's security stamp (changes with his password, username, role or state).</summary>
    public const string SecurityStamp = "stamp";

    /// <summary>The security stamp in the token ("D" form), or null when the token has none.</summary>
    public static string? Stamp(string? token) =>
        Read(token, SecurityStamp) is { } text && Guid.TryParse(text, out var stamp) ? stamp.ToString("D") : null;

    public static string? Read(string? token, string claim)
    {
        var parts = token?.Split('.');
        if (parts is not { Length: 3 })
        {
            return null;
        }

        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
            using var document = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
            return document.RootElement.ValueKind == JsonValueKind.Object
                   && document.RootElement.TryGetProperty(claim, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (Exception e) when (e is FormatException or JsonException or ArgumentException)
        {
            return null;
        }
    }
}
