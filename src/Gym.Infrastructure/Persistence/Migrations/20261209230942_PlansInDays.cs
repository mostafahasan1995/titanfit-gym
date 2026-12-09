using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlansInDays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_subscriptions_dates",
                table: "subscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_subscriptions_months",
                table: "subscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_plans_months",
                table: "plans");

            migrationBuilder.RenameColumn(
                name: "months",
                table: "plans",
                newName: "days");

            migrationBuilder.AddColumn<int>(
                name: "days",
                table: "subscriptions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // v0.8 hand-written SQL (PlansInDaysMigrationSql): the plans' months become days, the memberships get their
            // length in days; no date is touched. Before the new check constraints, which need the days.
            PlansInDaysMigrationSql.Up(migrationBuilder);

            migrationBuilder.AddCheckConstraint(
                name: "ck_subscriptions_dates",
                table: "subscriptions",
                sql: "end_date >= start_date");

            migrationBuilder.AddCheckConstraint(
                name: "ck_subscriptions_length",
                table: "subscriptions",
                sql: "(kind = 'Membership' AND days >= 1) OR (kind <> 'Membership' AND months >= 1)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_plans_days",
                table: "plans",
                sql: "days >= 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Back to months (PlansInDaysMigrationSql): the plans' days and the memberships made since v0.8.
            PlansInDaysMigrationSql.Down(migrationBuilder);

            migrationBuilder.DropCheckConstraint(
                name: "ck_subscriptions_dates",
                table: "subscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_subscriptions_length",
                table: "subscriptions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_plans_days",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "days",
                table: "subscriptions");

            migrationBuilder.RenameColumn(
                name: "days",
                table: "plans",
                newName: "months");

            // A 1-day membership ends on its first day: the old rule is added for new rows only (NOT VALID).
            migrationBuilder.Sql("ALTER TABLE subscriptions ADD CONSTRAINT ck_subscriptions_dates CHECK (end_date > start_date) NOT VALID;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_subscriptions_months",
                table: "subscriptions",
                sql: "months >= 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_plans_months",
                table: "plans",
                sql: "months >= 1");
        }
    }
}
