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
