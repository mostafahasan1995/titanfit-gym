using System.ComponentModel;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore.Storage;

namespace Gym.Station;

/// <summary>
/// The station's sync with the server (docs/PLAN.md, "Local-first storage and sync"):
/// <list type="number">
/// <item>Every change is applied to the local database and queued in the outbox in one transaction, then sent at once
/// when the server answers; offline it waits and is sent in order when the connection is back.</item>
/// <item>Push: the operations in order (each with its id: the server applies it once). Applied ones are marked; refused
/// ones go to the "needs attention" list (an operation made online and refused at once goes back to the screen as an
/// error instead, like before).</item>
/// <item>Pull: the change feed after this PC's version, page by page.</item>
/// <item>Rebase, in one transaction: undo what local operations changed, apply the server's rows, drop the applied
/// operations, apply the ones still waiting again on top. The station then shows exactly the server's data plus its own
/// unsent work.</item>
/// </list>
/// A pull runs on a live event from the server, on a reconnect, every minute and after each change made here.
/// </summary>
public sealed class SyncEngine : ISyncStatus, IOnlineGate, IAsyncDisposable
{
    public const int PushBatch = 100;
    public const int PageSize = 500;
    public const int PhotosPerRound = 40;
    public static readonly TimeSpan Period = TimeSpan.FromMinutes(1);

    /// <summary>H2: while the server cannot be reached and <see cref="QuickRetry"/> is on, a sync is tried this often.</summary>
    public static readonly TimeSpan OfflineRetry = TimeSpan.FromSeconds(5);

    private readonly StationStore store;
    private readonly ISyncTransport transport;
    private readonly TimeProvider time;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Channel<bool> requests = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly CancellationTokenSource stop = new();
    private Task? loop;
    private string? username;
    private string? password;
    private bool online;
    private bool syncing;
    private int pending;
    private IReadOnlyList<AttentionItem> attention = [];
    private DateTime? lastSyncAt;
    private DateTime? oldestPendingAt;

