using System.Text;
using Gym.Contracts;

namespace Gym.UI.Hardware;

/// <summary>
/// The ZKTeco ZK9500 USB reader (v0.8, owner decision 2) through ZKTeco's ZKFinger SDK (<see cref="IZkfpNative"/>,
/// <c>libzkfp.dll</c> from ZKTeco's driver / SDK on the PC). It is <see cref="FingerprintReaderState.Ready"/> only while a
/// reader really answers: a PC without the SDK, without a reader, or whose reader was pulled out is
/// <see cref="FingerprintReaderState.NotConnected"/>, never a crash, and every fingerprint button is off.
/// <list type="bullet">
/// <item>Plugged in or out: polled every <see cref="PollEvery"/> (<c>ZKFPM_Init</c> + <c>ZKFPM_GetDeviceCount</c> + <c>ZKFPM_OpenDevice</c>
/// while none is open; while one is open its image width is read and the device count checked, and a capture that the
/// SDK answers with a device error closes it).</item>
/// <item>A capture: <c>ZKFPM_AcquireFingerprint</c> every <see cref="CaptureEvery"/> until it gives a template (no finger:
/// <see cref="ZkfpCodes.Capture"/>); a finger left on the sensor is read once (it must be lifted before the next capture).
/// The picture stays in this class: only the template leaves it, never an image.</item>
/// <item>Enrolment: <see cref="ZkfpCodes.EnrollPresses"/> presses of the same finger (each new one compared with the one
/// before with <c>ZKFPM_DBMatch</c>: a score above 0 is the same finger by the SDK's own threshold), merged into one
/// template with <c>ZKFPM_DBMerge</c>.</item>
/// <item>Identification: the stored templates of this format are loaded into the SDK's cache (<c>ZKFPM_DBAdd</c>, again only
/// when the list changes) and <c>ZKFPM_DBIdentify</c> gives the closest one the SDK accepts (its own 1:N threshold).</item>
/// </list>
/// Two ways to hold the reader (one program at a time can open a USB reader): <c>keepOpen</c> (the attendance kiosk and the
/// Reception app: opened as soon as it is plugged in, and kept) and on demand (the Admin app on the server PC, next to the
/// kiosk window: <see cref="FingerprintReaderState.Ready"/> while one is plugged in, opened only for an enrolment and closed
/// right after; while another program holds it the enrolment says so: <see cref="FingerprintReaderBusyException"/>).
/// Not tested on a real device yet: the first test needs the reader on site (docs/PLAN.md, v0.8 part 3).
/// </summary>
public sealed class ZkFingerprintReader : IFingerprintReader
{
    /// <summary>The template format stored with each finger (ZKFinger algorithm 10, the ZK9500's).</summary>
    public const string TemplateFormat = "zkfinger10";

    public const string DefaultName = "ZKTeco ZK9500";

    public static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(2);

    public static readonly TimeSpan CaptureEvery = TimeSpan.FromMilliseconds(150);

    /// <summary>The native library is looked for again this often while it is missing (installed while the app runs).</summary>
    public static readonly TimeSpan LoadRetryEvery = TimeSpan.FromSeconds(30);

    /// <summary>Errors of a capture in a row (not "no finger") after which the reader counts as gone.</summary>
    public const int MaxCaptureErrors = 20;

    private readonly Func<IZkfpNative?> load;
    private readonly bool keepOpen;
    private readonly TimeProvider time;
    private readonly object gate = new();
    private readonly SemaphoreSlim reading = new(1, 1);
    private readonly Dictionary<uint, FingerprintTemplateDto> loaded = [];
    private IZkfpNative? native;
    private DateTimeOffset nextLoad = DateTimeOffset.MinValue;
    private bool initialized;
    private nint device;
    private nint cache;
    private int imageSize;
    private bool fingerDown;
    private bool present;
    private bool openFailed;
    private IReadOnlyList<FingerprintTemplateDto>? loadedFrom;
    private ITimer? poll;
    private FingerprintReaderState state = FingerprintReaderState.NotConnected;
    private string name = DefaultName;
    private bool disposed;

    /// <param name="load">Loads the SDK (<see cref="ZkfpNative.TryLoad"/>); null: not installed.</param>
    /// <param name="keepOpen">Open the reader as soon as it is plugged in and keep it (kiosk, Reception), or only for an enrolment (Admin).</param>
    /// <param name="time">The clock of the poll timer and the capture pauses (tests).</param>
    public ZkFingerprintReader(Func<IZkfpNative?> load, bool keepOpen = true, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(load);
        this.load = load;
        this.keepOpen = keepOpen;
        this.time = time ?? TimeProvider.System;
    }

