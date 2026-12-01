using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LocalFirstSync : Migration
    {
        /// <summary>The synced tables (a frozen copy of Gym.Infrastructure.Sync.SyncTables at this migration).</summary>
        private static readonly string[] SyncedTables =
        [
            "staff", "settings", "exchange_rates", "currency_changes", "plans", "members", "subscriptions", "check_ins",
            "product_categories", "products", "shifts", "sales", "sale_lines", "stock_movements",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "sync_versions");

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "subscriptions",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "stock_movements",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "staff",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "shifts",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "settings",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "local_number",
                table: "sales",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "sales",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "sale_lines",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "products",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "product_categories",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "plans",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "members",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "exchange_rates",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "currency_changes",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "check_ins",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "member_changes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    op_id = table.Column<Guid>(type: "uuid", nullable: true),
                    station = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    staff_id = table.Column<int>(type: "integer", nullable: true),
                    edited_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    recorded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    outcome = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    values = table.Column<string>(type: "text", nullable: false),
                    previous = table.Column<string>(type: "text", nullable: true),
                    version_after = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_member_changes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sync_alerts",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    station = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    op_id = table.Column<Guid>(type: "uuid", nullable: true),
                    op_kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    product_id = table.Column<int>(type: "integer", nullable: true),
                    staff_id = table.Column<int>(type: "integer", nullable: true),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    detail = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    resolved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    resolved_by_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_alerts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sync_meta",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    epoch = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_meta", x => x.id);
                    table.CheckConstraint("ck_sync_meta_single_row", "id = 1");
                });

            migrationBuilder.CreateTable(
                name: "sync_operations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    scope = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    station_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    station_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    submitted_by_id = table.Column<int>(type: "integer", nullable: false),
                    client_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    offline = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    error_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    error_message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    result = table.Column<string>(type: "text", nullable: true),
                    payload = table.Column<string>(type: "text", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_operations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sync_tombstones",
                columns: table => new
                {
                    version = table.Column<long>(type: "bigint", nullable: false),
                    table_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    row_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sync_tombstones", x => x.version);
                });

            migrationBuilder.CreateIndex(
                name: "ix_subscriptions_row_version",
                table: "subscriptions",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_row_version",
                table: "stock_movements",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_staff_row_version",
                table: "staff",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_shifts_row_version",
                table: "shifts",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_settings_row_version",
                table: "settings",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_sales_local_number",
                table: "sales",
                column: "local_number");

            migrationBuilder.CreateIndex(
                name: "ix_sales_row_version",
                table: "sales",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_sale_lines_row_version",
                table: "sale_lines",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_products_row_version",
                table: "products",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_product_categories_row_version",
                table: "product_categories",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_plans_row_version",
                table: "plans",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_members_row_version",
                table: "members",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_exchange_rates_row_version",
                table: "exchange_rates",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_currency_changes_row_version",
                table: "currency_changes",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_check_ins_row_version",
                table: "check_ins",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_member_changes_member_id_edited_at",
                table: "member_changes",
                columns: new[] { "member_id", "edited_at" });

            migrationBuilder.CreateIndex(
                name: "ix_sync_alerts_at",
                table: "sync_alerts",
                column: "at");

            migrationBuilder.CreateIndex(
                name: "ix_sync_alerts_resolved_at",
                table: "sync_alerts",
                column: "resolved_at");

            migrationBuilder.CreateIndex(
                name: "ix_sync_operations_received_at",
                table: "sync_operations",
                column: "received_at");

            migrationBuilder.CreateIndex(
                name: "ix_sync_operations_station_id_received_at",
                table: "sync_operations",
                columns: new[] { "station_id", "received_at" });

            // The change versions for the stations (docs/PLAN.md, "Local-first storage and sync"): every insert and update
            // of a synced row takes the next value of sync_versions; a delete leaves a tombstone. Existing rows get theirs now.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION sync_stamp_row() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    NEW.row_version := nextval('sync_versions');
                    RETURN NEW;
                END $$;
                """);
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION sync_tombstone_row() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    INSERT INTO sync_tombstones (version, table_name, row_key, deleted_at)
                    VALUES (nextval('sync_versions'), TG_TABLE_NAME, OLD.id::text, now());
                    RETURN OLD;
                END $$;
                """);
            foreach (var table in SyncedTables)
            {
                migrationBuilder.Sql($"CREATE TRIGGER sync_stamp BEFORE INSERT OR UPDATE ON {table} FOR EACH ROW EXECUTE FUNCTION sync_stamp_row();");
                migrationBuilder.Sql($"CREATE TRIGGER sync_tombstone AFTER DELETE ON {table} FOR EACH ROW EXECUTE FUNCTION sync_tombstone_row();");
                migrationBuilder.Sql($"UPDATE {table} SET row_version = nextval('sync_versions');");
            }

            migrationBuilder.Sql("INSERT INTO sync_meta (id, epoch) VALUES (1, gen_random_uuid()) ON CONFLICT (id) DO NOTHING;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in SyncedTables)
            {
                migrationBuilder.Sql($"DROP TRIGGER IF EXISTS sync_stamp ON {table};");
                migrationBuilder.Sql($"DROP TRIGGER IF EXISTS sync_tombstone ON {table};");
            }

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sync_stamp_row();");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS sync_tombstone_row();");

            migrationBuilder.DropTable(
                name: "member_changes");

            migrationBuilder.DropTable(
                name: "sync_alerts");

            migrationBuilder.DropTable(
                name: "sync_meta");

            migrationBuilder.DropTable(
                name: "sync_operations");

            migrationBuilder.DropTable(
                name: "sync_tombstones");

            migrationBuilder.DropIndex(
                name: "ix_subscriptions_row_version",
                table: "subscriptions");

            migrationBuilder.DropIndex(
                name: "ix_stock_movements_row_version",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "ix_staff_row_version",
                table: "staff");

            migrationBuilder.DropIndex(
                name: "ix_shifts_row_version",
                table: "shifts");

            migrationBuilder.DropIndex(
                name: "ix_settings_row_version",
                table: "settings");

            migrationBuilder.DropIndex(
                name: "ix_sales_local_number",
                table: "sales");

            migrationBuilder.DropIndex(
                name: "ix_sales_row_version",
                table: "sales");

            migrationBuilder.DropIndex(
                name: "ix_sale_lines_row_version",
                table: "sale_lines");

            migrationBuilder.DropIndex(
                name: "ix_products_row_version",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_product_categories_row_version",
                table: "product_categories");

            migrationBuilder.DropIndex(
                name: "ix_plans_row_version",
                table: "plans");

            migrationBuilder.DropIndex(
                name: "ix_members_row_version",
                table: "members");

            migrationBuilder.DropIndex(
                name: "ix_exchange_rates_row_version",
                table: "exchange_rates");

            migrationBuilder.DropIndex(
                name: "ix_currency_changes_row_version",
                table: "currency_changes");

            migrationBuilder.DropIndex(
                name: "ix_check_ins_row_version",
                table: "check_ins");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "shifts");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "local_number",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "sale_lines");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "products");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "product_categories");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "members");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "exchange_rates");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "currency_changes");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "check_ins");

            migrationBuilder.DropSequence(
                name: "sync_versions");
        }
    }
}
