using System.Security.Cryptography;
using Gym.Contracts;
using Gym.Domain;
using Gym.Infrastructure;
using Gym.Infrastructure.Persistence;
using Gym.Infrastructure.Services;
using Gym.Station;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Gym.Tests.Station;

/// <summary>
/// v0.8: an offline renewal and an offline new member on a Reception PC's encrypted database use the plan's days with the
/// same rule as the server (the same <see cref="MemberService"/> runs there): an N-day plan runs from its start through
/// day N, a renewal while valid starts the day after the old end, after expiry that day; the private training service
/// keeps its calendar months.
/// </summary>
public sealed class PlanDaysStationTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 9);
    private readonly string folder = Path.Combine(Path.GetTempPath(), "titanfit-days-" + Guid.NewGuid().ToString("N"));
    private StationStore? store;

    public void Dispose()
    {
        store?.Dispose();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Offline_renewals_on_a_reception_pc_count_the_plan_s_days()
    {
        await SeedAsync();

        // A new member on the 7-day plan: today through day 7.
        var member = await MembersAt(Today).CreateAsync(new CreateMemberRequest("Lina", "Haddad", PlanId: 7), 1, Guid.NewGuid(), null, null);
        Assert.Equal(Today.AddDays(6), member.Membership?.EndDate);

        // Renewed while still valid with the 1-day plan: the day after the old end, that day only.
        var oneDay = await MembersAt(Today.AddDays(3)).RenewAsync(member.Id, 8, 1);
        Assert.Equal((Today.AddDays(7), Today.AddDays(7), 1, 0), (oneDay.StartDate, oneDay.EndDate, oneDay.Days, oneDay.Months));

        // After expiry (two weeks later) the 30-day plan starts that day and runs through day 30.
        var late = await MembersAt(Today.AddDays(14)).RenewAsync(member.Id, 30, 1);
        Assert.Equal((Today.AddDays(14), Today.AddDays(43), 30), (late.StartDate, late.EndDate, late.Days));

        // The private training service stays in calendar months.
        await using (var db = (await StoreAsync()).CreateContext())
        {
            var trainer = await db.Members.SingleAsync(m => m.Id == member.Id);
            trainer.Type = MemberType.PrivateTrainer;
            await db.SaveChangesAsync();
        }

        var service = await MembersAt(new DateOnly(2027, 1, 31)).AddPrivateServiceAsync(member.Id, 1, 1);
        Assert.Equal((new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), 1, 0), (service.StartDate, service.EndDate, service.Months, service.Days));
    }

    private MemberService MembersAt(DateOnly day)
    {
        var db = store!.CreateContext();
        var clock = new GymClock(new PinnedTimeProvider(day.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc), TimeZoneInfo.Utc));
        var settings = new SettingsService(db, clock);
        return new MemberService(db, clock, settings, new ExchangeRateService(db, clock, settings));
    }

    private async Task<StationStore> StoreAsync() => store ??= await StationStore.OpenAsync(
        Path.Combine(folder, StationStore.FileName(ModelScope.Reception)), ModelScope.Reception, new FixedStationKey(RandomNumberGenerator.GetBytes(32)));

    private async Task SeedAsync()
    {
        await using var db = (await StoreAsync()).CreateContext();
        db.Staff.Add(new StaffMember { Id = 1, FullName = "Sara", Type = StaffType.Reception, CreatedAt = DateTime.UtcNow });
        db.Plans.AddRange(
            new Plan { Id = 7, Days = 7, Price = 12m },
            new Plan { Id = 8, Days = 1, Price = 3m },
            new Plan { Id = 30, Days = 30, Price = 20m });
        await db.SaveChangesAsync();
    }
}
