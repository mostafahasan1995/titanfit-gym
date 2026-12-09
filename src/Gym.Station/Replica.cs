using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Gym.Station;

/// <summary>
/// Writes the server's rows into the station's copy of a table, with the same value conversions EF uses (so EF reads them
/// back exactly): <c>INSERT OR REPLACE</c> a row from the change feed, delete a row by its key.
/// </summary>
internal static class Replica
{
    /// <summary>
    /// Writes rows (JSON objects from <see cref="RowCodec"/>) of one table. A column the row does not have (a row from an
    /// older server, or a before-image saved by an older app version) gets the model's default, so a required column is
    /// never NULL. A row with a value this app version cannot read (an enum value added by a newer server) is skipped and
    /// counted: the sync goes on with the other rows. Returns the number of skipped rows.
    /// </summary>
    public static async Task<int> UpsertAsync(GymDbContext db, SyncTable table, IEnumerable<JsonElement> rows, CancellationToken ct)
    {
        var skipped = 0;
        var columns = SyncTables.Columns(table.EntityType(db));
        var (connection, transaction) = Connection(db);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            $"INSERT OR REPLACE INTO \"{table.Name}\" ({string.Join(", ", columns.Select(c => $"\"{c.Name}\""))}) " +
            $"VALUES ({string.Join(", ", columns.Select((_, i) => "$p" + i.ToString(CultureInfo.InvariantCulture)))});";
        foreach (var row in rows)
        {
            object?[] values;
            try
            {
                values = columns.Select(c => ValueOf(row, c)).ToArray();
            }
            catch (Exception e) when (e is ArgumentException or FormatException or InvalidOperationException or JsonException or OverflowException)
            {
                System.Diagnostics.Trace.TraceWarning($"Station sync: a row of {table.Name} was skipped (this app version cannot read it): {e.Message}");
                skipped++;
                continue;
            }

            command.Parameters.Clear();
            for (var i = 0; i < columns.Count; i++)
            {
                var column = columns[i];
                command.Parameters.Add(column.Property.GetRelationalTypeMapping()
                    .CreateParameter(command, "$p" + i.ToString(CultureInfo.InvariantCulture), values[i], column.Property.IsNullable));
            }

            await command.ExecuteNonQueryAsync(ct);
        }

        return skipped;
    }

    /// <summary>A column's value from a row; a missing (or null) value of a required column is the model's default.</summary>
    internal static object? ValueOf(JsonElement row, SyncColumn column)
    {
        if (row.ValueKind == JsonValueKind.Object && row.TryGetProperty(column.Name, out var found) && found.ValueKind != JsonValueKind.Null)
        {
            return RowCodec.Read(found, column.Property.ClrType);
        }

        // v0.8: a column a newer model derives from an older one (plans.days from months) gets that value, not 0.
        if (DerivedColumns.FromRow(column, row) is { } derived)
        {
            return derived;
        }

        return column.Property.IsNullable ? null : ModelDefault(column.Property);
    }

    /// <summary>
    /// The value a required column gets when it has none: the model's default value (<c>HasDefaultValue</c>), otherwise
    /// the type's empty value ("" for text, 0, the zero time, the zero id, the first enum value).
    /// </summary>
    internal static object? ModelDefault(IReadOnlyProperty property)
    {
        if (property.GetDefaultValue() is { } configured)
        {
            return configured;
        }

        var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
        return type == typeof(string) ? ""
            : type == typeof(byte[]) ? Array.Empty<byte>()
            : type.IsValueType ? Activator.CreateInstance(type)
            : null;
    }

    /// <summary>Deletes a row by its key (as text: a number, or an id in lower case).</summary>
    public static async Task DeleteAsync(GymDbContext db, SyncTable table, string key, CancellationToken ct)
    {
        var entityType = table.EntityType(db);
        var keyProperty = entityType.FindPrimaryKey()!.Properties.Single();
        var keyColumn = SyncTables.Columns(entityType).Single(c => c.Property == keyProperty);
        var (connection, transaction) = Connection(db);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"DELETE FROM \"{table.Name}\" WHERE \"{keyColumn.Name}\" = $key;";
        command.Parameters.Add(keyProperty.GetRelationalTypeMapping().CreateParameter(command, "$key", ParseKey(key, keyProperty.ClrType), nullable: false));
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Deletes every row of the station's copy of the tables (a full reload after a server restore).</summary>
    public static async Task ClearAsync(GymDbContext db, IEnumerable<SyncTable> tables, CancellationToken ct)
    {
        var (connection, transaction) = Connection(db);
        foreach (var table in tables)
        {
            await StationStore.ExecuteAsync(connection, transaction, $"DELETE FROM \"{table.Name}\";", ct);
        }
    }

    /// <summary>The text of a key (as the server's tombstones write it).</summary>
    public static string KeyText(object key) => key switch
    {
        Guid id => id.ToString("D"),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => key.ToString() ?? "",
    };

    public static object ParseKey(string key, Type type) =>
        type == typeof(Guid) ? Guid.Parse(key)
        : type == typeof(long) ? long.Parse(key, CultureInfo.InvariantCulture)
        : type == typeof(int) ? int.Parse(key, CultureInfo.InvariantCulture)
        : key;

    private static (DbConnection Connection, DbTransaction? Transaction) Connection(GymDbContext db) =>
        (db.Database.GetDbConnection(), db.Database.CurrentTransaction?.GetDbTransaction());
}

