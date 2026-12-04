namespace Gym.Domain;

/// <summary>A planned shift on one day, as UTC instants.</summary>
public readonly record struct ShiftWindow(DateTime Start, DateTime End)
{
    public int Minutes => AttendanceRules.Minutes(Start, End);
}

/// <summary>A staff member's day as computed from his punches and his planned shift (the punches ordered by time).</summary>
public sealed record AttendanceFigures(
    int WorkedMinutes,
    int LateMinutes,
    int EarlyLeaveMinutes,
    int OvertimeMinutes,
    bool MissingOut,
    DateTime? FirstIn,
    DateTime? LastOut);

/// <summary>
/// The staff attendance rules (H1, docs/PLAN.md "HR, attendance and finance (H1)"), one place for the server, the stations
/// and the tests. Minutes are whole minutes per in / out pair (seconds dropped). Computed and shown only: nothing here
/// deducts or blocks.
/// </summary>
public static class AttendanceRules
{
    /// <summary>Whole minutes from <paramref name="from"/> to <paramref name="to"/> (0 when not after).</summary>
    public static int Minutes(DateTime from, DateTime to) => to > from ? (int)(to - from).TotalMinutes : 0;

    /// <summary>The whole minutes two time ranges share.</summary>
    public static int Overlap(DateTime aFrom, DateTime aTo, DateTime bFrom, DateTime bTo) =>
        Minutes(aFrom > bFrom ? aFrom : bFrom, aTo < bTo ? aTo : bTo);

    /// <summary>The day's punches alternate in, out, in, out (by time, then id): the <paramref name="index"/>-th one.</summary>
    public static PunchDirection DirectionAt(int index) => index % 2 == 0 ? PunchDirection.In : PunchDirection.Out;

    /// <summary>A second scan this close to a punch (before or after it) is that punch (the reader read the card twice).</summary>
    public static bool IsSamePunch(DateTime punchAt, DateTime scanAt) => (scanAt - punchAt).Duration() <= HrDefaults.SamePunchWindow;

    /// <summary>The punch a scan at <paramref name="at"/> is the same as (the nearest within the window), or null.</summary>
    public static T? SamePunch<T>(IEnumerable<T> punches, Func<T, DateTime> timeOf, DateTime at)
        where T : class =>
        punches.Where(p => IsSamePunch(timeOf(p), at)).MinBy(p => (timeOf(p) - at).Duration());

    /// <summary>A day's punches in their order: by time, then id.</summary>
    public static List<T> InOrder<T>(IEnumerable<T> punches, Func<T, DateTime> timeOf, Func<T, long> idOf) =>
        punches.OrderBy(timeOf).ThenBy(idOf).ToList();

    /// <summary>True when the staff member is employed on <paramref name="day"/> (from his first to his last day).</summary>
    public static bool IsEmployed(DateOnly? hiredOn, DateOnly? endedOn, DateOnly day) =>
        (hiredOn is not { } hired || day >= hired) && (endedOn is not { } ended || day <= ended);

    /// <summary>The planned day: the manager's change for that day, else the weekly shift and day off.</summary>
    public static (int? ShiftId, bool DayOff) Plan(int? weeklyShiftId, DayOfWeek? weeklyDayOff, DateOnly day, (int? ShiftId, bool DayOff)? change)
    {
        if (change is { } changed)
        {
            return changed.DayOff ? (null, true) : (changed.ShiftId, false);
        }

        return weeklyDayOff == day.DayOfWeek ? (null, true) : (weeklyShiftId, false);
    }

