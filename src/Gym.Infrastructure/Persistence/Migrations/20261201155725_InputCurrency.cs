using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InputCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "price_currency",
                table: "subscriptions",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Usd");

            migrationBuilder.AddColumn<string>(
                name: "cash_currency",
                table: "shifts",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Usd");

            migrationBuilder.AddColumn<string>(
                name: "input_currency",
                table: "settings",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Usd");

            migrationBuilder.AddColumn<string>(
                name: "price_currency",
                table: "sales",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Usd");

            migrationBuilder.AddColumn<string>(
                name: "price_currency",
                table: "products",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Usd");

            migrationBuilder.AddColumn<string>(
                name: "price_currency",
                table: "plans",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "Usd");

            migrationBuilder.AddColumn<bool>(
                name: "kept",
                table: "exchange_rates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "currency_changes",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    from_currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    to_currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    syp_per_usd = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    changed_by_id = table.Column<int>(type: "integer", nullable: false),
                    changed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    plans_converted = table.Column<int>(type: "integer", nullable: false),
                    products_converted = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_currency_changes", x => x.id);
                    table.CheckConstraint("ck_currency_changes_rate", "syp_per_usd > 0");
                    table.ForeignKey(
                        name: "fk_currency_changes_staff_changed_by_id",
                        column: x => x.changed_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_currency_changes_changed_at",
                table: "currency_changes",
                column: "changed_at");

            migrationBuilder.CreateIndex(
                name: "ix_currency_changes_changed_by_id",
                table: "currency_changes",
                column: "changed_by_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "currency_changes");

            migrationBuilder.DropColumn(
                name: "price_currency",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "cash_currency",
                table: "shifts");

            migrationBuilder.DropColumn(
                name: "input_currency",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "price_currency",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "price_currency",
                table: "products");

            migrationBuilder.DropColumn(
                name: "price_currency",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "kept",
                table: "exchange_rates");
        }
    }
}
