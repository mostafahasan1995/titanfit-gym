using Gym.Contracts;
using Gym.Domain;

namespace Gym.Admin.Logic;

/// <summary>What the manager should look at on an attendance day (shown only; nothing is deducted for late or early minutes).</summary>
[Flags]
public enum DayIssues
{
    None = 0,
    MissingOut = 1,
    Late = 2,
    EarlyLeave = 4,
    Absent = 8,
    OvertimeWaiting = 16,
}

/// <summary>Where a day's overtime stands.</summary>
public enum OvertimeState
{
    /// <summary>Asked for beforehand; nothing recorded yet (the day is ahead or he did not stay).</summary>
    Requested,

    /// <summary>Every recorded minute is paid (inside a request or approved).</summary>
    Paid,

    /// <summary>Recorded minutes not covered by a request and not decided yet: the manager approves or not.</summary>
    Waiting,

    /// <summary>The manager approved part of it; the rest stays unpaid.</summary>
    PartlyPaid,
}

/// <summary>
/// Today at a glance (H1): who is in, who came late, who is expected and not here yet, who already left, and the earlier
/// days still without an "out".
/// </summary>
public sealed record TodayBoard(
    IReadOnlyList<AttendanceDayDto> InNow,
    IReadOnlyList<AttendanceDayDto> Late,
    IReadOnlyList<AttendanceDayDto> NotArrived,
    IReadOnlyList<AttendanceDayDto> Left,
    IReadOnlyList<AttendanceDayDto> MissingOutEarlier);

/// <summary>A staff member's row of the week: his 7 planned days (null: not employed that day).</summary>
public sealed record ScheduleRow(int StaffId, string Name, IReadOnlyList<ScheduleDayDto?> Days);

/// <summary>The staff of one weekly shift (null shift: no shift set), with their rows.</summary>
public sealed record ScheduleGroup(WorkShiftDto? Shift, IReadOnlyList<ScheduleRow> Rows);

/// <summary>The attendance, overtime and schedule rules of the HR screens (computed and shown, never enforced).</summary>
public static class AttendanceLogic
{
    /// <summary>The issues of a day. <paramref name="overtimeWaiting"/>: the day's overtime awaits the manager's decision.</summary>
    public static DayIssues IssuesOf(AttendanceDayDto day, bool overtimeWaiting = false)
    {
        ArgumentNullException.ThrowIfNull(day);
        var issues = DayIssues.None;
        if (day.MissingOut || day.Status == AttendanceDayStatus.MissingOut)
        {
            issues |= DayIssues.MissingOut;
        }

        if (day.Status == AttendanceDayStatus.Absent)
        {
            issues |= DayIssues.Absent;
        }

        if (day.LateMinutes > 0)
        {
            issues |= DayIssues.Late;
        }

        if (day.EarlyLeaveMinutes > 0)
        {
            issues |= DayIssues.EarlyLeave;
        }

        if (overtimeWaiting)
        {
            issues |= DayIssues.OvertimeWaiting;
        }

        return issues;
    }

    /// <summary>The days with an issue (missing out, late, early leave, absent, overtime waiting).</summary>
    public static IReadOnlyList<AttendanceDayDto> IssuesOnly(IEnumerable<AttendanceDayDto> days, IEnumerable<OvertimeDayDto> overtime)
    {
        var waiting = Waiting(overtime);
        return [.. days.Where(d => IssuesOf(d, waiting.Contains((d.StaffId, d.Date))) != DayIssues.None)];
    }

    /// <summary>The (staff, day) pairs whose overtime awaits a decision.</summary>
    public static HashSet<(int StaffId, DateOnly Date)> Waiting(IEnumerable<OvertimeDayDto> overtime) =>
        [.. overtime.Where(o => o.AwaitsDecision).Select(o => (o.StaffId, o.Date))];

