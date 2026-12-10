using Gym.Client.Sample;
using Gym.Contracts;

namespace Gym.UI.Attendance;

/// <summary>The kiosk states of the smoke screenshots (both hosts).</summary>
public enum KioskSampleState
{
    /// <summary>Waiting for a scan, today's list loaded.</summary>
    Waiting,

    /// <summary>Clocked in on time (2 minutes before the shift start).</summary>
    In,

    /// <summary>Clocked in 25 minutes after the shift start.</summary>
    Late,

    /// <summary>Clocked out 40 minutes after the shift end (the overtime note).</summary>
    Out,

    /// <summary>The same card again a minute later: the same punch.</summary>
    SamePunch,

    /// <summary>A staff card nobody has.</summary>
    UnknownCard,

    /// <summary>The ID card of a dismissed employee.</summary>
    Inactive,
}

/// <summary>
/// Puts a kiosk in a <see cref="KioskSampleState"/> on the sample data (smoke screenshots): picks staff members with a QR
/// card who work today, makes their punches at fixed times (<see cref="SampleGymApi.PunchAtAsync"/>), and shows the
/// result. The unknown card and the inactive employee go through the kiosk's own scan path.
/// </summary>
public static class KioskSmoke
{
    /// <summary>A well-formed staff card code that no staff member has.</summary>
    public const string UnknownCode = "TFS-0000000000000000000000ZZ";

    public static async Task ShowAsync(SampleGymApi sample, StaffKioskView view, KioskSampleState state, string station)
    {
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(view);
        switch (state)
        {
            case KioskSampleState.Waiting:
                await view.LoadAsync().ConfigureAwait(true);
                view.Reset();
                return;
            case KioskSampleState.UnknownCard:
                await view.LoadAsync().ConfigureAwait(true);
                await view.ScanAsync(UnknownCode).ConfigureAwait(true);
                return;
            case KioskSampleState.Inactive:
                var gone = (await sample.GetEmployeesAsync().ConfigureAwait(true)).FirstOrDefault(e => !e.Staff.IsActive && e.NationalNo is not null);
                await view.LoadAsync().ConfigureAwait(true);
                await view.ScanAsync(gone?.NationalNo ?? "00000000000").ConfigureAwait(true);
                return;
        }

        var working = await WorkingTodayAsync(sample).ConfigureAwait(true);
        if (working.Count == 0)
        {
            throw new InvalidOperationException("The sample has nobody with a staff card working today.");
        }

        var pick = state switch
        {
            KioskSampleState.In => working[0],
            KioskSampleState.Late => working[Math.Min(1, working.Count - 1)],
            _ => working[Math.Min(2, working.Count - 1)],
        };
        var day = sample.Today;
        DateTime At(TimeOnly time, int minutes) => day.ToDateTime(time, DateTimeKind.Local).AddMinutes(minutes).ToUniversalTime();
        var request = new PunchRequest(station, Code: pick.Code);
        PunchResultDto result;
        if (state is KioskSampleState.In or KioskSampleState.Late)
        {
            // A fresh day for him: his sample punch of today goes, then he comes in on time or late.
            foreach (var punch in await sample.GetPunchesAsync(day, day, pick.StaffId).ConfigureAwait(true))
            {
                await sample.VoidPunchAsync(punch.Id, new VoidPunchRequest("Smoke screenshot")).ConfigureAwait(true);
            }

            result = await sample.PunchAtAsync(request, At(pick.Start, state == KioskSampleState.In ? -2 : 25)).ConfigureAwait(true);
        }
        else
        {
            result = await sample.PunchAtAsync(request, At(pick.End, 40)).ConfigureAwait(true);
            if (state == KioskSampleState.SamePunch)
            {
                result = await sample.PunchAtAsync(request, At(pick.End, 41)).ConfigureAwait(true);
            }
        }

        await view.LoadAsync().ConfigureAwait(true);
        view.ShowResult(result);

        // v0.8: the staff member's photo on the card.
        await view.PhotoLoading.ConfigureAwait(true);
    }

    /// <summary>The active staff with a QR card and a shift today (not a day off, no leave), earliest shift first.</summary>
    private static async Task<List<(int StaffId, TimeOnly Start, TimeOnly End, string Code)>> WorkingTodayAsync(SampleGymApi sample)
    {
        var day = sample.Today;
        var withCard = (await sample.GetEmployeesAsync(includeInactive: false).ConfigureAwait(true))
            .Where(e => e.Staff.IsActive && e.HasAttendanceCard)
            .Select(e => e.Staff.Id)
            .ToHashSet();
        var plans = (await sample.GetScheduleAsync(day, day).ConfigureAwait(true))
            .Where(p => p.Start is not null && p.End is not null && !p.IsDayOff && p.Leave is null && withCard.Contains(p.StaffId))
            .OrderBy(p => p.Start)
            .ThenBy(p => p.StaffId)
            .ToList();
        var working = new List<(int, TimeOnly, TimeOnly, string)>();
        foreach (var plan in plans)
        {
            if (await sample.GetAttendanceCardAsync(plan.StaffId).ConfigureAwait(true) is { } card)
            {
                working.Add((plan.StaffId, plan.Start!.Value, plan.End!.Value, card.Code));
            }
        }

        return working;
    }
}
