using System.Windows.Media;

namespace Gym.Admin.Pages;

/// <summary>Line icons of the HR pages (24 x 24 grid, 1.8 stroke, like <see cref="Gym.UI.UiIcons"/>).</summary>
public static class HrIcons
{
    /// <summary>Positions.</summary>
    public static Geometry Briefcase { get; } = Make(
        "M5.5,7 H18.5 A1.5,1.5 0 0 1 20,8.5 V18.5 A1.5,1.5 0 0 1 18.5,20 H5.5 A1.5,1.5 0 0 1 4,18.5 V8.5 A1.5,1.5 0 0 1 5.5,7 Z "
        + "M9,7 V5.5 A1.5,1.5 0 0 1 10.5,4 H13.5 A1.5,1.5 0 0 1 15,5.5 V7 M4,12.5 H20 M12,11.5 V13.5");

    /// <summary>Staff attendance and fingerprints.</summary>
    public static Geometry Fingerprint { get; } = Make(
        "M4.2,7.5 A9,9 0 0 1 19.8,7.5 M4.5,15.5 C5.6,13.4 6,11.5 6,10 A6,6 0 0 1 18,10 C18,12.4 17.8,15 17.2,17.4 "
        + "M7.5,19.5 C8.6,17 9,14.6 9,12 A3,3 0 0 1 15,12 V13.5 M12,12 C12,15.5 11.4,18.5 10,21 M15,16.5 C14.7,18 14.3,19.4 13.7,20.6");

    /// <summary>Overtime: a clock with a plus.</summary>
    public static Geometry ClockPlus { get; } = Make(
        "M20,11 A8,8 0 1 0 12.5,19.98 M12,7.5 V12 L14.5,13.5 M18,15.5 V21.5 M15,18.5 H21");

    /// <summary>Leave: an umbrella.</summary>
    public static Geometry Umbrella { get; } = Make(
        "M3,12 A9,9 0 0 1 21,12 Z M12,12 V18.5 A2,2 0 0 1 8,18.5 M12,3 V4");

    /// <summary>The week of the schedule: a calendar with rows.</summary>
    public static Geometry CalendarWeek { get; } = Make(
        "M5.5,5 H18.5 A1.5,1.5 0 0 1 20,6.5 V19.5 A1.5,1.5 0 0 1 18.5,21 H5.5 A1.5,1.5 0 0 1 4,19.5 V6.5 A1.5,1.5 0 0 1 5.5,5 Z "
        + "M4,10 H20 M8,3 V7 M16,3 V7 M7.5,13.5 H10 M14,13.5 H16.5 M7.5,17 H10 M14,17 H16.5");

    private static Geometry Make(string pathData)
    {
        var geometry = Geometry.Parse(pathData);
        geometry.Freeze();
        return geometry;
    }
}
