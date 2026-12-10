using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Attendance;
using Gym.UI.Shell;

namespace Gym.Admin.Kiosk;

/// <summary>
/// The server PC kiosk (<c>--attendance-kiosk</c>) in the smoke screenshots: the window's content on its own sample (the
/// kiosk endpoints), filling the screen, in every state; plus the two problems it explains: not the server PC (403
/// <c>local_only</c>) and a server that does not answer.
/// </summary>
internal static class AttendanceKioskSmoke
{
    public static IReadOnlyList<SmokeWindow> Windows { get; } =
    [
        new("attendance-kiosk", sample => CreateAsync(sample, KioskSampleState.Waiting)),
        new("attendance-kiosk-in", sample => CreateAsync(sample, KioskSampleState.In)),
        new("attendance-kiosk-late", sample => CreateAsync(sample, KioskSampleState.Late)),
        new("attendance-kiosk-out", sample => CreateAsync(sample, KioskSampleState.Out)),
        new("attendance-kiosk-same", sample => CreateAsync(sample, KioskSampleState.SamePunch)),
        new("attendance-kiosk-unknown", sample => CreateAsync(sample, KioskSampleState.UnknownCard)),
        new("attendance-kiosk-inactive", sample => CreateAsync(sample, KioskSampleState.Inactive)),
        new("attendance-kiosk-not-server-pc", sample => FailingAsync(
            new GymApiException(HttpStatusCode.Forbidden, "local_only", "This endpoint answers the server PC only."))),
        new("attendance-kiosk-server-down", sample => FailingAsync(
            new HttpRequestException("No connection could be made because the target machine actively refused it. (localhost:5080)"))),
    ];

    private static async Task<FrameworkElement> CreateAsync(SampleGymApi sample, KioskSampleState state)
    {
        var own = new SampleGymApi(sample.Today);
        var view = AttendanceKioskHost.CreateView(new ServerPcKioskBackend(own), AttendanceKioskHost.DefaultStation, isSample: true, store: null);
        var frame = WindowFrame(view);
        await KioskSmoke.ShowAsync(own, view, state, AttendanceKioskHost.DefaultStation).ConfigureAwait(true);
        return frame;
    }

    private static async Task<FrameworkElement> FailingAsync(Exception failure)
    {
        var view = AttendanceKioskHost.CreateView(new FailingBackend(failure), AttendanceKioskHost.DefaultStation, isSample: true, store: null);
        var frame = WindowFrame(view);
        await view.LoadAsync().ConfigureAwait(true);
        return frame;
    }

    /// <summary>The window's content (themed root, drawn larger on big screens) filling the desktop like a maximized window.</summary>
    private static FillDecorator WindowFrame(StaffKioskView view)
    {
        var root = KioskWindow.ComposeRoot(view);
        var window = new Border { BorderThickness = new Thickness(1), Child = new UiScaleHost(root) { Reference = UiScale.DefaultReference } };
        window.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        return new FillDecorator { Child = window };
    }

    /// <summary>Takes all the room it is given (the smoke desktop aligns small windows bottom right).</summary>
    private sealed class FillDecorator : Decorator
    {
        protected override Size MeasureOverride(Size constraint)
        {
            Child?.Measure(constraint);
            var desired = Child?.DesiredSize ?? default;
            return new Size(
                double.IsInfinity(constraint.Width) ? desired.Width : constraint.Width,
                double.IsInfinity(constraint.Height) ? desired.Height : constraint.Height);
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            Child?.Arrange(new Rect(arrangeSize));
            return arrangeSize;
        }
    }

    /// <summary>A kiosk backend that fails like the real one does off the server PC or with the server stopped.</summary>
    private sealed class FailingBackend(Exception failure) : IKioskBackend
    {
        public Task<PunchResultDto> PunchAsync(PunchRequest request, CancellationToken ct = default) => Task.FromException<PunchResultDto>(failure);

        public Task<AttendanceTodayDto> GetTodayAsync(CancellationToken ct = default) => Task.FromException<AttendanceTodayDto>(failure);

        public Task<IReadOnlyList<FingerprintTemplateDto>> GetFingerprintTemplatesAsync(CancellationToken ct = default) =>
            Task.FromException<IReadOnlyList<FingerprintTemplateDto>>(failure);

        public Task<byte[]?> GetStaffPhotoAsync(int staffId, CancellationToken ct = default) => Task.FromException<byte[]?>(failure);
    }
}
