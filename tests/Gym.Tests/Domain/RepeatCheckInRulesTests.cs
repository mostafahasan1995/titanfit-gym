using Gym.Domain;

namespace Gym.Tests.Domain;

/// <summary>
/// The repeat check-in rule (owner, 2026-12-02): a member let in again the same day is a repeat entry (a warning, never a
/// block); a second scan within 2 minutes is the same entry; a refused scan is not an entry.
/// </summary>
public sealed class RepeatCheckInRulesTests
{
    private static readonly Guid Omar = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Sara = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static DateTime T(string time, int day = 26) => DateTime.SpecifyKind(DateTime.Parse($"2026-11-{day:00}T{time}", System.Globalization.CultureInfo.InvariantCulture), DateTimeKind.Utc);

    private static DateOnly Day(DateTime utc) => DateOnly.FromDateTime(utc);

    [Fact]
    public void The_first_entry_of_the_day_is_not_a_repeat_and_later_ones_list_every_earlier_time()
    {
        var earlier = CheckInRules.EarlierSameDay(
        [
            new(1, Omar, T("09:15"), CheckInResult.Active),
            new(2, Omar, T("12:40"), CheckInResult.Active),
            new(3, Omar, T("18:05"), CheckInResult.ExpiringSoon),
        ], Day);

        Assert.Empty(earlier[1]);
        Assert.Equal(new[] { T("09:15") }, earlier[2]);
        Assert.Equal(new[] { T("09:15"), T("12:40") }, earlier[3]);
    }

    [Fact]
    public void Only_admitted_entries_count_and_a_refused_scan_is_never_a_repeat()
    {
        var earlier = CheckInRules.EarlierSameDay(
        [
            new(1, Omar, T("08:00"), CheckInResult.Expired),
            new(2, Omar, T("08:01"), CheckInResult.Active),
            new(3, Omar, T("19:00"), CheckInResult.NoSubscription),
            new(4, null, T("19:30"), CheckInResult.UnknownMember),
        ], Day);

        Assert.Empty(earlier[2]); // the refused scan before it does not make it a repeat
        Assert.False(earlier.ContainsKey(1));
        Assert.False(earlier.ContainsKey(3));
        Assert.False(earlier.ContainsKey(4));
    }

    [Fact]
    public void Each_member_and_each_day_stand_alone()
    {
        var earlier = CheckInRules.EarlierSameDay(
        [
            new(1, Omar, T("20:00", 25), CheckInResult.Active),
            new(2, Omar, T("07:00"), CheckInResult.Active),
            new(3, Sara, T("07:30"), CheckInResult.Active),
            new(4, Sara, T("21:00"), CheckInResult.Active),
        ], Day);

        Assert.Empty(earlier[1]);
        Assert.Empty(earlier[2]); // yesterday evening does not count
        Assert.Empty(earlier[3]);
        Assert.Equal(new[] { T("07:30") }, earlier[4]);
    }

    [Fact]
    public void The_marks_do_not_depend_on_the_order_the_entries_arrived()
    {
        // An offline station's morning entry that reached the server after the evening one: the evening one is the repeat.
        CheckInEntry[] arrived = [new(7, Omar, T("18:00"), CheckInResult.Active), new(9, Omar, T("10:00"), CheckInResult.Active)];

        var earlier = CheckInRules.EarlierSameDay(arrived, Day);
        var reversed = CheckInRules.EarlierSameDay(Enumerable.Reverse(arrived), Day);

        Assert.Empty(earlier[9]);
        Assert.Equal(new[] { T("10:00") }, earlier[7]);
        Assert.Equal(earlier[7], reversed[7]);
        Assert.Equal(earlier[9], reversed[9]);
    }

    [Fact]
    public void The_local_day_decides_what_today_is()
    {
        // 23:30 UTC is the next day in Damascus (UTC+3): two entries of the same local day.
        var damascus = TimeSpan.FromHours(3);
        DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(utc + damascus);

        var earlier = CheckInRules.EarlierSameDay(
            [new(1, Omar, T("23:30", 25), CheckInResult.Active), new(2, Omar, T("08:00"), CheckInResult.Active)], LocalDay);

        Assert.Equal(new[] { T("23:30", 25) }, earlier[2]);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(119, true)]
    [InlineData(120, true)] // exactly 2 minutes: still the same entry
    [InlineData(121, false)]
    [InlineData(-90, true)] // a scan made before the entry (an offline station's, arriving late)
    [InlineData(-121, false)]
    public void A_scan_within_2_minutes_of_an_entry_is_that_entry(int secondsAfter, bool same)
    {
        Assert.Equal(TimeSpan.FromMinutes(2), CheckInRules.SameEntryWindow);
        Assert.Equal(same, CheckInRules.IsSameEntry(T("09:15"), T("09:15").AddSeconds(secondsAfter)));
    }

    [Fact]
    public void People_are_different_members_let_in()
    {
        CheckInEntry[] today =
        [
            new(1, Omar, T("09:15"), CheckInResult.Active),
            new(2, Omar, T("18:00"), CheckInResult.Active),
            new(3, Sara, T("10:00"), CheckInResult.ExpiringSoon),
            new(4, Guid.NewGuid(), T("11:00"), CheckInResult.Expired),
            new(5, null, T("11:05"), CheckInResult.UnknownMember),
        ];

        Assert.Equal(2, CheckInRules.People(today));
    }
}