/// <summary>
/// Records what a local operation changed in the server tables (<c>local_overlay</c>): the rows it added, and the
/// server's version of a row before it changed it. Before the server's changes are applied, every recorded change is
/// undone (rows added on the station are removed, changed rows get the server's version back); then the operations still
/// waiting are applied again on top. So the station shows the server's data plus its own unsent work, and after a sync
/// it is exactly the server's copy.
/// </summary>
internal sealed class OverlayRecorder
{
    private readonly List<(string Table, string Key, string Kind, string? Before)> changes = [];
    private readonly HashSet<(string, string)> seen = [];
    private EventHandler<SavingChangesEventArgs>? handler;

    public static OverlayRecorder Attach(GymDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        var recorder = new OverlayRecorder();
        recorder.handler = (_, _) => recorder.Capture(db);
        db.SavingChanges += recorder.handler;
        return recorder;
    }

    public void Detach(GymDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (handler is not null)
        {
            db.SavingChanges -= handler;
            handler = null;
        }
    }

    private void Capture(GymDbContext db)
    {
        foreach (var entry in db.ChangeTracker.Entries().ToList())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            var table = SyncTables.All.FirstOrDefault(t => t.ClrType == entry.Metadata.ClrType);
            if (table is null)
            {
                continue;
            }

            var keyProperty = entry.Metadata.FindPrimaryKey()!.Properties.Single();
            var key = Replica.KeyText(entry.Property(keyProperty.Name).CurrentValue!);
            if (!seen.Add((table.Name, key)))
            {
                continue;
            }

            if (entry.State == EntityState.Added)
            {
                changes.Add((table.Name, key, "insert", null));
            }
            else
            {
                var before = Encode(entry, table, original: true);
                changes.Add((table.Name, key, "update", before));
            }
        }
    }

    /// <summary>Writes the recorded changes for the operation (the first record of a row wins: it has the server's version).</summary>
    public async Task SaveAsync(GymDbContext db, Guid opId, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        foreach (var (table, key, kind, before) in changes)
        {
            await StationStore.ExecuteAsync(
                connection, transaction,
                "INSERT OR IGNORE INTO local_overlay (op_id, table_name, row_key, kind, before) VALUES ($op, $table, $key, $kind, $before);",
                ct, ("$op", opId.ToString("D")), ("$table", table), ("$key", key), ("$kind", kind), ("$before", before));
        }
    }

    /// <summary>Undoes every recorded change of every operation (newest first) and forgets them.</summary>
    public static async Task UndoAllAsync(GymDbContext db, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        var rows = new List<(string Table, string Key, string Kind, string? Before)>();
        await using (var command = StationStore.Command(connection, transaction, "SELECT table_name, row_key, kind, before FROM local_overlay ORDER BY id DESC;"))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
            }
        }

        foreach (var (tableName, key, kind, before) in rows)
        {
            var table = SyncTables.Find(tableName);
            if (table is null)
            {
                continue;
            }

            if (kind == "insert" || before is null)
            {
                await Replica.DeleteAsync(db, table, key, ct);
            }
            else
            {
                using var document = JsonDocument.Parse(before);
                await Replica.UpsertAsync(db, table, [document.RootElement], ct);
            }
        }

        await StationStore.ExecuteAsync(connection, transaction, "DELETE FROM local_overlay;", ct);
    }

    private static string Encode(EntityEntry entry, SyncTable table, bool original)
    {
        var columns = SyncTables.Columns(entry.Metadata);
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            foreach (var column in columns)
            {
                writer.WritePropertyName(column.Name);
                var property = entry.Property(column.Property.Name);
                RowCodec.Write(writer, original ? property.OriginalValue : property.CurrentValue);
            }

            writer.WriteEndObject();
        }

        _ = table;
        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }
}
