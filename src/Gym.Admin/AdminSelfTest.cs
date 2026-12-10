using Gym.UI;

namespace Gym.Admin;

/// <summary>
/// The Admin app's <c>--self-test</c> checks (see <see cref="SelfTest"/>): the native libraries of the dashboard chart
/// (SkiaSharp and HarfBuzz), a LiveCharts2 column chart like the dashboard's, drawn offscreen, and (v0.8) the OpenCV
/// library of the webcam for the staff photo.
/// </summary>
public static class AdminSelfTest
{
    public static IReadOnlyList<SelfTestCheck> Checks { get; } =
    [
        new("SkiaSharp native library", ChartSelfTest.SkiaSharpLibrary),
        new("HarfBuzz native library (text shaping)", ChartSelfTest.HarfBuzzLibrary),
        new("Dashboard chart (LiveCharts2 on SkiaSharp, offscreen)", ChartSelfTest.DashboardChart),
        new("OpenCV native library (staff photo webcam)", Gym.Camera.CameraSelfTest.OpenCvLibrary),
    ];
}
