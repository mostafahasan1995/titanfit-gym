using Gym.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gym.IntegrationTests.Database;

/// <summary>
/// The upgrade to the messages (v0.9) with the odd rows a real gym has: phones written in every way, two members with one
/// number, no phone at all, a deleted member, a membership without a plan. Nothing old changes, nothing is sent.
/// </summary>
public sealed class MessagesMigrationTests : IAsyncLifetime
{
    private const string Before = "20261228220705_AccountingDecisions";

    private static readonly DateTimeOffset Now = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly TestDatabase database = TestDatabase.Create();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await database.DisposeAsync();

    [Fact]
    public async Task Old_rows_stay_as_they_were_and_the_messages_start_switched_off()
    {
        await using (var db = database.CreateContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(Before);
            var seed = """
                INSERT INTO staff (id, full_name, type, is_active, security_stamp, created_at) VALUES (900, 'Sara', 'Reception', true, gen_random_uuid(), now());
                INSERT INTO members (id, type, first_name, last_name, phone, qr_code, search_name, created_at, updated_at, deleted_at) VALUES
                  ('00000000-0000-0000-0000-000000000001', 'Regular', 'Good', 'One', '0900000001', 'TF0000000000000000000000000A', 'good one', '2025-01-01 08:00Z', '2025-01-01 08:00Z', NULL),
                  ('00000000-0000-0000-0000-000000000002', 'Regular', 'Plus', 'Two', '+963 900 000 002', 'TF0000000000000000000000000B', 'plus two', '2025-01-01 08:00Z', '2025-01-01 08:00Z', NULL),
                  ('00000000-0000-0000-0000-000000000003', 'Regular', 'Brother', 'Two', '00963900000002', 'TF0000000000000000000000000C', 'brother two', '2025-01-01 08:00Z', '2025-01-01 08:00Z', NULL),
                  ('00000000-0000-0000-0000-000000000004', 'Regular', 'Odd', 'Four', 'call his father', 'TF0000000000000000000000000D', 'odd four', '2025-01-01 08:00Z', '2025-01-01 08:00Z', NULL),
                  ('00000000-0000-0000-0000-000000000005', 'Regular', 'None', 'Five', NULL, 'TF0000000000000000000000000E', 'none five', '2025-01-01 08:00Z', '2025-01-01 08:00Z', NULL),
                  ('00000000-0000-0000-0000-000000000006', 'Regular', 'Gone', 'Six', '0900000006', 'TF0000000000000000000000000F', 'gone six', '2025-01-01 08:00Z', '2025-01-01 08:00Z', '2026-01-01 08:00Z');
                INSERT INTO subscriptions (member_id, kind, plan_id, months, days, start_date, end_date, price_paid, paid_amount, created_by_id, created_at)
                  SELECT id, 'Membership', NULL, 0, 30, '2026-12-03', '2027-01-01', 20, 20, 900, '2026-12-03 08:00Z' FROM members;
                """;
            await db.Database.ExecuteSqlRawAsync(seed); // test data only
        }

        List<string> members, columns;
        await using (var db = database.CreateContext())
        {
            (members, columns) = (await MembersAsync(db), await ColumnsAsync(db));
            Assert.Equal(6, members.Count);
            await new DatabaseInitializer(db).InitializeAsync();
        }

        await using var check = database.CreateContext();
        Assert.Empty(await check.Database.GetPendingMigrationsAsync());
        Assert.Equal(members, await MembersAsync(check));

        // One new column in the old tables, with a value of its own for a program that does not know it; the rest is new tables.
        var added = (await ColumnsAsync(check)).Except(columns).ToList();
        Assert.Empty(columns.Except(await ColumnsAsync(check)));
        Assert.Equal(["members.no_messages NO false"], added.Where(c => !c.StartsWith("sms_", StringComparison.Ordinal)));
        Assert.Equal(["sms_batches", "sms_messages", "sms_rules", "sms_settings", "sms_templates"], added.Where(c => c.StartsWith("sms_", StringComparison.Ordinal)).Select(c => c.Split('.')[0]).Distinct().Order(StringComparer.Ordinal));
        await check.Database.ExecuteSqlRawAsync(
            "INSERT INTO members (id, type, first_name, last_name, qr_code, search_name, created_at, updated_at) VALUES (gen_random_uuid(), 'Regular', 'Old', 'App', 'TF0000000000000000000000000G', 'old app', now(), now())");

        // Off, in test mode, four drafts, three rules that are off, and no message.
        var settings = await check.SmsSettings.AsNoTracking().SingleAsync();
        Assert.Equal((false, true, null, SmsSettings.DefaultBalanceWarning), (settings.Enabled, settings.TestMode, settings.Password, settings.BalanceWarning));
        Assert.Equal((4, 3, 0), (await check.SmsTemplates.CountAsync(), await check.SmsRules.CountAsync(r => !r.Enabled), await check.SmsMessages.CountAsync()));

        // A second start changes nothing: what the gym stopped or renamed stays.
        await check.SmsTemplates.Where(t => t.Key == "welcome").ExecuteUpdateAsync(s => s.SetProperty(t => t.Name, "x").SetProperty(t => t.State, SmsTemplateState.Stopped));
        await new DatabaseInitializer(check).InitializeAsync();
        Assert.Equal((4, 3, 1), (await check.SmsTemplates.CountAsync(), await check.SmsRules.CountAsync(), await check.SmsSettings.CountAsync()));
        Assert.Equal(("x", SmsTemplateState.Stopped), await check.SmsTemplates.Where(t => t.Key == "welcome").Select(t => new ValueTuple<string, SmsTemplateState>(t.Name, t.State)).SingleAsync());

        // The odd rows are read, and nobody is lost: a number or a name on the list of those without one.
        var clock = new GymClock(new TestTimeProvider(Now));
        var cipher = new FingerprintCipher(new byte[32]);
        var gym = new SettingsService(check, clock);
        var caller = new SmsCaller(NullLogger<SmsCaller>.Instance);
        var queue = new SmsQueue(check, clock, caller, cipher, NullLogger<SmsQueue>.Instance);
        var service = new SmsSendService(check, clock, gym, new SmsSettingsService(check, clock, caller, cipher, queue, gym), cipher);
        var preview = await service.PreviewAsync(new SmsSendRequest(SmsAudience.Active, TemplateId: await check.SmsTemplates.Where(t => t.Key == "ending-soon").Select(t => t.Id).SingleAsync()));
        Assert.Equal((3, "sms_off"), (preview.Messages, preview.Problem));
        Assert.Equal(["Odd Four", "None Five"], preview.WithoutNumber.Select(m => m.FullName));
        Assert.Contains(preview.Samples, s => s.Number == "0900000002" && s.Text.Contains("01/01/2027", StringComparison.Ordinal));
        var free = await service.PreviewAsync(new SmsSendRequest(SmsAudience.All, Text: "نص"));
        Assert.Equal((2, 1), (free.Messages, free.SameNumber)); // one number, one message

        // And the rules see the last days, also when nothing is switched on.
        var rules = new SmsRuleService(check, clock, gym, cipher, NullLogger<SmsRuleService>.Instance);
        Assert.Equal(3, (await rules.PreviewAsync(SmsRuleKind.EndingSoon)).Items.Count);
        Assert.Equal(0, await rules.RunDueAsync());
    }

    /// <summary>Every old member as text, with its change version, without the new column.</summary>
    private static async Task<List<string>> MembersAsync(GymDbContext db) => await db.Database.SqlQueryRaw<string>(
        "SELECT (to_jsonb(m) - 'no_messages')::text AS \"Value\" FROM members m ORDER BY id").ToListAsync();

    private static async Task<List<string>> ColumnsAsync(GymDbContext db) => await db.Database.SqlQueryRaw<string>(
        """
        SELECT table_name || '.' || column_name || ' ' || is_nullable || ' ' || coalesce(column_default, 'none') AS "Value"
        FROM information_schema.columns WHERE table_schema = 'public' AND table_name <> '__ef_migrations_history'
        """).ToListAsync();
}
