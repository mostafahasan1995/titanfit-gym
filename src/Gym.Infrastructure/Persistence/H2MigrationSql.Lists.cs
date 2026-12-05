using Microsoft.EntityFrameworkCore.Migrations;

namespace Gym.Infrastructure.Persistence;

// H2 decision 4 (the dynamic lists): the change versions and tombstones of the new synced tables. The built-in rows
// (pay item types, leave types, payment methods) are added at the start by ListSeeds, by code.
internal static partial class H2MigrationSql
{
    /// <summary>The H2 list tables the stations keep a copy of (see SyncTables).</summary>
    public static IReadOnlyList<string> ListsSyncedTables { get; } = ["payment_methods", "custom_field_definitions", "member_field_values"];

    public static void ListsUp(MigrationBuilder migrationBuilder) => AddSyncTriggers(migrationBuilder, [.. ListsSyncedTables]);

    public static void ListsDown(MigrationBuilder migrationBuilder) => DropSyncTriggers(migrationBuilder, [.. ListsSyncedTables]);
}
