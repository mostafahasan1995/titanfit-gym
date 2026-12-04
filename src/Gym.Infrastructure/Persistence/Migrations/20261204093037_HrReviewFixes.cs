using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gym.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HrReviewFixes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "details",
                table: "payroll_lines",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "recorded_minutes",
                table: "overtime_approvals",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "details",
                table: "payroll_lines");

            migrationBuilder.DropColumn(
                name: "recorded_minutes",
                table: "overtime_approvals");
        }
    }
}
