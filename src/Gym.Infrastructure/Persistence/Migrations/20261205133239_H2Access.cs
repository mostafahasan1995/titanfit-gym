using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class H2Access : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "delete_note",
                table: "staff",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "staff",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "deleted_by_id",
                table: "staff",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delete_note",
                table: "members",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "deleted_at",
                table: "members",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "deleted_by_id",
                table: "members",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    staff_id = table.Column<int>(type: "integer", nullable: true),
                    action = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    entity = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    entity_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    station = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    detail = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_log", x => x.id);
                    table.ForeignKey(
                        name: "fk_audit_log_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "position_permissions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    position_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    granted_by_id = table.Column<int>(type: "integer", nullable: true),
                    granted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_position_permissions", x => x.id);
                    table.ForeignKey(
                        name: "fk_position_permissions_positions_position_id",
                        column: x => x.position_id,
                        principalTable: "positions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_position_permissions_staff_granted_by_id",
                        column: x => x.granted_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "staff_permissions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    granted = table.Column<bool>(type: "boolean", nullable: false),
                    set_by_id = table.Column<int>(type: "integer", nullable: true),
                    set_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_staff_permissions", x => x.id);
                    table.ForeignKey(
                        name: "fk_staff_permissions_staff_set_by_id",
                        column: x => x.set_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_permissions_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_staff_deleted_by_id",
                table: "staff",
                column: "deleted_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_members_deleted_by_id",
                table: "members",
                column: "deleted_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_at",
                table: "audit_log",
                column: "at");

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_entity_entity_id",
                table: "audit_log",
                columns: new[] { "entity", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_staff_id",
                table: "audit_log",
                column: "staff_id");

            migrationBuilder.CreateIndex(
                name: "ix_position_permissions_granted_by_id",
                table: "position_permissions",
                column: "granted_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_position_permissions_row_version",
                table: "position_permissions",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ux_position_permissions_name",
                table: "position_permissions",
                columns: new[] { "position_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_staff_permissions_row_version",
                table: "staff_permissions",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_staff_permissions_set_by_id",
                table: "staff_permissions",
                column: "set_by_id");

            migrationBuilder.CreateIndex(
                name: "ux_staff_permissions_name",
                table: "staff_permissions",
                columns: new[] { "staff_id", "name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_members_staff_deleted_by_id",
                table: "members",
                column: "deleted_by_id",
                principalTable: "staff",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_staff_staff_deleted_by_id",
                table: "staff",
                column: "deleted_by_id",
                principalTable: "staff",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // H2 (hand-written, H2MigrationSql): the sync triggers of the new synced tables and the move of the H1 role
            // permissions onto the positions, before the old table goes.
            H2MigrationSql.AccessUp(migrationBuilder);

            migrationBuilder.DropTable(
                name: "role_permissions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            H2MigrationSql.AccessDown(migrationBuilder);

            migrationBuilder.DropForeignKey(
                name: "fk_members_staff_deleted_by_id",
                table: "members");

            migrationBuilder.DropForeignKey(
                name: "fk_staff_staff_deleted_by_id",
                table: "staff");

            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "position_permissions");

            migrationBuilder.DropTable(
                name: "staff_permissions");

            migrationBuilder.DropIndex(
                name: "ix_staff_deleted_by_id",
                table: "staff");

            migrationBuilder.DropIndex(
                name: "ix_members_deleted_by_id",
                table: "members");

            migrationBuilder.DropColumn(
                name: "delete_note",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "deleted_by_id",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "delete_note",
                table: "members");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "members");

            migrationBuilder.DropColumn(
                name: "deleted_by_id",
                table: "members");

            migrationBuilder.CreateTable(
                name: "role_permissions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    allowed = table.Column<bool>(type: "boolean", nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role_permissions", x => x.id);
                    table.ForeignKey(
                        name: "fk_role_permissions_staff_updated_by_id",
                        column: x => x.updated_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_role_permissions_row_version",
                table: "role_permissions",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_role_permissions_updated_by_id",
                table: "role_permissions",
                column: "updated_by_id");

            migrationBuilder.CreateIndex(
                name: "ux_role_permissions_name",
                table: "role_permissions",
                columns: new[] { "role", "name" },
                unique: true);

            H2MigrationSql.AddSyncTriggers(migrationBuilder, "role_permissions");
        }
    }
}
