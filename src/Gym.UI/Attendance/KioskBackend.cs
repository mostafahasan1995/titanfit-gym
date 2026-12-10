using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI.Hardware;

namespace Gym.UI.Attendance;

/// <summary>Where the kiosk sends its punches and reads today's list and the fingerprint templates.</summary>
public interface IKioskBackend
{
    Task<PunchResultDto> PunchAsync(PunchRequest request, CancellationToken ct = default);

    Task<AttendanceTodayDto> GetTodayAsync(CancellationToken ct = default);

    /// <summary>The staff fingerprints to match a finger against on this PC.</summary>
    Task<IReadOnlyList<FingerprintTemplateDto>> GetFingerprintTemplatesAsync(CancellationToken ct = default);

    /// <summary>v0.8: the staff member's photo for the card after a punch, or null (none, or not on this PC yet).</summary>
    Task<byte[]?> GetStaffPhotoAsync(int staffId, CancellationToken ct = default);
}

/// <summary>
/// A signed-in station (the Reception app): <c>PunchAsync</c> (A, or R with <see cref="PermissionNames.StaffAttendance"/>;
/// on a local-first station it goes through the outbox and works offline), today's list and the staff templates.
/// </summary>
public sealed class StationKioskBackend(IGymApi api) : IKioskBackend
{
    public Task<PunchResultDto> PunchAsync(PunchRequest request, CancellationToken ct = default) => api.PunchAsync(request, ct);

    public Task<AttendanceTodayDto> GetTodayAsync(CancellationToken ct = default) => api.GetAttendanceTodayAsync(ct);

    public Task<IReadOnlyList<FingerprintTemplateDto>> GetFingerprintTemplatesAsync(CancellationToken ct = default) =>
        api.GetFingerprintTemplatesAsync(FingerprintOwner.Staff, ct);

    /// <summary>On a Reception PC from its own copy (synced with the staff), so the card has it offline too.</summary>
    public Task<byte[]?> GetStaffPhotoAsync(int staffId, CancellationToken ct = default) => api.GetStaffPhotoAsync(staffId, ct);
}

/// <summary>
/// The server PC without a login (<c>Gym.Admin.exe --attendance-kiosk</c>): the local-only kiosk endpoints (403
/// <c>local_only</c> from any other PC).
/// </summary>
public sealed class ServerPcKioskBackend(IGymApi api) : IKioskBackend
{
    public Task<PunchResultDto> PunchAsync(PunchRequest request, CancellationToken ct = default) => api.KioskPunchAsync(request, ct);

    public Task<AttendanceTodayDto> GetTodayAsync(CancellationToken ct = default) => api.GetKioskTodayAsync(ct);

    public Task<IReadOnlyList<FingerprintTemplateDto>> GetFingerprintTemplatesAsync(CancellationToken ct = default) => api.GetKioskFingerprintsAsync(ct);

    public Task<byte[]?> GetStaffPhotoAsync(int staffId, CancellationToken ct = default) => api.GetKioskStaffPhotoAsync(staffId, ct);
}

/// <summary>
/// Waits for fingers while the reader is ready: captures one, matches it on this PC against the staff templates (fetched
/// again every few minutes) and hands the id of the template that matched (null: not recognised) to
/// <c>onFinger</c>. Without a reader (<see cref="NotConnectedFingerprintReader"/>) it only waits. Never throws.
/// </summary>
public sealed class FingerprintScanLoop(
    IFingerprintReader reader,
    Func<CancellationToken, Task<IReadOnlyList<FingerprintTemplateDto>>> templates,
    Func<long?, Task> onFinger) : IAsyncDisposable
{
    public static readonly TimeSpan TemplatesMaxAge = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan IdleWait = TimeSpan.FromSeconds(1);

    private CancellationTokenSource? stop;
    private Task? running;
    private IReadOnlyList<FingerprintTemplateDto> cached = [];
    private DateTime cachedAt = DateTime.MinValue;

    public bool IsRunning => stop is not null;

    public void Start()
    {
        if (stop is not null)
        {
            return;
        }

        stop = new CancellationTokenSource();
        var token = stop.Token;
        running = Task.Run(() => RunAsync(token), CancellationToken.None);
    }

    /// <summary>Stops the loop (a <see cref="Start"/> right after starts a new one while the old one ends).</summary>
    public async Task StopAsync()
    {
        var (cancel, task) = (stop, running);
        (stop, running) = (null, null);
        if (cancel is null || task is null)
        {
            return;
        }

        await cancel.CancelAsync().ConfigureAwait(false);
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }

        cancel.Dispose();
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    /// <summary>One finger: capture, match, report. False when nothing was captured (no reader, cancelled).</summary>
    public async Task<bool> ScanOnceAsync(CancellationToken ct)
    {
        if (reader.State != FingerprintReaderState.Ready)
        {
            return false;
        }

        var capture = await reader.CaptureAsync(ct).ConfigureAwait(false);
        if (capture is null)
        {
            return false;
        }

        if (cached.Count == 0 || DateTime.UtcNow - cachedAt > TemplatesMaxAge)
        {
            cached = await templates(ct).ConfigureAwait(false);
            cachedAt = DateTime.UtcNow;
        }

        var match = reader.Identify(capture, cached);
        await onFinger(match?.Template.Id).ConfigureAwait(false);
        return true;
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!await ScanOnceAsync(ct).ConfigureAwait(false))
                {
                    await Task.Delay(IdleWait, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // A reader or network error must not stop the kiosk: wait and try again.
            catch (Exception)
#pragma warning restore CA1031
            {
                try
                {
                    await Task.Delay(IdleWait * 2, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }
}
