namespace Gym.UI.Hardware;

/// <summary>How an app uses the PC's fingerprint reader (<see cref="FingerprintDevice"/>).</summary>
public enum FingerprintReaderUse
{
    /// <summary>No reader (the Cafeteria app).</summary>
    None,

    /// <summary>Opened while it is plugged in and held (Reception, the attendance kiosk).</summary>
    KeepOpen,

    /// <summary>Opened only for an enrolment (the Admin app).</summary>
    OnDemand,
}

/// <summary>
/// The fingerprint reader of this PC, one per app (v0.8): <see cref="NotConnectedFingerprintReader"/> until the app starts
/// the installed one with <see cref="UseInstalledReader"/> (the Reception app, the Admin app and the attendance kiosk do, at
/// their normal start; the sample data and the smoke screenshots never do, so their fingerprint buttons are off). The
/// pages read <see cref="Reader"/> and follow its <see cref="IFingerprintReader.StateChanged"/>.
/// </summary>
public static class FingerprintDevice
{
    private static IFingerprintReader reader = NotConnectedFingerprintReader.Instance;

    public static IFingerprintReader Reader => reader;

    /// <summary>
    /// Starts the ZKTeco reader through the SDK installed on this PC (<see cref="ZkFingerprintReader"/>; without it the reader
    /// stays "not connected"). <paramref name="keepOpen"/>: hold the reader while it is plugged in (kiosk, Reception), or
    /// open it only for an enrolment (the Admin app, next to the kiosk window on the server PC). Once per app; before the pages.
    /// </summary>
    public static void UseInstalledReader(bool keepOpen)
    {
        if (reader is ZkFingerprintReader)
        {
            return;
        }

        reader = ZkFingerprintReader.StartInstalled(keepOpen);
    }

    /// <summary>Starts the installed reader the way the app uses it (nothing for <see cref="FingerprintReaderUse.None"/>).</summary>
    public static void UseInstalledReader(FingerprintReaderUse use)
    {
        if (use != FingerprintReaderUse.None)
        {
            UseInstalledReader(keepOpen: use == FingerprintReaderUse.KeepOpen);
        }
    }
}
