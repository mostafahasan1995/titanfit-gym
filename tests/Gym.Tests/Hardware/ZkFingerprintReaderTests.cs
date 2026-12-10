using Gym.Contracts;
using Gym.Domain;
using Gym.UI.Attendance;
using Gym.UI.Hardware;

namespace Gym.Tests.Hardware;

/// <summary>
/// v0.8 part 3: the ZKTeco ZK9500 reader over a fake ZKFinger SDK (<see cref="IZkfpNative"/>): no SDK, no reader, plugged
/// in and out, the 3-press enrolment (same finger, a different one, a failed merge), 1:N identification (a match, no
/// match), a reader pulled out during a capture, and the Admin app's on-demand use next to the kiosk window. The real
/// device is tested on site (docs/PLAN.md).
/// </summary>
public sealed class ZkFingerprintReaderTests
{
    [Fact]
    public async Task Without_the_SDK_the_reader_is_not_connected_and_never_throws_on_a_poll()
    {
        var loads = 0;
        await using var reader = new ZkFingerprintReader(() =>
        {
            loads++;
            return null;
        });
        var changes = new List<FingerprintReaderState>();
        reader.StateChanged += (_, state) => changes.Add(state);

        reader.Poll();
        reader.Poll();

        Assert.Equal(FingerprintReaderState.NotConnected, reader.State);
        Assert.Empty(changes);
        Assert.Equal(1, loads); // looked for again only after ZkFingerprintReader.LoadRetryEvery
        await Assert.ThrowsAsync<FingerprintReaderNotConnectedException>(() => reader.CaptureAsync());
        await Assert.ThrowsAsync<FingerprintReaderNotConnectedException>(() => reader.EnrollAsync());
        Assert.Null(reader.Identify(new FingerprintCapture(ZkFingerprintReader.TemplateFormat, [1], 0), [Template(1, 1)]));
    }

    [Fact]
    public void The_real_SDK_is_not_on_this_PC_so_it_does_not_load()
    {
        // The CI runner has no ZKTeco driver: TryLoad says why instead of throwing.
        Assert.Null(ZkfpNative.TryLoad(out var problem));
        Assert.False(string.IsNullOrWhiteSpace(problem));
    }

    [Fact]
    public async Task No_reader_is_not_connected_and_a_reader_plugged_in_later_is_found()
    {
        var sdk = new FakeZkfp { Devices = 0 };
        await using var reader = new ZkFingerprintReader(() => sdk);
        var changes = new List<FingerprintReaderState>();
        reader.StateChanged += (_, state) => changes.Add(state);

        reader.Poll();
        Assert.Equal(FingerprintReaderState.NotConnected, reader.State);
        Assert.Equal(1, sdk.Terminates); // started again from Init next time, so a new reader is seen
        Assert.Equal(0, sdk.Opens);

        sdk.Devices = 1;
        reader.Poll();

        Assert.Equal(FingerprintReaderState.Ready, reader.State);
        Assert.Equal(new[] { FingerprintReaderState.Ready }, changes);
        Assert.Equal("ZKTeco ZK9500", reader.Name);
        Assert.Equal(1, sdk.Opens);
    }

    [Fact]
    public async Task A_reader_pulled_out_while_idle_is_seen_by_the_poll()
    {
        var sdk = new FakeZkfp();
        await using var reader = new ZkFingerprintReader(() => sdk);
        reader.Poll();
        Assert.Equal(FingerprintReaderState.Ready, reader.State);

        sdk.Devices = 0;
        sdk.Unplugged = true;
        reader.Poll();

        Assert.Equal(FingerprintReaderState.NotConnected, reader.State);
        Assert.Equal(1, sdk.Closes);
        Assert.True(sdk.Terminates >= 1);
    }

    [Fact]
    public async Task A_failing_driver_on_a_poll_leaves_the_reader_not_connected()
    {
        var sdk = new FakeZkfp { ThrowOnCount = true };
        await using var reader = new ZkFingerprintReader(() => sdk);

        reader.Poll();

        Assert.Equal(FingerprintReaderState.NotConnected, reader.State);
    }

