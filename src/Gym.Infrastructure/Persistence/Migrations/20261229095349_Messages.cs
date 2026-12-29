using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Messages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "no_messages",
                table: "members",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "sms_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    test_mode = table.Column<bool>(type: "boolean", nullable: false),
                    user_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    password = table.Column<byte[]>(type: "bytea", nullable: true),
                    sender = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    way = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    allowed_from = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    allowed_to = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    balance_warning = table.Column<int>(type: "integer", nullable: false),
                    gateway = table.Column<string>(type: "text", nullable: true),
                    certificate_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    certificate_accepted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    certificate_accepted_by_id = table.Column<int>(type: "integer", nullable: true),
                    account = table.Column<string>(type: "text", nullable: true),
                    account_checked_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    paused_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    pause_error = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    pause_answer = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    pause_count = table.Column<int>(type: "integer", nullable: false),
                    epoch = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_by_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sms_settings", x => x.id);
                    table.CheckConstraint("ck_sms_settings_single_row", "id = 1");
                    table.ForeignKey(
                        name: "fk_sms_settings_staff_certificate_accepted_by_id",
                        column: x => x.certificate_accepted_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sms_settings_staff_updated_by_id",
                        column: x => x.updated_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sms_templates",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    blanks = table.Column<string>(type: "text", nullable: false),
                    state = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    state_date = table.Column<DateOnly>(type: "date", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sms_templates", x => x.id);
                    table.ForeignKey(
                        name: "fk_sms_templates_staff_updated_by_id",
                        column: x => x.updated_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sms_batches",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    audience = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    audience_value = table.Column<int>(type: "integer", nullable: true),
                    template_id = table.Column<int>(type: "integer", nullable: true),
                    text = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    scheduled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    total = table.Column<int>(type: "integer", nullable: false),
                    is_test = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sms_batches", x => x.id);
                    table.ForeignKey(
                        name: "fk_sms_batches_sms_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "sms_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_sms_batches_staff_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sms_rules",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    template_id = table.Column<int>(type: "integer", nullable: true),
                    days = table.Column<int[]>(type: "integer[]", nullable: false),
                    hour = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    came_within_days = table.Column<int>(type: "integer", nullable: false),
                    values = table.Column<string>(type: "text", nullable: false),
                    last_run_on = table.Column<DateOnly>(type: "date", nullable: true),
                    enabled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_by_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sms_rules", x => x.id);
                    table.ForeignKey(
                        name: "fk_sms_rules_sms_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "sms_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_sms_rules_staff_updated_by_id",
                        column: x => x.updated_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sms_messages",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    batch_id = table.Column<int>(type: "integer", nullable: true),
                    member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    member_name = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    template_id = table.Column<int>(type: "integer", nullable: true),
                    template_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    template_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    values = table.Column<string[]>(type: "text[]", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    parts = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    is_test = table.Column<bool>(type: "boolean", nullable: false),
                    dedupe_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    not_before = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_on = table.Column<DateOnly>(type: "date", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    claimed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    sent_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    job_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    answer = table.Column<string>(type: "text", nullable: true),
                    error = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    next_check_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    checks = table.Column<int>(type: "integer", nullable: false),
                    state_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    resent_of_id = table.Column<long>(type: "bigint", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sms_messages", x => x.id);
                    table.ForeignKey(
                        name: "fk_sms_messages_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sms_messages_sms_batches_batch_id",
                        column: x => x.batch_id,
                        principalTable: "sms_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sms_messages_sms_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "sms_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_sms_messages_staff_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sms_batches_created_by_id",
                table: "sms_batches",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_batches_template_id",
                table: "sms_batches",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "ux_sms_batches_request",
                table: "sms_batches",
                column: "request_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sms_messages_batch_id",
                table: "sms_messages",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_messages_created_at",
                table: "sms_messages",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_sms_messages_created_by_id",
                table: "sms_messages",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_messages_member_id",
                table: "sms_messages",
                column: "member_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_messages_resent_of_id",
                table: "sms_messages",
                column: "resent_of_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_messages_state_not_before",
                table: "sms_messages",
                columns: new[] { "state", "not_before" });

            migrationBuilder.CreateIndex(
                name: "ix_sms_messages_template_id",
                table: "sms_messages",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "ux_sms_messages_dedupe_key",
                table: "sms_messages",
                column: "dedupe_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sms_rules_template_id",
                table: "sms_rules",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_rules_updated_by_id",
                table: "sms_rules",
                column: "updated_by_id");

            migrationBuilder.CreateIndex(
                name: "ux_sms_rules_kind",
                table: "sms_rules",
                column: "kind",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sms_settings_certificate_accepted_by_id",
                table: "sms_settings",
                column: "certificate_accepted_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_settings_updated_by_id",
                table: "sms_settings",
                column: "updated_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_sms_templates_updated_by_id",
                table: "sms_templates",
                column: "updated_by_id");

            migrationBuilder.CreateIndex(
                name: "ux_sms_templates_key",
                table: "sms_templates",
                column: "key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sms_messages");

            migrationBuilder.DropTable(
                name: "sms_rules");

            migrationBuilder.DropTable(
                name: "sms_settings");

            migrationBuilder.DropTable(
                name: "sms_batches");

            migrationBuilder.DropTable(
                name: "sms_templates");

            migrationBuilder.DropColumn(
                name: "no_messages",
                table: "members");
        }
    }
}
