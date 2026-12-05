using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Gym.IntegrationTests.Database;

/// <summary>
/// The H2 data move on a database as H1 left it (docs/PLAN.md "Dynamic staff, lists and network (H2)"): the Reception role
/// rows become the Receptionist position's set, the Cashier position gets what the Cashier role could do, a login in the
/// Administrator position becomes a full administrator, and every login whose old role gave other access than his
/// position keeps exactly his old access through his own grants and denies.
/// </summary>
public sealed class H2MigrationTests : IAsyncLifetime
{
    /// <summary>The last migration of H1 (v0.6.0).</summary>
    private const string LastH1Migration = "20261204093037_HrReviewFixes";

    private readonly TestDatabase database = TestDatabase.Create();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await database.DisposeAsync();

    [Fact]
    public async Task H1_roles_and_reception_permissions_move_onto_the_positions_and_every_login_keeps_its_access()
    {
        await using (var db = database.CreateContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(LastH1Migration);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO positions (id, code, name_en, name_ar, staff_type, shift_group, sort_order, is_active) VALUES
                  (1, 'administrator', 'Administrator', 'إداري', 'Admin', 'Staff', 1, true),
                  (2, 'receptionist', 'Receptionist', 'موظف استقبال', 'Reception', 'Staff', 2, true),
                  (3, 'cashier', 'Cashier', 'كاشير', 'Cashier', 'Staff', 3, true),
                  (4, 'trainer', 'Trainer', 'مدرب', 'ClubTrainer', 'Trainers', 4, true),
                  (5, 'bar', 'Bar', 'بار', 'Other', 'Staff', 8, true);
                INSERT INTO staff (id, full_name, type, is_active, username, password_hash, role, security_stamp, created_at, position_id) VALUES
                  (1, 'Owner', 'Admin', true, 'owner', 'x', 'Admin', gen_random_uuid(), now(), 1),
                  (2, 'Receptionist', 'Reception', true, 'rec', 'x', 'Reception', gen_random_uuid(), now(), 2),
                  (3, 'Cashier', 'Cashier', true, 'cash', 'x', 'Cashier', gen_random_uuid(), now(), 3),
                  (4, 'Coach at reception', 'ClubTrainer', true, 'coach', 'x', 'Reception', gen_random_uuid(), now(), 4),
                  (5, 'Receptionist on the till', 'Reception', true, 'mixed', 'x', 'Cashier', gen_random_uuid(), now(), 2),
                  (6, 'Manager with a reception login', 'Admin', true, 'boss2', 'x', 'Reception', gen_random_uuid(), now(), 1),
                  (7, 'Bartender', 'Other', true, NULL, NULL, NULL, gen_random_uuid(), now(), 5),
                  (8, 'Admin at the bar', 'Other', true, 'baradmin', 'x', 'Admin', gen_random_uuid(), now(), 5);
                INSERT INTO role_permissions (role, name, allowed, updated_by_id, updated_at) VALUES
                  ('Reception', 'members.renew', false, 1, now()),
                  ('Reception', 'check-in', true, 1, now());
                SELECT setval(pg_get_serial_sequence('positions', 'id'), 20);
                SELECT setval(pg_get_serial_sequence('staff', 'id'), 20);
                """);
        }

        await using (var db = database.CreateContext())
        {
            await new DatabaseInitializer(db).InitializeAsync();
        }

        await using var check = database.CreateContext();
        var receptionSet = PermissionNames.ReceptionistDefaults.Where(n => n != PermissionNames.MembersRenew).ToList();
        Assert.Equal(receptionSet.Order(), (await NamesAsync(check, 2)).Order());
        Assert.Equal(PermissionNames.CashierDefaults.Order(), (await NamesAsync(check, 3)).Order());
        Assert.Empty(await NamesAsync(check, 1));
        Assert.Empty(await NamesAsync(check, 4));
        // Every moved row has a change version (the trigger ran), so the stations download it.
        Assert.Equal(0, await check.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM position_permissions WHERE row_version = 0").SingleAsync());
        Assert.Equal(0, await check.Database.SqlQueryRaw<int>(
            "SELECT count(*)::int AS \"Value\" FROM staff_permissions WHERE row_version = 0").SingleAsync());

        // The overrides keep each login's old access.
        Assert.Empty(await OverridesAsync(check, 1));
        Assert.Empty(await OverridesAsync(check, 2));
        Assert.Empty(await OverridesAsync(check, 3));
        Assert.Equal(receptionSet.Select(n => "+" + n).Order(), (await OverridesAsync(check, 4)).Order());
        Assert.Equal(
            PermissionNames.CashierDefaults.Select(n => "+" + n).Concat(receptionSet.Select(n => "-" + n)).Order(),
            (await OverridesAsync(check, 5)).Order());
        Assert.Empty(await OverridesAsync(check, 6));
        Assert.Empty(await OverridesAsync(check, 7));
        Assert.Empty(await OverridesAsync(check, 8));

        // The Administrator position makes full administrators; the role Admin elsewhere is kept.
        Assert.Equal(StaffRole.Admin, (await check.Staff.SingleAsync(s => s.Id == 6)).Role);
        var permissions = new PermissionService(check, new GymClock(TimeProvider.System));
        Assert.True((await permissions.AccessAsync(6)).IsAdministrator);
        Assert.True((await permissions.AccessAsync(8)).IsAdministrator);
        Assert.Equal(receptionSet, (await permissions.AccessAsync(4)).Permissions.ToList());
        Assert.Equal(PermissionNames.CashierDefaults, (await permissions.AccessAsync(5)).Permissions);
        Assert.Equal(receptionSet, (await permissions.AccessAsync(2)).Permissions.ToList());
        Assert.Empty((await permissions.AccessAsync(7)).Permissions);

        // The old table is gone, and the initializer added nothing more (the positions existed).
        Assert.Equal(0, await check.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_name = 'role_permissions'").SingleAsync());
        Assert.Equal(receptionSet.Count + PermissionNames.CashierDefaults.Count, await check.PositionPermissions.CountAsync());
    }

    [Fact]
    public async Task A_new_database_gets_the_same_sets_from_the_initializer()
    {
        await using (var db = database.CreateContext())
        {
            await new DatabaseInitializer(db).InitializeAsync();
        }

        await using var check = database.CreateContext();
        var receptionist = await check.Positions.SingleAsync(p => p.Code == PositionCodes.Receptionist);
        var cashier = await check.Positions.SingleAsync(p => p.Code == PositionCodes.Cashier);
        Assert.Equal(PermissionNames.ReceptionistDefaults.Order(), (await NamesAsync(check, receptionist.Id)).Order());
        Assert.Equal(PermissionNames.CashierDefaults.Order(), (await NamesAsync(check, cashier.Id)).Order());
        Assert.Equal(PermissionNames.ReceptionistDefaults.Count + PermissionNames.CashierDefaults.Count, await check.PositionPermissions.CountAsync());
    }

    private static Task<List<string>> NamesAsync(GymDbContext db, int positionId) =>
        db.PositionPermissions.AsNoTracking().Where(p => p.PositionId == positionId).Select(p => p.Name).ToListAsync();

    private static async Task<List<string>> OverridesAsync(GymDbContext db, int staffId) =>
        (await db.StaffPermissions.AsNoTracking().Where(p => p.StaffId == staffId).ToListAsync())
            .Select(p => (p.Granted ? "+" : "-") + p.Name)
            .ToList();
}
