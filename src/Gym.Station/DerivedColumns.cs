using System.Text.Json;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Gym.Station;

/// <summary>
/// Columns a later model derives from an older column, so a station never gets a wrong default for them (docs/PLAN.md
/// "Local-first storage and sync", schema upgrades). v0.8 (migration <c>PlansInDays</c>): <c>plans.days</c> replaced
/// <c>plans.months</c>, and <c>subscriptions.days</c> holds a membership's length in days. When an older table (the
/// station's own copy before the app update) or a row from an older server has <c>months</c> but no <c>days</c>, the days
/// come from the months like the server's migration: <see cref="SubscriptionRules.DaysForMonths"/> (12 months = 365 days,
/// other months × 30); a private training row keeps 0 days. Until the full download that follows an upgrade, the copied
/// plans already have their days, so an offline renewal right after the update works.
/// </summary>
internal static class DerivedColumns
{
    private const string Days = "days";
    private const string Months = "months";

    /// <summary>The months-to-days mapping in SQL over a column <c>months</c> (the same as the server migration's).</summary>
    public const string DaysForMonthsSql = "(CASE WHEN \"months\" % 12 = 0 THEN \"months\" / 12 * 365 ELSE \"months\" * 30 END)";

    /// <summary>
    /// The SQL value of a column the old table does not have, from the columns it has (null: none, the model default is
    /// used).
    /// </summary>
    public static string? Sql(string table, string column, IReadOnlySet<string> oldColumns)
    {
        if (column != Days || !oldColumns.Contains(Months))
        {
            return null;
        }

        return table switch
        {
            "plans" => $"(CASE WHEN \"months\" >= 1 THEN {DaysForMonthsSql} ELSE 0 END)",
            "subscriptions" when oldColumns.Contains("kind") => $"(CASE WHEN \"kind\" = 'Membership' AND \"months\" >= 1 THEN {DaysForMonthsSql} ELSE 0 END)",
            _ => null,
        };
    }

    /// <summary>
    /// The value of a column a row (from an older server, or a saved before-image) does not have, from the row's other
    /// values; null when it cannot be derived.
    /// </summary>
    public static object? FromRow(SyncColumn column, JsonElement row)
    {
        if (column.Name != Days
            || row.ValueKind != JsonValueKind.Object
            || !row.TryGetProperty(Months, out var months)
            || months.ValueKind != JsonValueKind.Number
            || !months.TryGetInt32(out var value))
        {
            return null;
        }

        var table = (column.Property.DeclaringType as IReadOnlyEntityType)?.GetTableName();
        var days = value >= 1 ? SubscriptionRules.DaysForMonths(value) : 0;
        return table switch
        {
            "plans" => days,
            "subscriptions" => row.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String && kind.GetString() == nameof(SubscriptionKind.Membership)
                ? days
                : 0,
            _ => null,
        };
    }
}
