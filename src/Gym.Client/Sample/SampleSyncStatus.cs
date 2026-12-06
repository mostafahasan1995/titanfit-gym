using System.ComponentModel;
using Gym.Contracts;

namespace Gym.Client.Sample;

/// <summary>
/// The sync state of a local-first station in the smoke screenshots (no server, no database): online by default;
/// <see cref="SimulateOffline"/> and <see cref="SimulateAttention"/> show the offline banner, the "N waiting" count and the
/// needs-attention list.
/// </summary>
public sealed class SampleSyncStatus : ISyncStatus
{
    private bool online = true;
    private int pending;
    private IReadOnlyList<AttentionItem> attention = [];

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsOnline => online;

    public bool IsSyncing => false;

    public int PendingCount => pending;

    public IReadOnlyList<AttentionItem> Attention => attention;

    public DateTime? LastSyncAt { get; private set; } = DateTime.UtcNow.AddMinutes(-2);

    public DateTime? OldestPendingAt { get; private set; }

    public Task<bool> SyncNowAsync(CancellationToken ct = default) => Task.FromResult(online);

    public Task DismissAsync(Guid opId, CancellationToken ct = default)
    {
        attention = attention.Where(a => a.OpId != opId).ToList();
        Changed(nameof(Attention));
        return Task.CompletedTask;
    }

    /// <summary>The server cannot be reached; <paramref name="waiting"/> changes are saved on this PC.</summary>
    public void SimulateOffline(int waiting)
    {
        online = false;
        pending = waiting;
        LastSyncAt = DateTime.UtcNow.AddMinutes(-25);
        OldestPendingAt = waiting > 0 ? DateTime.UtcNow.AddMinutes(-20) : null;
        Changed(nameof(IsOnline));
        Changed(nameof(PendingCount));
        Changed(nameof(OldestPendingAt));
    }

    /// <summary>
    /// The server stopped answering a moment ago (H2: a router restart): the station retries and looks for it on the LAN
    /// by its id; the chip says "Reconnecting…". <paramref name="waiting"/> changes are saved on this PC.
    /// </summary>
    public void SimulateReconnecting(int waiting)
    {
        online = false;
        pending = waiting;
        LastSyncAt = DateTime.UtcNow.AddSeconds(-40);
        OldestPendingAt = waiting > 0 ? DateTime.UtcNow.AddSeconds(-25) : null;
        Changed(nameof(IsOnline));
        Changed(nameof(PendingCount));
        Changed(nameof(OldestPendingAt));
    }

    /// <summary>Back online with nothing waiting and nothing to look at.</summary>
    public void SimulateOnline()
    {
        online = true;
        pending = 0;
        attention = [];
        LastSyncAt = DateTime.UtcNow;
        OldestPendingAt = null;
        Changed(nameof(IsOnline));
        Changed(nameof(PendingCount));
        Changed(nameof(OldestPendingAt));
        Changed(nameof(Attention));
    }

    /// <summary>Two changes the server refused (a duplicate national number, an inactive item).</summary>
    public void SimulateAttention(bool cafeteria)
    {
        var now = DateTime.UtcNow;
        attention = cafeteria
            ?
            [
                new AttentionItem(Guid.NewGuid(), SyncOpKinds.SaleCreate, now.AddMinutes(-40), "أحمد قاسم", "7KQ2-00042 · 3", "product_inactive", "Protein bar is not for sale.", now.AddMinutes(-5)),
                new AttentionItem(Guid.NewGuid(), SyncOpKinds.StockAdjust, now.AddMinutes(-35), "أحمد قاسم", "Protein bar", "product_not_found", "Product 99 does not exist.", now.AddMinutes(-5)),
            ]
            :
            [
                new AttentionItem(Guid.NewGuid(), SyncOpKinds.MemberCreate, now.AddMinutes(-50), "سارة منصور", "لينا سمير حداد", "duplicate_national_no", "Another member already has this national number.", now.AddMinutes(-6)),
                new AttentionItem(Guid.NewGuid(), SyncOpKinds.MemberRenew, now.AddMinutes(-45), "سارة منصور", "لينا سمير حداد", "member_not_found", "Member does not exist.", now.AddMinutes(-6)),
            ];
        Changed(nameof(Attention));
    }

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