    public event EventHandler<FingerprintReaderState>? StateChanged;

    /// <summary>The reader's product name from the SDK ("ZKTeco ZK9500" until one answers).</summary>
    public string Name
    {
        get
        {
            lock (gate)
            {
                return name;
            }
        }
    }

    public FingerprintReaderState State
    {
        get
        {
            lock (gate)
            {
                return state;
            }
        }
    }

    /// <summary>The installed SDK, polled for a reader every <see cref="PollEvery"/> from now on.</summary>
    public static ZkFingerprintReader StartInstalled(bool keepOpen)
    {
        var reader = new ZkFingerprintReader(() => ZkfpNative.TryLoad(out _), keepOpen);
        reader.Start();
        return reader;
    }

    /// <summary>Looks for the reader now and then every <see cref="PollEvery"/>.</summary>
    public void Start()
    {
        lock (gate)
        {
            if (poll is not null || disposed)
            {
                return;
            }

            poll = time.CreateTimer(_ => PollSafely(), null, TimeSpan.Zero, PollEvery);
        }
    }

    /// <summary>One look at the reader: open one that was plugged in, close one that is gone. Never throws.</summary>
    public void Poll()
    {
        FingerprintReaderState? changed;
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            try
            {
                if (device != 0)
                {
                    // Open: kept (is it still there?), or on demand during an enrolment (left alone).
                    if (keepOpen && !StillThere())
                    {
                        Close();
                    }
                }
                else if (keepOpen)
                {
                    TryOpen();
                }
                else
                {
                    present = IsPluggedIn();
                }
            }
#pragma warning disable CA1031 // A failing driver must never take the app down: the reader is "not connected".
            catch (Exception)
#pragma warning restore CA1031
            {
                Close();
                present = false;
            }

            changed = SetState(CurrentState());
        }

