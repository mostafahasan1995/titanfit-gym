using System.ComponentModel;
using Gym.Contracts;

namespace Gym.Client;

/// <summary>
/// A station app that works on its own local database (Reception, Cafeteria): reads come from the local copy, every
/// change is saved locally and queued, and sent to the server at once or when the connection is back (docs/PLAN.md,
/// "Local-first storage and sync"). The Admin app stays online-only and has none.
/// </summary>
public interface ILocalFirstApi : IGymApi
{
    /// <summary>Online / offline, the operations waiting, the refused ones ("needs attention").</summary>
    ISyncStatus Sync { get; }

    /// <summary>This station's name (station.json), sent with its operations.</summary>
    string StationName { get; set; }

    /// <summary>
    /// Wraps the server's live connection: the pages get each event after this PC pulled the change into its database, and
    /// every event (and a reconnect) starts a pull.
    /// </summary>
    ILiveConnection WrapLive(ILiveConnection server);

    /// <summary>The first sync of a new station (everything, with the photos): call after login; quick when done before.</summary>
    Task<bool> EnsureInitialSyncAsync(IProgress<string>? progress = null, CancellationToken ct = default);
}

/// <summary>The station's sync state for the header, the offline banner, the needs-attention list and the shift close.</summary>
public interface ISyncStatus : INotifyPropertyChanged
{
    /// <summary>The server answered the last time (the live connection or a sync).</summary>
    bool IsOnline { get; }

    /// <summary>Sending or downloading right now.</summary>
    bool IsSyncing { get; }

    /// <summary>Operations saved on this PC and not sent yet.</summary>
    int PendingCount { get; }

    /// <summary>Operations the server refused: shown until someone marks them as handled.</summary>
    IReadOnlyList<AttentionItem> Attention { get; }

    /// <summary>When this PC last got the server's changes (UTC).</summary>
    DateTime? LastSyncAt { get; }

    /// <summary>A shift may be closed only online with nothing waiting (so the cash count is right).</summary>
    bool CanCloseShift => IsOnline && PendingCount == 0;

    /// <summary>Sends and downloads now; false when the server cannot be reached.</summary>
    Task<bool> SyncNowAsync(CancellationToken ct = default);

    /// <summary>Takes an item off the needs-attention list (someone dealt with it).</summary>
    Task DismissAsync(Guid opId, CancellationToken ct = default);
}

/// <summary>
/// An operation the server refused (e.g. a duplicate national number): what it was (<see cref="Kind"/>, one of
/// <see cref="SyncOpKinds"/>, and <see cref="Summary"/>), who made it, the server's error code and message.
/// </summary>
public sealed record AttentionItem(
    Guid OpId, string Kind, DateTime At, string? StaffName, string? Summary, string? Code, string? Message, DateTime RejectedAt);
