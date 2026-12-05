using Microsoft.EntityFrameworkCore.Migrations;

namespace Gym.Infrastructure.Persistence;

/// <summary>
/// The hand-written SQL of the H2 migration (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the sync triggers of
/// the new synced tables and the data moves. Kept out of the generated migration file, in one part per area, so the
/// migration can be generated again from the model and call these at the end of <c>Up</c> (and the start of <c>Down</c>).
/// </summary>
internal static partial class H2MigrationSql
{
    /// <summary>The sync triggers of a synced table (the functions exist since LocalFirstSync).</summary>
    public static void AddSyncTriggers(MigrationBuilder migrationBuilder, params string[] tables)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        foreach (var table in tables)
        {
            migrationBuilder.Sql($"CREATE TRIGGER sync_stamp BEFORE INSERT OR UPDATE ON {table} FOR EACH ROW EXECUTE FUNCTION sync_stamp_row();");
            migrationBuilder.Sql($"CREATE TRIGGER sync_tombstone AFTER DELETE ON {table} FOR EACH ROW EXECUTE FUNCTION sync_tombstone_row();");
        }
    }

    public static void DropSyncTriggers(MigrationBuilder migrationBuilder, params string[] tables)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        foreach (var table in tables)
        {
            migrationBuilder.Sql($"DROP TRIGGER IF EXISTS sync_stamp ON {table};");
            migrationBuilder.Sql($"DROP TRIGGER IF EXISTS sync_tombstone ON {table};");
        }
    }
}