        Raise(changed);
    }

    // The timer's callback: an exception there would end the app.
    private void PollSafely()
    {
        try
        {
            Poll();
        }
#pragma warning disable CA1031 // The reader stays "not connected"; the next poll tries again.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    public async Task<FingerprintCapture?> CaptureAsync(CancellationToken ct = default)
    {
        EnsureReady();
        try
        {
            await reading.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        var opened = false;
        try
        {
            opened = OpenSession();
            return await CaptureCoreAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            EndSession(opened);
            reading.Release();
        }
    }

    public async Task<FingerprintEnrollment> EnrollAsync(IProgress<int>? progress = null, CancellationToken ct = default)
    {
        EnsureReady();
        await reading.WaitAsync(ct).ConfigureAwait(false);
        var opened = false;
        try
        {
            opened = OpenSession();
            var presses = new List<byte[]>();
            while (presses.Count < ZkfpCodes.EnrollPresses)
            {
                var capture = await CaptureCoreAsync(ct).ConfigureAwait(false) ?? throw new OperationCanceledException(ct);
                if (presses.Count > 0 && Native(n => n.DBMatch(cache, capture.Template, presses[^1])) <= 0)
                {
                    throw new FingerprintEnrollmentException(FingerprintEnrollmentProblem.DifferentFinger);
                }

                presses.Add(capture.Template);
                progress?.Report(presses.Count);
            }

            var merged = new byte[ZkfpCodes.MaxTemplateSize];
            uint size = (uint)merged.Length;
            var result = Native(n => n.DBMerge(cache, presses[0], presses[1], presses[2], merged, ref size));
            if (result != ZkfpCodes.Ok || size == 0 || size > merged.Length)
            {
                throw new FingerprintEnrollmentException(FingerprintEnrollmentProblem.MergeFailed);
            }

            return new FingerprintEnrollment(TemplateFormat, merged[..(int)size], Name);
        }
        finally
        {
            EndSession(opened);
            reading.Release();
        }
    }

    public FingerprintMatch? Identify(FingerprintCapture capture, IReadOnlyList<FingerprintTemplateDto> templates)
    {
        ArgumentNullException.ThrowIfNull(capture);
        ArgumentNullException.ThrowIfNull(templates);
        if (capture.Format != TemplateFormat)
        {
            return null;
        }

        lock (gate)
        {
            if (device == 0 || cache == 0 || native is null)
            {
                return null;
            }

            if (!ReferenceEquals(loadedFrom, templates))
            {
                native.DBClear(cache);
                loaded.Clear();
                uint fid = 0;
                foreach (var template in templates.Where(t => t.Format == TemplateFormat && t.Template.Length > 0))
                {
                    // Ids from 1: the SDK's demos treat 0 as "none".
                    if (native.DBAdd(cache, ++fid, template.Template) == ZkfpCodes.Ok)
                    {
                        loaded[fid] = template;
                    }
                }

                loadedFrom = templates;
            }

            return loaded.Count > 0
                && native.DBIdentify(cache, capture.Template, out var found, out var score) == ZkfpCodes.Ok
                && loaded.TryGetValue(found, out var match)
                    ? new FingerprintMatch(match, score > int.MaxValue ? int.MaxValue : (int)score)
                    : null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        ITimer? timer;
        FingerprintReaderState? changed;
        lock (gate)
        {
            disposed = true;
            timer = poll;
            poll = null;
            Close();
            if (initialized && native is not null)
            {
                native.Terminate();
                initialized = false;
            }

            changed = SetState(FingerprintReaderState.NotConnected);
        }

        if (timer is not null)
        {
            await timer.DisposeAsync().ConfigureAwait(false);
        }

        Raise(changed);
    }

    // Capture: poll the sensor until a finger gives a template; a device error closes the reader.
    private async Task<FingerprintCapture?> CaptureCoreAsync(CancellationToken ct)
    {
        var errors = 0;
        while (true)
        {
            if (ct.IsCancellationRequested)
            {
                return null;
            }

            int result;
            byte[] template = new byte[ZkfpCodes.MaxTemplateSize];
            uint size = (uint)template.Length;
            lock (gate)
            {
                if (device == 0 || native is null)
                {
                    throw new FingerprintReaderNotConnectedException();
                }

                var image = new byte[imageSize];
                result = native.AcquireFingerprint(device, image, template, ref size);
            }

            if (result == ZkfpCodes.Ok && size is > 0 and <= ZkfpCodes.MaxTemplateSize)
            {
                errors = 0;
                if (!fingerDown)
                {
                    fingerDown = true;
                    return new FingerprintCapture(TemplateFormat, template[..(int)size], 0);
                }
            }
            else if (result is ZkfpCodes.Capture or ZkfpCodes.Busy)
            {
                errors = 0;
                fingerDown = false;
            }
            else if (result is ZkfpCodes.NoDevice or ZkfpCodes.Open or ZkfpCodes.InvalidHandle || ++errors >= MaxCaptureErrors)
            {
                Gone();
                throw new FingerprintReaderNotConnectedException();
            }

            try
            {
                await Task.Delay(CaptureEvery, time, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
        }
    }

    // Before a capture or an enrolment: the reader opened on demand (true: close it after), or already open (false).
    private bool OpenSession()
    {
        FingerprintReaderState? changed = null;
        try
        {
            lock (gate)
            {
                if (device != 0)
                {
                    return false;
                }

                TryOpen();
                if (device != 0)
                {
                    return true;
                }

                // Plugged in but another program holds it (the kiosk window), or it went away.
                var busy = openFailed;
                present = busy;
                changed = SetState(CurrentState());
                if (busy)
                {
                    throw new FingerprintReaderBusyException();
                }

                throw new FingerprintReaderNotConnectedException();
            }
        }
        finally
        {
            Raise(changed);
        }
    }

    private void EndSession(bool opened)
    {
        if (!opened || keepOpen)
        {
            return;
        }

        lock (gate)
        {
            Close();
        }
    }

    // Under the gate: on demand, a reader is plugged in (the SDK started, counted, stopped; nothing opened).
    private bool IsPluggedIn()
    {
        if (Load() is not { } sdk || sdk.Init() is not (ZkfpCodes.Ok or ZkfpCodes.AlreadyInit))
        {
            return false;
        }

        var count = sdk.GetDeviceCount();
        sdk.Terminate();
        initialized = false;
        return count > 0;
    }

    // Under the gate.
    private FingerprintReaderState CurrentState() =>
        device != 0 || (!keepOpen && present) ? FingerprintReaderState.Ready
        : keepOpen && openFailed ? FingerprintReaderState.Error
        : FingerprintReaderState.NotConnected;

    // Under the gate: the SDK, loaded once (looked for again every LoadRetryEvery while it is missing); null without it.
    private IZkfpNative? Load()
    {
        if (native is null && time.GetUtcNow() >= nextLoad)
        {
            native = load();
            if (native is null)
            {
                nextLoad = time.GetUtcNow() + LoadRetryEvery;
            }
        }

        return native;
    }

    private void EnsureReady()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (State != FingerprintReaderState.Ready)
        {
            throw new FingerprintReaderNotConnectedException();
        }
    }

    private int Native(Func<IZkfpNative, int> call)
    {
        lock (gate)
        {
            return device == 0 || native is null ? throw new FingerprintReaderNotConnectedException() : call(native);
        }
    }

    // The reader went away during a capture: closed now, opened again by the poll when it is back.
    private void Gone()
    {
        FingerprintReaderState? changed;
        lock (gate)
        {
            Close();
            (present, openFailed) = (false, false);
            changed = SetState(CurrentState());
        }

        Raise(changed);
    }

    // Under the gate: opens the first reader; openFailed when one is plugged in but cannot be opened (another program has it).
    private void TryOpen()
    {
        openFailed = false;
        if (Load() is not { } sdk)
        {
            return;
        }

        if (!initialized)
        {
            if (sdk.Init() is not (ZkfpCodes.Ok or ZkfpCodes.AlreadyInit))
            {
                return;
            }

            initialized = true;
        }

        if (sdk.GetDeviceCount() <= 0)
        {
            // Start again from Init next time, so a reader plugged in later is found.
            sdk.Terminate();
            initialized = false;
            return;
        }

        var opened = sdk.OpenDevice(0);
        var size = opened == 0 ? 0 : ImageSize(sdk, opened);
        var db = size > 0 ? sdk.DBInit() : 0;
        if (db == 0)
        {
            if (opened != 0)
            {
                sdk.CloseDevice(opened);
            }

            sdk.Terminate();
            initialized = false;
            openFailed = true;
            return;
        }

        (device, cache, imageSize, fingerDown) = (opened, db, size, false);
        name = ProductName(sdk, opened) ?? DefaultName;
        loaded.Clear();
        loadedFrom = null;
    }

    // Under the gate: the open reader still answers.
    private bool StillThere() =>
        native is { } sdk && sdk.GetDeviceCount() > 0 && IntParameter(sdk, device, ZkfpCodes.ParamImageWidth) is > 0;

    // Under the gate.
    private void Close()
    {
        if (native is not null)
        {
            if (cache != 0)
            {
                native.DBFree(cache);
            }

            if (device != 0)
            {
                native.CloseDevice(device);
            }

            if (initialized && device != 0)
            {
                native.Terminate();
                initialized = false;
            }
        }

        (device, cache, imageSize, fingerDown) = (0, 0, 0, false);
        loaded.Clear();
        loadedFrom = null;
    }

    private static int ImageSize(IZkfpNative sdk, nint opened)
    {
        var width = IntParameter(sdk, opened, ZkfpCodes.ParamImageWidth) ?? 0;
        var height = IntParameter(sdk, opened, ZkfpCodes.ParamImageHeight) ?? 0;
        return width > 0 && height > 0 ? width * height : Math.Max(IntParameter(sdk, opened, ZkfpCodes.ParamImageSize) ?? 0, 0);
    }

    private static int? IntParameter(IZkfpNative sdk, nint handle, int code)
    {
        var value = new byte[4];
        uint size = 4;
        return sdk.GetParameters(handle, code, value, ref size) == ZkfpCodes.Ok && size == 4 ? BitConverter.ToInt32(value, 0) : null;
    }

    private static string? ProductName(IZkfpNative sdk, nint handle)
    {
        var value = new byte[64];
        uint size = (uint)value.Length;
        if (sdk.GetParameters(handle, ZkfpCodes.ParamProductName, value, ref size) != ZkfpCodes.Ok || size == 0 || size > value.Length)
        {
            return null;
        }

        var text = Encoding.ASCII.GetString(value, 0, (int)size).TrimEnd('\0', ' ').Trim();
        return text.Length == 0 ? null : text.StartsWith("ZK", StringComparison.OrdinalIgnoreCase) ? "ZKTeco " + text : text;
    }

    // Under the gate: the new state, or null when it did not change.
    private FingerprintReaderState? SetState(FingerprintReaderState value)
    {
        if (state == value)
        {
            return null;
        }

        state = value;
        return value;
    }

    private void Raise(FingerprintReaderState? changed)
    {
        if (changed is { } value)
        {
            StateChanged?.Invoke(this, value);
        }
    }
}
