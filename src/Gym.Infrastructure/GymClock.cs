namespace Gym.Infrastructure;

/// <summary>
/// "Now" and "today" for the business rules. Timestamps are stored in UTC; days (today, report ranges,
/// check-ins by hour) use the server's local time zone, which is the gym's.
/// </summary>
public sealed class GymClock(TimeProvider time)
{
    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    /// <summary>The gym's time zone (the server's or the station PC's local time zone).</summary>
    public TimeZoneInfo LocalTimeZone => time.LocalTimeZone;

    /// <summary>
    /// A clock stopped at <paramref name="utc"/> in the same time zone: an operation made on a station (maybe offline)
    /// is applied as of the moment it was made ("today" for a renewal, the time of a check-in or sale).
    /// </summary>
    public GymClock At(DateTime utc) => new(new PinnedTimeProvider(DateTime.SpecifyKind(utc, DateTimeKind.Utc), time.LocalTimeZone));

    public DateTime LocalNow => ToLocal(UtcNow);

    public DateOnly Today => DateOnly.FromDateTime(LocalNow);

    public DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), time.LocalTimeZone);

    public DateOnly ToLocalDate(DateTime utc) => DateOnly.FromDateTime(ToLocal(utc));

    /// <summary>The UTC instant of a local time (a time skipped by daylight saving moves forward to the next valid one).</summary>
    public DateTime LocalToUtc(DateTime local)
    {
        var zone = time.LocalTimeZone;
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(30);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    /// <summary>The UTC instant the local <paramref name="day"/> starts.</summary>
    public DateTime StartOfDayUtc(DateOnly day)
    {
        var zone = time.LocalTimeZone;
        var local = day.ToDateTime(TimeOnly.MinValue);
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(30); // a daylight-saving gap at midnight
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    /// <summary>UTC range [start of <paramref name="from"/>, start of the day after <paramref name="to"/>).</summary>
    public (DateTime Start, DateTime End) UtcRange(DateOnly from, DateOnly to)
    {
        if (to < from)
        {
            throw new DomainException("invalid_range", "The end date is before the start date.");
        }

        return (StartOfDayUtc(from), StartOfDayUtc(to.AddDays(1)));
    }
}

/// <summary>A time provider that always says the same instant (see <see cref="GymClock.At"/>).</summary>
public sealed class PinnedTimeProvider(DateTime utc, TimeZoneInfo zone) : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => zone;

    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
}
