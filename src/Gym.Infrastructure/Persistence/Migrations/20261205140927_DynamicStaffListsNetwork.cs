using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DynamicStaffListsNetwork : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "payment_method_id",
                table: "subscriptions",
                type: "integer",
                nullable: true);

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

            migrationBuilder.AddColumn<DateTime>(
                name: "close_synced_at",
                table: "shifts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "closed_offline",
                table: "shifts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "gym_name",
                table: "settings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "TitanFit");

            migrationBuilder.AddColumn<string>(
                name: "week_starts_on",
                table: "settings",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Saturday");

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

            migrationBuilder.CreateTable(
                name: "stock_counts",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    category_id = table.Column<int>(type: "integer", nullable: true),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    started_by_id = table.Column<int>(type: "integer", nullable: false),
                    closed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    closed_by_id = table.Column<int>(type: "integer", nullable: true),
                    note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_counts", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_counts_product_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "product_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_counts_staff_closed_by_id",
                        column: x => x.closed_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_counts_staff_started_by_id",
                        column: x => x.started_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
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

            migrationBuilder.CreateTable(
                name: "stock_count_lines",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    count_id = table.Column<int>(type: "integer", nullable: false),
                    product_id = table.Column<int>(type: "integer", nullable: false),
                    system_quantity = table.Column<int>(type: "integer", nullable: false),
                    counted_quantity = table.Column<int>(type: "integer", nullable: true),
                    unit_price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    counted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    counted_by_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_count_lines", x => x.id);
                    table.CheckConstraint("ck_stock_count_lines_counted", "counted_quantity IS NULL OR counted_quantity >= 0");
                    table.CheckConstraint("ck_stock_count_lines_price", "unit_price >= 0");
                    table.ForeignKey(
                        name: "fk_stock_count_lines_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_count_lines_staff_counted_by_id",
                        column: x => x.counted_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_count_lines_stock_counts_count_id",
                        column: x => x.count_id,
                        principalTable: "stock_counts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "settings",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "gym_name", "week_starts_on" },
                values: new object[] { "TitanFit", "Saturday" });

            migrationBuilder.CreateIndex(
                name: "ix_subscriptions_payment_method_id",
                table: "subscriptions",
                column: "payment_method_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_deleted_by_id",
                table: "staff",
                column: "deleted_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_sales_payment_method_id",
                table: "sales",
                column: "payment_method_id");

            migrationBuilder.CreateIndex(
                name: "ix_pay_adjustments_type_id",
                table: "pay_adjustments",
                column: "type_id");

            migrationBuilder.CreateIndex(
                name: "ix_members_deleted_by_id",
                table: "members",
                column: "deleted_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaves_leave_type_id",
                table: "leaves",
                column: "leave_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_payment_method_id",
                table: "expenses",
                column: "payment_method_id");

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
                name: "ix_staff_field_values_definition_id",
                table: "staff_field_values",
                column: "definition_id");

            migrationBuilder.CreateIndex(
                name: "ux_staff_field_values_field",
                table: "staff_field_values",
                columns: new[] { "staff_id", "definition_id" },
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

            migrationBuilder.CreateIndex(
                name: "ix_stock_count_lines_counted_by_id",
                table: "stock_count_lines",
                column: "counted_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_count_lines_product_id",
                table: "stock_count_lines",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "ux_stock_count_lines_product",
                table: "stock_count_lines",
                columns: new[] { "count_id", "product_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_category_id",
                table: "stock_counts",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_closed_at",
                table: "stock_counts",
                column: "closed_at");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_closed_by_id",
                table: "stock_counts",
                column: "closed_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_started_at",
                table: "stock_counts",
                column: "started_at");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_started_by_id",
                table: "stock_counts",
                column: "started_by_id");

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
                name: "fk_members_staff_deleted_by_id",
                table: "members",
                column: "deleted_by_id",
                principalTable: "staff",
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
                name: "fk_staff_staff_deleted_by_id",
                table: "staff",
                column: "deleted_by_id",
                principalTable: "staff",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_subscriptions_payment_methods_payment_method_id",
                table: "subscriptions",
                column: "payment_method_id",
                principalTable: "payment_methods",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // H2 hand-written SQL (H2MigrationSql, one part per area): the sync triggers of the new synced tables and the
            // move of the H1 role permissions onto the positions, before the old table goes (Access); the sync triggers of
            // the synced list tables (Lists); the shifts closed before H2 marked as synced when closed (CafeNet).
            H2MigrationSql.AccessUp(migrationBuilder);

            migrationBuilder.DropTable(
                name: "role_permissions");

            H2MigrationSql.ListsUp(migrationBuilder);
            H2MigrationSql.CafeNetUp(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            H2MigrationSql.CafeNetDown(migrationBuilder);
            H2MigrationSql.ListsDown(migrationBuilder);
            H2MigrationSql.AccessDown(migrationBuilder);

            migrationBuilder.DropForeignKey(
                name: "fk_expenses_payment_methods_payment_method_id",
                table: "expenses");

            migrationBuilder.DropForeignKey(
                name: "fk_leaves_leave_types_leave_type_id",
                table: "leaves");

            migrationBuilder.DropForeignKey(
                name: "fk_members_staff_deleted_by_id",
                table: "members");

            migrationBuilder.DropForeignKey(
                name: "fk_pay_adjustments_pay_item_types_type_id",
                table: "pay_adjustments");

            migrationBuilder.DropForeignKey(
                name: "fk_sales_payment_methods_payment_method_id",
                table: "sales");

            migrationBuilder.DropForeignKey(
                name: "fk_staff_staff_deleted_by_id",
                table: "staff");

            migrationBuilder.DropForeignKey(
                name: "fk_subscriptions_payment_methods_payment_method_id",
                table: "subscriptions");

            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "leave_types");

            migrationBuilder.DropTable(
                name: "member_field_values");

            migrationBuilder.DropTable(
                name: "pay_rules");

            migrationBuilder.DropTable(
                name: "payment_methods");

            migrationBuilder.DropTable(
                name: "position_permissions");

            migrationBuilder.DropTable(
                name: "staff_field_values");

            migrationBuilder.DropTable(
                name: "staff_permissions");

            migrationBuilder.DropTable(
                name: "stock_count_lines");

            migrationBuilder.DropTable(
                name: "pay_item_types");

            migrationBuilder.DropTable(
                name: "custom_field_definitions");

            migrationBuilder.DropTable(
                name: "stock_counts");

            migrationBuilder.DropIndex(
                name: "ix_subscriptions_payment_method_id",
                table: "subscriptions");

            migrationBuilder.DropIndex(
                name: "ix_staff_deleted_by_id",
                table: "staff");

            migrationBuilder.DropIndex(
                name: "ix_sales_payment_method_id",
                table: "sales");

            migrationBuilder.DropIndex(
                name: "ix_pay_adjustments_type_id",
                table: "pay_adjustments");

            migrationBuilder.DropIndex(
                name: "ix_members_deleted_by_id",
                table: "members");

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
                name: "delete_note",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "deleted_by_id",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "close_synced_at",
                table: "shifts");

            migrationBuilder.DropColumn(
                name: "closed_offline",
                table: "shifts");

            migrationBuilder.DropColumn(
                name: "gym_name",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "week_starts_on",
                table: "settings");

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
                name: "delete_note",
                table: "members");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "members");

            migrationBuilder.DropColumn(
                name: "deleted_by_id",
                table: "members");

            migrationBuilder.DropColumn(
                name: "leave_type_id",
                table: "leaves");

            migrationBuilder.DropColumn(
                name: "payment_method_id",
                table: "expenses");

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

            // The H1 table was synced: its triggers come back with it.
            H2MigrationSql.AddSyncTriggers(migrationBuilder, "role_permissions");
        }
    }
}
