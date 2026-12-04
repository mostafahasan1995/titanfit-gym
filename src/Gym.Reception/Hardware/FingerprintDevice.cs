using Gym.UI.Hardware;

namespace Gym.Reception.Hardware;

/// <summary>
/// The fingerprint reader of this reception PC (H1 decision 8). The model is not confirmed yet, so it is
/// <see cref="NotConnectedFingerprintReader"/>: the staff kiosk, the member enrolment and the check-in say the reader is
/// not connected, and everything else works. The vendor SDK's reader plugs in here when the device arrives.
/// </summary>
internal static class FingerprintDevice
{
    public static IFingerprintReader Reader { get; } = NotConnectedFingerprintReader.Instance;
}
