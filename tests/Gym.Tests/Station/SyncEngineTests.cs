using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.Infrastructure.Persistence;
using Gym.Infrastructure.Sync;
using Gym.Station;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gym.Tests.Station;

/// <summary>
/// The sync engine against a fake server: an offline change waits in the outbox and shows locally; the server's copy
/// replaces it after the sync; a refused change goes to "needs attention" and is undone; waiting changes are applied again
/// on top of new server data; a restored server is loaded again from scratch; a server error after the local save never
/// reaches the screen; an expired token is renewed by the pull and the photo download; rows from another version.
/// </summary>
public sealed class SyncEngineTests : IAsyncLifetime
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "titanfit-engine-" + Guid.NewGuid().ToString("N"));
    private readonly FakeServer server = new();
    private readonly byte[] key = RandomNumberGenerator.GetBytes(32);
    private StationStore store = null!;
    private SyncEngine engine = null!;

    public async Task InitializeAsync()
    {
        store = await StationStore.OpenAsync(Path.Combine(folder, "cafeteria.db"), ModelScope.Cafeteria, new FixedStationKey(key));
        engine = await SyncEngine.CreateAsync(store, server);
        engine.StationName = "Cafeteria 1";
        server.Add("staff", new { id = 4, full_name = "Ahmad", type = "Cashier", is_active = true, username = "ahmad", role = "Cashier", security_stamp = Guid.NewGuid(), created_at = Time(0) });
        server.Add("settings", new { id = 1, expiring_soon_days = 3, private_training_monthly_fee = 25m, syp_rounding_step = 1, input_currency = "Usd", updated_at = Time(0) });
        server.Add("product_categories", new { id = 1, name_en = "Drinks", name_ar = "مشروبات", sort_order = 1, is_active = true });
        server.Add("products", new { id = 10, name_en = "Water", name_ar = "ماء", category_id = 1, price = 1.5m, price_currency = "Usd", min_stock = 0, is_active = true, created_at = Time(0), updated_at = Time(0) });
        server.Add("stock_movements", new { id = 100, product_id = 10, quantity = 5, type = "StockIn", staff_id = 4, at = Time(1) });
    }

    public async Task DisposeAsync()
    {
        await engine.DisposeAsync();
        store.Dispose();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task An_offline_sale_shows_at_once_waits_and_is_replaced_by_the_server_copy()
    {
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(5, await StockAsync(10));

        server.Down = true;
        engine.MarkOffline();
        var write = await engine.WriteAsync(SyncOpKinds.SaleCreate, Sale(10, 2), "sale", 4, "Ahmad");
        Assert.False(write.Applied);
        var local = Assert.IsType<ReceiptDto>(write.Local);
        Assert.True(local.Id < 0 && local.Number < 0, "provisional ids on the station");
        Assert.Equal(1, engine.PendingCount);
        Assert.Equal(3, await StockAsync(10));
        Assert.False(await engine.SyncNowAsync());
        Assert.Equal(1, engine.PendingCount);

        // The server applies it and sends its own rows back.
        server.Down = false;
        server.OnPush = op =>
        {
            server.Add("shifts", new { id = 7, cashier_id = 4, station = "Cafeteria 1", opened_at = Time(2), opening_cash = 0m, cash_currency = "Usd" });
            server.Add("sales", new { id = 500, number = 1001, station = "Cafeteria 1", cashier_id = 4, shift_id = 7, at = Time(2), total = 3m, price_currency = "Usd", currency = "Usd", paid_amount = 3m, local_number = "7KQ2-00001" });
            server.Add("sale_lines", new { id = 900, sale_id = 500, product_id = 10, quantity = 2, unit_price = 1.5m, line_total = 3m });
            server.Add("stock_movements", new { id = 101, product_id = 10, quantity = -2, type = "Sale", sale_id = 500, staff_id = 4, at = Time(2) });
            return new SyncOpResultDto(op.OpId, SyncOpStatus.Applied, Outcome: new SyncOpOutcome(SaleId: 500, ReceiptNumber: 1001));
        };
        Assert.True(await engine.SyncNowAsync());

        Assert.Equal(0, engine.PendingCount);
        Assert.Single(server.Pushed);
        Assert.True(server.Pushed[0].Offline, "sent with the offline rules");
        Assert.Equal(3, await StockAsync(10));
        await using var db = store.CreateContext();
        var sale = await db.Sales.SingleAsync();
        Assert.Equal((500L, 1001L), (sale.Id, sale.Number));
        Assert.Equal(0, await db.Sales.CountAsync(s => s.Id < 0) + await db.Shifts.CountAsync(s => s.Id < 0) + await db.StockMovements.CountAsync(m => m.Id < 0));
    }

    [Fact]
    public async Task A_refused_operation_is_undone_and_listed_for_attention()
    {
        Assert.True(await engine.SyncNowAsync());
        server.Down = true;
        engine.MarkOffline();
        await engine.WriteAsync(SyncOpKinds.SaleCreate, Sale(10, 1), "7KQ2-00001 · 1", 4, "Ahmad");
        Assert.Equal(4, await StockAsync(10));

        server.Down = false;
        server.OnPush = op => new SyncOpResultDto(op.OpId, SyncOpStatus.Rejected, "product_inactive", "Water is not for sale.");
        Assert.True(await engine.SyncNowAsync());

        Assert.Equal(0, engine.PendingCount);
        var item = Assert.Single(engine.Attention);
        Assert.Equal((SyncOpKinds.SaleCreate, "product_inactive", "Ahmad", "7KQ2-00001 · 1"), (item.Kind, item.Code, item.StaffName, item.Summary));
        Assert.Equal(5, await StockAsync(10));
        await engine.DismissAsync(item.OpId);
        Assert.Empty(engine.Attention);
    }

    [Fact]
    public async Task Waiting_operations_stay_on_top_of_new_server_data()
    {
        Assert.True(await engine.SyncNowAsync());
        server.Down = true;
        engine.MarkOffline();
        await engine.WriteAsync(SyncOpKinds.SaleCreate, Sale(10, 4), "sale", 4, "Ahmad");
        Assert.Equal(1, await StockAsync(10));

        // The server got a delivery meanwhile and does not take the sale yet (no result for it): the delivery comes down,
        // the waiting sale stays on top of it.
        server.Down = false;
        server.Add("stock_movements", new { id = 102, product_id = 10, quantity = 20, type = "StockIn", staff_id = 4, at = Time(3) });
        server.OnPush = null;
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(1, engine.PendingCount);
        Assert.Equal(21, await StockAsync(10));

        server.OnPush = op =>
        {
            server.Add("sales", new { id = 501, number = 1002, station = "Cafeteria 1", cashier_id = 4, at = Time(4), total = 6m, price_currency = "Usd", currency = "Usd", paid_amount = 6m });
            server.Add("stock_movements", new { id = 103, product_id = 10, quantity = -4, type = "Sale", sale_id = 501, staff_id = 4, at = Time(4) });
            return new SyncOpResultDto(op.OpId, SyncOpStatus.Applied, Outcome: new SyncOpOutcome(SaleId: 501));
        };
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(21, await StockAsync(10));
        Assert.Equal(0, engine.PendingCount);
        await using var db = store.CreateContext();
        Assert.Equal(501L, (await db.Sales.SingleAsync()).Id);
    }

    [Fact]
    public async Task A_restored_server_is_loaded_again_from_scratch()
    {
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(5, await StockAsync(10));

        server.Restore(keep: ["staff", "settings", "product_categories", "products"]);
        server.Add("stock_movements", new { id = 100, product_id = 10, quantity = 9, type = "StockIn", staff_id = 4, at = Time(1) });
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(9, await StockAsync(10));
    }

    [Fact]
    public async Task A_server_error_after_the_local_save_never_reaches_the_screen()
    {
        Assert.True(await engine.SyncNowAsync());
        Assert.True(engine.IsOnline);

        // The server answers the push with an error page (a 500 while it restarts): the sale is saved here and waits.
        server.PushFailure = new GymApiException(HttpStatusCode.InternalServerError, null, "Internal Server Error");
        var write = await engine.WriteAsync(SyncOpKinds.SaleCreate, Sale(10, 2), "sale", 4, "Ahmad");
        Assert.Null(write.Server);
        Assert.False(write.Refused);
        Assert.False(engine.IsOnline);
        Assert.Equal(1, engine.PendingCount);
        Assert.Equal(3, await StockAsync(10));

        // Any other failure later in the round (here the pull) does not reach the screen either.
        server.PushFailure = null;
        server.PullFailure = new InvalidOperationException("the change feed failed");
        engine.MarkOnline();
        var second = await engine.WriteAsync(SyncOpKinds.SaleCreate, Sale(10, 1), "sale", 4, "Ahmad");
        Assert.True(second.Applied, "the server's answer is kept although the pull failed afterwards");
        Assert.False(engine.IsOnline);

        // Back: the first sale is sent with the offline rules (it was not applied at once).
        server.PullFailure = null;
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(0, engine.PendingCount);
        Assert.Equal(new[] { write.Entry.OpId, second.Entry.OpId }, server.Pushed.Select(o => o.OpId));
        Assert.True(server.Pushed[0].Offline, "a change the server did not take at once is sent with the offline rules");
    }

    [Fact]
    public async Task An_unreachable_server_fails_in_about_3_seconds_and_counts_as_offline()
    {
        // 10.255.255.1 is not routable: nothing ever answers the connection (the system alone waits about 21 s).
        using var http = StationHttp.CreateClient(new Uri("http://10.255.255.1:5080/"));
        var unreachable = new GymApiClient(http);
        var watch = Stopwatch.StartNew();
        var error = await Record.ExceptionAsync(() => unreachable.GetHealthAsync());
        watch.Stop();
        Assert.NotNull(error);
        Assert.True(SyncEngine.IsTransportError(error), $"not counted as offline: {error}");
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(7), $"the failed connection took {watch.Elapsed}");

        // A sale on a PC that still counts as online: saved here, the screen waits about 3 s, then the PC is offline.
        Assert.True(await engine.SyncNowAsync());
        await using var station = await SyncEngine.CreateAsync(store, unreachable);
        station.SetCredentials("ahmad", FakeServer.Password);
        station.MarkOnline();
        watch.Restart();
        var write = await station.WriteAsync(SyncOpKinds.SaleCreate, Sale(10, 1), "sale", 4, "Ahmad");
        watch.Stop();
        Assert.Null(write.Server);
        Assert.False(station.IsOnline);
        Assert.Equal(1, station.PendingCount);
        Assert.Equal(4, await StockAsync(10));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(7), $"the sale waited {watch.Elapsed}");
    }

    [Fact]
    public async Task An_idle_station_logs_in_again_when_its_token_ran_out()
    {
        engine.SetCredentials("ahmad", FakeServer.Password);
        Assert.True(await engine.SyncNowAsync());

        // 12 hours later: the server refuses the old token. Nothing waits here, so the pull is the only call.
        server.Token = "token-2";
        server.Add("stock_movements", new { id = 101, product_id = 10, quantity = 7, type = "StockIn", staff_id = 4, at = Time(5) });
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(1, server.Logins);
        Assert.Equal("token-2", server.AccessToken);
        Assert.Equal(12, await StockAsync(10));
    }

    [Fact]
    public async Task The_photo_download_logs_in_again_when_its_token_ran_out()
    {
        var receptionServer = new FakeServer();
        using var reception = await StationStore.OpenAsync(Path.Combine(folder, "reception.db"), ModelScope.Reception, new FixedStationKey(key));
        await using var receptionEngine = await SyncEngine.CreateAsync(reception, receptionServer);
        receptionEngine.SetCredentials("rana", FakeServer.Password);
        var memberId = Guid.NewGuid();
        await using (var db = reception.CreateContext())
        {
            await db.Database.OpenConnectionAsync();
            await Replica.UpsertAsync(db, SyncTables.Find("members")!, [Row(new { id = memberId, member_no = 3, first_name = "Lina", last_name = "Haddad", qr_code = "TF1-ABCDEFGH", photo_file = "lina.jpg", created_at = Time(0), updated_at = Time(0) })], CancellationToken.None);
        }

        receptionServer.Photos[memberId] = [1, 2, 3];
        receptionServer.Token = "token-2";
        Assert.Equal(1, await receptionEngine.DownloadPhotosAsync(10));
        Assert.Equal(1, receptionServer.Logins);
        await using var connection = reception.OpenConnection();
        Assert.Equal(new byte[] { 1, 2, 3 }, (await Bookkeeping.PhotoAsync(connection, memberId, CancellationToken.None))!.Value.Bytes);
    }

    [Fact]
    public async Task A_server_restore_is_seen_also_when_the_station_loads_from_zero_after_an_upgrade()
    {
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(5, await StockAsync(10));

        // An app upgrade keeps the rows and starts the sync from 0; meanwhile the server was restored without movement 100.
        await store.SetMetaAsync("cursor", "0");
        server.Restore(keep: ["staff", "settings", "product_categories", "products"]);
        server.Add("stock_movements", new { id = 200, product_id = 10, quantity = 9, type = "StockIn", staff_id = 4, at = Time(1) });
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(9, await StockAsync(10));
        await using var db = store.CreateContext();
        Assert.Null(await db.StockMovements.FindAsync(100L));
    }

    [Fact]
    public async Task Rows_this_version_cannot_read_are_skipped_and_loaded_again_at_the_next_start()
    {
        server.Add("products", new { id = 11, name_ar = "عصير", category_id = 1, is_active = true }); // an older server: no name_en, price, times
        server.Add("stock_movements", new { id = 102, product_id = 10, quantity = 4, type = "Gift", staff_id = 4, at = Time(2) }); // a newer server
        server.Add("stock_movements", new { id = 103, product_id = 10, quantity = 2, type = "StockIn", staff_id = 4, at = Time(3) });
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(7, await StockAsync(10));
        await using (var db = store.CreateContext())
        {
            var juice = await db.Products.AsNoTracking().SingleAsync(p => p.Id == 11);
            Assert.Equal(("", 0m, Currency.Usd), (juice.NameEn, juice.Price, juice.PriceCurrency));
        }

        Assert.Equal("1", await store.GetMetaAsync("skipped_rows"));
        await engine.DisposeAsync();
        store.Dispose();
        SqliteConnection.ClearAllPools();
        store = await StationStore.OpenAsync(Path.Combine(folder, "cafeteria.db"), ModelScope.Cafeteria, new FixedStationKey(key));
        engine = await SyncEngine.CreateAsync(store, server);
        Assert.Equal("0", await store.GetMetaAsync("cursor"));
        Assert.Null(await store.GetMetaAsync("skipped_rows"));
    }

    [Fact]
    public async Task This_PC_knows_its_own_check_ins_by_its_database_id_not_its_name()
    {
        var hub = new SampleLiveConnection();
        var live = new StationLive(hub, engine);
        var seen = new List<long>();
        live.CheckInRecorded += c => seen.Add(c.Id);

        // Two PCs called "Cafeteria 1": the other one's check-in is shown here, this PC's own echo is not.
        hub.PublishCheckIn(CheckIn(1, "Cafeteria 1") with { StationId = store.StationId });
        hub.PublishCheckIn(CheckIn(2, "Cafeteria 1") with { StationId = "the-other-pc" });
        hub.PublishCheckIn(CheckIn(3, "Cafeteria 1"));
        Assert.True(await engine.SyncNowAsync());
        Assert.Equal(new long[] { 2, 3 }, seen);
    }

    private async Task<int> StockAsync(int productId)
    {
        await using var db = store.CreateContext();
        return await db.StockMovements.Where(m => m.ProductId == productId).SumAsync(m => m.Quantity);
    }

    private static SaleCreateOp Sale(int productId, int quantity) =>
        new(new CreateSaleRequest("Cafeteria 1", [new SaleLineRequest(productId, quantity)]), "7KQ2-00001");

    private static DateTime Time(int minutes) => new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc).AddMinutes(minutes);

    private static CheckInResultDto CheckIn(long id, string station) =>
        new(id, CheckInResult.Active, true, Time(1), station, CheckInMethod.QrCode, null, null, null, null, null, null, null, 0, 0, null);

    private static JsonElement Row(object values)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var property in values.GetType().GetProperties())
            {
                writer.WritePropertyName(property.Name);
                RowCodec.Write(writer, property.GetValue(values));
            }

            writer.WriteEndObject();
        }

        return JsonDocument.Parse(buffer.ToArray()).RootElement.Clone();
    }

    /// <summary>A server in memory: rows with versions, a push handler, and a switch for the network.</summary>
    private sealed class FakeServer : ISyncTransport
    {
        private readonly List<SyncRowDto> rows = [];
        private Guid epoch = Guid.NewGuid();
        private long version;

        public const string Password = "pw";

        public string? AccessToken { get; set; } = "token";

        /// <summary>The token the server accepts now (another one gets 401, like an expired one).</summary>
        public string Token { get; set; } = "token";

        public int Logins { get; private set; }

        public bool Down { get; set; }

        public bool PushDown { get; set; }

        /// <summary>Thrown by the push (e.g. a 500 error page).</summary>
        public Exception? PushFailure { get; set; }

        /// <summary>Thrown by the pull.</summary>
        public Exception? PullFailure { get; set; }

        public Dictionary<Guid, byte[]> Photos { get; } = [];

        public List<SyncOperationDto> Pushed { get; } = [];

        /// <summary>The server's answer to each operation; null = it takes none of them now (no results).</summary>
        public Func<SyncOperationDto, SyncOpResultDto>? OnPush { get; set; } = op => new SyncOpResultDto(op.OpId, SyncOpStatus.Applied, Outcome: new SyncOpOutcome());

        /// <summary>Adds (or replaces, by id) a row; its values are written like the server writes them (RowCodec).</summary>
        public void Add(string table, object row)
        {
            var properties = row.GetType().GetProperties();
            var id = properties.Single(p => p.Name == "id").GetValue(row);
            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();
                foreach (var property in properties)
                {
                    writer.WritePropertyName(property.Name);
                    RowCodec.Write(writer, property.GetValue(row));
                }

                writer.WriteNumber("row_version", ++version);
                writer.WriteEndObject();
            }

            var key = Convert.ToString(id, System.Globalization.CultureInfo.InvariantCulture);
            rows.RemoveAll(r => r.Table == table && r.Data.GetProperty("id").ToString() == key);
            rows.Add(new SyncRowDto(table, version, JsonDocument.Parse(buffer.ToArray()).RootElement.Clone()));
        }

        /// <summary>A restore: a new epoch, lower versions, only some tables.</summary>
        public void Restore(IReadOnlyCollection<string> keep)
        {
            epoch = Guid.NewGuid();
            var kept = rows.Where(r => keep.Contains(r.Table)).ToList();
            rows.Clear();
            version = 0;
            foreach (var row in kept)
            {
                version++;
                rows.Add(row with { Version = version });
            }
        }

        public Task<SyncChangesDto> GetSyncChangesAsync(string scope, long since, int limit, CancellationToken ct = default)
        {
            if (Down)
            {
                throw new HttpRequestException("down");
            }

            if (PullFailure is { } failure)
            {
                throw failure;
            }

            CheckToken();
            var page = rows.Where(r => r.Version > since).OrderBy(r => r.Version).Take(limit).ToList();
            var next = page.Count > 0 ? page[^1].Version : since;
            return Task.FromResult(new SyncChangesDto(epoch, since, next, rows.Count(r => r.Version > next) > 0, version, page, []));
        }

        public Task<SyncPushResponse> PushSyncAsync(SyncPushRequest request, CancellationToken ct = default)
        {
            if (Down || PushDown)
            {
                throw new HttpRequestException("down");
            }

            if (PushFailure is { } failure)
            {
                throw failure;
            }

            CheckToken();
            if (OnPush is not { } answer)
            {
                return Task.FromResult(new SyncPushResponse([]));
            }

            Pushed.AddRange(request.Operations);
            return Task.FromResult(new SyncPushResponse(request.Operations.Select(answer).ToList()));
        }

        public Task<byte[]?> GetMemberPhotoAsync(Guid id, CancellationToken ct = default)
        {
            if (Down)
            {
                throw new HttpRequestException("down");
            }

            CheckToken();
            return Task.FromResult(Photos.GetValueOrDefault(id));
        }

        public Task<LoginResponse> LoginAsync(string username, string password, CancellationToken ct = default)
        {
            if (Down)
            {
                throw new HttpRequestException("down");
            }

            if (password != Password)
            {
                throw new GymApiException(HttpStatusCode.Unauthorized, "invalid_login", "Wrong username or password.");
            }

            Logins++;
            AccessToken = Token;
            var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{{\"stamp\":\"{Guid.NewGuid()}\"}}")).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            var staff = new StaffDto(4, "Ahmad", null, StaffType.Cashier, true, username, StaffRole.Cashier, true, Time(0), null);
            return Task.FromResult(new LoginResponse(
                $"e30.{payload}.sig", Time(0).AddHours(12), staff, new AccessDto(false, [PermissionNames.AppReception, PermissionNames.AppCafeteria])));
        }

        private void CheckToken()
        {
            if (AccessToken != Token)
            {
                throw new GymApiException(HttpStatusCode.Unauthorized, "unauthorized", "The login is no longer valid.");
            }
        }

        public Task<HealthResponse> GetHealthAsync(CancellationToken cancellationToken = default) => Task.FromResult(new HealthResponse("ok", "test"));
    }
}
