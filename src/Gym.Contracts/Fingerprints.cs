namespace Gym.Contracts;

// Fingerprints of staff and members (H1). The reader model is not confirmed yet: the template is stored as the reader's
// SDK gives it (Format names it, e.g. "zkfinger10"); matching runs on the PC with the vendor SDK.

/// <summary>An enrolled fingerprint (without the template).</summary>
public sealed record FingerprintDto(
    long Id,
    FingerprintOwner Owner,
    int? StaffId,
    Guid? MemberId,
    FingerPosition Finger,
    string Format,
    string? Device,
    DateTime EnrolledAt,
    string EnrolledBy);

/// <summary>Enrols a finger (a finger enrolled again replaces the old template). The template is at most 8 KB.</summary>
public sealed record EnrollFingerprintRequest(FingerPosition Finger, string Format, byte[] Template, string? Device = null);

/// <summary>A template for matching on the PC: the kiosk matches a finger against these and sends the id it found.</summary>
public sealed record FingerprintTemplateDto(
    long Id,
    FingerprintOwner Owner,
    int? StaffId,
    Guid? MemberId,
    FingerPosition Finger,
    string Format,
    byte[] Template);

/// <summary>
/// The server's fingerprint templates key (H2): <see cref="KeyId"/> (the first 16 hex digits of its SHA-256, the same in
/// every copy of the key file) and how many older keys the server still reads (after a restore or an import).
/// </summary>
public sealed record FingerprintKeyDto(string KeyId, int OlderKeys);

/// <summary>A key file to import: as exported, or the copy next to a backup (<see cref="FingerprintKeyFile"/>).</summary>
public sealed record ImportFingerprintKeyRequest(byte[] File);

/// <summary>
/// The import's result: the key in use now, whether it changed, how many stored templates were encrypted again with it
/// (read with an older key) and how many no key of the server can read (enrol those fingers again).
/// </summary>
public sealed record FingerprintKeyImportDto(string KeyId, bool Changed, int Reencrypted, int Unreadable);
