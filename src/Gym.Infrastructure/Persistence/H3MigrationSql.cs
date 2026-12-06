using Microsoft.EntityFrameworkCore.Migrations;

namespace Gym.Infrastructure.Persistence;

/// <summary>
/// The hand-written SQL of the H3 migration <c>DocumentsAndContracts</c> (docs/PLAN.md "Documents and contracts (H3)"):
/// the sync triggers of the new synced tables. The four default templates are added at the start (DocumentSeeds), by code.
/// </summary>
internal static class H3MigrationSql
{
    /// <summary>The H3 tables the Reception PCs keep a copy of (see SyncTables).</summary>
    public static IReadOnlyList<string> SyncedTables { get; } = ["document_templates", "document_template_versions", "document_acceptances"];

    public static void Up(MigrationBuilder migrationBuilder) => H2MigrationSql.AddSyncTriggers(migrationBuilder, [.. SyncedTables]);

    public static void Down(MigrationBuilder migrationBuilder) => H2MigrationSql.DropSyncTriggers(migrationBuilder, [.. SyncedTables]);
}
