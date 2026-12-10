using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Gym.Station;

/// <summary>
/// The station's own database: a SQLCipher-encrypted SQLite file with the server's tables of this app (built from the same
/// EF model as the server's PostgreSQL database, <see cref="GymDbContext"/> with a station <see cref="ModelScope"/>) and the
/// station's bookkeeping tables (<c>local_*</c>: the outbox, the "needs attention" list, the provisional changes, the
/// offline logins, the photo cache, the sync state). One file per app: <c>%ProgramData%\TitanFit\local\reception.db</c>,
/// <c>cafeteria.db</c>. See docs/PLAN.md, "Local-first storage and sync".
/// </summary>
public sealed class StationStore : IDisposable
{
    /// <summary>The bookkeeping tables' own version (they are changed by hand, never rebuilt: they hold unsent operations).</summary>
    public const int BookkeepingVersion = 1;

    private static int initialized;

    private readonly DbContextOptions<GymDbContext> options;

    private StationStore(string path, ModelScope scope, string connectionString)
    {
        Path = path;
        Scope = scope;
        ConnectionString = connectionString;
        var builder = new DbContextOptionsBuilder<GymDbContext>();
        builder.UseSqlite(connectionString)
            .UseSnakeCaseNamingConvention()
            .ReplaceService<IModelCacheKeyFactory, GymModelCacheKeyFactory>();
        options = builder.Options;
    }

    public string Path { get; }

    public ModelScope Scope { get; }

    /// <summary>"reception" or "cafeteria".</summary>
    public string ScopeName => SyncTables.NameOf(Scope);

    public string ConnectionString { get; }

    /// <summary>The provisional keys and numbers of rows made on this station (negative).</summary>
    public ProvisionalValues Provisional { get; private set; } = new(0);

    /// <summary>This station database's id (sent with the operations).</summary>
    public string StationId { get; private set; } = "";

    /// <summary>4 characters in front of this station's receipt numbers (e.g. <c>7KQ2-00042</c>).</summary>
    public string StationCode { get; private set; } = "";

    /// <summary>What the last open did to the schema: "created", "kept" or "upgraded".</summary>
    public string SchemaAction { get; private set; } = "";

    /// <summary>The file name of an app's database in the station folder.</summary>
    public static string FileName(ModelScope scope) => SyncTables.NameOf(scope) + ".db";

