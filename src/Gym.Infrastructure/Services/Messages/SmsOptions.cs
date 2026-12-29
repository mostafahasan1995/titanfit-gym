using System.Text.Json;
using Gym.Infrastructure.Storage;

namespace Gym.Infrastructure.Services;

/// <summary>The worker of the messages (section "Messages" of the configuration). What the gym chooses is in <see cref="SmsSettings"/>.</summary>
public sealed class SmsOptions
{
    public const string SectionName = "Messages";

    /// <summary>False: nothing is sent and no automatic message runs (tests).</summary>
    public bool WorkerEnabled { get; set; } = true;

    public TimeSpan StartupDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How often the worker looks at the queue.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(10);
}

/// <summary>JSON columns of the messages.</summary>
internal static class SmsJson
{
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, GymJson.Options);

    /// <summary>The value, or <paramref name="fallback"/> for an empty or unreadable text (a hand-edited row never stops the page).</summary>
    public static T Read<T>(string? json, T fallback)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return fallback;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, GymJson.Options) ?? fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }

    public static SmsGateway Gateway(this SmsSettings settings) => Read(settings.Gateway, new SmsGateway()) is { } gateway && gateway.Problem() is null
        ? gateway
        : new SmsGateway();

    public static IReadOnlyList<SmsBlankDef> BlankDefs(this SmsTemplate template) => Read<List<SmsBlankDef>>(template.Blanks, []);

    public static IReadOnlyDictionary<int, string> TypedValues(this SmsRule rule) => Read<Dictionary<int, string>>(rule.Values, []);
}

/// <summary>The password of Syriatel at rest: AES-GCM with a key of its own from the server's key ring.</summary>
internal static class SmsSecret
{
    private const string Purpose = "syriatel password";

    public static byte[] Protect(FingerprintCipher cipher, string password) => cipher.ProtectText(password, Purpose);

    public static string? Read(FingerprintCipher cipher, SmsSettings settings) => cipher.TryUnprotectText(settings.Password, Purpose);
}
