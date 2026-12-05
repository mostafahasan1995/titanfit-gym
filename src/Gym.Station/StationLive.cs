using System.Collections.Concurrent;

namespace Gym.Station;

/// <summary>
/// The live events for a local-first station's pages. A server event starts a pull, and the pages get the event after the
/// change is in this PC's database (so a page that reloads on it sees the new data). A reconnect starts a pull too. The
/// changes made on this PC are announced at once (the server's echo of this station's own check-ins is dropped, the page
/// already shows them; it is known by the station's database id, not its name).
/// </summary>
internal sealed class StationLive : ILiveConnection
{
    private readonly ILiveConnection server;
    private readonly SyncEngine engine;
    private readonly ConcurrentQueue<Action> held = new();

    public StationLive(ILiveConnection server, SyncEngine engine)
    {
        this.server = server;
        this.engine = engine;
        server.CheckInRecorded += e =>
        {
            // This PC's own check-in (by its database id: two PCs may have the same name) is already on its screen.
            if (!string.IsNullOrEmpty(e.StationId) && string.Equals(e.StationId, engine.Store.StationId, StringComparison.Ordinal))
            {
                engine.RequestSync();
            }
            else
            {
                Hold(() => CheckInRecorded?.Invoke(e));
            }
        };
        server.MemberChanged += e => Hold(() => MemberChanged?.Invoke(e));
        server.StockChanged += e => Hold(() => StockChanged?.Invoke(e));
        server.ProductChanged += e => Hold(() => ProductChanged?.Invoke(e));
        server.SaleCompleted += e => Hold(() => SaleCompleted?.Invoke(e));
        server.SettingsChanged += e => Hold(() => SettingsChanged?.Invoke(e));
        server.ExchangeRateChanged += e => Hold(() => ExchangeRateChanged?.Invoke(e));
        server.StaffPunched += e =>
        {
            // Like a check-in: this PC's own punch is already on its screen.
            if (!string.IsNullOrEmpty(e.StationId) && string.Equals(e.StationId, engine.Store.StationId, StringComparison.Ordinal))
            {
                engine.RequestSync();
            }
            else
            {
                Hold(() => StaffPunched?.Invoke(e));
            }
        };
        server.PermissionsChanged += e => Hold(() => PermissionsChanged?.Invoke(e));
        server.SyncChanged += e =>
        {
            engine.RequestSync();
            SyncChanged?.Invoke(e);
        };
        server.StatusChanged += status =>
        {
            if (status == LiveStatus.Connected)
            {
                engine.RequestSync();
            }
            else if (status is LiveStatus.Reconnecting or LiveStatus.Offline)
            {
                // The server went away: the next change is saved here at once instead of waiting for a timeout.
                engine.MarkOffline();
            }

            StatusChanged?.Invoke(status);
        };
        engine.Applied += (_, _) => Release();
    }

    public event Action<CheckInResultDto>? CheckInRecorded;

    public event Action<MemberChangedEvent>? MemberChanged;

    public event Action<StockChangedEvent>? StockChanged;

    public event Action<ProductChangedEvent>? ProductChanged;

    public event Action<SaleCompletedEvent>? SaleCompleted;

    public event Action<SettingsDto>? SettingsChanged;

    public event Action<ExchangeRateStatusDto>? ExchangeRateChanged;

    public event Action<SyncChangedEvent>? SyncChanged;

    public event Action<PunchDto>? StaffPunched;

    public event Action<PermissionsChangedEvent>? PermissionsChanged;

    public event Action<LiveStatus>? StatusChanged;

    public LiveStatus Status => server.Status;

    public void Connect() => server.Connect();

    public Task StopAsync(CancellationToken cancellationToken = default) => server.StopAsync(cancellationToken);

    public ValueTask DisposeAsync() => server.DisposeAsync();

    // The changes made on this PC.

    public void PublishCheckIn(CheckInResultDto checkIn) => CheckInRecorded?.Invoke(checkIn);

    public void PublishPunch(PunchDto punch) => StaffPunched?.Invoke(punch);

    public void PublishMemberChanged(Guid memberId, MemberChangeKind kind) => MemberChanged?.Invoke(new MemberChangedEvent(memberId, kind));

    public void PublishSale(ReceiptDto receipt) =>
        SaleCompleted?.Invoke(new SaleCompletedEvent(receipt.Id, receipt.Number, receipt.Station, receipt.Total, receipt.At));

    public void PublishStock(IReadOnlyList<StockLevelDto> levels)
    {
        if (levels.Count > 0)
        {
            StockChanged?.Invoke(new StockChangedEvent(levels));
        }
    }

    private void Hold(Action raise)
    {
        held.Enqueue(raise);
        engine.RequestSync();
    }

    private void Release()
    {
        while (held.TryDequeue(out var raise))
        {
            raise();
        }
    }
}
