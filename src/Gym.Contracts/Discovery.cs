using System.Text;
using System.Text.Json;

namespace Gym.Contracts;

/// <summary>
/// LAN discovery (H2): a station sends <see cref="Request"/> by UDP to port <see cref="DefaultPort"/> (broadcast on every
/// network); the server answers the sender with a <see cref="DiscoveryReply"/> as JSON (camelCase).
/// </summary>
public static class DiscoveryProtocol
{
    /// <summary>The UDP port next to the HTTP port 5080.</summary>
    public const int DefaultPort = 5081;

    /// <summary>The request text (UTF-8, nothing else in the datagram except spaces or a line end).</summary>
    public const string Request = "TITANFIT-DISCOVER 1";

    /// <summary>Answers bigger than this are not ours.</summary>
    public const int MaxReplyBytes = 4096;

    public static byte[] RequestBytes() => Encoding.UTF8.GetBytes(Request);

    public static bool IsRequest(ReadOnlySpan<byte> datagram)
    {
        if (datagram.Length > 64)
        {
            return false;
        }

        return string.Equals(Encoding.UTF8.GetString(datagram).Trim(), Request, StringComparison.Ordinal);
    }

    public static byte[] Encode(DiscoveryReply reply) => JsonSerializer.SerializeToUtf8Bytes(reply, GymJson.Options);

    /// <summary>The reply in a datagram, or null when it is not a valid answer.</summary>
    public static DiscoveryReply? Parse(ReadOnlySpan<byte> datagram)
    {
        if (datagram.Length is 0 or > MaxReplyBytes)
        {
            return null;
        }

        try
        {
            var reply = JsonSerializer.Deserialize<DiscoveryReply>(datagram, GymJson.Options);
            return reply is { ServerId: var id, HttpPort: > 0 and <= 65535 } && id != Guid.Empty ? reply : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// The server's answer: its stable id (made at install, in server.json), the PC's name, the gym's name, the HTTP port, its
/// LAN IPv4 addresses and its version.
/// </summary>
public sealed record DiscoveryReply(
    Guid ServerId,
    string Machine,
    string GymName,
    int HttpPort,
    IReadOnlyList<string> Addresses,
    string Version);
