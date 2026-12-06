using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DocumentsAndContracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "address",
                table: "settings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "contract_notice_days",
                table: "settings",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<string>(
                name: "legal_name",
                table: "settings",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "manager_name",
                table: "settings",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "phone",
                table: "settings",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "registration_no",
                table: "settings",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "document_templates",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    audience = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name_en = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    name_ar = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_document_templates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "document_template_versions",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    template_id = table.Column<int>(type: "integer", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    sections_ar = table.Column<string>(type: "text", nullable: false),
                    sections_en = table.Column<string>(type: "text", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_by_id = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_document_template_versions", x => x.id);
                    table.CheckConstraint("ck_document_template_versions_number", "number >= 1");
                    table.ForeignKey(
                        name: "fk_document_template_versions_document_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "document_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_document_template_versions_staff_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "document_acceptances",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    template_id = table.Column<int>(type: "integer", nullable: false),
                    template_version_id = table.Column<int>(type: "integer", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    staff_id = table.Column<int>(type: "integer", nullable: true),
                    language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    context = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    accepted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    station = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    recorded_by_id = table.Column<int>(type: "integer", nullable: true),
                    has_signature = table.Column<bool>(type: "boolean", nullable: false),
                    signature = table.Column<byte[]>(type: "bytea", nullable: true),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_document_acceptances", x => x.id);
                    table.CheckConstraint("ck_document_acceptances_subject", "(member_id IS NULL) <> (staff_id IS NULL)");
                    table.ForeignKey(
                        name: "fk_document_acceptances_document_template_versions_template_ve",
                        column: x => x.template_version_id,
                        principalTable: "document_template_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_document_acceptances_document_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "document_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_document_acceptances_members_member_id",
                        column: x => x.member_id,
                        principalTable: "members",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_document_acceptances_staff_recorded_by_id",
                        column: x => x.recorded_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_document_acceptances_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "staff_contracts",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    template_id = table.Column<int>(type: "integer", nullable: false),
                    template_version_id = table.Column<int>(type: "integer", nullable: false),
                    previous_contract_id = table.Column<int>(type: "integer", nullable: true),
                    language = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    months = table.Column<int>(type: "integer", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    probation_months = table.Column<int>(type: "integer", nullable: false),
                    sections_ar = table.Column<string>(type: "text", nullable: false),
                    sections_en = table.Column<string>(type: "text", nullable: false),
                    extra_ar = table.Column<string>(type: "text", nullable: false),
                    extra_en = table.Column<string>(type: "text", nullable: false),
                    snapshot = table.Column<string>(type: "text", nullable: false),
                    overrides = table.Column<string>(type: "text", nullable: false),
                    rendered_ar = table.Column<string>(type: "text", nullable: true),
                    rendered_en = table.Column<string>(type: "text", nullable: true),
                    sign_method = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    signed_on = table.Column<DateOnly>(type: "date", nullable: true),
                    employee_signature = table.Column<byte[]>(type: "bytea", nullable: true),
                    manager_signature = table.Column<byte[]>(type: "bytea", nullable: true),
                    signed_by_id = table.Column<int>(type: "integer", nullable: true),
                    signed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    terminated_on = table.Column<DateOnly>(type: "date", nullable: true),
                    termination_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    terminated_by_id = table.Column<int>(type: "integer", nullable: true),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_by_id = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by_id = table.Column<int>(type: "integer", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_staff_contracts", x => x.id);
                    table.CheckConstraint("ck_staff_contracts_dates", "end_date >= start_date");
                    table.CheckConstraint("ck_staff_contracts_months", "months >= 1");
                    table.CheckConstraint("ck_staff_contracts_probation", "probation_months >= 0");
                    table.ForeignKey(
                        name: "fk_staff_contracts_document_template_versions_template_version",
                        column: x => x.template_version_id,
                        principalTable: "document_template_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_contracts_document_templates_template_id",
                        column: x => x.template_id,
                        principalTable: "document_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_contracts_staff_contracts_previous_contract_id",
                        column: x => x.previous_contract_id,
                        principalTable: "staff_contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_contracts_staff_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_contracts_staff_signed_by_id",
                        column: x => x.signed_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_contracts_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_contracts_staff_terminated_by_id",
                        column: x => x.terminated_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_staff_contracts_staff_updated_by_id",
                        column: x => x.updated_by_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "settings",
                keyColumn: "id",
                keyValue: 1,
                columns: new[] { "address", "contract_notice_days", "legal_name", "manager_name", "phone", "registration_no" },
                values: new object[] { null, 30, null, null, null, null });

            migrationBuilder.CreateIndex(
                name: "ix_document_acceptances_accepted_at",
                table: "document_acceptances",
                column: "accepted_at");

            migrationBuilder.CreateIndex(
                name: "ix_document_acceptances_member_id_template_id",
                table: "document_acceptances",
                columns: new[] { "member_id", "template_id" });

            migrationBuilder.CreateIndex(
                name: "ix_document_acceptances_recorded_by_id",
                table: "document_acceptances",
                column: "recorded_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_document_acceptances_row_version",
                table: "document_acceptances",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ix_document_acceptances_staff_id_template_id",
                table: "document_acceptances",
                columns: new[] { "staff_id", "template_id" });

            migrationBuilder.CreateIndex(
                name: "ix_document_acceptances_template_id",
                table: "document_acceptances",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "ix_document_acceptances_template_version_id",
                table: "document_acceptances",
                column: "template_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_document_template_versions_created_by_id",
                table: "document_template_versions",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_document_template_versions_row_version",
                table: "document_template_versions",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ux_document_template_versions_number",
                table: "document_template_versions",
                columns: new[] { "template_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_document_templates_row_version",
                table: "document_templates",
                column: "row_version");

            migrationBuilder.CreateIndex(
                name: "ux_document_templates_code",
                table: "document_templates",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_staff_contracts_created_by_id",
                table: "staff_contracts",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_contracts_end_date",
                table: "staff_contracts",
                column: "end_date");

            migrationBuilder.CreateIndex(
                name: "ix_staff_contracts_previous_contract_id",
                table: "staff_contracts",
                column: "previous_contract_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_contracts_signed_by_id",
                table: "staff_contracts",
                column: "signed_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_contracts_staff_id",
                table: "staff_contracts",
                column: "staff_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_contracts_template_id",
                table: "staff_contracts",
                column: "template_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_contracts_template_version_id",
                table: "staff_contracts",
                column: "template_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_contracts_terminated_by_id",
                table: "staff_contracts",
                column: "terminated_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_staff_contracts_updated_by_id",
                table: "staff_contracts",
                column: "updated_by_id");

            // H3 hand-written SQL (H3MigrationSql): the sync triggers of the three tables the Reception PCs keep a copy of.
            H3MigrationSql.Up(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            H3MigrationSql.Down(migrationBuilder);

            migrationBuilder.DropTable(
                name: "document_acceptances");

            migrationBuilder.DropTable(
                name: "staff_contracts");

            migrationBuilder.DropTable(
                name: "document_template_versions");

            migrationBuilder.DropTable(
                name: "document_templates");

            migrationBuilder.DropColumn(
                name: "address",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "contract_notice_days",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "legal_name",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "manager_name",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "phone",
                table: "settings");

            migrationBuilder.DropColumn(
                name: "registration_no",
                table: "settings");
        }
    }
}
