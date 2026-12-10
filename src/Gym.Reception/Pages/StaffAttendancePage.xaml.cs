using System.Windows;
using Gym.Camera;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Reception.Views;
using Gym.UI.Attendance;
using Gym.UI.Hardware;
using Gym.UI.Shell;

namespace Gym.Reception.Pages;

/// <summary>
/// Staff attendance (H1): the shared kiosk (<see cref="StaffKioskView"/>) on this reception PC. It only waits for a scan:
/// the staff QR card (this PC's webcam or the USB scanner), the ID card, or a finger once a reader is connected. Every
/// employee clocks in and out here, the receptionist too. Punches go through <c>PunchAsync</c> (on this local-first PC
/// through the outbox, also offline). Who is in now follows the live <c>StaffPunched</c> events. Needs the
/// <see cref="PermissionNames.StaffAttendance"/> permission. Full screen moves the kiosk into its own window (Esc comes back).
/// </summary>
public partial class StaffAttendancePage : PageView
{
    private readonly StaffKioskView kiosk;
    private readonly CameraView camera = new();
    private readonly PageGate gate;
    private KioskWindow? fullScreen;
    private bool cameraOwned;

    public StaffAttendancePage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        kiosk = new StaffKioskView(new StationKioskBackend(Context.Api), FingerprintDevice.Reader, () => Context.StationName, Context.IsSample)
        {
            CameraContent = camera,
        };
        kiosk.FullScreenToggleRequested += (_, _) => OpenFullScreen();
        KioskHost.Content = kiosk;
        gate = new PageGate(this, PermissionNames.StaffAttendance, KioskText.Title);
        gate.Access.Changed += async (_, _) =>
        {
            if (IsVisible)
            {
                await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
            }
        };
        Context.Live.StaffPunched += punch => Dispatcher.InvokeAsync(() => kiosk.ApplyPunch(punch));
        Unloaded += (_, _) =>
        {
            CloseFullScreen();
            StopCamera();
        };
    }

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        if (!await gate.CheckAsync(cancellationToken).ConfigureAwait(true))
        {
            CloseFullScreen();
            StopCamera();
            return;
        }

        await kiosk.LoadAsync(cancellationToken).ConfigureAwait(true);
        if (Context.IsSample)
        {
            camera.ShowSample();
        }
        else
        {
            StartCamera();
        }
    }

    public override void OnLanguageChanged()
    {
        kiosk.ApplyLanguage();
        camera.ApplyLanguage();
        gate.ApplyLanguage();
    }

    /// <summary>Smoke screenshots: the kiosk in a state (punches made at fixed times on the sample data).</summary>
    internal Task ShowSampleAsync(KioskSampleState state) =>
        Context.Api is SampleGymApi sample ? KioskSmoke.ShowAsync(sample, kiosk, state, Context.StationName) : Task.CompletedTask;

    // The webcam reads the staff QR card like the member QR at check-in (one camera, shared by the pages).

    private void StartCamera()
    {
        CameraFeed.Shared.Acquire(this, Context.Station.CameraName, decodeQr: true);
        if (!cameraOwned)
        {
            CameraFeed.Shared.QrCodeFound += OnQrCodeFound;
            cameraOwned = true;
        }

        camera.Attach(CameraFeed.Shared);
    }

    private void StopCamera()
    {
        if (!cameraOwned)
        {
            return;
        }

        CameraFeed.Shared.QrCodeFound -= OnQrCodeFound;
        camera.Detach();
        CameraFeed.Shared.Release(this);
        cameraOwned = false;
    }

    private void OnQrCodeFound(string code) => kiosk.OnCameraCode(code);

    // Full screen: the kiosk (with the camera) moves into a window of its own; Esc or the button brings it back.

    private void OpenFullScreen()
    {
        if (fullScreen is not null || Context.IsSample)
        {
            return; // in full screen the window itself leaves it
        }

        KioskHost.Content = null;
        var window = new KioskWindow(kiosk, Context.App.ScaleReference, closesOnLeave: true) { Owner = Window.GetWindow(this) };
        window.Closed += (_, _) =>
        {
            fullScreen = null;
            KioskHost.Content = kiosk;
        };
        fullScreen = window;
        window.EnterFullScreen();
        window.Show();
        window.Activate();
    }

    private void CloseFullScreen() => fullScreen?.Close();
}
