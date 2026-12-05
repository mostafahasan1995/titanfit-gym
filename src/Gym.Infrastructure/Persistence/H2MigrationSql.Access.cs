using Microsoft.EntityFrameworkCore.Migrations;

namespace Gym.Infrastructure.Persistence;

/// <summary>
/// H2 permissions (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the sync triggers of the two new synced tables
/// and the move of the H1 role permissions onto the positions. Call <see cref="AccessUp"/> after the new tables exist and
/// before <c>role_permissions</c> is dropped.
/// </summary>
internal static partial class H2MigrationSql
{
    private const string ReceptionNames =
        "('app.reception'), ('check-in'), ('members.view'), ('members.create'), ('members.renew'), ('members.edit'), ('members.qr'), ('private-trainers'), ('staff-attendance')";

    private const string CashierNames =
        "('app.cafeteria'), ('cafeteria.sell'), ('cafeteria.shift-close'), ('cafeteria.stock'), ('cafeteria.items')";

    /// <summary>
    /// The triggers first (the new rows get change versions, so the stations download them), then: the Receptionist
    /// position gets <c>app.reception</c> and every H1 reception permission the manager had not unticked; the Cashier
    /// position <c>app.cafeteria</c> and what the Cashier role could do; every login of the Administrator position becomes
    /// a full administrator (role Admin); every other login whose old role gave other access than his position gets the
    /// grants and denies that keep exactly his old access; the old table's tombstones go. A new database has no positions
    /// yet: the initializer seeds them with the same sets.
    /// </summary>
    public static void AccessUp(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        AddSyncTriggers(migrationBuilder, "position_permissions", "staff_permissions");

        migrationBuilder.Sql($"""
            INSERT INTO position_permissions (position_id, name, granted_at)
            SELECT p.id, n.name, now()
            FROM positions p CROSS JOIN (VALUES {ReceptionNames}) AS n(name)
            WHERE p.code = 'receptionist'
              AND NOT EXISTS (SELECT 1 FROM role_permissions r WHERE r.role = 'Reception' AND r.name = n.name AND NOT r.allowed);
            """);
        migrationBuilder.Sql($"""
            INSERT INTO position_permissions (position_id, name, granted_at)
            SELECT p.id, n.name, now()
            FROM positions p CROSS JOIN (VALUES {CashierNames}) AS n(name)
            WHERE p.code = 'cashier';
            """);
        migrationBuilder.Sql("""
            UPDATE staff SET role = 'Admin'
            WHERE username IS NOT NULL AND (role IS NULL OR role <> 'Admin')
              AND position_id IN (SELECT id FROM positions WHERE code = 'administrator');
            """);
        migrationBuilder.Sql($"""
            CREATE TEMP TABLE h2_role_sets (role text NOT NULL, name text NOT NULL) ON COMMIT DROP;
            INSERT INTO h2_role_sets (role, name)
            SELECT 'Reception', n.name FROM (VALUES {ReceptionNames}) AS n(name)
            WHERE NOT EXISTS (SELECT 1 FROM role_permissions r WHERE r.role = 'Reception' AND r.name = n.name AND NOT r.allowed);
            INSERT INTO h2_role_sets (role, name) SELECT 'Cashier', n.name FROM (VALUES {CashierNames}) AS n(name);
            INSERT INTO staff_permissions (staff_id, name, granted, set_at)
            SELECT s.id, r.name, true, now()
            FROM staff s JOIN h2_role_sets r ON r.role = s.role
            WHERE s.username IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM position_permissions pp WHERE pp.position_id = s.position_id AND pp.name = r.name);
            INSERT INTO staff_permissions (staff_id, name, granted, set_at)
            SELECT s.id, pp.name, false, now()
            FROM staff s JOIN position_permissions pp ON pp.position_id = s.position_id
            WHERE s.username IS NOT NULL AND s.role IN ('Reception', 'Cashier')
              AND NOT EXISTS (SELECT 1 FROM h2_role_sets r WHERE r.role = s.role AND r.name = pp.name);
            DROP TABLE h2_role_sets;
            """);
        migrationBuilder.Sql("DELETE FROM sync_tombstones WHERE table_name = 'role_permissions';");
    }

    public static void AccessDown(MigrationBuilder migrationBuilder) =>
        DropSyncTriggers(migrationBuilder, "position_permissions", "staff_permissions");
}
