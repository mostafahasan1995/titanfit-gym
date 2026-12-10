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

    /// <summary>
    /// v0.8 part 4: the server's own API for the pages that work on the server's data (the Reception app's Management group,
    /// the Admin pages): every call goes to the server, never to this PC's copy, with this station's login and token (a
    /// login made offline signs in on the server first). Without a server it throws <c>offline</c> or the connection error.
    /// </summary>
    IGymApi Server { get; }

    /// <summary>The first sync of a new station (everything, with the photos): call after login; quick when done before.</summary>
    Task<bool> EnsureInitialSyncAsync(IProgress<string>? progress = null, CancellationToken ct = default);

    /// <summary>
    /// The server's stable id (H2, from station.json <c>serverId</c>; learned from <c>/health</c> when unknown). While it is
    /// known, a server that cannot be reached is retried every few seconds and found again on the LAN by this id when its
    /// address changed (<see cref="ServerLocated"/>).
    /// </summary>
    Guid? ServerId { get; set; }

    /// <summary>
    /// The server's id was learned, or the server was found at another address (the API already uses it): save both in
    /// station.json. Raised on any thread.
    /// </summary>
    event EventHandler<ServerLocation>? ServerLocated;

    /// <summary>
    /// Like <see cref="WrapLive(ILiveConnection)"/>; <paramref name="forAddress"/> makes the live connection for a new
    /// server address when the server was found elsewhere (H2), so the pages keep their subscriptions.
    /// </summary>
    ILiveConnection WrapLive(ILiveConnection server, Func<Uri, ILiveConnection> forAddress);
}

/// <summary>Where the station's server is (H2): its address and stable id.</summary>
public sealed record ServerLocation(Uri Url, Guid ServerId);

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

    /// <summary>
    /// When the oldest change still waiting on this PC was made (UTC; null when nothing waits): with
    /// <see cref="PendingCount"/> and <see cref="LastSyncAt"/> what the "last sync · N waiting" indicator shows (H2).
    /// </summary>
    DateTime? OldestPendingAt { get; }

    /// <summary>
    /// H2 (owner, 2026-12-05): a shift can always be closed, also offline: the close goes through the outbox like a sale and
    /// the server applies it on sync (the L1 rule "online with nothing waiting" is gone). Kept for the screens.
    /// </summary>
    bool CanCloseShift => true;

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
