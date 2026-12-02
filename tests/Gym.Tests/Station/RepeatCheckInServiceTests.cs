using System.Globalization;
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
/// The repeat check-in rule in the real check-in service, on a Reception PC's encrypted database (the same service the
/// server runs on PostgreSQL): first entry and repeat, every earlier time of the day, the 2-minute double scan, a refused
/// scan that does not count, and a scan applied late (an offline station's, made before one already recorded).
/// </summary>
public sealed class RepeatCheckInServiceTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 11, 26);
    private readonly string folder = Path.Combine(Path.GetTempPath(), "titanfit-repeat-" + Guid.NewGuid().ToString("N"));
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
    public async Task The_first_entry_is_plain_and_each_later_one_lists_every_earlier_time_of_the_day()
    {
        var omar = await MemberAsync(501, Today.AddDays(20));

        var morning = await CheckInAsync(omar, At("09:15"));
        var noon = await CheckInAsync(omar, At("12:40"));
        var evening = await CheckInAsync(omar, At("18:05"));

        Assert.Equal((CheckInResult.Active, false, false), (morning.Result, morning.IsRepeat, morning.SameEntry));
        Assert.Empty(morning.EarlierToday);
        Assert.True(noon.IsRepeat);
        Assert.True(noon.Admitted); // a warning only: the member is let in
        Assert.Equal(new[] { At("09:15") }, noon.EarlierToday);
        Assert.Equal(new[] { At("09:15"), At("12:40") }, evening.EarlierToday);

        // The list (Reception's recent check-ins, a member's history) marks the same entries.
        var list = await ListAsync(omar.Id);
        Assert.Equal(new[] { evening.Id, noon.Id, morning.Id }, list.Select(c => c.Id));
        Assert.Equal(new[] { true, true, false }, list.Select(c => c.IsRepeat));
        Assert.Equal(evening.EarlierToday, list[0].EarlierToday);

        // The next day starts again.
        Assert.False((await CheckInAsync(omar, At("08:00", 1))).IsRepeat);
    }

    [Fact]
    public async Task A_second_scan_within_2_minutes_is_the_same_entry_and_records_nothing()
    {
        var omar = await MemberAsync(502, Today.AddDays(20));
        var first = await CheckInAsync(omar, At("10:00:00"));

        var twice = await CheckInAsync(omar, At("10:01:30"));
        var edge = await CheckInAsync(omar, At("10:02:00"));

        Assert.True(twice.SameEntry);
        Assert.Equal((first.Id, first.At), (twice.Id, twice.At));
        Assert.False(twice.IsRepeat); // green: no repeat warning for a double read
        Assert.Equal(CheckInResult.Active, twice.Result);
        Assert.True(edge.SameEntry); // exactly 2 minutes is still the same entry
        Assert.Equal(1, await CountAsync(omar.Id));

        // Measured from the recorded entry (10:00), not from the double scans: 10:02:01 is a new, repeat entry.
        var later = await CheckInAsync(omar, At("10:02:01"));
        Assert.False(later.SameEntry);
        Assert.Equal(new[] { At("10:00:00") }, later.EarlierToday);
        Assert.Equal(2, await CountAsync(omar.Id));
    }

    [Fact]
    public async Task A_refused_scan_is_logged_but_is_not_an_entry()
    {
        var omar = await MemberAsync(503, Today.AddDays(-6));

        var refused = await CheckInAsync(omar, At("09:00"));
        var refusedAgain = await CheckInAsync(omar, At("09:00:30"));
        await RenewAsync(omar.Id, Today.AddMonths(1));
        var admitted = await CheckInAsync(omar, At("09:01"));
        var evening = await CheckInAsync(omar, At("19:00"));

        Assert.Equal((CheckInResult.Expired, false), (refused.Result, refused.Admitted));
        Assert.False(refusedAgain.SameEntry); // every refused scan is logged
        Assert.False(admitted.SameEntry); // the refused scans a minute before do not make it the same entry
        Assert.False(admitted.IsRepeat); // nor a repeat
        Assert.Equal(new[] { At("09:01") }, evening.EarlierToday);
        var list = await ListAsync(omar.Id);
        Assert.Equal(4, list.Count);
        Assert.Equal(new[] { true, false, false, false }, list.Select(c => c.IsRepeat));
    }

    [Fact]
    public async Task A_scan_applied_late_follows_the_rule_as_of_its_own_time()
    {
        // The server (or a station rebasing) gets an offline station's 10:00 scan after the 18:00 entry was recorded.
        var omar = await MemberAsync(504, Today.AddDays(20));
        var evening = await CheckInAsync(omar, At("18:00"));
        Assert.False(evening.IsRepeat);

        var morning = await CheckInAsync(omar, At("10:00"));

        Assert.False(morning.IsRepeat); // nothing before 10:00
        var list = await ListAsync(omar.Id);
        Assert.Equal(new[] { evening.Id, morning.Id }, list.Select(c => c.Id));
        Assert.Equal(new[] { At("10:00") }, list[0].EarlierToday); // now the 18:00 entry is the repeat

        // A late scan within 2 minutes before a recorded entry is that entry too.
        var late = await CheckInAsync(omar, At("17:58:30"));
        Assert.True(late.SameEntry);
        Assert.Equal(evening.Id, late.Id);
        Assert.Equal(2, await CountAsync(omar.Id));
    }

    [Fact]
    public async Task Today_counts_people_and_lists_every_entry()
    {
        var omar = await MemberAsync(505, Today.AddDays(20));
        var sara = await MemberAsync(506, Today.AddDays(2));
        var expired = await MemberAsync(507, Today.AddDays(-1));
        await CheckInAsync(omar, At("08:00"));
        await CheckInAsync(omar, At("08:01")); // double read: not listed
        await CheckInAsync(omar, At("13:00"));
        await CheckInAsync(sara, At("09:00"));
        await CheckInAsync(expired, At("09:30"));

        var today = await ListAsync(null);

        Assert.Equal(4, today.Count);
        Assert.Equal(2, CheckInRules.People(today.Select(c => new CheckInEntry(c.Id, c.MemberId, c.At, c.Result))));
        Assert.Equal(1, today.Count(c => c.IsRepeat));
    }

    private static DateTime At(string time, int dayOffset = 0) =>
        Today.AddDays(dayOffset).ToDateTime(TimeOnly.Parse(time, CultureInfo.InvariantCulture), DateTimeKind.Utc);

    private static GymClock Clock(DateTime utc) => new(new PinnedTimeProvider(utc, TimeZoneInfo.Utc));

    private async Task<StationStore> StoreAsync() => store ??= await StationStore.OpenAsync(
        Path.Combine(folder, StationStore.FileName(ModelScope.Reception)), ModelScope.Reception, new FixedStationKey(RandomNumberGenerator.GetBytes(32)));

    private async Task<Member> MemberAsync(int memberNo, DateOnly membershipEnd)
    {
        await using var db = (await StoreAsync()).CreateContext();
        if (!await db.Staff.AnyAsync(s => s.Id == 1))
        {
            db.Staff.Add(new StaffMember { Id = 1, FullName = "Sara", Type = StaffType.Reception, CreatedAt = At("07:00") });
        }

        var member = new Member
        {
            Id = Guid.NewGuid(),
            MemberNo = memberNo,
            FirstName = "Member",
            LastName = memberNo.ToString(CultureInfo.InvariantCulture),
            QrCode = MemberQrCode.Prefix + "REPEAT" + memberNo.ToString(CultureInfo.InvariantCulture),
            CreatedAt = At("07:00", -40),
            UpdatedAt = At("07:00", -40),
        };
        db.Members.Add(member);
        await db.SaveChangesAsync();
        await RenewAsync(member.Id, membershipEnd);
        return member;
    }

    private async Task RenewAsync(Guid memberId, DateOnly end)
    {
        await using var db = (await StoreAsync()).CreateContext();
        db.Subscriptions.Add(new Subscription
        {
            MemberId = memberId,
            Kind = SubscriptionKind.Membership,
            Months = 1,
            StartDate = end.AddMonths(-1),
            EndDate = end,
            PricePaid = 20m,
            PaidAmount = 20m,
            CreatedById = 1,
            CreatedAt = At("07:00", -40),
        });
        await db.SaveChangesAsync();
    }

    private async Task<CheckInResultDto> CheckInAsync(Member member, DateTime at)
    {
        await using var db = (await StoreAsync()).CreateContext();
        var clock = Clock(at);
        return await new CheckInService(db, clock, new SettingsService(db, clock)).CheckInAsync(new CheckInRequest("Reception 1", member.QrCode), 1);
    }

    private async Task<IReadOnlyList<CheckInResultDto>> ListAsync(Guid? memberId)
    {
        await using var db = (await StoreAsync()).CreateContext();
        var clock = Clock(At("23:00"));
        return await new CheckInService(db, clock, new SettingsService(db, clock)).ListAsync(Today, Today, memberId);
    }

    private async Task<int> CountAsync(Guid memberId)
    {
        await using var db = (await StoreAsync()).CreateContext();
        return await db.CheckIns.CountAsync(c => c.MemberId == memberId);
    }
}