    [Fact]
    public async Task Enrolment_takes_three_presses_of_the_same_finger_and_merges_them()
    {
        var sdk = new FakeZkfp();
        sdk.Captures.Enqueue(Capture.NoFinger);
        sdk.Captures.Enqueue(Capture.Finger([1, 1]));
        sdk.Captures.Enqueue(Capture.Finger([1, 1])); // still on the sensor: not a second press
        sdk.Captures.Enqueue(Capture.NoFinger);
        sdk.Captures.Enqueue(Capture.Finger([2, 2]));
        sdk.Captures.Enqueue(Capture.NoFinger);
        sdk.Captures.Enqueue(Capture.Finger([3, 3]));
        sdk.MatchScore = 85;
        sdk.Merged = [9, 9, 9, 9];
        await using var reader = new ZkFingerprintReader(() => sdk);
        reader.Poll();
        var presses = new List<int>();

        var enrollment = await reader.EnrollAsync(new SyncProgress(presses.Add));

        Assert.Equal(ZkFingerprintReader.TemplateFormat, enrollment.Format);
        Assert.Equal(new byte[] { 9, 9, 9, 9 }, enrollment.Template);
        Assert.Equal("ZKTeco ZK9500", enrollment.Device);
        Assert.Equal(new[] { 1, 2, 3 }, presses);
        Assert.Equal(new[] { new byte[] { 1, 1 }, new byte[] { 2, 2 }, new byte[] { 3, 3 } }, sdk.MergedFrom);
        Assert.Equal(2, sdk.Matches); // each new press against the one before
        Assert.All(sdk.ImageSizes, size => Assert.Equal(300 * 400, size)); // the picture stays in the SDK's buffer
    }

    [Fact]
    public async Task Another_finger_in_the_enrolment_stops_it_and_nothing_is_merged()
    {
        var sdk = new FakeZkfp { MatchScore = 0 };
        sdk.Captures.Enqueue(Capture.Finger([1]));
        sdk.Captures.Enqueue(Capture.NoFinger);
        sdk.Captures.Enqueue(Capture.Finger([7]));
        await using var reader = new ZkFingerprintReader(() => sdk);
        reader.Poll();

        var error = await Assert.ThrowsAsync<FingerprintEnrollmentException>(() => reader.EnrollAsync());

        Assert.Equal(FingerprintEnrollmentProblem.DifferentFinger, error.Problem);
        Assert.Empty(sdk.MergedFrom);
        Assert.Equal(KioskText.EnrollDifferentFinger, KioskText.ReaderProblem(error));
        Assert.Equal(FingerprintReaderState.Ready, reader.State);
    }

    [Fact]
    public async Task A_failed_merge_gives_no_template()
    {
        var sdk = new FakeZkfp { MatchScore = 70, MergeResult = ZkfpCodes.Merge };
        foreach (var t in new byte[] { 1, 2, 3 })
        {
            sdk.Captures.Enqueue(Capture.Finger([t]));
            sdk.Captures.Enqueue(Capture.NoFinger);
        }

        await using var reader = new ZkFingerprintReader(() => sdk);
        reader.Poll();

        var error = await Assert.ThrowsAsync<FingerprintEnrollmentException>(() => reader.EnrollAsync());

        Assert.Equal(FingerprintEnrollmentProblem.MergeFailed, error.Problem);
        Assert.Equal(KioskText.EnrollMergeFailed, KioskText.ReaderProblem(error));
    }

    [Fact]
    public async Task Identify_loads_the_templates_of_its_format_once_and_gives_the_one_the_SDK_matched()
    {
        var sdk = new FakeZkfp();
        await using var reader = new ZkFingerprintReader(() => sdk);
        reader.Poll();
        IReadOnlyList<FingerprintTemplateDto> templates =
        [
            Template(11, 1),
            Template(12, 2) with { Format = "another-reader" },
            Template(13, 3),
        ];
        sdk.IdentifyAs = template => template[0] == 3 ? (ZkfpCodes.Ok, 2u, 77u) : (ZkfpCodes.Fail, 0u, 0u);

        var match = reader.Identify(new FingerprintCapture(ZkFingerprintReader.TemplateFormat, [3], 0), templates);
        var none = reader.Identify(new FingerprintCapture(ZkFingerprintReader.TemplateFormat, [5], 0), templates);

        Assert.NotNull(match);
        Assert.Equal((13L, 77), (match.Template.Id, match.Score));
        Assert.Null(none);
        Assert.Equal(new (uint, byte)[] { (1u, 1), (2u, 3) }, sdk.Added); // ids from 1; the other format is left out
        Assert.Equal(1, sdk.Clears); // the same list is not loaded again

        // A new list (the kiosk fetched the templates again) is loaded again.
        reader.Identify(new FingerprintCapture(ZkFingerprintReader.TemplateFormat, [3], 0), [.. templates]);
        Assert.Equal(2, sdk.Clears);

        // A capture of another format is never compared.
        Assert.Null(reader.Identify(new FingerprintCapture("another-reader", [3], 0), templates));
    }

