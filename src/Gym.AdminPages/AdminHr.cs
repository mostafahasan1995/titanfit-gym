using Gym.Admin.Pages;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin;

/// <summary>
/// The HR group of the Admin sidebar (H1, docs/PLAN.md "HR, attendance and finance (H1)"): staff and ratings, positions
/// and shifts, the work schedule, staff attendance, overtime, leave and absence; and their smoke screenshot states.
/// <see cref="AdminPages"/> adds these blocks to its pages and states.
/// </summary>
internal static class AdminHr
{
    public static IReadOnlyList<ShellPage> Pages { get; } =
    [
        new("staff", UiIcons.Staff, AdminText.Staff, context => new StaffPage(context)),
        new("positions", HrIcons.Briefcase, HrText.Positions, context => new PositionsPage(context)),
        new("schedule", HrIcons.CalendarWeek, HrText.Schedule, context => new SchedulePage(context)),
        new("attendance", HrIcons.Fingerprint, HrText.Attendance, context => new AttendancePage(context)),
        new("overtime", HrIcons.ClockPlus, HrText.Overtime, context => new OvertimePage(context)),
        new("leave", HrIcons.Umbrella, HrText.Leave, context => new LeavePage(context)),
    ];

    /// <summary>The HR pages' dialogs and states for the smoke screenshots (prices in dollars, today's rate known).</summary>
    public static IReadOnlyList<SmokeState> SmokeStates { get; } =
    [
        new("staff-other-job", "staff", view => ((StaffPage)view).ShowOtherJobForSmokeAsync()),
        new("staff-pay", "staff", view => ((StaffPage)view).PayForSmokeAsync()),
        new("staff-card", "staff", view => ((StaffPage)view).CardForSmokeAsync()),
        new("staff-fingerprints", "staff", view => ((StaffPage)view).FingerprintsForSmokeAsync()),

        // v0.8: the staff photo (a file chosen in the photo dialog) and a person without one.
        new("staff-photo", "staff", view => ((StaffPage)view).PhotoForSmokeAsync()),
        new("staff-no-photo", "staff", view => ((StaffPage)view).ShowWithoutPhotoForSmokeAsync()),
        new("positions-upcoming", "positions", view => ((PositionsPage)view).ShowUpcomingForSmokeAsync()),
        new("positions-terms", "positions", view => ((PositionsPage)view).TermsForSmokeAsync()),
        new("positions-shifts", "positions", view => Open(((PositionsPage)view).ShowShiftsForSmoke)),
        new("positions-shift-edit", "positions", view => Open(((PositionsPage)view).EditShiftForSmoke)),
        new("schedule-override", "schedule", view => ((SchedulePage)view).ShowOverrideForSmokeAsync(openDialog: false)),
        new("schedule-override-edit", "schedule", view => ((SchedulePage)view).ShowOverrideForSmokeAsync(openDialog: true)),
        new("attendance-issues", "attendance", view => ((AttendancePage)view).ShowIssuesForSmokeAsync()),
        new("attendance-month", "attendance", view => ((AttendancePage)view).ShowMonthForSmokeAsync()),
        new("attendance-corrections", "attendance", view => ((AttendancePage)view).ShowCorrectionsForSmokeAsync()),
        new("attendance-correction", "attendance", view => Open(((AttendancePage)view).AddPunchForSmoke)),
        new("attendance-move", "attendance", view => ((AttendancePage)view).MovePunchForSmokeAsync()),
        new("overtime-last-month", "overtime", view => ((OvertimePage)view).ShowLastMonthForSmokeAsync()),
        new("overtime-requests", "overtime", view => ((OvertimePage)view).ShowRequestsForSmokeAsync()),
        new("overtime-request-new", "overtime", view => Open(((OvertimePage)view).NewRequestForSmoke)),
        new("leave-photo", "leave", view => ((LeavePage)view).ShowPhotoForSmokeAsync()),
        new("leave-edit-sick", "leave", view => ((LeavePage)view).EditSickForSmokeAsync()),
        new("leave-balances", "leave", view => ((LeavePage)view).ShowBalancesForSmokeAsync()),
        new("leave-absences", "leave", view => ((LeavePage)view).ShowAbsencesForSmokeAsync()),
        new("leave-absence-review", "leave", view => ((LeavePage)view).ReviewForSmokeAsync()),
    ];

    /// <summary>After the switch to Syrian pounds: the positions' salaries converted.</summary>
    public static IReadOnlyList<SmokeState> SypStates { get; } =
    [
        new("positions-syp", "positions", view => ((PositionsPage)view).ShowUpcomingForSmokeAsync()),
    ];

    private static Task Open(Action open)
    {
        open();
        return Task.CompletedTask;
    }
}
