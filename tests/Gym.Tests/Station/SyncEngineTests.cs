using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using Gym.Client;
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
/// on top of new server data; a restored server is loaded again from scratch.
/// </summary>
public sealed class SyncEngineTests : IAsyncLifetime
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "titanfit-engine-" + Guid.NewGuid().ToString("N"));
    private readonly FakeServer server = new();
    private StationStore store = null!;
    private SyncEngine engine = null!;

    public async Task InitializeAsync()
    {
        store = await StationStore.OpenAsync(Path.Combine(folder, "cafeteria.db"), ModelScope.Cafeteria, new FixedStationKey(RandomNumberGenerator.GetBytes(32)));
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

    private async Task<int> StockAsync(int productId)
    {
        await using var db = store.CreateContext();
        return await db.StockMovements.Where(m => m.ProductId == productId).SumAsync(m => m.Quantity);
    }

    private static SaleCreateOp Sale(int productId, int quantity) =>
        new(new CreateSaleRequest("Cafeteria 1", [new SaleLineRequest(productId, quantity)]), "7KQ2-00001");

    private static DateTime Time(int minutes) => new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc).AddMinutes(minutes);

    /// <summary>A server in memory: rows with versions, a push handler, and a switch for the network.</summary>
    private sealed class FakeServer : ISyncTransport
    {
        private readonly List<SyncRowDto> rows = [];
        private Guid epoch = Guid.NewGuid();
        private long version;

        public string? AccessToken { get; set; } = "token";

        public bool Down { get; set; }

        public bool PushDown { get; set; }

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

            if (OnPush is not { } answer)
            {
                return Task.FromResult(new SyncPushResponse([]));
            }

            Pushed.AddRange(request.Operations);
            return Task.FromResult(new SyncPushResponse(request.Operations.Select(answer).ToList()));
        }

        public Task<byte[]?> GetMemberPhotoAsync(Guid id, CancellationToken ct = default) => Task.FromResult<byte[]?>(null);

        public Task<LoginResponse> LoginAsync(string username, string password, CancellationToken ct = default) =>
            Task.FromException<LoginResponse>(new HttpRequestException("not used"));

        public Task<HealthResponse> GetHealthAsync(CancellationToken cancellationToken = default) => Task.FromResult(new HealthResponse("ok", "test"));
    }
}
