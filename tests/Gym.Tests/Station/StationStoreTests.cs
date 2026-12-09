using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Gym.Contracts;
using Gym.Domain;
using Gym.Infrastructure.Persistence;
using Gym.Infrastructure.Sync;
using Gym.Station;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;

namespace Gym.Tests.Station;

/// <summary>The station database: encrypted, its bookkeeping (outbox, needs attention, offline logins, receipt numbers).</summary>
public sealed class StationStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "titanfit-store-" + Guid.NewGuid().ToString("N"));
    private readonly byte[] key = RandomNumberGenerator.GetBytes(32);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private string DbPath(ModelScope scope = ModelScope.Reception) => Path.Combine(folder, StationStore.FileName(scope));

    [Fact]
    public async Task The_database_is_encrypted_and_needs_its_key()
    {
        using (var store = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key)))
        {
            Assert.Equal("created", store.SchemaAction);
            Assert.Contains("community", await store.CipherVersionAsync(), StringComparison.OrdinalIgnoreCase);
            await store.SetMetaAsync("secret", "member data");
        }

        SqliteConnection.ClearAllPools();
        Assert.False(StationStore.LooksUnencrypted(DbPath()));
        Assert.DoesNotContain("member data", System.Text.Encoding.UTF8.GetString(await File.ReadAllBytesAsync(DbPath())), StringComparison.Ordinal);
        await Assert.ThrowsAnyAsync<Exception>(() => StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(RandomNumberGenerator.GetBytes(32))));

        SqliteConnection.ClearAllPools();
        using var again = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key));
        Assert.Equal("kept", again.SchemaAction);
        Assert.Equal("member data", await again.GetMetaAsync("secret"));
    }

    [Fact]
    public async Task Receipt_numbers_never_repeat_on_a_station_also_after_a_restart()
    {
        var numbers = new List<string>();
        string code;
        using (var store = await StationStore.OpenAsync(DbPath(ModelScope.Cafeteria), ModelScope.Cafeteria, new FixedStationKey(key)))
        {
            code = store.StationCode;
            await using var connection = store.OpenConnection();
            numbers.Add(await store.NextReceiptNumberAsync(connection, null, CancellationToken.None));
            numbers.Add(await store.NextReceiptNumberAsync(connection, null, CancellationToken.None));
        }

        SqliteConnection.ClearAllPools();
        using (var store = await StationStore.OpenAsync(DbPath(ModelScope.Cafeteria), ModelScope.Cafeteria, new FixedStationKey(key)))
        {
            Assert.Equal(code, store.StationCode);
            await using var connection = store.OpenConnection();
            numbers.Add(await store.NextReceiptNumberAsync(connection, null, CancellationToken.None));
        }

        Assert.Matches("^[0-9A-Z]{4}$", code);
        Assert.Equal(new[] { $"{code}-00001", $"{code}-00002", $"{code}-00003" }, numbers);
    }

    [Fact]
    public async Task The_outbox_keeps_the_order_and_a_refused_operation_moves_to_needs_attention()
    {
        using var store = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key));
        await using var connection = store.OpenConnection();
        var at = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
        var first = new OutboxEntry(0, Guid.NewGuid(), SyncOpKinds.CheckIn, at, 2, "Sara", true, "{}", "TF1-A", 0, null);
        var second = first with { OpId = Guid.NewGuid(), Kind = SyncOpKinds.MemberCreate, At = at.AddMinutes(1), Summary = "New member" };
        var third = first with { OpId = Guid.NewGuid(), At = at.AddMinutes(2) };
        foreach (var entry in new[] { first, second, third })
        {
            await Bookkeeping.AddAsync(connection, null, entry, CancellationToken.None);
        }

        Assert.Equal(new[] { first.OpId, second.OpId, third.OpId }, (await Bookkeeping.PendingAsync(connection, null, CancellationToken.None)).Select(e => e.OpId));
        await Bookkeeping.MarkAckedAsync(connection, null, first.OpId, null, CancellationToken.None);
        await Bookkeeping.MoveToAttentionAsync(connection, null, second, "duplicate_national_no", "Another member already has this national number.", at.AddHours(1), CancellationToken.None);

        Assert.Equal(1, await Bookkeeping.CountAsync(connection, null, CancellationToken.None));
        Assert.Equal(new[] { third.OpId }, (await Bookkeeping.PendingAsync(connection, null, CancellationToken.None)).Select(e => e.OpId));
        Assert.Equal(new[] { first.OpId, third.OpId }, (await Bookkeeping.PendingAsync(connection, null, CancellationToken.None, withAcked: true)).Select(e => e.OpId));
        var attention = Assert.Single(await Bookkeeping.AttentionAsync(connection, CancellationToken.None));
        Assert.Equal((second.OpId, SyncOpKinds.MemberCreate, "duplicate_national_no", "Sara", "New member"), (attention.OpId, attention.Kind, attention.Code, attention.StaffName, attention.Summary));

        await Bookkeeping.RemoveAckedAsync(connection, null, CancellationToken.None);
        await Bookkeeping.DismissAsync(connection, second.OpId, CancellationToken.None);
        Assert.Empty(await Bookkeeping.AttentionAsync(connection, CancellationToken.None));
        Assert.Equal(new[] { third.OpId }, (await Bookkeeping.PendingAsync(connection, null, CancellationToken.None, withAcked: true)).Select(e => e.OpId));
    }

    [Fact]
    public async Task An_offline_login_needs_an_earlier_online_login_with_the_same_password()
    {
        using var store = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key));
        await using var connection = store.OpenConnection();
        var sara = new StaffDto(2, "Sara", null, StaffType.Reception, true, "sara", StaffRole.Reception, true, DateTime.UtcNow, null);
        Assert.False(await Bookkeeping.HasLoginAsync(connection, "sara", CancellationToken.None));

        var stamp = Guid.NewGuid().ToString("D");
        await Bookkeeping.RememberLoginAsync(connection, " Sara ", sara, "secret-1", DateTime.UtcNow, stamp, CancellationToken.None);
        Assert.Equal(stamp, Assert.Single(await Bookkeeping.LoginsAsync(connection, null, CancellationToken.None)).Stamp);
        Assert.True(await Bookkeeping.HasLoginAsync(connection, "SARA", CancellationToken.None));
        var login = await Bookkeeping.VerifyLoginAsync(connection, "sara", "secret-1", CancellationToken.None);
        Assert.Equal((2, "Sara", StaffRole.Reception), (login!.StaffId, login.FullName, login.Role));
        Assert.Null(await Bookkeeping.VerifyLoginAsync(connection, "sara", "secret-2", CancellationToken.None));

        // The password itself is never stored: only a salted PBKDF2 verifier (in the encrypted database).
        var verifier = await StationStore.ScalarAsync(connection, null, "SELECT verifier FROM local_logins", CancellationToken.None);
        Assert.DoesNotContain("secret-1", verifier!, StringComparison.Ordinal);

        await Bookkeeping.RevokeLoginAsync(connection, null, "sara", CancellationToken.None);
        Assert.Null(await Bookkeeping.VerifyLoginAsync(connection, "sara", "secret-1", CancellationToken.None));
    }

    [Fact]
    public async Task A_changed_model_rebuilds_the_tables_keeping_rows_and_waiting_operations()
    {
        using (var store = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key)))
        {
            await using var connection = store.OpenConnection();
            await StationStore.ExecuteAsync(
                connection, null,
                "INSERT INTO plans (id, days, price, price_currency, is_active, row_version) VALUES (7, 30, '20', 'Usd', 1, 15);" +
                "ALTER TABLE plans DROP COLUMN is_active; UPDATE local_meta SET value = 'OLD' WHERE key = 'schema_hash';" +
                "INSERT INTO local_meta (key, value) VALUES ('cursor', '15');",
                CancellationToken.None);
            await Bookkeeping.AddAsync(
                connection, null, new OutboxEntry(0, Guid.NewGuid(), SyncOpKinds.CheckIn, DateTime.UtcNow, 1, null, true, "{}", null, 0, null), CancellationToken.None);
        }

        SqliteConnection.ClearAllPools();
        using var upgraded = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key));
        Assert.Equal("upgraded", upgraded.SchemaAction);
        await using var check = upgraded.OpenConnection();
        Assert.Equal(1, await Bookkeeping.CountAsync(check, null, CancellationToken.None));
        Assert.Equal("30", await StationStore.ScalarAsync(check, null, "SELECT days FROM plans WHERE id = 7", CancellationToken.None));
        Assert.Equal("0", await StationStore.GetMetaAsync(check, null, "cursor", CancellationToken.None));
    }

    [Fact]
    public async Task A_new_required_text_time_or_amount_column_gets_a_default_EF_can_read()
    {
        var memberId = Guid.NewGuid();
        using (var store = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key)))
        {
            await using var db = store.CreateContext();
            await db.Database.OpenConnectionAsync();
            var created = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
            await Replica.UpsertAsync(db, SyncTables.Find("members")!, [Row(new { id = memberId, member_no = 7, first_name = "Lina", last_name = "Haddad", qr_code = "TF1-ABCDEFGH", created_at = created, updated_at = created })], CancellationToken.None);
            await Replica.UpsertAsync(db, SyncTables.Find("plans")!, [Row(new { id = 3, days = 30, price = 20m, price_currency = "Usd", is_active = true })], CancellationToken.None);

            // An older app version's tables: a required text (first_name), time (created_at) and amount (price) column is
            // missing (plans is made again without price: a check constraint uses that column, so it cannot be dropped).
            await StationStore.ExecuteAsync(
                db.Database.GetDbConnection(), null,
                "ALTER TABLE members DROP COLUMN first_name; ALTER TABLE members DROP COLUMN created_at;" +
                "CREATE TABLE old_plans AS SELECT id, days, price_currency, is_active, row_version FROM plans; DROP TABLE plans; ALTER TABLE old_plans RENAME TO plans;" +
                "UPDATE local_meta SET value = 'OLD' WHERE key = 'schema_hash';",
                CancellationToken.None);
        }

        SqliteConnection.ClearAllPools();
        using var upgraded = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key));
        Assert.Equal("upgraded", upgraded.SchemaAction);
        await using var check = upgraded.CreateContext();
        var member = await check.Members.AsNoTracking().SingleAsync();
        Assert.Equal((memberId, "", "Haddad", DateTime.MinValue), (member.Id, member.FirstName, member.LastName, member.CreatedAt));
        var plan = await check.Plans.AsNoTracking().SingleAsync();
        Assert.Equal((3, 0m, Currency.Usd), (plan.Id, plan.Price, plan.PriceCurrency));
    }

    [Fact]
    public async Task A_row_without_a_required_column_gets_the_model_default_and_an_unknown_value_is_skipped()
    {
        using var store = await StationStore.OpenAsync(DbPath(ModelScope.Cafeteria), ModelScope.Cafeteria, new FixedStationKey(key));
        await using var db = store.CreateContext();
        await db.Database.OpenConnectionAsync();

        // From an older server (or a before-image saved by an older app): no name_en, price, created_at, price_currency.
        var skipped = await Replica.UpsertAsync(db, SyncTables.Find("products")!, [Row(new { id = 11, name_ar = "عصير", category_id = 1, is_active = true })], CancellationToken.None);
        Assert.Equal(0, skipped);
        var product = await db.Products.AsNoTracking().SingleAsync(p => p.Id == 11);
        Assert.Equal(("", 0m, DateTime.MinValue, Currency.Usd), (product.NameEn, product.Price, product.CreatedAt, product.PriceCurrency));

        // A value a newer server added (an enum value this version does not know): that row is skipped, the others are written.
        skipped = await Replica.UpsertAsync(
            db, SyncTables.Find("stock_movements")!,
            [Row(new { id = 1, product_id = 11, quantity = 5, type = "Gift", staff_id = 4, at = DateTime.UtcNow }),
             Row(new { id = 2, product_id = 11, quantity = 3, type = "StockIn", staff_id = 4, at = DateTime.UtcNow })],
            CancellationToken.None);
        Assert.Equal(1, skipped);
        Assert.Equal(new[] { 2L }, await db.StockMovements.AsNoTracking().Select(m => m.Id).ToListAsync());
    }

    [Fact]
    public async Task An_upgrade_from_plans_in_months_gives_the_copied_plans_their_days()
    {
        // v0.8: the station's copy from the app version before (plans.months) is rebuilt; the days come from the months
        // like the server's migration, so an offline renewal right after the update works.
        using (var store = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key)))
        {
            await using var connection = store.OpenConnection();
            await StationStore.ExecuteAsync(
                connection, null,
                "CREATE TABLE old_plans AS SELECT id, days AS months, price, price_currency, is_active, row_version FROM plans; DROP TABLE plans; ALTER TABLE old_plans RENAME TO plans;" +
                "INSERT INTO plans (id, months, price, price_currency, is_active, row_version) VALUES (1, 1, '20', 'Usd', 1, 1), (2, 3, '55', 'Usd', 1, 2), (4, 12, '180', 'Usd', 1, 3), (5, 24, '300', 'Usd', 0, 4);" +
                "UPDATE local_meta SET value = 'OLD' WHERE key = 'schema_hash';",
                CancellationToken.None);

            // The memberships' SQL (kind and months of the old subscriptions table) gives the same days.
            var membership = DerivedColumns.Sql("subscriptions", "days", new HashSet<string> { "kind", "months" })!;
            Assert.Equal("365", await StationStore.ScalarAsync(connection, null, $"SELECT {membership} FROM (SELECT 'Membership' AS kind, 12 AS months)", CancellationToken.None));
            Assert.Equal("90", await StationStore.ScalarAsync(connection, null, $"SELECT {membership} FROM (SELECT 'Membership' AS kind, 3 AS months)", CancellationToken.None));
            Assert.Equal("0", await StationStore.ScalarAsync(connection, null, $"SELECT {membership} FROM (SELECT 'PrivateTraining' AS kind, 2 AS months)", CancellationToken.None));
            Assert.Null(DerivedColumns.Sql("subscriptions", "days", new HashSet<string> { "kind", "days" }));
        }

        SqliteConnection.ClearAllPools();
        using var upgraded = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key));
        Assert.Equal("upgraded", upgraded.SchemaAction);
        await using var check = upgraded.CreateContext();
        Assert.Equal(
            new[] { (1, 30), (2, 90), (4, 365), (5, 730) },
            (await check.Plans.AsNoTracking().OrderBy(p => p.Id).ToListAsync()).Select(p => (p.Id, p.Days)));
    }

    [Fact]
    public async Task Rows_of_an_older_server_with_months_get_their_days()
    {
        using var store = await StationStore.OpenAsync(DbPath(), ModelScope.Reception, new FixedStationKey(key));
        await using var db = store.CreateContext();
        await db.Database.OpenConnectionAsync();

        // A plan and the payments as a server from before v0.8 sends them: months, no days.
        await Replica.UpsertAsync(db, SyncTables.Find("plans")!, [Row(new { id = 2, months = 3, price = 55m, price_currency = "Usd", is_active = true })], CancellationToken.None);
        Assert.Equal(90, (await db.Plans.AsNoTracking().SingleAsync(p => p.Id == 2)).Days);

        var membership = Row(new { id = 10, kind = "Membership", months = 12 });
        var service = Row(new { id = 11, kind = "PrivateTraining", months = 2 });
        var days = SyncTables.Columns(SyncTables.Find("subscriptions")!.EntityType(db)).Single(c => c.Name == "days");
        Assert.Equal(365, Replica.ValueOf(membership, days));
        Assert.Equal(0, Replica.ValueOf(service, days));

        // A row of this version keeps its own days.
        Assert.Equal(7, Replica.ValueOf(Row(new { id = 12, kind = "Membership", months = 0, days = 7 }), days));
    }

    [Fact]
    public void The_offline_login_takes_the_security_stamp_from_the_login_token()
    {
        var stamp = Guid.NewGuid();
        static string Part(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var token = $"{Part("{\"alg\":\"HS256\"}")}.{Part($"{{\"sub\":\"4\",\"stamp\":\"{stamp}\",\"name\":\"Ahmad ü\"}}")}.signature";

        Assert.Equal(stamp.ToString("D"), TokenClaims.Stamp(token));
        Assert.Null(TokenClaims.Stamp("not-a-token"));
        Assert.Null(TokenClaims.Stamp($"{Part("{}")}.{Part("{\"sub\":\"4\"}")}.x"));
        Assert.Null(TokenClaims.Stamp(null));
    }

    [Fact]
    public async Task Reception_and_cafeteria_starting_together_get_the_same_key()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var keyFolder = Path.Combine(folder, "local");
        var start = new ManualResetEventSlim();
        var tasks = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            start.Wait();
            return new DpapiStationKey(keyFolder).GetOrCreateKey();
        })).ToList();
        start.Set();
        var keys = await Task.WhenAll(tasks);

        Assert.All(keys, k => Assert.Equal(keys[0], k));
        Assert.Equal(keys[0], new DpapiStationKey(keyFolder).GetOrCreateKey());
        Assert.Equal(new[] { DpapiStationKey.FileName }, Directory.GetFiles(keyFolder).Select(Path.GetFileName));
    }

    /// <summary>A row as the server writes it (RowCodec).</summary>
    private static JsonElement Row(object values)
    {
        var buffer = new ArrayBufferWriter<byte>();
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

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }
}