    /// <summary>
    /// A day's figures from its ordered punch times: minutes worked (in / out pairs), late (first in after the shift
    /// start), early leave (last out before the shift end, with the last pair complete), overtime (every minute worked
    /// outside the shift; all of them without a shift), and a missing "out" (an odd count on a day that is over).
    /// </summary>
    public static AttendanceFigures Figures(IReadOnlyList<DateTime> punches, ShiftWindow? shift, bool dayIsOver)
    {
        ArgumentNullException.ThrowIfNull(punches);
        int worked = 0, overtime = 0;
        for (var i = 0; i + 1 < punches.Count; i += 2)
        {
            var minutes = Minutes(punches[i], punches[i + 1]);
            worked += minutes;
            overtime += minutes - (shift is { } s ? Overlap(punches[i], punches[i + 1], s.Start, s.End) : 0);
        }

        var complete = punches.Count % 2 == 0;
        var late = shift is { } planned && punches.Count > 0 && punches[0] > planned.Start ? Minutes(planned.Start, punches[0]) : 0;
        var early = shift is { } until && punches.Count >= 2 && complete && punches[^1] < until.End ? Minutes(punches[^1], until.End) : 0;
        return new AttendanceFigures(
            worked,
            late,
            early,
            overtime,
            !complete && dayIsOver,
            punches.Count > 0 ? (DateTime?)punches[0] : null,
            punches.Count >= 2 ? (DateTime?)punches[(punches.Count / 2 * 2) - 1] : null);
    }

    /// <summary>
    /// The status of a day: not employed; punches (present, or a missing out); leave; day off; no shift; today or later
    /// (upcoming); otherwise an absence (a planned working day in the past with no punch and no leave).
    /// </summary>
    public static AttendanceDayStatus Status(bool employed, int punchCount, bool missingOut, bool onLeave, bool dayOff, bool hasShift, bool dayIsPast) =>
        !employed ? AttendanceDayStatus.NotEmployed
        : punchCount > 0 ? (missingOut ? AttendanceDayStatus.MissingOut : AttendanceDayStatus.Present)
        : onLeave ? AttendanceDayStatus.Leave
        : dayOff ? AttendanceDayStatus.DayOff
        : !hasShift ? AttendanceDayStatus.NotScheduled
        : !dayIsPast ? AttendanceDayStatus.Upcoming
        : AttendanceDayStatus.Absent;

    /// <summary>
    /// The overtime minutes worked inside the windows asked for beforehand (not counting the shift itself). Overlapping
    /// requests count once (their union).
    /// </summary>
    public static int RequestedMinutes(IReadOnlyList<DateTime> punches, ShiftWindow? shift, IEnumerable<(DateTime From, DateTime To)> requests)
    {
        ArgumentNullException.ThrowIfNull(punches);
        ArgumentNullException.ThrowIfNull(requests);
        var windows = Union(requests);
        var minutes = 0;
        for (var i = 0; i + 1 < punches.Count; i += 2)
        {
            foreach (var (from, to) in windows)
            {
                var inWindow = Overlap(punches[i], punches[i + 1], from, to);
                var alsoInShift = shift is { } s
                    ? Overlap(punches[i] > from ? punches[i] : from, punches[i + 1] < to ? punches[i + 1] : to, s.Start, s.End)
                    : 0;
                minutes += inWindow - alsoInShift;
            }
        }

        return minutes;
    }

    /// <summary>Time ranges merged so that none overlap or touch (in order): each minute is in at most one of them.</summary>
    public static List<(DateTime From, DateTime To)> Union(IEnumerable<(DateTime From, DateTime To)> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        var merged = new List<(DateTime From, DateTime To)>();
        foreach (var (from, to) in ranges.Where(r => r.To > r.From).OrderBy(r => r.From))
        {
            if (merged.Count > 0 && from <= merged[^1].To)
            {
                merged[^1] = (merged[^1].From, to > merged[^1].To ? to : merged[^1].To);
            }
            else
            {
                merged.Add((from, to));
            }
        }

        return merged;
    }

    /// <summary>Overtime that is paid: what was asked for beforehand plus what was approved afterwards, never more than recorded.</summary>
    public static int PaidOvertime(int recorded, int requested, int approved) =>
        Math.Max(0, Math.Min(recorded, Math.Min(recorded, requested) + Math.Max(0, approved)));
}
