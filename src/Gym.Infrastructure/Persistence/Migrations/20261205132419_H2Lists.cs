using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class H2Lists : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "payment_method_id",
                table: "subscriptions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "payment_method_id",
                table: "sales",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "rule_allowances",
                table: "payroll_lines",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "rule_deductions",
                table: "payroll_lines",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "type_id",
                table: "pay_adjustments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "leave_type_id",
                table: "leaves",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "payment_method_id",
                table: "expenses",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "custom_field_definitions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    entity = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    label_en = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    label_ar = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    options = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_custom_field_definitions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "leave_types",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    name_en = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    paid = table.Column<bool>(type: "boolean", nullable: false),
                    from_annual_balance = table.Column<bool>(type: "boolean", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leave_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "pay_item_types",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name_en = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pay_item_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "payment_methods",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    name_en = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payment_methods", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "member_field_values",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    definition_id = table.Column<int>(type: "integer", nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_member_field_values", x => x.id);
                    table.ForeignKey(
                        name: "fk_member_field_values_custom_field_definitions_definition_id",
                        column: x => x.definition_id,
                        principalTable: "custom_field_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_member_field_values_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "staff_field_values",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    definition_id = table.Column<int>(type: "integer", nullable: false),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_staff_field_values", x => x.id);
                    table.ForeignKey(
                        name: "fk_staff_field_values_custom_field_definitions_definition_id",
                        column: x => x.definition_id,
                        principalTable: "custom_field_definitions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_field_values_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "pay_rules",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    type_id = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    percent = table.Column<decimal>(type: "numeric(7,3)", precision: 7, scale: 3, nullable: true),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    scope = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    position_id = table.Column<int>(type: "integer", nullable: true),
                    staff_id = table.Column<int>(type: "integer", nullable: true),
                    from_month = table.Column<DateOnly>(type: "date", nullable: false),
                    to_month = table.Column<DateOnly>(type: "date", nullable: true),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_by_id = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by_id = table.Column<int>(type: "integer", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pay_rules", x => x.id);
                    table.CheckConstraint("ck_pay_rules_amount", "amount IS NULL OR amount > 0");
                    table.CheckConstraint("ck_pay_rules_months", "to_month IS NULL OR to_month >= from_month");
                    table.CheckConstraint("ck_pay_rules_percent", "percent IS NULL OR (percent > 0 AND percent <= 100)");
                    table.CheckConstraint("ck_pay_rules_value", "(amount IS NULL) <> (percent IS NULL)");
                    table.ForeignKey(
                        name: "fk_pay_rules_pay_item_types_type_id",
                        column: x => x.type_id,
                        principalTable: "pay_item_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pay_rules_positions_position_id",
                        column: x => x.position_id,
                        principalTable: "positions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pay_rules_staff_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pay_rules_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pay_rules_staff_updated_by_id",
                        column: x => x.updated_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_subscriptions_payment_method_id",
                table: "subscriptions",
                column: "payment_method_id");

            migrationBuilder.CreateIndex(
                name: "ix_sales_payment_method_id",
                table: "sales",
                column: "payment_method_id");

            migrationBuilder.CreateIndex(
                name: "ix_pay_adjustments_type_id",
                table: "pay_adjustments",
                column: "type_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaves_leave_type_id",
                table: "leaves",
                column: "leave_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_payment_method_id",
                table: "expenses",
                column: "payment_method_id");

            migrationBuilder.CreateIndex(
                name: "ix_custom_field_definitions_entity_sort_order",
                table: "custom_field_definitions",
                columns: new[] { "entity", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_custom_field_definitions_row_version",
                table: "custom_field_definitions",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ux_leave_types_code",
                table: "leave_types",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_member_field_values_definition_id",
                table: "member_field_values",
                column: "definition_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_field_values_row_version",
                table: "member_field_values",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ux_member_field_values_field",
                table: "member_field_values",
                columns: new[] { "member_id", "definition_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_pay_item_types_code",
                table: "pay_item_types",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pay_rules_created_by_id",
                table: "pay_rules",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_pay_rules_from_month",
                table: "pay_rules",
                column: "from_month");

            migrationBuilder.CreateIndex(
                name: "ix_pay_rules_position_id",
                table: "pay_rules",
                column: "position_id");

            migrationBuilder.CreateIndex(
                name: "ix_pay_rules_staff_id",
                table: "pay_rules",
                column: "staff_id");

            migrationBuilder.CreateIndex(
                name: "ix_pay_rules_type_id",
                table: "pay_rules",
                column: "type_id");

            migrationBuilder.CreateIndex(
                name: "ix_pay_rules_updated_by_id",
                table: "pay_rules",
                column: "updated_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_methods_row_version",
                table: "payment_methods",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ux_payment_methods_code",
                table: "payment_methods",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_staff_field_values_definition_id",
                table: "staff_field_values",
                column: "definition_id");

            migrationBuilder.CreateIndex(
                name: "ux_staff_field_values_field",
                table: "staff_field_values",
                columns: new[] { "staff_id", "definition_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_expenses_payment_methods_payment_method_id",
                table: "expenses",
                column: "payment_method_id",
                principalTable: "payment_methods",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_leaves_leave_types_leave_type_id",
                table: "leaves",
                column: "leave_type_id",
                principalTable: "leave_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_pay_adjustments_pay_item_types_type_id",
                table: "pay_adjustments",
                column: "type_id",
                principalTable: "pay_item_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_sales_payment_methods_payment_method_id",
                table: "sales",
                column: "payment_method_id",
                principalTable: "payment_methods",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_subscriptions_payment_methods_payment_method_id",
                table: "subscriptions",
                column: "payment_method_id",
                principalTable: "payment_methods",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // H2 lists: the sync triggers of the new synced tables (hand-written SQL, see H2MigrationSql).
            H2MigrationSql.ListsUp(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            H2MigrationSql.ListsDown(migrationBuilder);

            migrationBuilder.DropForeignKey(
                name: "fk_expenses_payment_methods_payment_method_id",
                table: "expenses");

            migrationBuilder.DropForeignKey(
                name: "fk_leaves_leave_types_leave_type_id",
                table: "leaves");

            migrationBuilder.DropForeignKey(
                name: "fk_pay_adjustments_pay_item_types_type_id",
                table: "pay_adjustments");

            migrationBuilder.DropForeignKey(
                name: "fk_sales_payment_methods_payment_method_id",
                table: "sales");

            migrationBuilder.DropForeignKey(
                name: "fk_subscriptions_payment_methods_payment_method_id",
                table: "subscriptions");

            migrationBuilder.DropTable(
                name: "leave_types");

            migrationBuilder.DropTable(
                name: "member_field_values");

            migrationBuilder.DropTable(
                name: "pay_rules");

            migrationBuilder.DropTable(
                name: "payment_methods");

            migrationBuilder.DropTable(
                name: "staff_field_values");

            migrationBuilder.DropTable(
                name: "pay_item_types");

            migrationBuilder.DropTable(
                name: "custom_field_definitions");

            migrationBuilder.DropIndex(
                name: "ix_subscriptions_payment_method_id",
                table: "subscriptions");

            migrationBuilder.DropIndex(
                name: "ix_sales_payment_method_id",
                table: "sales");

            migrationBuilder.DropIndex(
                name: "ix_pay_adjustments_type_id",
                table: "pay_adjustments");

            migrationBuilder.DropIndex(
                name: "ix_leaves_leave_type_id",
                table: "leaves");

            migrationBuilder.DropIndex(
                name: "ix_expenses_payment_method_id",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "payment_method_id",
                table: "subscriptions");

            migrationBuilder.DropColumn(
                name: "payment_method_id",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "rule_allowances",
                table: "payroll_lines");

            migrationBuilder.DropColumn(
                name: "rule_deductions",
                table: "payroll_lines");

            migrationBuilder.DropColumn(
                name: "type_id",
                table: "pay_adjustments");

            migrationBuilder.DropColumn(
                name: "leave_type_id",
                table: "leaves");

            migrationBuilder.DropColumn(
                name: "payment_method_id",
                table: "expenses");
        }
    }
}
