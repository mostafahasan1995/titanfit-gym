using System.Windows.Media;

namespace Gym.UI.Attendance;

/// <summary>Line icons of the attendance screens (24 x 24 grid, drawn with a stroke like <see cref="UiIcons"/>).</summary>
public static class KioskIcons
{
    /// <summary>A fingerprint: arches over a few ridges.</summary>
    public static Geometry Fingerprint { get; } = Make(
        "M6.6,5.8 A8.2,8.2 0 0 1 17.4,5.8 M5,12 A7,7 0 0 1 19,12 V14 M8,12.5 A4,4 0 0 1 16,12.5 V14 C16,16.5 15.3,18.5 14,20 " +
        "M12,12 V14.5 C12,16.9 11.2,18.8 9.8,20.3 M8,15.6 C8,17.2 7.5,18.6 6.6,19.8 M5,15.2 C5,16.1 4.9,16.9 4.6,17.6 M19,17 C18.8,18 18.5,19 18,19.8");

    /// <summary>An ID card: a frame with a photo and two lines.</summary>
    public static Geometry IdCard { get; } = Make(
        "M4.5,5 H19.5 A1.5,1.5 0 0 1 21,6.5 V17.5 A1.5,1.5 0 0 1 19.5,19 H4.5 A1.5,1.5 0 0 1 3,17.5 V6.5 A1.5,1.5 0 0 1 4.5,5 Z " +
        "M6.5,10 A2,2 0 1 0 10.5,10 A2,2 0 1 0 6.5,10 Z M5.8,15.5 C6.3,14.3 7.3,13.6 8.5,13.6 S10.7,14.3 11.2,15.5 M14,10 H18 M14,13.5 H17");

    /// <summary>Into a door: clocked in.</summary>
    public static Geometry ClockIn { get; } = Make("M14,4 H18.5 A1.5,1.5 0 0 1 20,5.5 V18.5 A1.5,1.5 0 0 1 18.5,20 H14 M10,7.5 L14.5,12 L10,16.5 M14.5,12 H3.5");

    /// <summary>Out of a door: clocked out.</summary>
    public static Geometry ClockOut { get; } = Make("M10,4 H5.5 A1.5,1.5 0 0 0 4,5.5 V18.5 A1.5,1.5 0 0 0 5.5,20 H10 M15.5,7.5 L20,12 L15.5,16.5 M20,12 H9");

    /// <summary>Full screen: four corners pointing out.</summary>
    public static Geometry FullScreen { get; } = Make("M4,9 V4 H9 M15,4 H20 V9 M20,15 V20 H15 M9,20 H4 V15");

    /// <summary>Leave full screen: four corners pointing in.</summary>
    public static Geometry ExitFullScreen { get; } = Make("M9,4 V9 H4 M20,9 H15 V4 M15,20 V15 H20 M4,15 H9 V20");

    private static Geometry Make(string pathData)
    {
        var geometry = Geometry.Parse(pathData);
        geometry.Freeze();
        return geometry;
    }
}