    private SyncEngine(StationStore store, ISyncTransport transport, TimeProvider time)
    {
        this.store = store;
        this.transport = transport;
        this.time = time;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The server's changes were written to the local database (the live events are released after it).</summary>
    public event EventHandler? Applied;

    /// <summary>The server refused this PC's login (password changed, deactivated): back to the login screen.</summary>
    public event EventHandler? SessionRevoked;

    public StationStore Store => store;

    /// <summary>The station name sent with the operations.</summary>
    public string StationName { get; set; } = "";

    /// <summary>The permission that opens this app (H2; an offline login without it is revoked at the next sync).</summary>
    public string AppPermission { get; set; } = PermissionNames.AppReception;

    public bool IsOnline => online;

    public bool IsSyncing => syncing;

    public int PendingCount => pending;

    public IReadOnlyList<AttentionItem> Attention => attention;

    public DateTime? LastSyncAt => lastSyncAt;

    public DateTime? OldestPendingAt => oldestPendingAt;

    /// <summary>
    /// H2: retry every <see cref="OfflineRetry"/> while offline (instead of once a minute). On when the server's id is known
    /// (LAN discovery can find it again).
    /// </summary>
    public bool QuickRetry { get; set; }

    /// <summary>
    /// H2: called after a background round that could not reach the server (e.g. to find it again on the LAN); true when
    /// the server's address changed: a new round starts at once.
    /// </summary>
    public Func<CancellationToken, Task<bool>>? ServerLost { get; set; }

    /// <summary>The station's time zone ("today" for the local rules).</summary>
    public TimeZoneInfo TimeZone => time.LocalTimeZone;

    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public static async Task<SyncEngine> CreateAsync(StationStore store, ISyncTransport transport, TimeProvider? time = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(transport);
        var engine = new SyncEngine(store, transport, time ?? TimeProvider.System);
        await engine.RefreshStatusAsync(ct);
        if (await store.GetMetaAsync(MetaKeys.LastSyncAt, ct) is { } last)
        {
            engine.lastSyncAt = Bookkeeping.ParseTime(last);
        }

        return engine;
    }

    /// <summary>The login used to get a new token when the server is back (kept in memory only, for this session).</summary>
    public void SetCredentials(string? user, string? secret)
    {
        username = user;
        password = secret;
    }

    /// <summary>Starts the background sync (every minute and on request).</summary>
    public void Start()
    {
        loop ??= Task.Run(() => LoopAsync(stop.Token));
        _ = Task.Run(() => TimerAsync(stop.Token));
    }

    /// <summary>Asks for a sync soon (several requests become one).</summary>
    public void RequestSync() => requests.Writer.TryWrite(true);

    public void MarkOffline() => SetOnline(false);

    /// <summary>The server just answered (an online login).</summary>
    public void MarkOnline() => SetOnline(true);

    public async Task<bool> SyncNowAsync(CancellationToken ct = default)
    {
        await gate.WaitAsync(ct);
        try
        {
            await SyncCoreAsync(null, new Dictionary<Guid, SyncOpResultDto>(), ct);
            return online;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task DismissAsync(Guid opId, CancellationToken ct = default)
    {
        await using (var connection = store.OpenConnection())
        {
            await Bookkeeping.DismissAsync(connection, opId, ct);
        }

        await RefreshStatusAsync(ct);
    }

    /// <summary>
    /// A change made on this PC: applied locally and queued in one transaction, then sent at once when the server answers.
    /// Returns the local result, and the server's answer when it was sent (applied or refused).
    /// </summary>
    /// <param name="waitForServer">
    /// Online, send it at once and wait for the server's answer (its numbers, its refusal); false for a check-in at the door
    /// (sent right after, without waiting). Offline nothing waits: it is sent when the server is back.
    /// </param>
    public async Task<WriteResult> WriteAsync(
        string kind, object payload, string? summary, int staffId, string? staffName, bool waitForServer = true, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        await gate.WaitAsync(ct);
        try
        {
            var entry = new OutboxEntry(
                0, Guid.NewGuid(), kind, UtcNow, staffId, staffName, Offline: !online,
                JsonSerializer.Serialize(payload, payload.GetType(), GymJson.Options), summary, 0, null);
            object? local;
            await using (var db = store.CreateContext())
            {
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                var recorder = OverlayRecorder.Attach(db);
                local = await LocalOperations.ApplyAsync(db, store, entry, TimeZone, ct);
                await recorder.SaveAsync(db, entry.OpId, ct);
                recorder.Detach(db);
                await Bookkeeping.AddAsync(db.Database.GetDbConnection(), transaction.GetDbTransaction(), entry, ct);
                await transaction.CommitAsync(ct);
            }

            await RefreshStatusAsync(ct);
            SyncOpResultDto? server = null;
            if (online && waitForServer)
            {
                // The change is saved on this PC now: from here nothing may fail the screen (the staff would do it again).
                // Whatever the server does (no answer, an error page), the change waits here and is sent later.
                var round = new Dictionary<Guid, SyncOpResultDto>();
                try
                {
                    await SyncCoreAsync(entry, round, ct);
                }
#pragma warning disable CA1031 // After the local commit any failure of the round only means "sent later".
                catch (Exception e) when (!ct.IsCancellationRequested)
#pragma warning restore CA1031
                {
                    System.Diagnostics.Trace.TraceWarning($"Station sync after a change failed (the change waits on this PC): {e}");
                    SetOnline(false);
                    if (!round.ContainsKey(entry.OpId))
                    {
                        await MarkForegroundOfflineAsync(entry, CancellationToken.None);
                    }

                    await RefreshStatusAsync(CancellationToken.None);
                }

                server = round.GetValueOrDefault(entry.OpId);
            }
            else
            {
                RequestSync();
            }

            return new WriteResult(entry, local, server);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Runs a server call that needs the login (online-only actions), renewing the token once if needed.</summary>
    public async Task<T> OnlineAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (!await EnsureTokenAsync(ct))
        {
            throw new GymApiException(HttpStatusCode.ServiceUnavailable, "offline", "The server cannot be reached.");
        }

        try
        {
            var result = await call(ct);
            SetOnline(true);
            return result;
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.Unauthorized && username is not null)
        {
            transport.AccessToken = null;
            if (!await EnsureTokenAsync(ct))
            {
                throw;
            }

            return await call(ct);
        }
        catch (Exception e) when (IsTransportError(e, ct))
        {
            SetOnline(false);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await stop.CancelAsync();
        if (loop is not null)
        {
            try
            {
                await loop;
            }
            catch (OperationCanceledException)
            {
            }
        }

        stop.Dispose();
        gate.Dispose();
    }

    /// <summary>True for an error that only means "the server cannot be reached now" (the work waits on this PC).</summary>
    public static bool IsTransportError(Exception error, CancellationToken ct = default) => error switch
    {
        HttpRequestException or SocketException or IOException => true,
        TaskCanceledException or TimeoutException => !ct.IsCancellationRequested,
        GymApiException api => api.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout,
        _ => false,
    };

    /// <summary>
    /// The server cannot be reached or did not do its part (any 5xx answer, e.g. an error page while it restarts): for the
    /// sync, the login and a change already saved on this PC this is the same as offline (the work waits here, the staff
    /// work on). An online-only action shows the server's error instead (<see cref="OnlineAsync{T}"/>).
    /// </summary>
    public static bool IsServerFailure(Exception error, CancellationToken ct = default) =>
        IsTransportError(error, ct) || error is GymApiException { StatusCode: >= HttpStatusCode.InternalServerError };

    // The sync round (the caller holds the gate).

    private async Task SyncCoreAsync(OutboxEntry? foreground, Dictionary<Guid, SyncOpResultDto> results, CancellationToken ct)
    {
        SetSyncing(true);
        try
        {
            if (!await EnsureTokenAsync(ct))
            {
                await MarkForegroundOfflineAsync(foreground, ct);
                return;
            }

            var pushed = await PushAsync(foreground, results, ct);
            if (!pushed)
            {
                await MarkForegroundOfflineAsync(foreground, ct);
                if (results.Count > 0)
                {
                    await RebaseAsync(null, pulled: false, ct);
                }

                return;
            }

            var pull = await PullAsync(ct);
            if (pull is null)
            {
                await RebaseAsync(null, pulled: false, ct);
                return;
            }

            await RebaseAsync(pull, pulled: true, ct);
            if (store.Scope == ModelScope.Reception)
            {
                await DownloadPhotosAsync(PhotosPerRound, ct);
            }

            lastSyncAt = UtcNow;
            await store.SetMetaAsync(MetaKeys.LastSyncAt, Bookkeeping.Time(lastSyncAt.Value), ct);
            OnPropertyChanged(nameof(LastSyncAt));
            Applied?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            SetSyncing(false);
            await RefreshStatusAsync(CancellationToken.None);
        }
    }

    /// <summary>Sends the waiting operations in order. False when the server could not be reached.</summary>
    private async Task<bool> PushAsync(OutboxEntry? foreground, Dictionary<Guid, SyncOpResultDto> results, CancellationToken ct)
    {
        var renewed = false;
        while (true)
        {
            IReadOnlyList<OutboxEntry> batch;
            await using (var connection = store.OpenConnection())
            {
                batch = await Bookkeeping.PendingAsync(connection, null, ct, PushBatch);
            }

            if (batch.Count == 0)
            {
                return true;
            }

            SyncPushResponse response;
            try
            {
                response = await transport.PushSyncAsync(
                    new SyncPushRequest(store.StationId, StationName, store.ScopeName, batch.Select(ToDto).ToList()), ct);
            }
            catch (GymApiException e) when (e.StatusCode == HttpStatusCode.Unauthorized && !renewed)
            {
                renewed = true;
                if (!await RenewTokenAsync(ct))
                {
                    return false;
                }

                continue;
            }
            catch (GymApiException e) when (IsAppAccessLost(e))
            {
                await AppAccessLostAsync(ct);
                return false;
            }
            catch (Exception e) when (IsServerFailure(e, ct) || e is GymApiException { StatusCode: HttpStatusCode.Unauthorized })
            {
                SetOnline(false);
                return false;
            }

            SetOnline(true);
            await using (var connection = store.OpenConnection())
            {
                await using var transaction = await connection.BeginTransactionAsync(ct);
                var now = UtcNow;
                foreach (var result in response.Results)
                {
                    var entry = batch.FirstOrDefault(b => b.OpId == result.OpId);
                    if (entry is null)
                    {
                        continue;
                    }

                    results[result.OpId] = result;
                    if (result.Status == SyncOpStatus.Applied)
                    {
                        await Bookkeeping.MarkAckedAsync(
                            connection, transaction, result.OpId,
                            result.Outcome is null ? null : JsonSerializer.Serialize(result.Outcome, GymJson.Options), ct);
                    }
                    else if (foreground is not null && result.OpId == foreground.OpId && !entry.Offline)
                    {
                        // Made online and refused at once: the screen shows the error (as before local-first); nothing waits.
                        await Bookkeeping.RemoveAsync(connection, transaction, result.OpId, ct);
                    }
                    else
                    {
                        await Bookkeeping.MoveToAttentionAsync(connection, transaction, entry, result.Code, result.Message, now, ct);
                    }
                }

                await transaction.CommitAsync(ct);
            }

            if (response.Results.Count < batch.Count)
            {
                return true;
            }
        }
    }

    /// <summary>The server's changes after this PC's version (every page), or null when it could not be reached.</summary>
    private async Task<PullResult?> PullAsync(CancellationToken ct)
    {
        long cursor;
        string? epoch;
        await using (var connection = store.OpenConnection())
        {
            cursor = await StationStore.GetLongAsync(connection, null, MetaKeys.Cursor, ct);
            epoch = await StationStore.GetMetaAsync(connection, null, MetaKeys.Epoch, ct);
        }

        var pages = new List<SyncChangesDto>();
        var reset = false;
        var renewed = false;
        var since = cursor;
        try
        {
            while (true)
            {
                SyncChangesDto page;
                try
                {
                    page = await transport.GetSyncChangesAsync(store.ScopeName, since, PageSize, ct);
                }
                catch (GymApiException e) when (e.StatusCode == HttpStatusCode.Unauthorized && !renewed)
                {
                    // The token ran out (an idle PC sends nothing, so only the pull sees it): log in again, once.
                    renewed = true;
                    if (!await RenewTokenAsync(ct))
                    {
                        return null;
                    }

                    continue;
                }

                var epochChanged = epoch is not null && !string.Equals(epoch, page.Epoch.ToString("D"), StringComparison.Ordinal);
                if ((epochChanged || since > page.MaxVersion) && !reset)
                {
                    // The server's database was restored (or replaced): the rows here are cleared and everything is loaded
                    // again, also when this PC starts from 0 anyway (after an app upgrade it keeps its rows until then).
                    reset = true;
                    pages.Clear();
                    if (since > 0)
                    {
                        since = 0;
                        continue;
                    }
                }

                pages.Add(page);
                since = page.Next;
                if (!page.HasMore)
                {
                    break;
                }
            }
        }
        catch (GymApiException e) when (IsAppAccessLost(e))
        {
            await AppAccessLostAsync(ct);
            return null;
        }
        catch (Exception e) when (IsServerFailure(e, ct) || e is GymApiException { StatusCode: HttpStatusCode.Unauthorized })
        {
            SetOnline(false);
            return null;
        }

        SetOnline(true);
        return new PullResult(pages, reset, since, pages.Count > 0 ? pages[^1].Epoch.ToString("D") : epoch);
    }

    /// <summary>
    /// Undo the local changes, apply the server's rows, drop the operations the server applied (once their rows are here),
    /// apply the waiting ones again, check the offline logins. One transaction: the screens never see half of it.
    /// </summary>
    private async Task RebaseAsync(PullResult? pull, bool pulled, CancellationToken ct)
    {
        await using var db = store.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var connection = db.Database.GetDbConnection();
        var tx = transaction.GetDbTransaction();
        await OverlayRecorder.UndoAllAsync(db, ct);

        if (pulled && pull is not null)
        {
            var tables = SyncTables.For(store.Scope);
            if (pull.Reset)
            {
                await Replica.ClearAsync(db, tables, ct);
            }

            var skipped = 0;
            foreach (var page in pull.Pages)
            {
                skipped += await ApplyPageAsync(db, page, ct);
            }

            if (skipped > 0)
            {
                // Rows this app version cannot read (e.g. a value a newer server added): kept out, and everything is
                // downloaded again when the app starts next (after the PC is updated they come in).
                System.Diagnostics.Trace.TraceWarning($"Station sync: {skipped} rows from the server could not be read by this version of the app (update this PC).");
                var before = await StationStore.GetLongAsync(connection, tx, MetaKeys.SkippedRows, ct);
                await StationStore.SetLongAsync(connection, tx, MetaKeys.SkippedRows, before + skipped, ct);
            }

            await StationStore.SetLongAsync(connection, tx, MetaKeys.Cursor, pull.Cursor, ct);
            if (pull.Epoch is not null)
            {
                await StationStore.SetMetaAsync(connection, tx, MetaKeys.Epoch, pull.Epoch, ct);
            }

            // A photo sent from here keeps its bytes under the server's file name (no download).
            foreach (var acked in (await Bookkeeping.PendingAsync(connection, tx, ct, withAcked: true)).Where(e => e.Acked && e.Kind == SyncOpKinds.MemberPhoto))
            {
                if (acked.Outcome is { } json && JsonSerializer.Deserialize<SyncOpOutcome>(json, GymJson.Options) is { MemberId: { } memberId, PhotoFile: { } file })
                {
                    await Bookkeeping.RenamePhotoAsync(connection, tx, memberId, file, ct);
                }
            }

            await Bookkeeping.RemoveAckedAsync(connection, tx, ct);
        }

        // The operations still waiting (and, when the download failed, the applied ones whose rows are not here yet).
        var again = await Bookkeeping.PendingAsync(connection, tx, ct, withAcked: !pulled);
        foreach (var entry in again)
        {
            await ReapplyAsync(db, transaction, entry, ct);
        }

        if (pulled)
        {
            await CheckLoginsAsync(db, connection, tx, ct);
        }

        await transaction.CommitAsync(ct);
    }

    private async Task ReapplyAsync(GymDbContext db, IDbContextTransaction transaction, OutboxEntry entry, CancellationToken ct)
    {
        var savepoint = "op_" + entry.Seq.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await transaction.CreateSavepointAsync(savepoint, ct);
        db.ChangeTracker.Clear();
        var recorder = OverlayRecorder.Attach(db);
        try
        {
            await LocalOperations.ApplyAsync(db, store, entry, TimeZone, ct);
            await recorder.SaveAsync(db, entry.OpId, ct);
            await transaction.ReleaseSavepointAsync(savepoint, ct);
        }
#pragma warning disable CA1031 // Whatever fails here, the operation still waits to be sent; the server decides.
        catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
        {
            // It cannot be shown on this PC now (e.g. the data changed on the server); it still waits to be sent and the
            // server decides.
            await transaction.RollbackToSavepointAsync(savepoint, ct);
        }
        finally
        {
            recorder.Detach(db);
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>Writes a page of the server's changes; returns the number of rows this app version could not read (skipped).</summary>
    private static async Task<int> ApplyPageAsync(GymDbContext db, SyncChangesDto page, CancellationToken ct)
    {
        var skipped = 0;
        // In version order; consecutive rows of one table go through one prepared command.
        var items = page.Rows.Select(r => (r.Version, Table: r.Table, Row: (JsonElement?)r.Data, Key: (string?)null))
            .Concat(page.Tombstones.Select(t => (t.Version, Table: t.Table, Row: (JsonElement?)null, Key: (string?)t.Key)))
            .OrderBy(i => i.Version)
            .ToList();
        var index = 0;
        while (index < items.Count)
        {
            var table = SyncTables.Find(items[index].Table);
            if (table is null || db.Model.FindEntityType(table.ClrType) is null)
            {
                index++;
                continue;
            }

            if (items[index].Key is { } key)
            {
                await Replica.DeleteAsync(db, table, key, ct);
                index++;
                continue;
            }

            var run = new List<JsonElement>();
            while (index < items.Count && items[index].Table == table.Name && items[index].Row is { } row)
            {
                run.Add(row);
                index++;
            }

            skipped += await Replica.UpsertAsync(db, table, run, ct);
        }

        return skipped;
    }

    /// <summary>
    /// The offline logins follow the server: a deactivated staff member, a changed password, username or role (the
    /// security stamp changes with each) or a role that may not use this app removes his offline login on this PC.
    /// </summary>
    private async Task CheckLoginsAsync(GymDbContext db, System.Data.Common.DbConnection connection, System.Data.Common.DbTransaction tx, CancellationToken ct)
    {
        foreach (var login in await Bookkeeping.LoginsAsync(connection, tx, ct))
        {
            var staff = await db.Staff.AsNoTracking().FirstOrDefaultAsync(s => s.Id == login.StaffId, ct);
            if (staff is null)
            {
                await Bookkeeping.RevokeLoginAsync(connection, tx, login.Username, ct);
                continue;
            }

            var stamp = staff.SecurityStamp.ToString("D");
            var valid = staff.IsActive && !staff.IsDeleted && staff.Username == login.Username
                        && (await new PermissionService(db, new GymClock(time)).AccessAsync(staff.Id, ct)).Allows(AppPermission)
                        && (login.Stamp is null || login.Stamp == stamp);
            if (!valid)
            {
                await Bookkeeping.RevokeLoginAsync(connection, tx, login.Username, ct);
            }
            else if (login.Stamp is null)
            {
                await Bookkeeping.SetLoginStampAsync(connection, tx, login.Username, stamp, ct);
            }
        }
    }

    /// <summary>
    /// Downloads the member photos and (v0.8) the staff photos this PC does not have yet (Reception), up to
    /// <paramref name="limit"/> of each kind. Returns how many arrived.
    /// </summary>
    public async Task<int> DownloadPhotosAsync(int limit, CancellationToken ct = default)
    {
        IReadOnlyList<(Guid MemberId, string File)> members;
        IReadOnlyList<(int StaffId, string File)> staff;
        await using (var connection = store.OpenConnection())
        {
            members = await Bookkeeping.MissingPhotosAsync(connection, limit, ct);
            staff = await Bookkeeping.MissingStaffPhotosAsync(connection, limit, ct);
        }

        var renewed = false;
        var done = 0;
        foreach (var (memberId, file) in members)
        {
            if (await DownloadAsync(c => transport.GetMemberPhotoAsync(memberId, c)) is not { } bytes)
            {
                return done;
            }

            await using var connection = store.OpenConnection();
            await Bookkeeping.PutPhotoAsync(connection, null, memberId, file, bytes, ct);
            done++;
        }

        foreach (var (staffId, file) in staff)
        {
            if (await DownloadAsync(c => transport.GetStaffPhotoAsync(staffId, c)) is not { } bytes)
            {
                return done;
            }

            await using var connection = store.OpenConnection();
            await Bookkeeping.PutStaffPhotoAsync(connection, null, staffId, file, bytes, ct);
            done++;
        }

        return done;

        // The photo's bytes (empty when the server has none: not asked again until it changes); null when the server
        // cannot be reached or the login is gone (the PC counts as offline and the rest waits for the next round).
        async Task<byte[]?> DownloadAsync(Func<CancellationToken, Task<byte[]?>> get)
        {
            try
            {
                return await get(ct) ?? [];
            }
            catch (GymApiException e) when (e.StatusCode == HttpStatusCode.Unauthorized && !renewed)
            {
                renewed = true;
                if (!await RenewTokenAsync(ct))
                {
                    return null;
                }

                try
                {
                    return await get(ct) ?? [];
                }
                catch (Exception again) when (IsServerFailure(again, ct) || again is GymApiException { StatusCode: HttpStatusCode.Unauthorized })
                {
                    SetOnline(false);
                    return null;
                }
            }
            catch (Exception e) when (IsServerFailure(e, ct) || e is GymApiException { StatusCode: HttpStatusCode.Unauthorized })
            {
                SetOnline(false);
                return null;
            }
        }
    }

    /// <summary>A token for the push and pull: the current one, or a new login with this session's credentials.</summary>
    private async Task<bool> EnsureTokenAsync(CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(transport.AccessToken))
        {
            return true;
        }

        if (username is null || password is null)
        {
            return false;
        }

        try
        {
            var login = await transport.LoginAsync(username, password, ct);
            SetOnline(true);

            // An online login again (a new token): the offline login gets the staff member's role, name and security stamp
            // as of now, like at the login screen.
            await using (var connection = store.OpenConnection())
            {
                if (login.Access?.Allows(AppPermission) == true)
                {
                    await Bookkeeping.RememberLoginAsync(connection, username, login.Staff, password, UtcNow, TokenClaims.Stamp(login.Token), ct);
                }
                else
                {
                    await Bookkeeping.ForgetLoginAsync(connection, username, ct);
                }
            }

            return true;
        }
        catch (GymApiException e) when (e.StatusCode == HttpStatusCode.Unauthorized)
        {
            // The password changed or the login was removed on the server: the offline login goes too.
            await using (var connection = store.OpenConnection())
            {
                await Bookkeeping.ForgetLoginAsync(connection, username, ct);
            }

            username = null;
            password = null;
            SessionRevoked?.Invoke(this, EventArgs.Empty);
            return false;
        }
        catch (Exception e) when (IsServerFailure(e, ct))
        {
            SetOnline(false);
            return false;
        }
    }

    /// <summary>The server says this login may no longer use this station's app (H2: its app permission was taken away).</summary>
    private static bool IsAppAccessLost(GymApiException e) => e.StatusCode == HttpStatusCode.Forbidden && e.Code == "not_allowed";

    /// <summary>
    /// The signed-in login lost this app (H2): his offline login on this PC goes, the session ends (back to the login
    /// screen); the changes waiting here stay and are sent with the next login that may use the app.
    /// </summary>
    private async Task AppAccessLostAsync(CancellationToken ct)
    {
        SetOnline(true);
        if (username is { } user)
        {
            await using var connection = store.OpenConnection();
            await Bookkeeping.ForgetLoginAsync(connection, user, ct);
        }

        username = null;
        password = null;
        transport.AccessToken = null;
        SessionRevoked?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The server refused the token (it ran out after 12 hours, or the server restarted with a new key): a new login.</summary>
    private Task<bool> RenewTokenAsync(CancellationToken ct)
    {
        transport.AccessToken = null;
        return EnsureTokenAsync(ct);
    }

    private async Task MarkForegroundOfflineAsync(OutboxEntry? foreground, CancellationToken ct)
    {
        if (foreground is null || foreground.Offline)
        {
            return;
        }

        await using var connection = store.OpenConnection();
        await Bookkeeping.MarkOfflineAsync(connection, null, foreground.OpId, ct);
    }

    private static SyncOperationDto ToDto(OutboxEntry entry)
    {
        using var document = JsonDocument.Parse(entry.Payload);
        return new SyncOperationDto(entry.OpId, entry.Kind, entry.At, entry.StaffId, entry.Offline, document.RootElement.Clone());
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        while (await requests.Reader.WaitToReadAsync(ct))
        {
            requests.Reader.TryRead(out _);
            await Task.Delay(TimeSpan.FromMilliseconds(250), ct);
            try
            {
                await SyncNowAsync(ct);
                if (!online && ServerLost is { } lost && await lost(ct))
                {
                    RequestSync();
                }
            }
#pragma warning disable CA1031 // A failed background round is tried again at the next request; the status shows it.
            catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
            {
                System.Diagnostics.Trace.TraceWarning($"Station sync failed: {e}");
            }
        }
    }

    /// <summary>A sync once a minute; with <see cref="QuickRetry"/> every few seconds while the server cannot be reached.</summary>
    private async Task TimerAsync(CancellationToken ct)
    {
        var waited = TimeSpan.Zero;
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(OfflineRetry, time, ct);
            waited += OfflineRetry;
            if (waited >= Period || (QuickRetry && !online))
            {
                waited = TimeSpan.Zero;
                RequestSync();
            }
        }
    }

    private async Task RefreshStatusAsync(CancellationToken ct)
    {
        await using var connection = store.OpenConnection();
        var count = await Bookkeeping.CountAsync(connection, null, ct);
        var list = await Bookkeeping.AttentionAsync(connection, ct);
        var oldest = await Bookkeeping.OldestPendingAtAsync(connection, null, ct);
        if (count != pending)
        {
            pending = count;
            OnPropertyChanged(nameof(PendingCount));
        }

        if (oldest != oldestPendingAt)
        {
            oldestPendingAt = oldest;
            OnPropertyChanged(nameof(OldestPendingAt));
        }

        if (list.Count != attention.Count || !list.Select(a => a.OpId).SequenceEqual(attention.Select(a => a.OpId)))
        {
            attention = list;
            OnPropertyChanged(nameof(Attention));
        }
    }

    private void SetOnline(bool value)
    {
        if (online != value)
        {
            online = value;
            OnPropertyChanged(nameof(IsOnline));
        }
    }

    private void SetSyncing(bool value)
    {
        if (syncing != value)
        {
            syncing = value;
            OnPropertyChanged(nameof(IsSyncing));
        }
    }

    private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private sealed record PullResult(IReadOnlyList<SyncChangesDto> Pages, bool Reset, long Cursor, string? Epoch);
}

/// <summary>A change made on this PC: its outbox entry, the local result, and the server's answer when it was sent at once.</summary>
public sealed record WriteResult(OutboxEntry Entry, object? Local, SyncOpResultDto? Server)
{
    /// <summary>The server applied it at once (online).</summary>
    public bool Applied => Server?.Status == SyncOpStatus.Applied;

    /// <summary>The server refused it at once (it was made online): show the error.</summary>
    public bool Refused => Server?.Status == SyncOpStatus.Rejected && !Entry.Offline;
}
