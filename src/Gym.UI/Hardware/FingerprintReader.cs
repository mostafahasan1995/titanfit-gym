using Gym.Contracts;

namespace Gym.UI.Hardware;

/// <summary>The state of a fingerprint reader, for the kiosk and the enrolment screens.</summary>
public enum FingerprintReaderState
{
    /// <summary>No reader is plugged in (or no driver for it yet): fingerprints are off, QR cards and ID cards still work.</summary>
    NotConnected = 0,

    /// <summary>Ready: waiting for a finger.</summary>
    Ready = 1,

    /// <summary>Plugged in but failing (it does not open, e.g. another program holds it).</summary>
    Error = 2,
}

/// <summary>A finger read by the reader, in its SDK's template format (<see cref="Format"/>), ready to match.</summary>
public sealed record FingerprintCapture(string Format, byte[] Template, int Quality);

/// <summary>An enrolled finger: the template to store on the server (<see cref="EnrollFingerprintRequest"/>).</summary>
public sealed record FingerprintEnrollment(string Format, byte[] Template, string? Device);

/// <summary>The stored template that matched a captured finger, and how sure the SDK is (its own score).</summary>
public sealed record FingerprintMatch(FingerprintTemplateDto Template, int Score);

/// <summary>
/// A USB fingerprint reader (docs/PLAN.md "HR, attendance and finance (H1)", decision 8; v0.8: the ZKTeco ZK9500,
/// <see cref="ZkFingerprintReader"/>, one at the admin desk for staff attendance and enrolment, one at reception for
/// members and staff). Matching runs on the PC with the vendor SDK: the kiosk captures a finger, matches it against the
/// templates it has (<c>GetFingerprintTemplatesAsync</c> on a Reception PC, <c>GetKioskFingerprintsAsync</c> on the server
/// PC) and sends the id of the template that matched (<see cref="PunchRequest.FingerprintId"/>,
/// <see cref="CheckInRequest.FingerprintId"/>). Every fingerprint action works only while <see cref="State"/> is
/// <see cref="FingerprintReaderState.Ready"/>; without a reader everything else (QR card, ID card) works.
/// </summary>
public interface IFingerprintReader : IAsyncDisposable
{
    /// <summary>The reader's name for the screen ("ZKTeco ZK9500", or "Not connected").</summary>
    string Name { get; }

    FingerprintReaderState State { get; }

    /// <summary>Raised when <see cref="State"/> changes (plugged in or out). Any thread.</summary>
    event EventHandler<FingerprintReaderState>? StateChanged;

    /// <summary>
    /// Waits for a finger and reads it (a finger left on the sensor is read once); null when cancelled. Throws
    /// <see cref="FingerprintReaderNotConnectedException"/> without a reader (also when it is pulled out meanwhile).
    /// </summary>
    Task<FingerprintCapture?> CaptureAsync(CancellationToken ct = default);

    /// <summary>
    /// Enrols a finger: asks for the same finger a few times (<paramref name="progress"/> gets the presses done so far) and
    /// merges them into one template. Throws <see cref="FingerprintReaderNotConnectedException"/> without a reader,
    /// <see cref="FingerprintReaderBusyException"/> while another program holds it, <see cref="FingerprintEnrollmentException"/>
    /// when the presses do not give one template.
    /// </summary>
    Task<FingerprintEnrollment> EnrollAsync(IProgress<int>? progress = null, CancellationToken ct = default);

    /// <summary>The template that matches <paramref name="capture"/> best, or null when none is close enough.</summary>
    FingerprintMatch? Identify(FingerprintCapture capture, IReadOnlyList<FingerprintTemplateDto> templates);
}

/// <summary>No fingerprint reader (none plugged in, or its SDK is not installed on this PC).</summary>
public sealed class FingerprintReaderNotConnectedException()
    : InvalidOperationException("No fingerprint reader is connected.");

/// <summary>v0.8: the reader is plugged in but another program holds it (on the server PC: the attendance kiosk window).</summary>
public sealed class FingerprintReaderBusyException()
    : InvalidOperationException("The fingerprint reader is in use by another program.");

/// <summary>Why an enrolment did not give a template.</summary>
public enum FingerprintEnrollmentProblem
{
    /// <summary>The presses were not of the same finger (the SDK's 1:1 match said no).</summary>
    DifferentFinger,

    /// <summary>The SDK could not merge the presses into one template.</summary>
    MergeFailed,
}

/// <summary>v0.8: an enrolment that failed on the reader (nothing is saved; the staff start again).</summary>
public sealed class FingerprintEnrollmentException(FingerprintEnrollmentProblem problem)
    : InvalidOperationException(problem == FingerprintEnrollmentProblem.DifferentFinger
        ? "The presses were not of the same finger."
        : "The reader could not merge the presses into one template.")
{
    public FingerprintEnrollmentProblem Problem { get; } = problem;
}

/// <summary>No reader at all (the sample data and the smoke screenshots): always <see cref="FingerprintReaderState.NotConnected"/>.</summary>
public sealed class NotConnectedFingerprintReader : IFingerprintReader
{
    public static NotConnectedFingerprintReader Instance { get; } = new();

    public string Name => "Not connected";

    public FingerprintReaderState State => FingerprintReaderState.NotConnected;

    public event EventHandler<FingerprintReaderState>? StateChanged
    {
        add { }
        remove { }
    }

    public Task<FingerprintCapture?> CaptureAsync(CancellationToken ct = default) =>
        Task.FromException<FingerprintCapture?>(new FingerprintReaderNotConnectedException());

    public Task<FingerprintEnrollment> EnrollAsync(IProgress<int>? progress = null, CancellationToken ct = default) =>
        Task.FromException<FingerprintEnrollment>(new FingerprintReaderNotConnectedException());

    public FingerprintMatch? Identify(FingerprintCapture capture, IReadOnlyList<FingerprintTemplateDto> templates) => null;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
