namespace Gym.Infrastructure.Sync;

/// <summary>
/// One operation a station sent (<c>POST /api/sync/push</c>), kept so that sending it again never applies it twice
/// (server-only table <c>sync_operations</c>). <see cref="Id"/> is the operation id the station generated.
/// </summary>
public sealed class SyncOperationRecord
{
    public const int KindMaxLength = 32;
    public const int StationMaxLength = 64;
    public const int StatusMaxLength = 16;
    public const int CodeMaxLength = 64;
    public const int MessageMaxLength = 1000;

    public Guid Id { get; set; }

    public string Kind { get; set; } = "";

    /// <summary>"reception" or "cafeteria".</summary>
    public string Scope { get; set; } = "";

    /// <summary>The station's own id (generated once per station database).</summary>
    public string StationId { get; set; } = "";

    public string StationName { get; set; } = "";

    /// <summary>Who made the operation on the station (maybe offline).</summary>
    public int StaffId { get; set; }

    /// <summary>Whose login sent it.</summary>
    public int SubmittedById { get; set; }

    /// <summary>When it was made on the station (UTC).</summary>
    public DateTime ClientAt { get; set; }

    public DateTime ReceivedAt { get; set; }

    /// <summary>Made while the station could not reach the server (offline rules, e.g. stock may go below zero).</summary>
    public bool Offline { get; set; }

    /// <summary><see cref="SyncStatuses.Applied"/> or <see cref="SyncStatuses.Rejected"/>.</summary>
    public string Status { get; set; } = "";

    public string? ErrorCode { get; set; }

    public string? ErrorMessage { get; set; }

    /// <summary>The outcome (JSON of <see cref="SyncOpOutcome"/>) of an applied operation.</summary>
    public string? Result { get; set; }

    /// <summary>The payload as received (a photo without its bytes), for the record.</summary>
    public string? Payload { get; set; }

    /// <summary>How many times it arrived.</summary>
    public int Attempts { get; set; }
}

public static class SyncStatuses
{
    public const string Applied = "Applied";
    public const string Rejected = "Rejected";
}

/// <summary>
/// Something the admin must see (server-only table <c>sync_alerts</c>), shown on the Admin dashboard: two receptions
/// renewed the same member offline, the same member edited on two PCs, stock below zero after offline sales, an
/// operation the server refused, a member QR code replaced.
/// </summary>
public sealed class SyncAlert
{
    public const int KindMaxLength = 32;
    public const int DetailMaxLength = 2000;

    public long Id { get; set; }

    /// <summary>One of <see cref="AlertKinds"/>.</summary>
    public string Kind { get; set; } = "";

    public DateTime At { get; set; }

    public string? Station { get; set; }

    public Guid? OpId { get; set; }

    public string? OpKind { get; set; }

    public Guid? MemberId { get; set; }

    public int? ProductId { get; set; }

    /// <summary>The staff member who made the operation.</summary>
    public int? StaffId { get; set; }

    /// <summary>The error code of a refused operation.</summary>
    public string? Code { get; set; }

    /// <summary>More facts for the message (plain text, e.g. dates, stock).</summary>
    public string? Detail { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public int? ResolvedById { get; set; }
}

/// <summary>
/// The change log of the member data (server-only table <c>member_changes</c>): every edit of a member's data with the
/// values it set and the values before. When the same member is edited on two PCs, the last edit wins and the other one
/// stays here (<see cref="MemberChangeOutcomes"/>).
/// </summary>
public sealed class MemberChange
{
    public const int OutcomeMaxLength = 16;

    public long Id { get; set; }

    public Guid MemberId { get; set; }

    public Guid? OpId { get; set; }

    /// <summary>The station's name (shown to the admin).</summary>
    public string? Station { get; set; }

    /// <summary>The station database that sent the edit (two PCs may have the same name); null for an online edit.</summary>
    public string? StationId { get; set; }

    public int? StaffId { get; set; }

    /// <summary>When the edit was made (on the station, maybe offline).</summary>
    public DateTime EditedAt { get; set; }

    /// <summary>When the server received it.</summary>
    public DateTime RecordedAt { get; set; }

    public string Outcome { get; set; } = "";

    /// <summary>The values of the edit (JSON of <see cref="UpdateMemberRequest"/>).</summary>
    public string Values { get; set; } = "";

    /// <summary>The member data before an applied edit (JSON of <see cref="UpdateMemberRequest"/>).</summary>
    public string? Previous { get; set; }

    /// <summary>The member row's version after the applied edit (0 when not applied).</summary>
    public long VersionAfter { get; set; }
}

public static class MemberChangeOutcomes
{
    /// <summary>The edit was applied (the last edit so far).</summary>
    public const string Applied = "Applied";

    /// <summary>The edit was applied, then a later edit made on another PC without seeing it replaced it.</summary>
    public const string Overwritten = "Overwritten";

    /// <summary>The edit arrived after a later edit of the same member had been applied: kept here only.</summary>
    public const string Overridden = "Overridden";
}

/// <summary>A deleted row of a synced table (server-only table <c>sync_tombstones</c>, written by a trigger).</summary>
public sealed class SyncTombstone
{
    public long Version { get; set; }

    public string TableName { get; set; } = "";

    public string RowKey { get; set; } = "";

    public DateTime DeletedAt { get; set; }
}

/// <summary>
/// The server database's identity for the stations (server-only table <c>sync_meta</c>, one row). A restore gives it a
/// new <see cref="Epoch"/>, so every station loads its copy again from scratch.
/// </summary>
public sealed class SyncMeta
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    public Guid Epoch { get; set; }
}
