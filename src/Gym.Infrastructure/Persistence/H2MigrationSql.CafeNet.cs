using Microsoft.EntityFrameworkCore.Migrations;

namespace Gym.Infrastructure.Persistence;

/// <summary>H2 items 5-7: stock counts, weekly report settings, offline shift close (no new synced table).</summary>
internal static partial class H2MigrationSql
{
    /// <summary>Shifts closed before H2 were closed online: the server got the close when it was made.</summary>
    public static void CafeNetUp(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql("UPDATE shifts SET close_synced_at = closed_at WHERE closed_at IS NOT NULL AND close_synced_at IS NULL;");
    }

    public static void CafeNetDown(MigrationBuilder migrationBuilder) => ArgumentNullException.ThrowIfNull(migrationBuilder);
}
