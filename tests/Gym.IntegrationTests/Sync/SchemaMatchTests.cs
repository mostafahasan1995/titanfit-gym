using System.Data.Common;
using Gym.Infrastructure.Sync;
using Gym.IntegrationTests.Api;
using Gym.Station;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// The owner's rule (2026-12-01): a station database has exactly the server's design for the tables it holds. Proven on
/// the real databases: PostgreSQL (migrated like on the server) and a station's encrypted SQLite file.
/// </summary>
public sealed class SchemaMatchTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData(ModelScope.Reception)]
    [InlineData(ModelScope.Cafeteria)]
    public async Task Station_tables_have_exactly_the_server_tables_and_columns(ModelScope scope)
    {
        var server = await PostgresColumnsAsync();
        var station = await StationHarness.OpenAsync(fx, scope, "Schema " + scope);
        try
        {
            await using var connection = station.Api.Store.OpenConnection();
            var local = await SqliteColumnsAsync(connection);
            var synced = SyncTables.For(scope).Select(t => t.Name).ToList();
            var columns = 0;
            foreach (var table in synced)
            {
                Assert.True(server.ContainsKey(table), $"the server has no table {table}");
                Assert.True(local.ContainsKey(table), $"the station has no table {table}");
                Assert.Equal(server[table].OrderBy(c => c, StringComparer.Ordinal), local[table].OrderBy(c => c, StringComparer.Ordinal));
                columns += server[table].Count;
            }

            // The station holds only its app's tables (plus its own bookkeeping, local_*).
            Assert.Equal(synced.OrderBy(t => t, StringComparer.Ordinal), local.Keys.Where(t => !t.StartsWith("local_", StringComparison.Ordinal)).OrderBy(t => t, StringComparer.Ordinal));
            output.WriteLine($"{scope}: {synced.Count} tables, {columns} columns identical on PostgreSQL and the station's SQLite.");
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    /// <summary>
    /// Every synced table, the ones each migration added included, takes a change version on insert and update and leaves
    /// a tombstone on delete (the triggers of LocalFirstSync, HrAttendanceFinance and DynamicStaffListsNetwork); the
    /// dropped H1 table <c>role_permissions</c> is gone.
    /// </summary>
    [Fact]
    public async Task Every_synced_table_has_the_sync_triggers_on_the_server()
    {
        await using var db = fx.CreateDbContext();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT event_object_table, trigger_name FROM information_schema.triggers WHERE trigger_schema = 'public'";
        var triggers = await ReadAsync(command);
        var missing = SyncTables.All
            .SelectMany(t => new[] { "sync_stamp", "sync_tombstone" }
                .Where(trigger => !(triggers.GetValueOrDefault(t.Name) ?? []).Contains(trigger))
                .Select(trigger => $"{t.Name}.{trigger}"))
            .ToList();
        Assert.Empty(missing);
        Assert.False(triggers.ContainsKey("role_permissions"), "role_permissions still has triggers");
        output.WriteLine($"{SyncTables.All.Count} synced tables, each with sync_stamp and sync_tombstone.");
    }

    [Fact]
    public async Task A_cafeteria_station_has_no_member_data_and_the_file_is_encrypted()
    {
        var station = await StationHarness.OpenAsync(fx, ModelScope.Cafeteria, "Cafeteria privacy");
        try
        {
            await using (var connection = station.Api.Store.OpenConnection())
            {
                var tables = (await SqliteColumnsAsync(connection)).Keys.ToList();
                foreach (var memberTable in new[] { "members", "subscriptions", "check_ins", "plans", "staff_ratings" })
                {
                    Assert.DoesNotContain(memberTable, tables);
                }

                Assert.DoesNotContain("member_id", (await SqliteColumnsAsync(connection)).SelectMany(t => t.Value));
            }

            Assert.False(StationStore.LooksUnencrypted(station.Api.Store.Path), "the station database starts with the plain SQLite header");
            Assert.False(string.IsNullOrWhiteSpace(await station.Api.Store.CipherVersionAsync()));
        }
        finally
        {
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }

    private async Task<Dictionary<string, List<string>>> PostgresColumnsAsync()
    {
        await using var db = fx.CreateDbContext();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT table_name, column_name FROM information_schema.columns WHERE table_schema = 'public'";
        return await ReadAsync(command);
    }

    private static async Task<Dictionary<string, List<string>>> SqliteColumnsAsync(DbConnection connection)
    {
        var tables = new List<string>();
        await using (var list = connection.CreateCommand())
        {
            list.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite%'";
            await using var reader = await list.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var table in tables)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT '{table}', name FROM pragma_table_info('{table}')";
            foreach (var (key, value) in await ReadAsync(command))
            {
                result[key] = value;
            }
        }

        return result;
    }

    private static async Task<Dictionary<string, List<string>>> ReadAsync(DbCommand command)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var table = reader.GetString(0);
            if (!result.TryGetValue(table, out var columns))
            {
                result[table] = columns = [];
            }

            columns.Add(reader.GetString(1));
        }

        return result;
    }
}
