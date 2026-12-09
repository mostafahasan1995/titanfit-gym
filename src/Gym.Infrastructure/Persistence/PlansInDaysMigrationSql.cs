using Microsoft.EntityFrameworkCore.Migrations;

namespace Gym.Infrastructure.Persistence;

/// <summary>
/// The hand-written SQL of the v0.8 migration <c>PlansInDays</c> (docs/PLAN.md "v0.8 (owner, 2026-12-09)", decision 3):
/// a plan's length moves from months to days, the memberships get their length in days. The mapping is
/// <see cref="SubscriptionRules.DaysForMonths"/>: each whole year 365 days, any other number of months × 30 (1 / 3 / 6 /
/// 12 months = 30 / 90 / 180 / 365 days). Start and end dates of the past subscriptions are not touched; the private
/// training service keeps its months (its own rule). The sync triggers give the changed rows new versions, so the
/// stations download them (they also load everything again after the app update, as for every model change).
/// </summary>
internal static class PlansInDaysMigrationSql
{
    /// <summary>Months to days in SQL over <paramref name="column"/>.</summary>
    public static string DaysForMonths(string column) =>
        $"CASE WHEN {column} % 12 = 0 THEN {column} / 12 * 365 ELSE {column} * 30 END";

    /// <summary>Days back to months (Down): whole years × 12, otherwise days ÷ 30 rounded, at least 1.</summary>
    public static string MonthsForDays(string column) =>
        $"GREATEST(1, CASE WHEN {column} % 365 = 0 THEN {column} / 365 * 12 ELSE round({column} / 30.0)::integer END)";

    /// <summary>After <c>plans.months</c> was renamed to <c>days</c> and <c>subscriptions.days</c> was added (0).</summary>
    public static void Up(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql($"UPDATE plans SET days = {DaysForMonths("days")} WHERE days >= 1;");
        migrationBuilder.Sql($"UPDATE subscriptions SET days = {DaysForMonths("months")} WHERE kind = 'Membership' AND months >= 1;");
    }

    /// <summary>Before the columns go back: the plans' days in months, and months for the memberships made since v0.8.</summary>
    public static void Down(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql($"UPDATE plans SET days = {MonthsForDays("days")};");
        migrationBuilder.Sql($"UPDATE subscriptions SET months = {MonthsForDays("days")} WHERE kind = 'Membership' AND months = 0 AND days >= 1;");
    }
}