    /// <summary>Today's board from today's days and the earlier days (only their missing outs are used).</summary>
    public static TodayBoard Today(IEnumerable<AttendanceDayDto> today, IEnumerable<AttendanceDayDto> earlier, DateOnly date)
    {
        var days = today.Where(d => d.Date == date && d.Status != AttendanceDayStatus.NotEmployed).ToList();
        return new TodayBoard(
            [.. days.Where(d => d.Punches.Count % 2 == 1).OrderBy(d => d.FirstIn ?? DateTime.MaxValue).ThenBy(d => d.StaffName, StringComparer.CurrentCulture)],
            [.. days.Where(d => d.LateMinutes > 0).OrderByDescending(d => d.LateMinutes).ThenBy(d => d.StaffName, StringComparer.CurrentCulture)],
            [.. days.Where(d => d.Punches.Count == 0 && d.ShiftStart is not null && d.Status is AttendanceDayStatus.Upcoming or AttendanceDayStatus.Absent)
                .OrderBy(d => d.ShiftStart).ThenBy(d => d.StaffName, StringComparer.CurrentCulture)],
            [.. days.Where(d => d.Punches.Count > 0 && d.Punches.Count % 2 == 0).OrderByDescending(d => d.LastOut ?? DateTime.MinValue)],
            [.. earlier.Where(d => d.Date < date && (d.MissingOut || d.Status == AttendanceDayStatus.MissingOut))
                .OrderByDescending(d => d.Date).ThenBy(d => d.StaffName, StringComparer.CurrentCulture)]);
    }

    /// <summary>Expected today and not here yet although the shift has started.</summary>
    public static bool IsOverdue(AttendanceDayDto day, TimeOnly now) => day.Punches.Count == 0 && day.ShiftStart is { } start && now > start;

    /// <summary>The month's target is not reached: a notice for the manager (no deduction).</summary>
    public static bool FewerHours(AttendanceMonthRowDto row) => row.TargetMinutes > 0 && row.WorkedMinutes < row.TargetMinutes;

    /// <summary>A staff member's overtime minutes that await the manager's decision.</summary>
    public static int WaitingMinutes(IEnumerable<OvertimeDayDto> overtime, int staffId) =>
        overtime.Where(o => o.StaffId == staffId && o.AwaitsDecision).Sum(o => o.UnpaidMinutes);

    public static OvertimeState StateOf(OvertimeDayDto day)
    {
        ArgumentNullException.ThrowIfNull(day);
        return day.RecordedMinutes == 0 ? OvertimeState.Requested
            : day.UnpaidMinutes <= 0 ? OvertimeState.Paid
            : day.AwaitsDecision ? OvertimeState.Waiting
            : OvertimeState.PartlyPaid;
    }

    /// <summary>
    /// The week of the schedule grouped by each staff member's weekly shift (the shifts' order, "no shift" last), names
    /// in order. A staff member shows when he has a planned day in the week.
    /// </summary>
    public static IReadOnlyList<ScheduleGroup> Week(
        IEnumerable<ScheduleDayDto> days, IEnumerable<EmployeeDto> employees, IReadOnlyList<WorkShiftDto> shifts, DateOnly weekStart)
    {
        var week = Enumerable.Range(0, 7).Select(i => weekStart.AddDays(i)).ToList();
        var byStaff = days.Where(d => d.Date >= week[0] && d.Date <= week[^1]).GroupBy(d => d.StaffId).ToDictionary(g => g.Key, g => g.ToList());
        var people = employees.Where(e => byStaff.ContainsKey(e.Staff.Id)).ToList();
        var groups = new List<ScheduleGroup>();
        foreach (var shift in shifts.Cast<WorkShiftDto?>().Append(null))
        {
            var rows = people
                .Where(e => shift is null ? e.ShiftId is null || shifts.All(s => s.Id != e.ShiftId) : e.ShiftId == shift.Id)
                .OrderBy(e => e.Staff.FullName, StringComparer.CurrentCulture)
                .Select(e => new ScheduleRow(
                    e.Staff.Id,
                    e.Staff.FullName,
                    [.. week.Select(day => byStaff[e.Staff.Id].FirstOrDefault(d => d.Date == day))]))
                .ToList();
            if (rows.Count > 0)
            {
                groups.Add(new ScheduleGroup(shift, rows));
            }
        }

        return groups;
    }
}
