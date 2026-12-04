namespace Gym.Contracts;

/// <summary>
/// Give the scanned QR <see cref="Code"/>, the typed <see cref="MemberNo"/>, or the <see cref="FingerprintId"/> of the
/// member's fingerprint the PC matched (H1).
/// </summary>
public sealed record CheckInRequest(string Station, string? Code = null, int? MemberNo = null, long? FingerprintId = null);

public sealed record CheckInResultDto(
    long Id,
    CheckInResult Result,
    bool Admitted,
    DateTime At,
    string Station,
    CheckInMethod Method,
    Guid? MemberId,
    int? MemberNo,
    string? MemberNoText,
    string? FullName,
    MemberType? MemberType,
    string? PhotoUrl,
    DateOnly? EndDate,
    int DaysLeft,
    int DaysOverdue,
    SubscriptionStatusDto? PrivateService)
{
    /// <summary>
    /// The station database that made the check-in (sync), so a station knows its own check-ins among the live events
    /// (two PCs may have the same name). Null for a check-in made online.
    /// </summary>
    public string? StationId { get; init; }

    /// <summary>
    /// The UTC times of the member's earlier admitted entries on the same local day, before this one, oldest first
    /// (docs/PLAN.md "Business rules", check-in). Empty for the first entry of the day and for a refused scan.
    /// </summary>
    public IReadOnlyList<DateTime> EarlierToday { get; init; } = [];

    /// <summary>
    /// A repeat entry: the member was let in earlier the same day. A warning only (orange card, "Repeat" mark): the member
    /// is let in and the entry is recorded.
    /// </summary>
    public bool IsRepeat => EarlierToday.Count > 0;

    /// <summary>
    /// A second scan within <see cref="CheckInRules.SameEntryWindow"/> of the member's admitted entry (the camera read the
    /// QR twice): nothing new was recorded; this result is that entry (its id, time and station).
    /// </summary>
    public bool SameEntry { get; init; }
}