    [Fact]
    public async Task A_reader_pulled_out_during_a_capture_is_not_connected_until_it_is_back()
    {
        var sdk = new FakeZkfp();
        sdk.Captures.Enqueue(Capture.NoFinger);
        sdk.Captures.Enqueue(Capture.NoFinger);
        sdk.Captures.Enqueue(new Capture(ZkfpCodes.InvalidHandle, []));
        await using var reader = new ZkFingerprintReader(() => sdk);
        reader.Poll();
        var changes = new List<FingerprintReaderState>();
        reader.StateChanged += (_, state) => changes.Add(state);

        await Assert.ThrowsAsync<FingerprintReaderNotConnectedException>(() => reader.CaptureAsync());

        Assert.Equal(FingerprintReaderState.NotConnected, reader.State);
        Assert.Equal(new[] { FingerprintReaderState.NotConnected }, changes);
        Assert.Equal(1, sdk.Closes);
        await Assert.ThrowsAsync<FingerprintReaderNotConnectedException>(() => reader.CaptureAsync());

        // Plugged in again: the next poll opens it.
        reader.Poll();
        Assert.Equal(FingerprintReaderState.Ready, reader.State);
        Assert.Equal(2, sdk.Opens);
    }

    [Fact]
    public async Task A_cancelled_capture_gives_null()
    {
        var sdk = new FakeZkfp();
        await using var reader = new ZkFingerprintReader(() => sdk);
        reader.Poll();
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));

        Assert.Null(await reader.CaptureAsync(cancel.Token)); // nobody puts a finger on it
        Assert.Equal(FingerprintReaderState.Ready, reader.State);
    }

    [Fact]
    public async Task On_demand_the_reader_is_ready_while_plugged_in_and_opened_only_for_an_enrolment()
    {
        var sdk = new FakeZkfp { MatchScore = 60, Merged = [4, 4] };
        foreach (var t in new byte[] { 1, 2, 3 })
        {
            sdk.Captures.Enqueue(Capture.Finger([t]));
            sdk.Captures.Enqueue(Capture.NoFinger);
        }

        await using var reader = new ZkFingerprintReader(() => sdk, keepOpen: false);
        reader.Poll();
        Assert.Equal(FingerprintReaderState.Ready, reader.State);
        Assert.Equal(0, sdk.Opens); // only counted

        var enrollment = await reader.EnrollAsync();

        Assert.Equal(new byte[] { 4, 4 }, enrollment.Template);
        Assert.Equal((1, 1), (sdk.Opens, sdk.Closes)); // closed right after, for the kiosk window
        sdk.Devices = 0;
        reader.Poll();
        Assert.Equal(FingerprintReaderState.NotConnected, reader.State);
    }

    [Fact]
    public async Task On_demand_a_reader_held_by_the_kiosk_window_says_so()
    {
        var sdk = new FakeZkfp { OpenFails = true };
        await using var reader = new ZkFingerprintReader(() => sdk, keepOpen: false);
        reader.Poll();
        Assert.Equal(FingerprintReaderState.Ready, reader.State);

        var error = await Assert.ThrowsAsync<FingerprintReaderBusyException>(() => reader.EnrollAsync());

        Assert.Equal(KioskText.ReaderBusy, KioskText.ReaderProblem(error));
    }

    [Fact]
    public async Task Kept_open_a_reader_that_does_not_open_is_an_error_not_ready()
    {
        var sdk = new FakeZkfp { OpenFails = true };
        await using var reader = new ZkFingerprintReader(() => sdk);

        reader.Poll();

        Assert.Equal(FingerprintReaderState.Error, reader.State);
        await Assert.ThrowsAsync<FingerprintReaderNotConnectedException>(() => reader.CaptureAsync());
    }

    [Fact]
    public async Task The_kiosk_loop_reads_a_finger_and_matches_it_on_the_real_reader_class()
    {
        var sdk = new FakeZkfp();
        sdk.Captures.Enqueue(Capture.Finger([3]));
        sdk.IdentifyAs = _ => (ZkfpCodes.Ok, 1u, 90u);
        await using var reader = new ZkFingerprintReader(() => sdk);
        reader.Poll();
        long? seen = null;
        await using var loop = new FingerprintScanLoop(reader, _ => Task.FromResult<IReadOnlyList<FingerprintTemplateDto>>([Template(55, 3)]), id =>
        {
            seen = id;
            return Task.CompletedTask;
        });

        Assert.True(await loop.ScanOnceAsync(CancellationToken.None));

        Assert.Equal(55L, seen);
    }

    [Fact]
    public void The_reader_messages_are_in_both_languages()
    {
        Assert.Equal("قارئ البصمة غير موصول", KioskText.ReaderNotConnected.Ar);
        Assert.Equal("Fingerprint reader not connected", KioskText.ReaderNotConnected.En);
        Assert.Equal(KioskText.ReaderNotConnected, KioskText.ReaderProblem(new FingerprintReaderNotConnectedException()));
        Assert.Null(KioskText.ReaderProblem(new InvalidOperationException()));
        Assert.Equal(FingerprintReaderState.NotConnected, FingerprintDevice.Reader.State); // no reader started in the tests
    }

    private static FingerprintTemplateDto Template(long id, byte first) =>
        new(id, FingerprintOwner.Staff, 2, null, FingerPosition.RightIndex, ZkFingerprintReader.TemplateFormat, [first, 0, 0]);

    private sealed record Capture(int Result, byte[] Template)
    {
        public static Capture NoFinger { get; } = new(ZkfpCodes.Capture, []);

        public static Capture Finger(byte[] template) => new(ZkfpCodes.Ok, template);
    }

    /// <summary>Reports at once (Progress&lt;T&gt; would post to a thread pool thread).</summary>
    private sealed class SyncProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }

    /// <summary>The ZKFinger SDK as the documents describe it, scripted.</summary>
    private sealed class FakeZkfp : IZkfpNative
    {
        private const nint Device = 0x1234;
        private const nint Cache = 0x5678;

        public int Devices { get; set; } = 1;

        public bool Unplugged { get; set; }

        public bool OpenFails { get; set; }

        public bool ThrowOnCount { get; set; }

        public int MatchScore { get; set; } = 80;

        public int MergeResult { get; set; } = ZkfpCodes.Ok;

        public byte[] Merged { get; set; } = [1, 2, 3];

        public Queue<Capture> Captures { get; } = new();

        public Func<byte[], (int Result, uint Fid, uint Score)> IdentifyAs { get; set; } = _ => (ZkfpCodes.Fail, 0, 0);

        public int Opens { get; private set; }

        public int Closes { get; private set; }

        public int Terminates { get; private set; }

        public int Matches { get; private set; }

        public int Clears { get; private set; }

        public List<byte[]> MergedFrom { get; } = [];

        public List<(uint Fid, byte First)> Added { get; } = [];

        public List<int> ImageSizes { get; } = [];

        public int Init() => ZkfpCodes.Ok;

        public int Terminate()
        {
            Terminates++;
            return ZkfpCodes.Ok;
        }

        public int GetDeviceCount() => ThrowOnCount ? throw new InvalidOperationException("driver") : Devices;

        public nint OpenDevice(int index)
        {
            if (OpenFails || Devices == 0)
            {
                return 0;
            }

            Opens++;
            Unplugged = false;
            return Device;
        }

        public int CloseDevice(nint device)
        {
            Closes++;
            return ZkfpCodes.Ok;
        }

        public int GetParameters(nint device, int code, byte[] value, ref uint size)
        {
            if (Unplugged)
            {
                return ZkfpCodes.InvalidHandle;
            }

            var number = code switch
            {
                ZkfpCodes.ParamImageWidth => 300,
                ZkfpCodes.ParamImageHeight => 400,
                _ => -1,
            };
            if (code == ZkfpCodes.ParamProductName)
            {
                var name = "ZK9500\0"u8.ToArray();
                name.CopyTo(value, 0);
                size = (uint)name.Length;
                return ZkfpCodes.Ok;
            }

            if (number < 0)
            {
                return ZkfpCodes.InvalidHandle;
            }

            BitConverter.GetBytes(number).CopyTo(value, 0);
            size = 4;
            return ZkfpCodes.Ok;
        }

        public int AcquireFingerprint(nint device, byte[] image, byte[] template, ref uint templateSize)
        {
            ImageSizes.Add(image.Length);
            var next = Captures.Count > 0 ? Captures.Dequeue() : Capture.NoFinger;
            if (next.Result == ZkfpCodes.Ok)
            {
                next.Template.CopyTo(template, 0);
                templateSize = (uint)next.Template.Length;
            }

            return next.Result;
        }

        public nint DBInit() => Cache;

        public int DBFree(nint db) => ZkfpCodes.Ok;

        public int DBMerge(nint db, byte[] template1, byte[] template2, byte[] template3, byte[] merged, ref uint mergedSize)
        {
            if (MergeResult != ZkfpCodes.Ok)
            {
                return MergeResult;
            }

            MergedFrom.AddRange([Trim(template1), Trim(template2), Trim(template3)]);
            Merged.CopyTo(merged, 0);
            mergedSize = (uint)Merged.Length;
            return ZkfpCodes.Ok;
        }

        public int DBAdd(nint db, uint fid, byte[] template)
        {
            Added.Add((fid, template[0]));
            return ZkfpCodes.Ok;
        }

        public int DBClear(nint db)
        {
            Clears++;
            Added.Clear();
            return ZkfpCodes.Ok;
        }

        public int DBIdentify(nint db, byte[] template, out uint fid, out uint score)
        {
            var (result, found, value) = IdentifyAs(template);
            (fid, score) = (found, value);
            return result;
        }

        public int DBMatch(nint db, byte[] template1, byte[] template2)
        {
            Matches++;
            return MatchScore;
        }

        // The templates handed over are the captured ones (no padding from the capture buffer).
        private static byte[] Trim(byte[] template) => template;
    }
}
