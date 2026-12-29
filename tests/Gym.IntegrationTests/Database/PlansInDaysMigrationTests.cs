using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Gym.IntegrationTests.Database;

/// <summary>
/// v0.8 (owner, 2026-12-09), migration <c>PlansInDays</c> on a database as v0.7 left it: the plans' months become days
/// (1 / 3 / 6 / 12 months = 30 / 90 / 180 / 365 days; whole years × 365, other months × 30), the memberships get their
/// length in days, the private training service keeps its months, and no start or end date is touched.
/// </summary>
public sealed class PlansInDaysMigrationTests : IAsyncLifetime
{
    /// <summary>The last migration of v0.7.0.</summary>
    private const string LastV07Migration = "20261206075054_DocumentsAndContracts";

    private readonly TestDatabase database = TestDatabase.Create();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await database.DisposeAsync();

    [Fact]
    public async Task Plans_in_months_become_days_and_past_subscriptions_keep_their_dates()
    {
        var member = PostgresFixture.NewMember(firstName: "Before", lastName: "Days");
        long planVersionBefore;
        await using (var db = database.CreateContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(LastV07Migration);

            // Written in SQL: the tables of the model got columns in later migrations (staff.photo_file, members.no_messages).
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO members (id, type, first_name, last_name, qr_code, search_name, created_at, updated_at)
                VALUES ({member.Id}, 'Regular', {member.FirstName}, {member.LastName}, {member.QrCode}, 'before days', now(), now())
                """);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO staff (id, full_name, type, is_active, security_stamp, created_at) VALUES (900, 'Sara', 'Reception', true, gen_random_uuid(), now())");

            var m = member.Id.ToString("D");
            const string s = "900";
            var seed =
                "INSERT INTO plans (id, months, price, price_currency, is_active) VALUES " +
                "(1, 1, 20, 'Usd', true), (2, 3, 55, 'Usd', true), (3, 6, 100, 'Usd', true), (4, 12, 180, 'Usd', true), (5, 24, 300, 'Usd', false), (6, 2, 38, 'Usd', true);" +
                "SELECT setval(pg_get_serial_sequence('plans', 'id'), 20);" +
                "INSERT INTO subscriptions (member_id, kind, plan_id, months, start_date, end_date, price_paid, paid_amount, created_by_id, created_at) VALUES " +
                $"('{m}', 'Membership', 1, 1, '2026-01-31', '2026-02-28', 20, 20, {s}, now())," +
                $"('{m}', 'Membership', 4, 12, '2026-03-01', '2027-03-01', 180, 180, {s}, now())," +
                $"('{m}', 'PrivateTraining', NULL, 2, '2026-01-31', '2026-03-31', 50, 50, {s}, now());";
            await db.Database.ExecuteSqlRawAsync(seed); // test data only (ids made here)
            planVersionBefore = await db.Database.SqlQueryRaw<long>("SELECT row_version AS \"Value\" FROM plans WHERE id = 1").SingleAsync();
        }

        await using (var db = database.CreateContext())
        {
            await new DatabaseInitializer(db).InitializeAsync();
        }

        await using var check = database.CreateContext();
        Assert.Empty(await check.Database.GetPendingMigrationsAsync());
        Assert.Equal(
            new[] { (1, 30), (2, 90), (3, 180), (4, 365), (5, 730), (6, 60) },
            (await check.Plans.AsNoTracking().OrderBy(p => p.Id).ToListAsync()).Select(p => (p.Id, p.Days)));
        Assert.Equal(6, await check.Plans.CountAsync()); // the initializer added no default plans (there were plans)

        var periods = await check.Subscriptions.AsNoTracking().Where(x => x.MemberId == member.Id).OrderBy(x => x.Id).ToListAsync();
        Assert.Equal(
            new[]
            {
                (SubscriptionKind.Membership, 1, 30, new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28)),
                (SubscriptionKind.Membership, 12, 365, new DateOnly(2026, 3, 1), new DateOnly(2027, 3, 1)),
                (SubscriptionKind.PrivateTraining, 2, 0, new DateOnly(2026, 1, 31), new DateOnly(2026, 3, 31)),
            },
            periods.Select(p => (p.Kind, p.Months, p.Days, p.StartDate, p.EndDate)));

        // The changed rows have new versions (the sync triggers ran), so the stations download them.
        Assert.True(await check.Database.SqlQueryRaw<long>("SELECT row_version AS \"Value\" FROM plans WHERE id = 1").SingleAsync() > planVersionBefore);

        // After the migration a renewal uses the plan's days: the 12-month (365-day) membership ends 1 Mar 2027.
        var clock = new GymClock(new TestTimeProvider(new DateTimeOffset(2027, 2, 20, 9, 0, 0, TimeSpan.Zero)));
        var settings = new SettingsService(check, clock);
        var renewal = await new MemberService(check, clock, settings, new ExchangeRateService(check, clock, settings)).RenewAsync(member.Id, 2, periods[0].CreatedById);
        Assert.Equal((new DateOnly(2027, 3, 2), new DateOnly(2027, 5, 30), 90, 0), (renewal.StartDate, renewal.EndDate, renewal.Days, renewal.Months));
    }
}
