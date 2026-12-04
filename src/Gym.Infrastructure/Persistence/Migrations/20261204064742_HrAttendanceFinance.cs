using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HrAttendanceFinance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "day_off",
                table: "staff",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ended_on",
                table: "staff",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "hired_on",
                table: "staff",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "position_id",
                table: "staff",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "shift_id",
                table: "staff",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "gym_closes_at",
                table: "settings",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<TimeOnly>(
                name: "gym_opens_at",
                table: "settings",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.CreateTable(
                name: "absence_reviews",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    justified = table.Column<bool>(type: "boolean", nullable: false),
                    justification = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    reviewed_by_id = table.Column<int>(type: "integer", nullable: false),
                    reviewed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_absence_reviews", x => x.id);
                    table.ForeignKey(
                        name: "fk_absence_reviews_staff_reviewed_by_id",
                        column: x => x.reviewed_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_absence_reviews_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attendance_punches",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    station = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    is_manual = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    entered_by_id = table.Column<int>(type: "integer", nullable: true),
                    is_voided = table.Column<bool>(type: "boolean", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_attendance_punches", x => x.id);
                    table.ForeignKey(
                        name: "fk_attendance_punches_staff_entered_by_id",
                        column: x => x.entered_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_attendance_punches_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "expense_categories",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    name_en = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expense_categories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "fingerprints",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    owner = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    staff_id = table.Column<int>(type: "integer", nullable: true),
                    member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    finger = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    format = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    template = table.Column<byte[]>(type: "bytea", nullable: false),
                    device = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    enrolled_by_id = table.Column<int>(type: "integer", nullable: false),
                    enrolled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fingerprints", x => x.id);
                    table.CheckConstraint("ck_fingerprints_owner", "(staff_id IS NULL) <> (member_id IS NULL)");
                    table.ForeignKey(
                        name: "fk_fingerprints_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_fingerprints_staff_enrolled_by_id",
                        column: x => x.enrolled_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_fingerprints_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "leaves",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    from_date = table.Column<DateOnly>(type: "date", nullable: false),
                    to_date = table.Column<DateOnly>(type: "date", nullable: false),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    attachment_file = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_by_id = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leaves", x => x.id);
                    table.CheckConstraint("ck_leaves_dates", "to_date >= from_date");
                    table.ForeignKey(
                        name: "fk_leaves_staff_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leaves_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "overtime_approvals",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    minutes = table.Column<int>(type: "integer", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    approved_by_id = table.Column<int>(type: "integer", nullable: false),
                    approved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_overtime_approvals", x => x.id);
                    table.CheckConstraint("ck_overtime_approvals_minutes", "minutes >= 0");
                    table.ForeignKey(
                        name: "fk_overtime_approvals_staff_approved_by_id",
                        column: x => x.approved_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_overtime_approvals_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "overtime_requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    from_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    to_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    requested_by_id = table.Column<int>(type: "integer", nullable: false),
                    requested_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_overtime_requests", x => x.id);
                    table.CheckConstraint("ck_overtime_requests_times", "to_time > from_time");
                    table.ForeignKey(
                        name: "fk_overtime_requests_staff_requested_by_id",
                        column: x => x.requested_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_overtime_requests_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "pay_adjustments",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    month = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    created_by_id = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pay_adjustments", x => x.id);
                    table.CheckConstraint("ck_pay_adjustments_amount", "amount > 0");
                    table.CheckConstraint("ck_pay_adjustments_month", "month BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "fk_pay_adjustments_staff_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pay_adjustments_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payroll_runs",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    year = table.Column<int>(type: "integer", nullable: false),
                    month = table.Column<int>(type: "integer", nullable: false),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    paid_on = table.Column<DateOnly>(type: "date", nullable: false),
                    paid_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    paid_by_id = table.Column<int>(type: "integer", nullable: false),
                    note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    expense_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payroll_runs", x => x.id);
                    table.CheckConstraint("ck_payroll_runs_month", "month BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "fk_payroll_runs_staff_paid_by_id",
                        column: x => x.paid_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "penalties",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    step = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    deduction_amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    deduction_days = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    deduction_value = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    created_by_id = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_penalties", x => x.id);
                    table.CheckConstraint("ck_penalties_value", "deduction_value >= 0");
                    table.ForeignKey(
                        name: "fk_penalties_staff_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_penalties_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "positions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    name_en = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    staff_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    shift_group = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_positions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "role_permissions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    allowed = table.Column<bool>(type: "boolean", nullable: false),
                    updated_by_id = table.Column<int>(type: "integer", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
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

            migrationBuilder.CreateTable(
                name: "staff_cards",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    card_code = table.Column<string>(type: "character varying(28)", maxLength: 28, nullable: true),
                    national_no = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_staff_cards", x => x.id);
                    table.ForeignKey(
                        name: "fk_staff_cards_staff_id",
                        column: x => x.id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "staff_pay",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    monthly_allowance = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    overtime_multiplier = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    extra_leave_days = table.Column<int>(type: "integer", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    updated_by_id = table.Column<int>(type: "integer", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_staff_pay", x => x.id);
                    table.CheckConstraint("ck_staff_pay_allowance", "monthly_allowance >= 0");
                    table.ForeignKey(
                        name: "fk_staff_pay_staff_id",
                        column: x => x.id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_staff_pay_staff_updated_by_id",
                        column: x => x.updated_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_shifts",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name_en = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    group = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_work_shifts", x => x.id);
                    table.CheckConstraint("ck_work_shifts_times", "end_time > start_time");
                });

            migrationBuilder.CreateTable(
                name: "punch_corrections",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    punch_id = table.Column<long>(type: "bigint", nullable: false),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    action = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    old_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    new_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    by_id = table.Column<int>(type: "integer", nullable: false),
                    at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_punch_corrections", x => x.id);
                    table.ForeignKey(
                        name: "fk_punch_corrections_attendance_punches_punch_id",
                        column: x => x.punch_id,
                        principalTable: "attendance_punches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_punch_corrections_staff_by_id",
                        column: x => x.by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_punch_corrections_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "expenses",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    category_id = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    payroll_run_id = table.Column<int>(type: "integer", nullable: true),
                    created_by_id = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expenses", x => x.id);
                    table.CheckConstraint("ck_expenses_amount", "amount >= 0");
                    table.ForeignKey(
                        name: "fk_expenses_expense_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "expense_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expenses_payroll_runs_payroll_run_id",
                        column: x => x.payroll_run_id,
                        principalTable: "payroll_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expenses_staff_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payroll_lines",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    run_id = table.Column<int>(type: "integer", nullable: false),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    staff_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    position_id = table.Column<int>(type: "integer", nullable: true),
                    position_name_en = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    position_name_ar = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    monthly_salary = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    monthly_hours = table.Column<int>(type: "integer", nullable: false),
                    overtime_multiplier = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    employed_days = table.Column<int>(type: "integer", nullable: false),
                    days_in_month = table.Column<int>(type: "integer", nullable: false),
                    base_salary = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    allowance = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    overtime_minutes = table.Column<int>(type: "integer", nullable: false),
                    overtime_pay = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    bonuses = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    deductions = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    penalty_deductions = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    absence_days = table.Column<int>(type: "integer", nullable: false),
                    absence_deduction = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    unpaid_leave_days = table.Column<int>(type: "integer", nullable: false),
                    unpaid_leave_deduction = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    target_minutes = table.Column<int>(type: "integer", nullable: false),
                    worked_minutes = table.Column<int>(type: "integer", nullable: false),
                    notices = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payroll_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_payroll_lines_payroll_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "payroll_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_payroll_lines_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "position_terms",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    position_id = table.Column<int>(type: "integer", nullable: false),
                    effective_month = table.Column<DateOnly>(type: "date", nullable: false),
                    monthly_salary = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    monthly_hours = table.Column<int>(type: "integer", nullable: false),
                    overtime_multiplier = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    annual_leave_days = table.Column<int>(type: "integer", nullable: false),
                    set_by_id = table.Column<int>(type: "integer", nullable: true),
                    set_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_position_terms", x => x.id);
                    table.CheckConstraint("ck_position_terms_hours", "monthly_hours >= 1");
                    table.CheckConstraint("ck_position_terms_leave", "annual_leave_days >= 0");
                    table.CheckConstraint("ck_position_terms_multiplier", "overtime_multiplier > 0");
                    table.CheckConstraint("ck_position_terms_salary", "monthly_salary >= 0");
                    table.ForeignKey(
                        name: "fk_position_terms_positions_position_id",
                        column: x => x.position_id,
                        principalTable: "positions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_position_terms_staff_set_by_id",
                        column: x => x.set_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "schedule_days",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    shift_id = table.Column<int>(type: "integer", nullable: true),
                    is_day_off = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    set_by_id = table.Column<int>(type: "integer", nullable: true),
                    set_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_schedule_days", x => x.id);
                    table.ForeignKey(
                        name: "fk_schedule_days_staff_set_by_id",
                        column: x => x.set_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_schedule_days_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_schedule_days_work_shifts_shift_id",
                        column: x => x.shift_id,
                        principalTable: "work_shifts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "settings",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "gym_closes_at", "gym_opens_at" },
                values: new object[] { new TimeOnly(23, 0, 0), new TimeOnly(7, 0, 0) });

            migrationBuilder.CreateIndex(
                name: "ix_staff_position_id",
                table: "staff",
                column: "position_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_shift_id",
                table: "staff",
                column: "shift_id");

            migrationBuilder.CreateIndex(
                name: "ix_absence_reviews_reviewed_by_id",
                table: "absence_reviews",
                column: "reviewed_by_id");

            migrationBuilder.CreateIndex(
                name: "ux_absence_reviews_staff_date",
                table: "absence_reviews",
                columns: new[] { "staff_id", "date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_attendance_punches_at",
                table: "attendance_punches",
                column: "at");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_punches_entered_by_id",
                table: "attendance_punches",
                column: "entered_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_punches_row_version",
                table: "attendance_punches",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_attendance_punches_staff_id_at",
                table: "attendance_punches",
                columns: new[] { "staff_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ux_expense_categories_code",
                table: "expense_categories",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_expenses_category_id",
                table: "expenses",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_created_by_id",
                table: "expenses",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_date",
                table: "expenses",
                column: "date");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_payroll_run_id",
                table: "expenses",
                column: "payroll_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_fingerprints_enrolled_by_id",
                table: "fingerprints",
                column: "enrolled_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_fingerprints_row_version",
                table: "fingerprints",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ux_fingerprints_member_finger",
                table: "fingerprints",
                columns: new[] { "member_id", "finger" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_fingerprints_staff_finger",
                table: "fingerprints",
                columns: new[] { "staff_id", "finger" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leaves_created_by_id",
                table: "leaves",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaves_staff_id_from_date",
                table: "leaves",
                columns: new[] { "staff_id", "from_date" });

            migrationBuilder.CreateIndex(
                name: "ix_overtime_approvals_approved_by_id",
                table: "overtime_approvals",
                column: "approved_by_id");

            migrationBuilder.CreateIndex(
                name: "ux_overtime_approvals_staff_date",
                table: "overtime_approvals",
                columns: new[] { "staff_id", "date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_overtime_requests_date",
                table: "overtime_requests",
                column: "date");

            migrationBuilder.CreateIndex(
                name: "ix_overtime_requests_requested_by_id",
                table: "overtime_requests",
                column: "requested_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_overtime_requests_staff_id_date",
                table: "overtime_requests",
                columns: new[] { "staff_id", "date" });

            migrationBuilder.CreateIndex(
                name: "ix_pay_adjustments_created_by_id",
                table: "pay_adjustments",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_pay_adjustments_staff_id",
                table: "pay_adjustments",
                column: "staff_id");

            migrationBuilder.CreateIndex(
                name: "ix_pay_adjustments_year_month",
                table: "pay_adjustments",
                columns: new[] { "year", "month" });

            migrationBuilder.CreateIndex(
                name: "ix_payroll_lines_staff_id",
                table: "payroll_lines",
                column: "staff_id");

            migrationBuilder.CreateIndex(
                name: "ux_payroll_lines_staff",
                table: "payroll_lines",
                columns: new[] { "run_id", "staff_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payroll_runs_paid_by_id",
                table: "payroll_runs",
                column: "paid_by_id");

            migrationBuilder.CreateIndex(
                name: "ux_payroll_runs_month",
                table: "payroll_runs",
                columns: new[] { "year", "month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_penalties_created_by_id",
                table: "penalties",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_penalties_staff_id_date",
                table: "penalties",
                columns: new[] { "staff_id", "date" });

            migrationBuilder.CreateIndex(
                name: "ix_position_terms_set_by_id",
                table: "position_terms",
                column: "set_by_id");

            migrationBuilder.CreateIndex(
                name: "ux_position_terms_month",
                table: "position_terms",
                columns: new[] { "position_id", "effective_month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_positions_row_version",
                table: "positions",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ux_positions_code",
                table: "positions",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_punch_corrections_at",
                table: "punch_corrections",
                column: "at");

            migrationBuilder.CreateIndex(
                name: "ix_punch_corrections_by_id",
                table: "punch_corrections",
                column: "by_id");

            migrationBuilder.CreateIndex(
                name: "ix_punch_corrections_punch_id",
                table: "punch_corrections",
                column: "punch_id");

            migrationBuilder.CreateIndex(
                name: "ix_punch_corrections_staff_id",
                table: "punch_corrections",
                column: "staff_id");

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

            migrationBuilder.CreateIndex(
                name: "ix_schedule_days_row_version",
                table: "schedule_days",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_schedule_days_set_by_id",
                table: "schedule_days",
                column: "set_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_schedule_days_shift_id",
                table: "schedule_days",
                column: "shift_id");

            migrationBuilder.CreateIndex(
                name: "ux_schedule_days_staff_date",
                table: "schedule_days",
                columns: new[] { "staff_id", "date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_staff_cards_row_version",
                table: "staff_cards",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ux_staff_cards_card_code",
                table: "staff_cards",
                column: "card_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_staff_cards_national_no",
                table: "staff_cards",
                column: "national_no",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_staff_pay_updated_by_id",
                table: "staff_pay",
                column: "updated_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_work_shifts_row_version",
                table: "work_shifts",
                column: "row_version");

            migrationBuilder.AddForeignKey(
                name: "fk_staff_positions_position_id",
                table: "staff",
                column: "position_id",
                principalTable: "positions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_staff_work_shifts_shift_id",
                table: "staff",
                column: "shift_id",
                principalTable: "work_shifts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // The new synced tables get the change versions and tombstones like the others (LocalFirstSync): every insert
            // and update takes the next value of sync_versions, a delete leaves a tombstone. The functions exist already.
            foreach (var table in SyncedTables)
            {
                migrationBuilder.Sql($"CREATE TRIGGER sync_stamp BEFORE INSERT OR UPDATE ON {table} FOR EACH ROW EXECUTE FUNCTION sync_stamp_row();");
                migrationBuilder.Sql($"CREATE TRIGGER sync_tombstone AFTER DELETE ON {table} FOR EACH ROW EXECUTE FUNCTION sync_tombstone_row();");
            }
        }

        /// <summary>The H1 tables the stations keep a copy of (see SyncTables).</summary>
        private static readonly string[] SyncedTables =
            ["positions", "work_shifts", "staff_cards", "schedule_days", "attendance_punches", "role_permissions", "fingerprints"];

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in SyncedTables)
            {
                migrationBuilder.Sql($"DROP TRIGGER IF EXISTS sync_stamp ON {table};");
                migrationBuilder.Sql($"DROP TRIGGER IF EXISTS sync_tombstone ON {table};");
            }

            migrationBuilder.DropForeignKey(
                name: "fk_staff_positions_position_id",
                table: "staff");

            migrationBuilder.DropForeignKey(
                name: "fk_staff_work_shifts_shift_id",
                table: "staff");

            migrationBuilder.DropTable(
                name: "absence_reviews");

            migrationBuilder.DropTable(
                name: "expenses");

            migrationBuilder.DropTable(
                name: "fingerprints");

            migrationBuilder.DropTable(
                name: "leaves");

            migrationBuilder.DropTable(
                name: "overtime_approvals");

            migrationBuilder.DropTable(
                name: "overtime_requests");

            migrationBuilder.DropTable(
                name: "pay_adjustments");

            migrationBuilder.DropTable(
                name: "payroll_lines");

            migrationBuilder.DropTable(
                name: "penalties");

            migrationBuilder.DropTable(
                name: "position_terms");

            migrationBuilder.DropTable(
                name: "punch_corrections");

            migrationBuilder.DropTable(
                name: "role_permissions");

            migrationBuilder.DropTable(
                name: "schedule_days");

            migrationBuilder.DropTable(
                name: "staff_cards");

            migrationBuilder.DropTable(
                name: "staff_pay");

            migrationBuilder.DropTable(
                name: "expense_categories");

            migrationBuilder.DropTable(
                name: "payroll_runs");

            migrationBuilder.DropTable(
                name: "positions");

            migrationBuilder.DropTable(
                name: "attendance_punches");

            migrationBuilder.DropTable(
                name: "work_shifts");

            migrationBuilder.DropIndex(
                name: "ix_staff_position_id",
                table: "staff");

            migrationBuilder.DropIndex(
                name: "ix_staff_shift_id",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "day_off",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "ended_on",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "hired_on",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "position_id",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "shift_id",
                table: "staff");

            migrationBuilder.DropColumn(
                name: "gym_closes_at",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "gym_opens_at",
                table: "settings");
        }
    }
}