    /// <summary>
    /// Opens (or creates) the database: checks it is SQLCipher, creates the tables, or rebuilds the server tables when the
    /// model changed (a new version of the app) keeping their rows and every bookkeeping table (the unsent operations stay).
    /// </summary>
    public static async Task<StationStore> OpenAsync(string path, ModelScope scope, IStationKeySource key, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(key);
        if (scope == ModelScope.Server)
        {
            throw new ArgumentOutOfRangeException(nameof(scope), scope, "A station database has a station scope.");
        }

        InitializeSqlCipher();
        if (System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)) is { Length: > 0 } folder)
        {
            StationFolder.Ensure(folder);
        }

        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Password = "x'" + Convert.ToHexString(key.GetOrCreateKey()) + "'",
            ForeignKeys = false,
            Pooling = true,
            DefaultTimeout = 30,
        }.ToString();
        var store = new StationStore(path, scope, connection);
        await store.InitializeAsync(ct);
        return store;
    }

    /// <summary>Loads SQLCipher as the SQLite library (once per process).</summary>
    public static void InitializeSqlCipher()
    {
        if (Interlocked.Exchange(ref initialized, 1) == 0)
        {
            SQLitePCL.Batteries_V2.Init();
        }
    }

    /// <summary>A context on this database (tracking; dispose it).</summary>
    public GymDbContext CreateContext() => new(options, Scope) { Provisional = Provisional };

    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        return connection;
    }

    /// <summary>The SQLCipher version in use ("4.6.1 community"); throws when the library has no encryption.</summary>
    public async Task<string> CipherVersionAsync(CancellationToken ct = default)
    {
        await using var connection = OpenConnection();
        var version = await ScalarAsync(connection, null, "PRAGMA cipher_version;", ct);
        return string.IsNullOrWhiteSpace(version)
            ? throw new InvalidOperationException("The SQLite library has no encryption (SQLCipher is not loaded).")
            : version;
    }

    /// <summary>True when the file starts with the plain SQLite header (it would not be encrypted).</summary>
    public static bool LooksUnencrypted(string path)
    {
        var header = "SQLite format 3\0"u8.ToArray();
        var bytes = new byte[header.Length];
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return file.Read(bytes, 0, bytes.Length) == bytes.Length && bytes.AsSpan().SequenceEqual(header);
    }

    public void Dispose() => SqliteConnection.ClearPool(new SqliteConnection(ConnectionString));

    // Sync state (local_meta)

    public async Task<string?> GetMetaAsync(string key, CancellationToken ct = default)
    {
        await using var connection = OpenConnection();
        return await GetMetaAsync(connection, null, key, ct);
    }

    public async Task SetMetaAsync(string key, string? value, CancellationToken ct = default)
    {
        await using var connection = OpenConnection();
        await SetMetaAsync(connection, null, key, value, ct);
    }

    internal static Task<string?> GetMetaAsync(DbConnection connection, DbTransaction? transaction, string key, CancellationToken ct) =>
        ScalarAsync(connection, transaction, "SELECT value FROM local_meta WHERE key = $key;", ct, ("$key", key));

    internal static async Task SetMetaAsync(DbConnection connection, DbTransaction? transaction, string key, string? value, CancellationToken ct)
    {
        if (value is null)
        {
            await ExecuteAsync(connection, transaction, "DELETE FROM local_meta WHERE key = $key;", ct, ("$key", key));
        }
        else
        {
            await ExecuteAsync(connection, transaction, "INSERT OR REPLACE INTO local_meta (key, value) VALUES ($key, $value);", ct, ("$key", key), ("$value", value));
        }
    }

    internal static async Task<long> GetLongAsync(DbConnection connection, DbTransaction? transaction, string key, CancellationToken ct) =>
        long.TryParse(await GetMetaAsync(connection, transaction, key, ct), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    internal static Task SetLongAsync(DbConnection connection, DbTransaction? transaction, string key, long value, CancellationToken ct) =>
        SetMetaAsync(connection, transaction, key, value.ToString(CultureInfo.InvariantCulture), ct);

    /// <summary>
    /// The next receipt number of this station (<c>7KQ2-00042</c>): the station code and a counter that never repeats on
    /// this PC (kept in the database, in the same transaction as the sale).
    /// </summary>
    internal async Task<string> NextReceiptNumberAsync(DbConnection connection, DbTransaction? transaction, CancellationToken ct)
    {
        var next = await GetLongAsync(connection, transaction, MetaKeys.ReceiptCounter, ct) + 1;
        await SetLongAsync(connection, transaction, MetaKeys.ReceiptCounter, next, ct);
        return FormatReceiptNumber(StationCode, next);
    }

    public static string FormatReceiptNumber(string stationCode, long counter) =>
        string.Create(CultureInfo.InvariantCulture, $"{stationCode}-{counter:D5}");

    internal static async Task<string?> ScalarAsync(
        DbConnection connection, DbTransaction? transaction, string sql, CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        var result = await command.ExecuteScalarAsync(ct);
        return result is null or DBNull ? null : Convert.ToString(result, CultureInfo.InvariantCulture);
    }

    internal static async Task<int> ExecuteAsync(
        DbConnection connection, DbTransaction? transaction, string sql, CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        return await command.ExecuteNonQueryAsync(ct);
    }

    internal static DbCommand Command(DbConnection connection, DbTransaction? transaction, string sql, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }

        return command;
    }

    private async Task InitializeAsync(CancellationToken ct)
    {
        await using var connection = OpenConnection();
        if (string.IsNullOrWhiteSpace(await ScalarAsync(connection, null, "PRAGMA cipher_version;", ct)))
        {
            throw new InvalidOperationException("The SQLite library has no encryption (SQLCipher is not loaded): the station database is not opened.");
        }

        await ScalarAsync(connection, null, "PRAGMA journal_mode = WAL;", ct);
        await ExecuteAsync(connection, null, BookkeepingSchema, ct);
        if (Scope == ModelScope.Reception)
        {
            await ExecuteAsync(connection, null, PhotoSchema, ct);
        }

        using var model = CreateContext();
        var script = model.Database.GenerateCreateScript();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(script)));
        var stored = await GetMetaAsync(connection, null, MetaKeys.SchemaHash, ct);
        var tables = await ReplicaTablesAsync(connection, ct);
        if (stored is null && tables.Count == 0)
        {
            await using var transaction = await connection.BeginTransactionAsync(ct);
            await ExecuteAsync(connection, transaction, script, ct);
            await SetMetaAsync(connection, transaction, MetaKeys.SchemaHash, hash, ct);
            await SetMetaAsync(connection, transaction, MetaKeys.Scope, ScopeName, ct);
            await transaction.CommitAsync(ct);
            SchemaAction = "created";
        }
        else if (stored != hash)
        {
            await UpgradeAsync(connection, model, script, hash, tables, ct);
            SchemaAction = "upgraded";
        }
        else
        {
            SchemaAction = "kept";
        }

        if (await GetLongAsync(connection, null, MetaKeys.SkippedRows, ct) > 0)
        {
            // The last version skipped rows it could not read: download everything again (this version may read them).
            await SetLongAsync(connection, null, MetaKeys.Cursor, 0, ct);
            await SetMetaAsync(connection, null, MetaKeys.SkippedRows, null, ct);
        }

        StationId = await GetMetaAsync(connection, null, MetaKeys.StationId, ct) ?? "";
        if (StationId.Length == 0)
        {
            StationId = Guid.NewGuid().ToString("N");
            await SetMetaAsync(connection, null, MetaKeys.StationId, StationId, ct);
        }

        StationCode = await GetMetaAsync(connection, null, MetaKeys.StationCode, ct) ?? "";
        if (StationCode.Length == 0)
        {
            StationCode = RandomNumberGenerator.GetString("0123456789ABCDEFGHJKMNPQRSTVWXYZ", 4);
            await SetMetaAsync(connection, null, MetaKeys.StationCode, StationCode, ct);
        }

        Provisional = new ProvisionalValues(await LowestProvisionalAsync(connection, ct));
    }

    /// <summary>
    /// A new app version changed the model: the server tables are rebuilt from the new model, their rows are copied over
    /// (the columns both have; a column derived from an older one gets its value, <see cref="DerivedColumns"/>; a new
    /// required column gets the model's default, written through its type mapping so EF reads it back), and the sync
    /// starts again from 0 (a full download fills the new columns). The bookkeeping tables
    /// (outbox, needs attention, provisional changes, logins, photos) are not touched.
    /// </summary>
    private static async Task UpgradeAsync(
        SqliteConnection connection, GymDbContext model, string script, string hash, IReadOnlyList<string> oldTables, CancellationToken ct)
    {
        await using var transaction = await connection.BeginTransactionAsync(ct);
        foreach (var table in oldTables)
        {
            await ExecuteAsync(connection, transaction, $"DROP TABLE IF EXISTS \"tmp_{table}\";", ct);
            await ExecuteAsync(connection, transaction, $"CREATE TABLE \"tmp_{table}\" AS SELECT * FROM \"{table}\";", ct);
            await ExecuteAsync(connection, transaction, $"DROP TABLE \"{table}\";", ct);
        }

        await ExecuteAsync(connection, transaction, script, ct);
        foreach (var table in oldTables)
        {
            var newColumns = await ColumnsAsync(connection, transaction, table, ct);
            if (newColumns.Count > 0)
            {
                var oldColumns = (await ColumnsAsync(connection, transaction, "tmp_" + table, ct)).Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
                var properties = ModelColumns(model, table);
                await using DbCommand copy = connection.CreateCommand();
                copy.Transaction = transaction;
                var names = new List<string>();
                var values = new List<string>();
                foreach (var column in newColumns)
                {
                    if (oldColumns.Contains(column.Name))
                    {
                        names.Add($"\"{column.Name}\"");
                        values.Add($"\"{column.Name}\"");
                    }
                    else if (DerivedColumns.Sql(table, column.Name, oldColumns) is { } derived)
                    {
                        // v0.8: a column that replaced an older one (plans.days from months), computed like the server.
                        names.Add($"\"{column.Name}\"");
                        values.Add(derived);
                    }
                    else if (column.NotNull && column.Default is null)
                    {
                        // A new required column: the model's default as EF writes it (a time or an amount is text here).
                        var parameter = "$d" + values.Count.ToString(CultureInfo.InvariantCulture);
                        if (properties.GetValueOrDefault(column.Name) is { } property)
                        {
                            copy.Parameters.Add(property.GetRelationalTypeMapping().CreateParameter(copy, parameter, Replica.ModelDefault(property), nullable: false));
                        }
                        else
                        {
                            copy.Parameters.Add(new SqliteParameter(parameter, column.Type.Contains("TEXT", StringComparison.OrdinalIgnoreCase) ? "" : 0));
                        }

                        names.Add($"\"{column.Name}\"");
                        values.Add(parameter);
                    }
                }

                if (names.Count > 0)
                {
                    copy.CommandText = $"INSERT OR REPLACE INTO \"{table}\" ({string.Join(", ", names)}) SELECT {string.Join(", ", values)} FROM \"tmp_{table}\";";
                    await copy.ExecuteNonQueryAsync(ct);
                }
            }

            await ExecuteAsync(connection, transaction, $"DROP TABLE \"tmp_{table}\";", ct);
        }

        // Everything is downloaded again at the next sync; until then the copied rows are used (also offline).
        await SetLongAsync(connection, transaction, MetaKeys.Cursor, 0, ct);
        await SetMetaAsync(connection, transaction, MetaKeys.SchemaHash, hash, ct);
        await SetMetaAsync(connection, transaction, MetaKeys.UpgradedAt, DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture), ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>The model's properties of a table by column name.</summary>
    private static Dictionary<string, Microsoft.EntityFrameworkCore.Metadata.IProperty> ModelColumns(GymDbContext model, string table)
    {
        var entityType = model.Model.GetEntityTypes().FirstOrDefault(e => e.GetTableName() == table);
        return entityType is null
            ? new Dictionary<string, Microsoft.EntityFrameworkCore.Metadata.IProperty>(StringComparer.Ordinal)
            : SyncTables.Columns(entityType).ToDictionary(c => c.Name, c => c.Property, StringComparer.Ordinal);
    }

    private static async Task<IReadOnlyList<string>> ReplicaTablesAsync(SqliteConnection connection, CancellationToken ct)
    {
        var tables = new List<string>();
        await using var command = Command(
            connection, null,
            "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'local\\_%' ESCAPE '\\' AND name NOT LIKE 'sqlite\\_%' ESCAPE '\\' AND name NOT LIKE 'tmp\\_%' ESCAPE '\\' ORDER BY name;");
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }

    internal sealed record ColumnInfo(string Name, string Type, bool NotNull, string? Default);

    internal static async Task<IReadOnlyList<ColumnInfo>> ColumnsAsync(DbConnection connection, DbTransaction? transaction, string table, CancellationToken ct)
    {
        var columns = new List<ColumnInfo>();
        await using var command = Command(connection, transaction, $"PRAGMA table_info(\"{table}\");");
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            columns.Add(new ColumnInfo(
                reader.GetString(1),
                reader.IsDBNull(2) ? "" : reader.GetString(2),
                reader.GetInt64(3) != 0,
                reader.IsDBNull(4) ? null : reader.GetString(4)));
        }

        return columns;
    }

    /// <summary>The lowest provisional key or number in use (0 when none), so new ones never repeat after a restart.</summary>
    private async Task<long> LowestProvisionalAsync(SqliteConnection connection, CancellationToken ct)
    {
        long lowest = 0;
        using var db = CreateContext();
        foreach (var table in SyncTables.For(Scope))
        {
            var entityType = table.EntityType(db);
            foreach (var column in SyncTables.Columns(entityType))
            {
                var isProvisional = column.Property.IsPrimaryKey()
                    || (table.Name, column.Name) is ("members", "member_no") or ("sales", "number");
                if (!isProvisional || (column.Property.ClrType != typeof(int) && column.Property.ClrType != typeof(long)))
                {
                    continue;
                }

                var min = await ScalarAsync(connection, null, $"SELECT MIN(\"{column.Name}\") FROM \"{table.Name}\";", ct);
                if (long.TryParse(min, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                {
                    lowest = Math.Min(lowest, value);
                }
            }
        }

        return lowest;
    }

    private const string BookkeepingSchema = """
        CREATE TABLE IF NOT EXISTS local_meta (key TEXT NOT NULL PRIMARY KEY, value TEXT);
        CREATE TABLE IF NOT EXISTS local_outbox (
            seq INTEGER PRIMARY KEY AUTOINCREMENT,
            op_id TEXT NOT NULL UNIQUE,
            kind TEXT NOT NULL,
            at TEXT NOT NULL,
            staff_id INTEGER NOT NULL,
            staff_name TEXT,
            offline INTEGER NOT NULL,
            payload TEXT NOT NULL,
            summary TEXT,
            attempts INTEGER NOT NULL DEFAULT 0,
            last_error TEXT,
            acked INTEGER NOT NULL DEFAULT 0,
            outcome TEXT);
        CREATE TABLE IF NOT EXISTS local_attention (
            op_id TEXT NOT NULL PRIMARY KEY,
            kind TEXT NOT NULL,
            at TEXT NOT NULL,
            staff_id INTEGER,
            staff_name TEXT,
            payload TEXT NOT NULL,
            summary TEXT,
            code TEXT,
            message TEXT,
            rejected_at TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS local_overlay (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            op_id TEXT NOT NULL,
            table_name TEXT NOT NULL,
            row_key TEXT NOT NULL,
            kind TEXT NOT NULL,
            before TEXT,
            UNIQUE (table_name, row_key));
        CREATE TABLE IF NOT EXISTS local_logins (
            username TEXT NOT NULL PRIMARY KEY,
            staff_id INTEGER NOT NULL,
            full_name TEXT NOT NULL,
            role TEXT NOT NULL,
            verifier TEXT NOT NULL,
            stamp TEXT,
            signed_in_at TEXT NOT NULL);
        INSERT OR IGNORE INTO local_meta (key, value) VALUES ('bookkeeping_version', '1');
        """;

    /// <summary>
    /// The member photo cache and (v0.8) the staff photo cache for the attendance kiosk card: on a Reception PC only (a
    /// Cafeteria PC holds no member data and no photos at all). A cached photo counts only while its file name is the one
    /// in the synced row, so a changed or removed photo is never shown.
    /// </summary>
    private const string PhotoSchema = """
        CREATE TABLE IF NOT EXISTS local_photos (member_id TEXT NOT NULL PRIMARY KEY, photo_file TEXT NOT NULL, bytes BLOB NOT NULL);
        CREATE TABLE IF NOT EXISTS local_staff_photos (staff_id INTEGER NOT NULL PRIMARY KEY, photo_file TEXT NOT NULL, bytes BLOB NOT NULL);
        """;
}

/// <summary>The keys of <c>local_meta</c>.</summary>
internal static class MetaKeys
{
    public const string SchemaHash = "schema_hash";
    public const string Scope = "scope";
    public const string StationId = "station_id";
    public const string StationCode = "station_code";
    public const string Cursor = "cursor";
    public const string Epoch = "epoch";
    public const string ReceiptCounter = "receipt_counter";
    public const string InitialSyncDone = "initial_sync_done";
    public const string LastSyncAt = "last_sync_at";
    public const string UpgradedAt = "upgraded_at";

    /// <summary>Rows from the server this app version could not read (skipped): everything is downloaded again at the next start.</summary>
    public const string SkippedRows = "skipped_rows";
}
